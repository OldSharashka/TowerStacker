using UnityEngine;

namespace Tower.Unity.View
{
    // ArtPrototype has a single board and a single game camera. The fixed setting
    // leaves the scene sky, shared materials and shader uniforms untouched.
    internal sealed class HarborLighting
    {
        internal enum Preset { Fixed, Morning, Sunset, Night, Automatic }

        private static readonly int Weights = Shader.PropertyToID("_TowerHarborLight");
        private Vector4 current;
        private const float TitleHold = 6f;
        private const float TitleFade = 4f;
        private double titleStartedAt;
        private int round = -1;
        private int previousRound;
        private PlanetSpin turn;
        private Color morningRim, morningFill;
        private Material sky, morningSky;
        private bool useSceneSky;
        private Color baseTint;
        private float baseExposure;
        private Skybox background;
        private Material previous;
        private bool added;
        private bool wasEnabled;
        private Vector4 savedWeights;
        private Renderer atmosphere;
        private MaterialPropertyBlock originalRim;
        private MaterialPropertyBlock rim;

        internal void SetRound(int next, PlanetSpin motion)
        {
            if (next < 0) titleStartedAt = Time.timeAsDouble;
            previousRound = round;
            round = next;
            turn = motion && next > 0 && next == previousRound + 1 ? motion : null;
        }

        private static Vector4 WeightsFor(int index) => index switch
        {
            0 => new Vector4(1, 0, 0, 1),
            1 => new Vector4(0, 1, 0, 1),
            _ => new Vector4(0, 0, 1, 1)
        };

        private Vector4 TitleDaylight()
        {
            // Only the menu runs on elapsed time. Wrap at dawn without accumulating frame drift.
            const float period = TitleHold + TitleFade;
            double elapsed = (Time.timeAsDouble - titleStartedAt) % (3 * period);
            int from = (int)(elapsed / period);
            float fade = (float)(elapsed - from * period - TitleHold) / TitleFade;
            return Vector4.Lerp(WeightsFor(from), WeightsFor((from + 1) % 3), Mathf.SmoothStep(0, 1, fade));
        }

        private Vector4 Daylight(Preset mode)
        {
            // Track the same clock as the spin, even while a manual preview is selected.
            float t = turn ? turn.TransitionProgress : 1f;
            if (t >= 1f) turn = null;
            if (mode != Preset.Automatic)
                return mode == Preset.Fixed ? Vector4.zero : WeightsFor((int)mode - 1);
            if (round < 0) return TitleDaylight();
            var target = WeightsFor(round);
            if (!turn) return target;
            // Ease off before the face stops, leaving a stable frame for the card offer.
            return Vector4.Lerp(WeightsFor(previousRound), target, Mathf.SmoothStep(0, 1, t / .94f));
        }

        private bool CreateSky()
        {
            // Preserve the scene's cubemaps, horizon and rotation without editing the shared asset.
            var source = RenderSettings.skybox;
            useSceneSky = source && source.HasProperty("_CubemapTransition") &&
                source.HasProperty("_TintColor") && source.HasProperty("_Exposure") &&
                source.HasProperty("_Tex") && source.GetTexture("_Tex") &&
                source.HasProperty("_Tex_Blend") && source.GetTexture("_Tex_Blend");
            if (useSceneSky)
            {
                sky = new Material(source);
                var dayShader = Resources.Load<Shader>("TowerMorningSky");
                if (dayShader && dayShader.isSupported)
                {
                    morningSky = new Material(dayShader) { name = "Sunny harbor", hideFlags = HideFlags.DontSave };
                    morningSky.CopyPropertiesFromMaterial(source);
                }
                baseTint = source.GetColor("_TintColor");
                baseExposure = source.GetFloat("_Exposure");
            }
            else
            {
                var fallback = Resources.Load<Shader>("TowerHarborSky");
                if (!fallback || !fallback.isSupported) return false;
                sky = new Material(fallback);
            }
            sky.name = "Harbor sky";
            sky.hideFlags = HideFlags.DontSave;
            return true;
        }

        private void ShadeSky(Vector4 w)
        {
            // At dusk and night keep the original rotating sky material and its exact colour response.
            var target = w.x > 0 && morningSky ? morningSky : sky;
            if (background.material != target) background.material = target;
            target.SetFloat("_CubemapTransition", .012f * w.x + .765f * w.y + .951f * w.z);
            Color tint = new Color(1.02f, 1.06f, .99f) * w.x +
                new Color(1.23f, .965f, .87f) * w.y + new Color(.54f, .75f, 1.08f) * w.z;
            target.SetColor("_TintColor", baseTint * tint);
            target.SetFloat("_Exposure", baseExposure * (1.06f * w.x + 1.03f * w.y + .62f * w.z));
        }

        internal void Apply(Preset mode, Transform board)
        {
            var next = Daylight(mode);
            if (next.Equals(current)) return;
            if (next == Vector4.zero)
            {
                Restore();
                return;
            }
            if (current == Vector4.zero)
            {
                var camera = Camera.main;
                if (!camera) return;
                if (!CreateSky()) return;
                added = !camera.TryGetComponent(out background);
                if (added) background = camera.gameObject.AddComponent<Skybox>();
                previous = background.material;
                wasEnabled = background.enabled;
                background.material = sky;
                background.enabled = true;
                savedWeights = Shader.GetGlobalVector(Weights);
                var shell = board ? board.Find("PlanetEnvironment/Atmos") : null;
                if (shell && shell.TryGetComponent(out atmosphere))
                {
                    originalRim = new MaterialPropertyBlock();
                    rim = new MaterialPropertyBlock();
                    atmosphere.GetPropertyBlock(originalRim);
                    atmosphere.GetPropertyBlock(rim);
                    morningRim = atmosphere.sharedMaterial.GetColor("_Color2") * .64f;
                    morningFill = atmosphere.sharedMaterial.GetColor("_Color");
                }
            }
            if (useSceneSky) ShadeSky(next);
            if (atmosphere)
            {
                // Atmos is a shared Shader Graph material. Only override this board's shell.
                rim.SetColor("_Color2", morningRim * next.x +
                    new Color(.40f,.24f,.24f,0) * next.y + new Color(.055f,.405f,.64f,0) * next.z);
                rim.SetColor("_Color", morningFill * next.x +
                    new Color(.52f,.27f,.19f,1) * next.y + new Color(.12f,.255f,.41f,1) * next.z);
                atmosphere.SetPropertyBlock(rim);
            }
            current = next;
            Shader.SetGlobalVector(Weights, next);
        }

        internal void Restore()
        {
            if (current == Vector4.zero) return;
            Shader.SetGlobalVector(Weights, savedWeights);
            if (background)
            {
                background.material = previous;
                background.enabled = !added && wasEnabled;
                if (added) Object.Destroy(background);
            }
            if (atmosphere) atmosphere.SetPropertyBlock(originalRim);
            atmosphere = null;
            Object.Destroy(sky);
            if (morningSky) Object.Destroy(morningSky);
            current = Vector4.zero;
        }
    }
}

#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public class RippleEffectURP : MonoBehaviour
{
    public AnimationCurve waveform = new AnimationCurve(
        new Keyframe(0.00f, 0.50f, 0, 0),
        new Keyframe(0.05f, 1.00f, 0, 0),
        new Keyframe(0.10f, 0.50f, 0, 0),
        new Keyframe(0.15f, 0.10f, 0, 0),
        new Keyframe(0.25f, 0.80f, 0, 0),
        new Keyframe(0.35f, 0.30f, 0, 0),
        new Keyframe(0.45f, 0.60f, 0, 0),
        new Keyframe(0.50f, 0.46f, 0, 0),
        new Keyframe(0.65f, 0.55f, 0, 0),
        new Keyframe(0.75f, 0.52f, 0, 0),
        new Keyframe(0.90f, 0.55f, 0, 0),
        new Keyframe(0.99f, 0.50f, 0, 0));

    [Range(.01f, 1f)] public float refractionStrength = .5f;
    public Color reflectionColor = Color.gray;
    [Range(.01f, 1f)] public float reflectionStrength = .7f;
    [Range(1f, 3f)] public float waveSpeed = 1.25f;
    [Range(.01f, 1f)] public float radius = .5f;

    [SerializeField, Min(.1f)] private float playbackSpeed = 2.9f;
    [SerializeField, Min(.1f)] private float duration = .42f;
    [SerializeField] private Shader shader;

    public bool activation;

    private static readonly int[] DropIds =
    {
        Shader.PropertyToID("_Drop1"), Shader.PropertyToID("_Drop2"), Shader.PropertyToID("_Drop3")
    };

    private struct Drop
    {
        public Transform Anchor;
        public Vector3 Position;
        public float Age;
        public float Strength;
        public float Speed;
        public bool SurfaceRings;
        public bool Active;
    }

    private readonly Drop[] drops = new Drop[DropIds.Length];
    private int nextDrop;
    private Material material;
    private Texture2D gradTexture;
    private Camera effectCamera;
#if UNITY_EDITOR
    private double lastEditorUpdate;
#endif

    private void OnEnable()
    {
#if UNITY_EDITOR
        EditorApplication.update += EditorUpdate;
#endif
    }

    private void OnDisable()
    {
        ClearRipple();
#if UNITY_EDITOR
        EditorApplication.update -= EditorUpdate;
#endif
    }

    public void Init()
    {
        if (material) return;

        if (!shader) shader = Shader.Find("Hidden/Ripple Effect URP");
        if (!shader)
        {
            Debug.LogError("未找到波纹 Shader，请检查 RippleEffectURP 的引用。", this);
            return;
        }

        effectCamera = GetComponent<Camera>();
        const int samples = 256;
        var pixels = new Color32[samples];
        for (int i = 0; i < samples; i++)
        {
            byte weight = (byte)Mathf.RoundToInt(Mathf.Clamp01(waveform.Evaluate(i / (samples - 1f))) * 255f);
            pixels[i] = new Color32(0, 0, 0, weight);
        }

        gradTexture = new Texture2D(samples, 1, TextureFormat.RGBA32, false, true)
        {
            filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        gradTexture.SetPixels32(pixels);
        gradTexture.Apply(false, true);

        material = new Material(shader) { hideFlags = HideFlags.DontSave };
        material.SetTexture("_GradTex", gradTexture);
    }

    public void ActivateRipple(Vector3 worldPosition, Transform anchor = null, float strength = 1f,
        float speed = 1f, bool surfaceRings = false)
    {
        if (!material) Init();
        if (!material) return;

        drops[nextDrop] = new Drop
        {
            Anchor = anchor,
            Position = anchor ? anchor.InverseTransformPoint(worldPosition) : worldPosition,
            Strength = strength,
            Speed = speed,
            SurfaceRings = surfaceRings,
            Active = true
        };
        nextDrop = (nextDrop + 1) % drops.Length;
        activation = true;
#if UNITY_EDITOR
        if (!Application.isPlaying) lastEditorUpdate = EditorApplication.timeSinceStartup;
#endif
        UpdateDrops(0f);
    }

    private void LateUpdate()
    {
        if (activation) UpdateDrops(Time.deltaTime);
    }

#if UNITY_EDITOR
    private void EditorUpdate()
    {
        if (Application.isPlaying || !activation) return;
        double now = EditorApplication.timeSinceStartup;
        UpdateDrops((float)(now - lastEditorUpdate));
        lastEditorUpdate = now;
        SceneView.RepaintAll();
    }
#endif

    private void UpdateDrops(float delta)
    {
        Camera camera = effectCamera;
#if UNITY_EDITOR
        if (!Application.isPlaying && SceneView.lastActiveSceneView != null)
            camera = SceneView.lastActiveSceneView.camera;
#endif
        if (!camera || !material)
        {
            ClearRipple();
            return;
        }

        bool hasActive = false;
        bool hasVisible = false;
        bool hasSurfaceRings = false;
        for (int i = 0; i < drops.Length; i++)
        {
            ref Drop drop = ref drops[i];
            drop.Age += delta * drop.Speed;
            drop.Active &= drop.Age < duration;
            hasActive |= drop.Active;

            Vector4 value = Vector4.zero;
            if (drop.Active)
            {
                var world = drop.Anchor ? drop.Anchor.TransformPoint(drop.Position) : drop.Position;
                var viewport = camera.WorldToViewportPoint(world);
                if (viewport.z > 0f && viewport.x * camera.aspect >= -radius &&
                    viewport.x * camera.aspect <= camera.aspect + radius &&
                    viewport.y >= -radius && viewport.y <= 1f + radius)
                {
                    float progress = drop.Age / duration;
                    float strength = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, progress));
                    value = new Vector4(viewport.x * camera.aspect, viewport.y, drop.Age * playbackSpeed,
                        strength * drop.Strength);
                    hasVisible = true;
                    hasSurfaceRings |= drop.SurfaceRings;
                }
            }
            material.SetVector(DropIds[i], value);
        }

        activation = hasActive;
        if (hasVisible)
        {
            material.SetColor("_Reflection", reflectionColor);
            material.SetVector("_Params1",
                new Vector4(camera.aspect, 1f, 1f / Mathf.Max(.01f, waveSpeed), hasSurfaceRings ? 1f : 0f));
            material.SetVector("_Params2", new Vector4(1f, 1f / camera.aspect, refractionStrength, reflectionStrength));
            material.SetVector("_radius", new Vector4(radius, 0f, 0f, 0f));
        }
        RippleEffectRenderPass.SetMaterial(hasVisible ? material : null, camera);
    }

    public void ClearRipple()
    {
        activation = false;
        nextDrop = 0;
        System.Array.Clear(drops, 0, drops.Length);
        RippleEffectRenderPass.SetMaterial(null);
    }

    private void OnDestroy()
    {
        if (material) ReleaseEffectObject(material);
        if (gradTexture) ReleaseEffectObject(gradTexture);
    }

    private static void ReleaseEffectObject(Object instance)
    {
        if (Application.isPlaying)
            Destroy(instance);
        else
            DestroyImmediate(instance);
    }
}

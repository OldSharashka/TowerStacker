using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    // One clock per committed placement. The transient effects never own a preview
    // target and cannot clear the next drag, even on a very fast second placement.
    internal sealed class PlacementLanding
    {
        internal const float Contact = .065f;
        private const float BuildEnd = 1.2f;
        // Allow for audio output latency without moving the splash or the first birds.
        private const float SoundLead = .05f;
        private const float SourceStart = .25f;
        internal const float ScoreStart = .35f;
        private const float LightEnd = .43f;

        private sealed class Drop
        {
            public int Cell;
            public int Kind;
            public Vector3 Chimney, SecondChimney;
            public float Start;
            public ScoreSequence.Tier Level;
            public float GlintStart;
            public float GlintDuration;
            public bool SoundPlayed;
            public bool Touched;
            public readonly HashSet<int> Sources = new();
        }

        private readonly List<Drop> active = new(3);
        private readonly Stack<Drop> recycled = new(3);
        private readonly PlanetBuildingSurface surface;
        private readonly PlanetPlacementEffects effects;
        private readonly float radius;
        private readonly float[] light = new float[Board.CellCount];
        private readonly float[] lift = new float[Board.CellCount];
        private readonly float[] phase = new float[Board.CellCount];
        private readonly Mesh trace;
        private readonly MeshRenderer renderer;
        private readonly Material material;
        private readonly List<Vector3> vertices = new(576);
        private readonly List<Vector4> uv = new(576);
        private readonly List<int> indices = new(1728);

        internal PlacementLanding(Transform parent, PlanetBuildingSurface surface, PlanetPlacementEffects effects,
            float radius)
        {
            this.surface = surface;
            this.effects = effects;
            this.radius = radius;
            var shader = Resources.Load<Shader>("TowerLandingTrace");
            if (!shader) return;
            var go = new GameObject("Landing glints", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            trace = new Mesh { name = "Landing glints" };
            trace.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = trace;
            renderer = go.GetComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            renderer.sharedMaterial = material;
        }

        internal void Begin(PlacementResult result, float resolveAt)
        {
            var drop = recycled.Count == 0 ? new Drop() : recycled.Pop();
            drop.Cell = result.CellId;
            drop.Kind = result.Value;
            drop.Chimney = result.Value == 1 ? surface.Chimney(result.CellId) : Vector3.zero;
            drop.SecondChimney = result.Value == 1 ? surface.Chimney(result.CellId, true) : Vector3.zero;
            drop.Start = Time.time;
            drop.Level = ScoreSequence.Strength(result.Score);
            bool converge = drop.Level == ScoreSequence.Tier.Converge;
            drop.GlintDuration = converge ? .35f : .28f;
            drop.GlintStart = Mathf.Max(.29f, resolveAt - (converge ? .27f : .17f));
            drop.SoundPlayed = false;
            drop.Touched = false;
            drop.Sources.Clear();
            if (result.Score > 0)
                PlacementScoreGlow.CollectSources(result.CellId, result.Contributions, drop.Sources);
            active.Add(drop);
        }

        // Release already has downward velocity. The quay crosses its resting
        // height at contact, then brakes into a single squash and rebound.
        private const float Bottom = .133f;
        private const float Crest = .30f;
        private const float Rest = .55f;

        internal static float DeckOffset(float age, int kind)
        {
            if (age >= Rest) return 0;
            float depth = kind == 1 ? .56f : kind == 3 ? .51f : .46f;
            if (age < Contact)
            {
                float t = age / Contact;
                return depth * (1 - t) * (.84f + .74f*t);
            }
            if (age < Bottom)
            {
                float t = (age - Contact) / (Bottom - Contact);
                return -depth * t * (1.65f - .30f*t - .35f*t*t);
            }
            float bounce = kind == 1 ? .22f : kind == 3 ? .32f : .26f;
            if (age < Crest) return Mathf.SmoothStep(-depth, bounce, (age - Bottom) / (Crest - Bottom));
            return Mathf.SmoothStep(bounce, 0, (age - Crest) / (Rest - Crest));
        }

        // Signed height change around each module's own foot. Keep the footprint
        // fixed so the shop fronts and neighbouring streets cannot overlap.
        internal static float HeightChange(float age, float deckOffset) =>
            age < Contact ? 0 : deckOffset * (deckOffset < 0 ? .56f : .47f);

        internal static float Approach(float age)
        {
            float t = Mathf.Clamp01(age / Contact);
            return .012f * (1 - t*t);
        }

        internal void Tick()
        {
            if (active.Count == 0) return;
            System.Array.Clear(light, 0, light.Length);
            System.Array.Clear(lift, 0, lift.Length);
            System.Array.Clear(phase, 0, phase.Length);
            vertices.Clear();
            uv.Clear();
            indices.Clear();
            for (int i = 0; i < active.Count;)
            {
                Drop drop = active[i];
                float age = Time.time - drop.Start;
                if (!drop.SoundPlayed && age >= Contact - SoundLead)
                {
                    drop.SoundPlayed = true;
                    if (effects) effects.PlayLandingSound();
                }
                if (!drop.Touched && age >= Contact)
                {
                    drop.Touched = true;
                    if (effects) effects.Play(drop.Cell, PlanetBuildingSurface.CellDirection(drop.Cell), radius, drop.Kind == 1);
                }
                float end = drop.Level >= ScoreSequence.Tier.Spark ? drop.GlintStart + drop.GlintDuration : LightEnd;
                if (age >= Mathf.Max(BuildEnd, end))
                {
                    recycled.Push(drop);
                    active.RemoveAt(i);
                    continue;
                }
                i++;
                lift[drop.Cell] = Approach(age);
                if (age < BuildEnd) phase[drop.Cell] = age;
                if (trace)
                {
                    AddWake(drop.Cell, age, drop.Kind == 1);
                    if (drop.Kind == 1)
                    {
                        AddSteam(drop, age, false);
                        AddSteam(drop, age, true);
                    }
                    AddFlourish(drop, age);
                }
                if (age < SourceStart || age >= LightEnd || drop.Sources.Count == 0) continue;
                float t = Mathf.InverseLerp(SourceStart, ScoreStart, age);
                float intensity = Mathf.SmoothStep(0, 1, t * 2) *
                    (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ScoreStart - .025f, LightEnd, age)));
                foreach (int source in drop.Sources)
                {
                    light[source] = Mathf.Max(light[source], intensity);
                    if (trace && drop.Level >= ScoreSequence.Tier.Spark)
                        AddTrace(source, drop.Cell, t, intensity, drop.Sources.Count > 3);
                }
            }

            surface.ApplyLanding(lift, light, phase);
            if (!trace) return;
            renderer.enabled = vertices.Count != 0;
            if (!renderer.enabled) return;
            trace.Clear();
            trace.SetVertices(vertices);
            trace.SetUVs(0, uv);
            trace.SetTriangles(indices, 0);
            // Steam corners are expanded in the vertex shader.
            var bounds = trace.bounds;
            bounds.Expand(.18f * radius);
            trace.bounds = bounds;
        }

        // A shallow wave on the planet, depth-tested behind the quay. No screen refraction.
        private void AddWake(int cell, float age, bool heavy)
        {
            float t = (age - Contact) / .76f;
            if (t <= 0 || t >= 1) return;
            var n = PlanetBuildingSurface.CellDirection(cell);
            var right = Vector3.Cross(n, Mathf.Abs(n.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            var up = Vector3.Cross(n, right);
            float opacity = Mathf.SmoothStep(0, heavy ? .82f : .57f, t * 6) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, 1, t)));
            float angle = .145f + .61f * t * (1.62f - .62f*t);
            float width = .028f + .014f * t;
            const int steps = 84;
            for (int j = 0; j <= steps; j++)
            {
                float a = j * (2 * Mathf.PI / steps);
                var tangent = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                float arc = angle + .009f*Mathf.Sin(5*a + t*4) + .006f*Mathf.Cos(3*a - t*3);
                Vector3 radial = n*Mathf.Cos(arc) + tangent*Mathf.Sin(arc);
                Vector3 side = (tangent*Mathf.Cos(arc) - n*Mathf.Sin(arc)) * width;
                float fade = opacity * (.76f + .24f*Mathf.Sin(4*a + cell));
                int k = vertices.Count;
                vertices.Add((radial - side) * (1.004f * radius));
                vertices.Add((radial + side) * (1.004f * radius));
                uv.Add(new Vector4(6, -1, fade, 0));
                uv.Add(new Vector4(6, 1, fade, 0));
                if (j > 0) Join(k);
            }
        }

        private void AddSteam(Drop drop, float age, bool second)
        {
            Vector3 lip = second ? drop.SecondChimney : drop.Chimney;
            float elapsed = age - (second ? .48f : .30f);
            if (lip == Vector3.zero || elapsed <= 0 || elapsed >= .72f) return;
            Vector3 up = lip.normalized;
            Vector3 normal = PlanetBuildingSurface.CellDirection(drop.Cell);
            Vector3 wind = Vector3.Cross(normal, Mathf.Abs(normal.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            float deck = DeckOffset(age, drop.Kind);
            float stack = lip.magnitude - (1 + DistrictRoofs.DeckRise);
            Vector3 start = lip + up * (DistrictRoofs.DeckRise * deck + stack * HeightChange(age, deck));
            for (int j = 0; j < 3; j++)
            {
                float t = (elapsed - j * .074f) / .57f;
                if (t <= 0 || t >= 1) continue;
                float opacity = Mathf.SmoothStep(0, .94f, t * 4.5f) *
                    (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.36f, 1, t)));
                float size = (.012f + .072f * Mathf.Sqrt(t)) * (1 - j * .14f) * radius;
                var center = (start + up * (.006f + .205f * t) +
                    wind * (.146f * t * t + .058f * t) + Vector3.Cross(up, wind) * (j == 1 ? .049f : -.012f) * t) * radius;
                int k = vertices.Count;
                vertices.Add(center); vertices.Add(center);
                vertices.Add(center); vertices.Add(center);
                // Non-zero W supplies the radius of a camera-facing steam sprite.
                uv.Add(new Vector4(-1, -1, opacity, size));
                uv.Add(new Vector4( 1, -1, opacity, size));
                uv.Add(new Vector4(-1,  1, opacity, size));
                uv.Add(new Vector4( 1,  1, opacity, size));
                Join(k + 2);
            }
        }

        private void AddTrace(int source, int target, float t, float intensity, bool dense)
        {
            Vector3 a = PlanetBuildingSurface.CellDirection(source);
            Vector3 b = PlanetBuildingSurface.CellDirection(target);
            Vector3 side = Vector3.Cross(a, b).normalized * (dense ? .013f : .022f);
            // A short curved streak rides over the shared quay. Do not draw a chord
            // through the planet or a full second set of preview lines.
            const int steps = 8;
            float head = Mathf.Lerp(.43f, .88f, t);
            float tail = head - Mathf.Lerp(.23f, .09f, t);
            for (int j = 0; j <= steps; j++)
            {
                float x = j / (float)steps;
                float s = Mathf.Lerp(tail, head, x);
                Vector3 n = Vector3.Lerp(a, b, s).normalized;
                Vector3 center = n * (1.15f + .126f * Mathf.Sin(s * Mathf.PI));
                int k = vertices.Count;
                vertices.Add((center - side) * radius);
                vertices.Add((center + side) * radius);
                uv.Add(new Vector3(x, -1, intensity));
                uv.Add(new Vector3(x, 1, intensity));
                if (j == 0) continue;
                Join(k);
            }
        }

        // Gold flecks and the expanding rim share the same dynamic mesh as the short traces.
        private void AddFlourish(Drop drop, float age)
        {
            if (drop.Level < ScoreSequence.Tier.Spark || age < drop.GlintStart || age >= drop.GlintStart + drop.GlintDuration) return;
            Vector3 n = PlanetBuildingSurface.CellDirection(drop.Cell);
            Vector3 right = Vector3.Cross(n, Mathf.Abs(n.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, n);
            bool high = drop.Level == ScoreSequence.Tier.Converge;
            float t = Mathf.Clamp01((age - drop.GlintStart) / drop.GlintDuration);
            float fade = Mathf.Sin(t * Mathf.PI);
            if (fade <= 0) return;

            if (drop.Level == ScoreSequence.Tier.Ring)
            {
                float angle = Mathf.Lerp(.19f, .56f, t * (2 - t));
                float opacity = fade * .76f;
                for (int i = 0; i <= 56; i++)
                {
                    float a = i * (Mathf.PI * 2 / 56);
                    Vector3 tangent = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Vector3 radial = n * Mathf.Cos(angle) + tangent * Mathf.Sin(angle);
                    Vector3 offset = (tangent * Mathf.Cos(angle) - n * Mathf.Sin(angle)) * .014f;
                    int k = vertices.Count;
                    vertices.Add((radial * 1.186f - offset) * radius);
                    vertices.Add((radial * 1.186f + offset) * radius);
                    uv.Add(new Vector3(.76f, -1, opacity));
                    uv.Add(new Vector3(.76f, 1, opacity));
                    if (i > 0) Join(k);
                }
            }

            int count = high ? 8 : 3;
            for (int i = 0; i < count; i++)
            {
                float a = drop.Cell * .73f + i * (2 * Mathf.PI / count) + .13f * Mathf.Sin(i * 7);
                Vector3 radial = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                float travel = high ? Mathf.Lerp(.58f, .042f, t * t) : .255f + .18f * t;
                Vector3 direction = (n + radial * travel).normalized;
                Vector3 center = direction * (1.18f + .145f * fade + .018f * (i % 3));
                float size = (.032f + .009f * (i % 3)) * fade;
                Vector3 across = Vector3.Cross(direction, radial).normalized * size;
                Vector3 along = Vector3.Cross(across, direction) * (high ? 1.6f : 1.2f);
                int k = vertices.Count;
                vertices.Add((center - across - along) * radius);
                vertices.Add((center + across - along) * radius);
                vertices.Add((center - across + along) * radius);
                vertices.Add((center + across + along) * radius);
                uv.Add(new Vector3(2, -1, fade));
                uv.Add(new Vector3(4, -1, fade));
                uv.Add(new Vector3(2, 1, fade));
                uv.Add(new Vector3(4, 1, fade));
                Join(k + 2);
            }
        }

        private void Join(int k)
        {
            indices.Add(k-2); indices.Add(k-1); indices.Add(k);
            indices.Add(k); indices.Add(k-1); indices.Add(k+1);
        }

        internal void Clear()
        {
            foreach (var drop in active) recycled.Push(drop);
            active.Clear();
            if (renderer) renderer.enabled = false;
            System.Array.Clear(light, 0, light.Length);
            System.Array.Clear(lift, 0, lift.Length);
            System.Array.Clear(phase, 0, phase.Length);
            surface.ApplyLanding(lift, light, phase);
        }

        internal void Dispose()
        {
            if (renderer) Object.Destroy(renderer.gameObject);
            if (trace) Object.Destroy(trace);
            if (material) Object.Destroy(material);
        }
    }
}

using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    /// <summary>描出本次可以为落点供分的整格，沿用面提示的球面遮挡。</summary>
    internal sealed class PlacementScoreGlow
    {
        private const int SamplesPerSide = 12;
        private static readonly int ColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int RadiusId = Shader.PropertyToID("_SurfaceRadius");
        private static readonly Color OutlineColor = new Color(1f, .82f, .08f);

        private readonly GameObject _root;
        private readonly Material _material;
        private readonly float _radius;
        private readonly HashSet<int> _sources = new HashSet<int>();
        private readonly Mesh[] _rings = new Mesh[Board.CellCount];
        private readonly List<MeshRenderer> _pool = new List<MeshRenderer>(BoardTopology.MaxNeighbors);
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();

        public PlacementScoreGlow(Transform parent, Material material, float radius)
        {
            _root = new GameObject("Score Source Outlines") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _root.layer = parent.gameObject.layer;
            _root.SetActive(false);
            _material = material;
            _radius = radius;
            _properties.SetFloat(RadiusId, radius);
        }

        public void Show(int target, IReadOnlyList<ScoreContribution> contributions)
        {
            CollectSources(target, contributions, _sources);
            int count = 0;
            foreach (int source in _sources) ShowCell(source, count++);

            for (int i = count; i < _pool.Count; i++) _pool[i].enabled = false;
            _root.SetActive(count > 0);
        }

        internal static void CollectSources(int target, IReadOnlyList<ScoreContribution> contributions,
            HashSet<int> sources)
        {
            sources.Clear();
            foreach (ScoreContribution hit in contributions)
            {
                if (hit.Amount <= 0 || hit.SourceCellId == target) continue;
                if (hit.RuleId == Scorer.RuleOrthoSame || hit.RuleId == Scorer.RuleDiagDiff)
                    sources.Add(hit.SourceCellId);
            }

            foreach (ScoreContribution hit in contributions)
                if (hit.Amount > 0 && hit.SupportCellId.HasValue && hit.SupportCellId.Value != target)
                    sources.Add(hit.SupportCellId.Value);
        }

        public void Clear() => _root.SetActive(false);

        private void ShowCell(int cell, int index)
        {

            if (index == _pool.Count)
            {
                var go = new GameObject("Score Outline", typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = _root.layer;
                go.transform.SetParent(_root.transform, false);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _pool.Add(renderer);
            }

            MeshRenderer outline = _pool[index];
            if (!_rings[cell]) _rings[cell] = BuildRing(cell);
            outline.GetComponent<MeshFilter>().sharedMesh = _rings[cell];
            outline.gameObject.name = $"Score Source {cell}";
            _properties.SetColor(ColorId, OutlineColor);
            outline.SetPropertyBlock(_properties);
            outline.enabled = true;
        }

        private Mesh BuildRing(int cell)
        {
            const int segments = SamplesPerSide * 4;
            float step = 2f / Board.CellsPerRow;
            float u = -1f + (Board.ColOf(cell) + .5f) * step;
            float v = -1f + (Board.RowOf(cell) + .5f) * step;
            int face = (int)Board.FaceOf(cell);
            var points = new Vector3[2 * segments];
            var uv = new Vector2[2 * segments];
            var triangles = new int[6 * segments];

            for (int i = 0; i < segments; i++)
            {
                float t = (i % SamplesPerSide) / (float)SamplesPerSide;
                Vector2 square = (i / SamplesPerSide) switch
                {
                    0 => new Vector2(-1f + 2f * t, -1f),
                    1 => new Vector2(1f, -1f + 2f * t),
                    2 => new Vector2(1f - 2f * t, 1f),
                    _ => new Vector2(-1f, 1f - 2f * t),
                };

                int current = i * 2;
                int next = ((i + 1) % segments) * 2;
                const float inner = .86f;
                const float outer = .92f;
                points[current] = SpherePoint(square * (step * .5f * inner));
                points[current + 1] = SpherePoint(square * (step * .5f * outer));
                uv[current + 1] = Vector2.right;

                int triangle = i * 6;
                triangles[triangle] = current;
                triangles[triangle + 1] = next;
                triangles[triangle + 2] = current + 1;
                triangles[triangle + 3] = current + 1;
                triangles[triangle + 4] = next;
                triangles[triangle + 5] = next + 1;
            }

            return new Mesh
            {
                name = $"Score Source Ring {cell}",
                vertices = points,
                uv = uv,
                triangles = triangles,
            };

            Vector3 SpherePoint(Vector2 offset) =>
                PlanetBuildingSurface.CubePoint(face, u + offset.x, v + offset.y).normalized * (_radius * 1.024f);
        }

        public void Dispose()
        {
            foreach (Mesh ring in _rings)
                if (ring) UnityEngine.Object.Destroy(ring);
            if (_root) UnityEngine.Object.Destroy(_root);
        }
    }
}

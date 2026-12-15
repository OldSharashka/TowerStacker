using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    // A single depth-tested patch over the legal target. Its four edges and
    // four corners are addressed in the target face's local coordinates.
    internal sealed class PlacementRelations
    {
        private const int Divisions = 16;
        private const int Stride = Divisions + 1;
        private static readonly int Edges = Shader.PropertyToID("_Edges");
        private static readonly int Corners = Shader.PropertyToID("_Corners");
        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private readonly Vector3[] vertices = new Vector3[Stride * Stride];
        private readonly int[] sources = new int[8];
        private readonly HashSet<int> unique = new HashSet<int>();
        private readonly Transform planet;
        private readonly MeshRenderer renderer;
        private readonly Material material;
        private readonly Mesh mesh;
        private readonly Mesh arrow;
        private readonly float radius;
        private int target = -1;
        private int lastHidden = -1;
        private int count;

        public PlacementRelations(Transform parent, float radius, Shader shader)
        {
            this.radius = radius;
            planet = parent;
            var go = new GameObject("Placement Relations", typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            renderer = go.GetComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            renderer.sharedMaterial = material;
            mesh = new Mesh { name = "Placement Relations" };
            mesh.MarkDynamic();
            var uv = new Vector2[vertices.Length];
            var indices = new int[Divisions * Divisions * 6];
            int k = 0;
            for (int y = 0; y < Stride; y++)
            for (int x = 0; x < Stride; x++)
            {
                int i = y * Stride + x;
                uv[i] = Coordinate(x, y);
                if (x == Divisions || y == Divisions) continue;
                indices[k++] = i;
                indices[k++] = i + 1;
                indices[k++] = i + Stride;
                indices[k++] = i + Stride;
                indices[k++] = i + 1;
                indices[k++] = i + Stride + 1;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = indices;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;

            // UVs outside the patch identify the small direction badge.
            arrow = new Mesh
            {
                name = "Hidden score source",
                vertices = new[] { new Vector3(-1,-1), new Vector3(1,-1), new Vector3(1,1), new Vector3(-1,1) },
                uv = new[] { new Vector2(3,-1), new Vector2(5,-1), new Vector2(5,1), new Vector2(3,1) },
                triangles = new[] { 0,1,2, 0,2,3 }
            };
        }

        private static Vector2 Coordinate(int x, int y) =>
            new Vector2(2f * x / Divisions - 1f, 2f * y / Divisions - 1f);

        public void Preview(int cell)
        {
            if (target == cell) return;
            target = cell;
            ResetLinks();
            int face = (int)Board.FaceOf(cell);
            int u = 2 * Board.ColOf(cell) - 2;
            int v = 2 * Board.RowOf(cell) - 2;
            for (int y = 0; y < Stride; y++)
            for (int x = 0; x < Stride; x++)
            {
                Vector2 p = Coordinate(x, y);
                Vector3 point = PlanetBuildingSurface.CubePoint(face, (u + p.x) / 3f, (v + p.y) / 3f);
                vertices[y * Stride + x] = point.normalized * (radius * 1.025f);
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            renderer.enabled = true;
        }

        public void Show(int cell, BoardTopology topology,
            IReadOnlyList<ScoreContribution> contributions)
        {
            Preview(cell);
            ResetLinks();
            PlacementScoreGlow.CollectSources(cell, contributions, unique);
            foreach (int source in unique)
            {
                if (!topology.AreAdjacent(cell, source, out bool diagonal)) continue;
                int slot = SharedSlot(cell, source, diagonal);
                if (slot < 0 || sources[slot] >= 0) continue;
                sources[slot] = source;
                count++;
            }
            // Resolve visibility after camera and planet motion in LateUpdate.
        }

        // Match exact cube vertices instead of inferring direction from screen
        // space. A shared edge wins at cube tips, as determined by BoardTopology.
        internal static int SharedSlot(int cell, int source, bool diagonal)
        {
            int mask = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3Int p = Vertex(cell, i);
                for (int j = 0; j < 4; j++)
                {
                    if (p != Vertex(source, j)) continue;
                    if (diagonal) return 4 + i;
                    mask |= 1 << i;
                    break;
                }
            }
            return mask switch { 5 => 0, 10 => 1, 3 => 2, 12 => 3, _ => -1 };
        }

        private static Vector3Int Vertex(int cell, int i) =>
            PlanetArtPresentation.Point((int)Board.FaceOf(cell),
                Board.ColOf(cell) + (i & 1), Board.RowOf(cell) + (i >> 1));

        public void UpdateView(Camera camera)
        {
            if (target < 0 || count == 0 || !camera) return;
            Vector3 eye = planet.InverseTransformPoint(camera.transform.position);
            Vector3 forward = planet.InverseTransformDirection(-camera.transform.forward);
            int hidden = 0;
            for (int i = 0; i < sources.Length; i++)
            {
                int source = sources[i];
                if (source < 0 || Board.FaceOf(source) == Board.FaceOf(target)) continue;
                Vector3 n = PlanetBuildingSurface.CellDirection(source);
                Vector3 view = camera.orthographic ? forward : (eye - n * radius).normalized;
                float limit = lastHidden >= 0 && (lastHidden & (1 << i)) != 0 ? .14f : .08f;
                if (Vector3.Dot(n, view) >= limit) continue;
                hidden |= 1 << i;
                DrawDirection(camera, i);
            }
            if (hidden == lastHidden) return;
            lastHidden = hidden;
            Vector4 edges = default, corners = default;
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] < 0) continue;
                if ((hidden & (1 << i)) != 0) continue;
                if (i < 4) edges[i] = 1f;
                else corners[i - 4] = 1f;
            }
            material.SetVector(Edges, edges);
            material.SetVector(Corners, corners);
            material.SetFloat(Motion, count <= 3 ? 1f : 0f);
        }

        // A line at grazing incidence shrinks to a few pixels and disappears
        // behind walls. Project the shared rim, then draw only a compact pointer
        // on the near side. Never draw a chord to the far-side source.
        private void DrawDirection(Camera camera, int slot)
        {
            Vector3 anchor = slot < 4
                ? vertices[slot switch
                {
                    0 => Stride * (Divisions / 2),
                    1 => Stride * (Divisions / 2) + Divisions,
                    2 => Divisions / 2,
                    _ => Stride * Divisions + Divisions / 2
                }]
                : (Vector3)Vertex(target, slot - 4);
            Vector3 centre = camera.WorldToScreenPoint(planet.position);
            Vector3 rim = camera.WorldToScreenPoint(planet.TransformPoint(anchor.normalized * radius));
            Vector2 outward = ((Vector2)(rim - centre)).normalized;
            float half = Mathf.Clamp(camera.pixelHeight * .016f, 10f, 22f);
            float depth = centre.z - radius * planet.lossyScale.x * 1.34f;
            if (depth < camera.nearClipPlane || outward.sqrMagnitude < .5f) return;
            Vector3 point = new Vector3(rim.x, rim.y, depth) - (Vector3)outward * (half * 1.4f);
            Vector3 origin = camera.ScreenToWorldPoint(point);
            float scale = Vector3.Distance(origin, camera.ScreenToWorldPoint(point + Vector3.right * half));
            Quaternion facing = camera.transform.rotation *
                Quaternion.Euler(0, 0, Mathf.Atan2(outward.y, outward.x) * Mathf.Rad2Deg);
            Graphics.DrawMesh(arrow, Matrix4x4.TRS(origin, facing, Vector3.one * scale), material,
                renderer.gameObject.layer, camera, 0, null, ShadowCastingMode.Off, false);
        }

        private void ResetLinks()
        {
            count = 0;
            lastHidden = -1;
            for (int i = 0; i < sources.Length; i++) sources[i] = -1;
            material.SetVector(Edges, Vector4.zero);
            material.SetVector(Corners, Vector4.zero);
        }

        public void Clear()
        {
            target = -1;
            count = 0;
            renderer.enabled = false;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(arrow);
            Object.Destroy(material);
            Object.Destroy(renderer.gameObject);
        }
    }
}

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
        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private static readonly int Age = Shader.PropertyToID("_Age");
        private readonly MeshRenderer marks;
        private readonly Mesh markMesh;
        private readonly Vector3[] points = new Vector3[8 * 4];
        private readonly Vector3[] markUV = new Vector3[8 * 4];
        private readonly int[] markIndices = new int[8 * 6];
        private float shownAt;
        private readonly Vector3[] vertices = new Vector3[Stride * Stride];
        private readonly int[] sources = new int[8];
        private readonly HashSet<int> unique = new HashSet<int>();
        private readonly Transform planet;
        private readonly MeshRenderer renderer;
        private readonly Material material;
        private readonly Mesh mesh;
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

            material.SetTexture("_Markers", Resources.Load<Texture2D>("TowerHarborMarkers"));
            var icons = new GameObject("Harbor markers", typeof(MeshFilter), typeof(MeshRenderer));
            icons.layer = go.layer;
            icons.transform.SetParent(go.transform, false);
            marks = icons.GetComponent<MeshRenderer>();
            marks.enabled = false;
            marks.shadowCastingMode = ShadowCastingMode.Off;
            marks.receiveShadows = false;
            marks.sharedMaterial = material;
            marks.sortingOrder = 1;
            markMesh = new Mesh { name = "Harbor markers" };
            markMesh.MarkDynamic();
            icons.GetComponent<MeshFilter>().sharedMesh = markMesh;
            for (int i = 0; i < sources.Length; i++)
            {
                int k0 = i * 6;
                markIndices[k0] = markIndices[k0 + 3] = i * 4;
                markIndices[k0 + 1] = i * 4 + 1;
                markIndices[k0 + 2] = markIndices[k0 + 4] = i * 4 + 2;
                markIndices[k0 + 5] = i * 4 + 3;
            }
        }

        private static Vector2 Coordinate(int x, int y) =>
            new Vector2(2f * x / Divisions - 1f, 2f * y / Divisions - 1f);

        // Keep the score markers but avoid drawing a second, lower target rim.
        internal void SetDistrictVisible(bool visible)
        {
            bool showPatch = target >= 0 && !visible;
            if (renderer.enabled != showPatch) renderer.enabled = showPatch;
        }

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
            shownAt = Time.time;
            material.SetFloat(Motion, count <= 3 ? 1f : 0f);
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

        // Place one camera-facing quad per occupied slot. The UV's third component
        // selects an atlas tile. The curved preview patch uses z = 0.
        public void UpdateView(Camera camera)
        {
            if (target < 0 || count == 0 || !camera) return;

            Vector3 eye = planet.InverseTransformPoint(camera.transform.position);
            Vector3 forward = planet.InverseTransformDirection(-camera.transform.forward);
            Vector2 Project(Vector3 p) => camera.WorldToScreenPoint(planet.TransformPoint(p));
            Vector3 targetPoint = vertices[vertices.Length / 2];
            Vector2 centre = Project(targetPoint);
            Vector2 globe = Project(Vector3.zero);
            Vector2 dx = Project(Anchor(1)) - Project(Anchor(0));
            Vector2 dy = Project(Anchor(3)) - Project(Anchor(2));
            float span = Mathf.Sqrt(Mathf.Abs(dx.x * dy.y - dx.y * dy.x));
            float unit = Mathf.Clamp(span / 384f, camera.pixelHeight / 2200f, camera.pixelHeight / 1150f);
            bool sparse = count <= 3;
            float age = Time.time - shownAt;
            material.SetFloat(Age, age);
            float enter = sparse ? Mathf.SmoothStep(0, 1, age / .21f) : 1;
            float half = 64 * unit * (sparse ? 1 : .84f);

            // All marks share a plane just in front of the scene. Only project
            // visible anchors, so a marker can never follow a far-side building.
            float near = camera.nearClipPlane;
            float depth = camera.WorldToScreenPoint(planet.position).z - radius * planet.lossyScale.x * 1.45f;
            Vector3 plane = new Vector3(0, 0, Mathf.Max(near + .1f, depth));
            Vector3 Local(Vector3 p) => planet.InverseTransformPoint(camera.ScreenToWorldPoint(p));
            Vector3 origin = Local(plane);
            Vector3 right = Local(plane + Vector3.right * 256) - origin;
            Vector3 up = Local(plane + Vector3.up * 256) - origin;
            Vector3 At(Vector2 p) => origin + (right * p.x + up * p.y) / 256;

            int hidden = 0;
            int used = 0;
            projectedCentre = centre;
            for (int i = 0; i < sources.Length; i++)
            {
                int source = sources[i];
                if (source < 0) continue;
                Vector3 anchor = Anchor(i);
                Vector3 view = camera.orthographic ? forward : (eye - anchor).normalized;
                bool atHorizon = Vector3.Dot(anchor, view) <= 0;
                bool behind = false;
                if (Board.FaceOf(source) != Board.FaceOf(target))
                {
                    Vector3 n = PlanetBuildingSurface.CellDirection(source);
                    float limit = lastHidden >= 0 && (lastHidden & (1 << i)) != 0 ? .14f : .08f;
                    behind = Vector3.Dot(n, camera.orthographic ? forward : (eye - n * radius).normalized) < limit;
                    if (behind) hidden |= 1 << i;
                }

                if (atHorizon && !behind) continue;
                if (atHorizon && Vector3.Dot(targetPoint, camera.orthographic ? forward : eye - targetPoint) <= 0) continue;
                Vector2 rim = Project(anchor);
                Vector2 outward = (rim - (behind ? globe : centre)).normalized;
                if (outward.sqrMagnitude < .5f) continue;
                bool corner = i >= 4;
                if (!behind && !corner)
                {
                    // Follow the projected edge, including skewed lots at face corners.
                    Vector2 tangent = i < 2 ? dy : dx;
                    Vector2 normal = new Vector2(-tangent.y, tangent.x).normalized;
                    if (Mathf.Abs(Vector2.Dot(normal, outward)) > .45f)
                        outward = Vector2.Dot(normal, outward) > 0 ? normal : -normal;
                }
                // A near-side neighbour rises into the target at grazing angles.
                // Keep the symbol on the water side of its projected quay.
                if (!behind)
                {
                    Vector2 deck = Project(anchor.normalized * (radius * 1.15f));
                    float intrusion = Mathf.Max(0, Vector2.Dot(rim - deck, outward));
                    rim -= outward * Mathf.Min(intrusion, Vector2.Distance(rim, centre) * .57f);
                }
                float size = behind ? half * .83f : half;
                float inset = behind ? -.19f : corner ? .96f : .46f;
                if (corner && !behind && sparse) inset += .025f * Mathf.Sin(age * 2.244f);
                rim -= outward * (size * (inset - .21f * (1 - enter)));
                Vector2 x = new Vector2(outward.y, -outward.x) * size;
                Vector2 y = outward * size;
                int tile = behind ? 3 : corner ? 2 : 1;
                footprints[used] = new Vector3(rim.x, rim.y, size * (corner && !behind ? .43f : .69f));
                int start = used++ * 4;
                points[start] = At(rim - x - y);
                points[start + 1] = At(rim + x - y);
                points[start + 2] = At(rim + x + y);
                points[start + 3] = At(rim - x + y);
                markUV[start] = new Vector3(0, 0, tile);
                markUV[start + 1] = new Vector3(1, 0, tile);
                markUV[start + 2] = new Vector3(1, 1, tile);
                markUV[start + 3] = new Vector3(0, 1, tile);
            }
            lastHidden = hidden;
            projectedCount = used;
            marks.enabled = used > 0;
            if (used == 0) return;
            // Keep the buffers fixed. The index count selects the active quads.
            markMesh.vertices = points;
            markMesh.SetUVs(0, markUV);
            markMesh.SetTriangles(markIndices, 0, used * 6, 0, false);
            Bounds bounds = new Bounds(points[0], Vector3.zero);
            for (int i = 1; i < used * 4; i++) bounds.Encapsulate(points[i]);
            markMesh.bounds = bounds;
        }

        // The drag image may move, but the pointer used for picking never does.
        // Use the most recent projection, cleared immediately on every target change.
        private readonly Vector3[] footprints = new Vector3[8];
        private Vector2 projectedCentre;
        private int projectedCount;

        internal Vector2 AvoidMarkers(Vector2 pos, float halfIcon)
        {
            Vector2 offset = Vector2.zero;
            for (int i = 0; i < projectedCount; i++)
            {
                Vector2 delta = pos - (Vector2)footprints[i];
                float clearance = halfIcon * 1.28f + footprints[i].z;
                float gap = delta.magnitude;
                if (gap >= clearance) continue;
                Vector2 inward = (projectedCentre - (Vector2)footprints[i]).normalized;
                Vector2 direction = gap < .5f ? inward : delta / gap;
                offset += direction * (clearance - gap);
            }
            return pos + Vector2.ClampMagnitude(offset, halfIcon * 2.5f);
        }

        private Vector3 Anchor(int slot)
        {
            const int mid = Divisions / 2;
            if (slot < 2) return vertices[mid * Stride + slot * Divisions];
            if (slot < 4) return vertices[(slot - 2) * Divisions * Stride + mid];
            int corner = slot - 4;
            return vertices[((corner >> 1) * Stride + (corner & 1)) * Divisions];
        }

        private void ResetLinks()
        {
            count = 0;
            projectedCount = 0;
            lastHidden = -1;
            marks.enabled = false;
            for (int i = 0; i < sources.Length; i++) sources[i] = -1;
        }

        public void Clear()
        {
            target = -1;
            ResetLinks();
            renderer.enabled = false;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(markMesh);
            Object.Destroy(material);
            Object.Destroy(renderer.gameObject);
        }
    }
}

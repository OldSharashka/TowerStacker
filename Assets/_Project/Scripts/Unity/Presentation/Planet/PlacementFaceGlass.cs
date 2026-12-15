using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    internal sealed class PlacementFaceGlass
    {
        private static readonly int RadiusId = Shader.PropertyToID("_SurfaceRadius");
        private static readonly int CellsId = Shader.PropertyToID("_OpenRows");
        private static readonly int CueId = Shader.PropertyToID("_FaceCue");
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly MeshRenderer renderer;
        private Vector4 cue;
        private FaceState activeCells;
        private readonly GameObject root;
        private readonly Mesh mesh;

        public PlacementFaceGlass(Transform parent, Material material, float radius)
        {
            root = new GameObject("Active Placement Face Glass", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;

            mesh = CreateSurface(radius);
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            properties.SetFloat(RadiusId, radius);
            renderer.SetPropertyBlock(properties);
            root.SetActive(false);
        }

        public void SetFace(FaceId? face, FaceState cells)
        {
            activeCells = cells;
            root.SetActive(face.HasValue);
            if (!face.HasValue) return;

            FaceFrame frame = FaceFrames.Get(face.Value);
            var normal = new Vector3(frame.Normal.X, frame.Normal.Y, frame.Normal.Z);
            var up = new Vector3(frame.Up.X, frame.Up.Y, frame.Up.Z);
            root.transform.localRotation = Quaternion.LookRotation(normal, up);
            // Scaled timestamps let the effect pause with the settings menu.
            // x: reveal, y: arrival, z: departure, w: dragging.
            cue = new Vector4(Time.time, -1f, -1f, 0f);
            RefreshCells(false);
        }

        public void RefreshCells(bool turnCompleted)
        {
            if (activeCells == null) return;
            // Three 3-bit row masks, plus the count. Source is the same board used for picking.
            Vector4 rows = Vector4.zero;
            for (int i = 0; i < FaceState.CellCount; i++)
                if (activeCells.IsEmpty(i))
                    rows[i / 3] += 1 << (i % 3);
            rows.w = activeCells.EmptyCount;
            if (turnCompleted) cue.z = Time.time;
            properties.SetVector(CellsId, rows);
            ApplyCue();
        }

        public void UpdateCue(bool rotating, bool dragging)
        {
            if (activeCells == null) return;
            if (cue.z >= 0f && Time.time - cue.z >= .18f)
            {
                SetFace(null, null);
                return;
            }
            float drag = dragging ? 1f : 0f;
            if (!rotating && cue.y < 0f) cue.y = Time.time;
            else if (cue.w == drag) return;
            cue.w = drag;
            ApplyCue();
        }

        private void ApplyCue()
        {
            properties.SetVector(CueId, cue);
            renderer.SetPropertyBlock(properties);
        }

        public void Dispose() => Object.Destroy(mesh);

        private static Mesh CreateSurface(float radius)
        {
            const int divisions = 32;
            const int stride = divisions + 1;
            const float panelLift = 1.018f;
            const float bevelLift = 1.012f;
            const float panelExtent = 0.955f;
            const float bevelInset = 0.038f;
            var vertices = new Vector3[stride * stride];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[divisions * divisions * 6];

            for (int y = 0; y < stride; y++)
            for (int x = 0; x < stride; x++)
            {
                float u = PanelCoordinate(x);
                float v = PanelCoordinate(y);
                bool edge = x == 0 || x == divisions || y == 0 || y == divisions;
                int index = y * stride + x;
                vertices[index] = new Vector3(u, v, 1f).normalized * (radius * (edge ? bevelLift : panelLift));
                uv[index] = new Vector2(u, v) / panelExtent;
            }

            int next = 0;
            for (int y = 0; y < divisions; y++)
            for (int x = 0; x < divisions; x++)
            {
                int a = y * stride + x;
                int b = a + 1;
                int d = a + stride;
                int c = d + 1;
                triangles[next++] = a;
                triangles[next++] = d;
                triangles[next++] = b;
                triangles[next++] = b;
                triangles[next++] = d;
                triangles[next++] = c;
            }

            return new Mesh { name = "Curved Placement Glass", vertices = vertices, uv = uv, triangles = triangles };

            float PanelCoordinate(int step)
            {
                if (step == 0) return -panelExtent;
                if (step == divisions) return panelExtent;
                float innerExtent = panelExtent - bevelInset;
                return Mathf.Lerp(-innerExtent, innerExtent, (step - 1f) / (divisions - 2f));
            }
        }
    }
}

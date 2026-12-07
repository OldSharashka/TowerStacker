using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    internal sealed class PlacementFaceGlass
    {
        private static readonly int RadiusId = Shader.PropertyToID("_SurfaceRadius");
        private readonly GameObject root;
        private readonly Mesh mesh;

        public PlacementFaceGlass(Transform parent, Material material, float radius)
        {
            root = new GameObject("Active Placement Face Glass", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;

            mesh = CreateSurface(radius);
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat(RadiusId, radius);
            renderer.SetPropertyBlock(properties);
            root.SetActive(false);
        }

        public void SetFace(FaceId? face)
        {
            root.SetActive(face.HasValue);
            if (!face.HasValue) return;

            FaceFrame frame = FaceFrames.Get(face.Value);
            var normal = new Vector3(frame.Normal.X, frame.Normal.Y, frame.Normal.Z);
            var up = new Vector3(frame.Up.X, frame.Up.Y, frame.Up.Z);
            root.transform.localRotation = Quaternion.LookRotation(normal, up);
        }

        public void Dispose() => Object.Destroy(mesh);

        private static Mesh CreateSurface(float radius)
        {
            const int divisions = 32;
            const int stride = divisions + 1;
            const float panelLift = 1.060f;
            const float bevelLift = 1.024f;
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

using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    internal sealed class PlacementFaceGlow
    {
        private static readonly int RadiusId = Shader.PropertyToID("_SurfaceRadius");
        private readonly GameObject root;
        private readonly Mesh mesh;

        public PlacementFaceGlow(Transform parent, Material material, float radius)
        {
            root = new GameObject("Active Placement Face Glow", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(parent, false);

            mesh = CreateRing(radius);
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

        private static Mesh CreateRing(float radius)
        {
            const int segmentsPerSide = 24;
            const int segments = 4 * segmentsPerSide;
            const float inner = .94f;
            const float outer = 1.02f;
            const float lift = 1.018f;
            var points = new List<Vector3>(2 * segments);
            var uv = new List<Vector2>(2 * segments);
            var triangles = new List<int>(6 * segments);

            for (int segment = 0; segment < segments; segment++)
            {
                float t = (segment % segmentsPerSide) / (float)segmentsPerSide;
                var square = (segment / segmentsPerSide) switch
                {
                    0 => new Vector2(-1f + 2f * t, 1f),
                    1 => new Vector2(1f, 1f - 2f * t),
                    2 => new Vector2(1f - 2f * t, -1f),
                    _ => new Vector2(-1f, -1f + 2f * t)
                };

                points.Add(new Vector3(square.x * inner, square.y * inner, 1f).normalized * radius * lift);
                points.Add(new Vector3(square.x * outer, square.y * outer, 1f).normalized * radius * lift);
                uv.Add(new Vector2(0f, 0f));
                uv.Add(new Vector2(1f, 0f));

                int current = segment * 2;
                int next = (current + 2) % (2 * segments);
                triangles.Add(current);
                triangles.Add(next);
                triangles.Add(current + 1);
                triangles.Add(current + 1);
                triangles.Add(next);
                triangles.Add(next + 1);
            }

            var mesh = new Mesh { name = "Active Placement Face Glow" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}

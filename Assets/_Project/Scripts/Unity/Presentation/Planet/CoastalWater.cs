using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    // One dynamic mesh of narrow ribbons fitted to the building/water intersection.
    internal sealed class CoastalWater
    {
        internal const float Reach = .068f;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly float radius;
        private readonly List<Vector4> banks = new();
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector4> uv = new();
        private readonly List<int> indices = new();

        public CoastalWater(Transform parent, float boardRadius)
        {
            radius = boardRadius * 1.004f;
            var shader = Resources.Load<Shader>("TowerCoastalWater");
            if (!shader) { Debug.LogWarning("Missing TowerCoastalWater shader"); return; }
            material = new Material(shader);
            mesh = new Mesh { name = "Shore foam" };
            mesh.MarkDynamic();
            Attach(parent,mesh);
            splash = new Mesh {name = "Coastal impact"};
            splash.MarkDynamic();
            Attach(parent,splash);
        }

        private void Attach(Transform parent, Mesh mesh)
        {
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Clear()
        {
            if (mesh) mesh.Clear();
            if (splash) splash.Clear();
            impacts.Clear();
        }

        public void Rebuild(PlanetBuildingSurface surface)
        {
            if (!mesh) return;
            vertices.Clear();
            uv.Clear();
            banks.Clear();
            indices.Clear();
            impacts.Clear();
            splash.Clear();
            surface.WriteWaterline(this);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetUVs(1,banks);
            mesh.SetTriangles(indices,0);
        }

        public void AddSegment(Vector3 a, Vector3 b, float birth, int bits,
            Vector3 outward, bool drop, Vector3 startOffset, Vector3 endOffset)
        {
            bool convex = (bits & (bits - 1)) == 0;
            bool straight = bits == 3 || bits == 6 || bits == 9 || bits == 12;
            if (Time.time-birth < .96f)
                impacts.Add((a,b,startOffset,endOffset,outward,birth,drop && (straight || convex)));

            // Identical cross-sections on both sides of each joint. Include a
            // centre row so the shader's distance starts at the wall itself.
            int steps = Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.045f));
            for (int i=0; i<=steps; i++)
            {
                float t = i/(float)steps;
                Vector3 p = i == steps ? b : Vector3.Lerp(a,b,t);
                Vector3 side = i == steps ? endOffset : Vector3.Lerp(startOffset,endOffset,t);
                var bank = new Vector4(side.x,side.y,side.z,straight ? 0 : convex ? 1 : -1);
                int start = vertices.Count;
                for (int row=0; row<3; row++)
                {
                    float d = row == 0 ? -.009f : row == 1 ? 0 : Reach;
                    vertices.Add((p+side*d).normalized*radius);
                    uv.Add(new Vector4(0,d,0,birth));
                    banks.Add(bank);
                    if (i == 0 || row == 0) continue;
                    int k = start+row;
                    indices.Add(k-4); indices.Add(k-1); indices.Add(k-3);
                    indices.Add(k-3); indices.Add(k-1); indices.Add(k);
                }
            }
        }

        // Rebuilt only on placements. A new neighbour removes hidden edges
        // immediately, while earlier open edges keep their original start time.
        private readonly List<(Vector3 a, Vector3 b, Vector3 left, Vector3 right, Vector3 outward, float birth, bool drop)> impacts = new();
        private readonly Mesh splash;

        public void UpdateImpact()
        {
            if (impacts.Count == 0) return;
            vertices.Clear();
            uv.Clear();
            banks.Clear();
            indices.Clear();
            for (int k = impacts.Count-1; k >= 0; --k)
            {
                var edge = impacts[k];
                float age = Time.time-edge.birth;
                if (age >= .96f) { impacts.RemoveAt(k); continue; }
                if (age < .48f) Sheet(edge.a,edge.b,edge.left,edge.right,age);
                if (edge.drop) Droplet((edge.a+edge.b).normalized,edge.outward,age);
            }
            splash.Clear();
            if (vertices.Count == 0) return;
            splash.SetVertices(vertices);
            splash.SetUVs(0,uv);
            splash.SetUVs(1,banks);
            splash.SetTriangles(indices,0);
        }

        private void Point(Vector3 p, float white, float opacity)
        {
            vertices.Add(p*radius);
            uv.Add(new Vector4(white,opacity,0,0));
            banks.Add(new Vector4(0,0,0,2));
        }

        private void JoinPair()
        {
            int i = vertices.Count-4;
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i+2); indices.Add(i+1); indices.Add(i+3);
        }

        private static float Pattern(Vector3 p, float scale) =>
            Mathf.PerlinNoise(42f+(p.x+.7f*p.y)*scale,37f+(p.z-.83f*p.y)*scale);

        private void Sheet(Vector3 a, Vector3 b, Vector3 left, Vector3 right, float age)
        {
            int steps = Mathf.Max(2,Mathf.CeilToInt(Vector3.Distance(a,b)/.009f));
            for (int j=0; j<=steps; j++)
            {
                Vector3 n = Vector3.Lerp(a,b,j/(float)steps).normalized;
                Vector3 outward = Vector3.Lerp(left,right,j/(float)steps);
                float peak = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.79f,Pattern(n,24)));
                float t = Mathf.Clamp01((age-.058f*Pattern(n,8))/.40f);
                float lift = 4*t*(1-t);
                float height = lift*(.009f+.075f*peak*peak);
                float spread = .005f+t*(.023f+.033f*peak);
                float opacity = lift*(.48f+.48f*peak);
                Point((n+outward*(spread+.016f*lift)).normalized,.12f,opacity*.72f);
                Point((n+outward*spread).normalized*(1+height),.96f,opacity);
                if (j>0) JoinPair();
            }
        }

        private void Droplet(Vector3 n, Vector3 outward, float age)
        {
            float seed = Pattern(n,17);
            float t = (age-.12f)/(.41f+.15f*seed);
            if (t < 0) return;
            Vector3 up = (n+outward*((.074f+.048f*seed)*Mathf.Min(t,1))).normalized;
            Vector3 right = Vector3.Cross(up,outward).normalized;
            Vector3 forward = Vector3.Cross(right,up);
            if (t < 1)
            {
                Vector3 c = up*(1+.035f*(1-t)+(.065f+.055f*seed)*4*t*(1-t));
                float r = (.005f+.005f*seed)*Mathf.SmoothStep(0,1,t*9);
                for (int j=0; j<=6; j++)
                {
                    float a = j*Mathf.PI/3;
                    Vector3 rim = c+r*(right*Mathf.Cos(a)+forward*Mathf.Sin(a));
                    Point(c+up*r*1.35f,1,.96f);
                    Point(rim,.79f,.90f);
                    if (j>0) JoinPair();
                }
                for (int j=0; j<=6; j++)
                {
                    float a = j*Mathf.PI/3;
                    Point(c-up*r,.5f,.82f);
                    Point(c+r*(right*Mathf.Cos(a)+forward*Mathf.Sin(a)),.79f,.90f);
                    if (j>0) JoinPair();
                }
                return;
            }
            float v = Mathf.Clamp01((t-1)*1.95f);
            if (v>=1) return;
            for (int j=0; j<=20; j++)
            {
                float a = j*Mathf.PI/10;
                Vector3 dir = right*Mathf.Cos(a)+forward*Mathf.Sin(a);
                float size = .004f+.047f*v;
                Point((up+dir*size).normalized,.85f,.64f*(1-v));
                Point((up+dir*(size+.006f*(1-v))).normalized,.92f,.64f*(1-v));
                if (j>0) JoinPair();
            }
        }

        public void Dispose()
        {
            if (splash) Object.Destroy(splash);
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }
    }
}

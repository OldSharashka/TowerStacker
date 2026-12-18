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
        private readonly Material impactMaterial;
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
            var impactShader = Resources.Load<Shader>("TowerCoastalImpact");
            if (!impactShader || !impactShader.isSupported)
            {
                Debug.LogWarning("Missing or unsupported TowerCoastalImpact shader, using the shoreline shader as fallback");
                impactMaterial = material;
            }
            else impactMaterial = new Material(impactShader);
            mesh = new Mesh { name = "Shore foam" };
            mesh.MarkDynamic();
            Attach(parent,mesh,material);
            splash = new Mesh {name = "Coastal impact"};
            splash.MarkDynamic();
            Attach(parent,splash,impactMaterial);
        }

        private void Attach(Transform parent, Mesh mesh, Material meshMaterial)
        {
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = meshMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Clear()
        {
            if (mesh) mesh.Clear();
            if (splash) splash.Clear();
            impacts.Clear();
            impactDegree.Clear();
        }

        public void Rebuild(PlanetBuildingSurface surface)
        {
            if (!mesh) return;
            vertices.Clear();
            uv.Clear();
            banks.Clear();
            indices.Clear();
            impacts.Clear();
            impactDegree.Clear();
            splash.Clear();
            surface.WriteWaterline(this);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetUVs(1,banks);
            mesh.SetTriangles(indices,0);
        }

        // Resolve joints before emitting any ribbon. The wash finishes
        // blending in at 1.4 s, after the last splash has disappeared.
        public void CountImpactEnds(Vector3 a, Vector3 b, float birth)
        {
            if (Time.time-birth >= 1.4f) return;
            CountEnd(a,birth);
            CountEnd(b,birth);
        }

        public void AddSegment(Vector3 a, Vector3 b, float birth, int bits,
            Vector3 outward, bool drop, Vector3 startOffset, Vector3 endOffset)
        {
            bool convex = (bits & (bits - 1)) == 0;
            bool straight = bits == 3 || bits == 6 || bits == 9 || bits == 12;
            if (Time.time-birth < .96f)
                impacts.Add((a,b,startOffset,endOffset,outward,birth,drop && (straight || convex)));

            bool fadeStart = impactDegree.TryGetValue((a,birth),out int left) && left == 1;
            bool fadeEnd = impactDegree.TryGetValue((b,birth),out int right) && right == 1;
            float length = Vector3.Distance(a,b);
            float fadeLength = Mathf.Clamp(length*(fadeStart && fadeEnd ? .5f : .65f),.001f,.095f);

            // Identical cross-sections on both sides of each joint. Include a
            // centre row so the shader's distance starts at the wall itself.
            int steps = Mathf.Max(1,Mathf.CeilToInt(length/.045f));
            for (int i=0; i<=steps; i++)
            {
                float t = i/(float)steps;
                Vector3 p = i == steps ? b : Vector3.Lerp(a,b,t);
                Vector3 side = i == steps ? endOffset : Vector3.Lerp(startOffset,endOffset,t);
                var bank = new Vector4(side.x,side.y,side.z,straight ? 0 : convex ? 1 : -1);
                // Interpolate each end separately so even a single quad can
                // have two soft tips and a fully bright middle.
                float fromStart = fadeStart ? t*length/fadeLength : 1;
                float fromEnd = fadeEnd ? (1-t)*length/fadeLength : 1;
                int start = vertices.Count;
                for (int row=0; row<3; row++)
                {
                    float d = row == 0 ? -.009f : row == 1 ? 0 : Reach;
                    vertices.Add((p+side*d).normalized*radius);
                    uv.Add(new Vector4(fromStart,d,fromEnd,birth));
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
        // AddCoast already snaps shared vertices. Separate landings can share
        // a point while their crests rise and fall at different times.
        private readonly Dictionary<(Vector3 point, float birth),int> impactDegree = new();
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
                if (age < 0) continue;
                if (age >= .96f) { impacts.RemoveAt(k); continue; }
                if (age < .48f) Sheet(edge.a,edge.b,edge.left,edge.right,edge.outward,age,
                    impactDegree[(edge.a,edge.birth)] == 1, impactDegree[(edge.b,edge.birth)] == 1);
                if (edge.drop) Droplet((edge.a+edge.b).normalized,edge.outward,age);
            }
            splash.Clear();
            if (vertices.Count == 0) return;
            splash.SetVertices(vertices);
            splash.SetUVs(0,uv);
            splash.SetUVs(1,banks);
            splash.SetTriangles(indices,0);
        }

        private void CountEnd(Vector3 point, float birth)
        {
            impactDegree.TryGetValue((point,birth),out int count);
            impactDegree[(point,birth)] = count+1;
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

        private void Sheet(Vector3 a, Vector3 b, Vector3 left, Vector3 right, Vector3 wallNormal, float age,
            bool fadeStart, bool fadeEnd)
        {
            float edgeLength = Vector3.Distance(a,b);
            float endFadeLength = Mathf.Clamp(edgeLength*(fadeStart && fadeEnd ? .5f : .65f),.001f,.095f);
            int steps = Mathf.Max(2,Mathf.CeilToInt(edgeLength/.009f));
            for (int j=0; j<=steps; j++)
            {
                float u = j/(float)steps;
                Vector3 n = Vector3.Lerp(a,b,u).normalized;
                Vector3 outward = Vector3.Lerp(left,right,u);
                // World-space sampling keeps the crest joined across segments.
                // Broad lobes rise together, then the shorter ones fall away first.
                float swell = Pattern(n,9);
                float peak = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,.78f,swell));
                float foam = Pattern(n,21);
                float t = Mathf.Clamp01((age-.012f*foam)/(.33f+.14f*peak));
                float up = 1-t;
                float lift = 9.48f*t*up*up*up;
                float height = lift*(.025f+.103f*peak+.038f*foam);
                float spread = .008f+(1-up*up*up)*(.057f+.084f*peak+.034f*foam);
                float opacity = Mathf.SmoothStep(0,1,t*10)*up*(.72f+.56f*peak);
                // A shortened wall-normal offset marks a tight inlet. The
                // diagonal miter itself can still have unit length.
                float inlet = Mathf.SmoothStep(0,1,(1f-Vector3.Dot(outward,wallNormal))/.2f);
                spread *= 1f-.65f*inlet;
                height *= 1f-.65f*inlet;
                // Taper only the free tips, leaving every shared section intact.
                if (fadeStart || fadeEnd)
                {
                    float distance = Mathf.Min(fadeStart ? u : 1,fadeEnd ? 1-u : 1)*edgeLength;
                    float tip = Mathf.SmoothStep(0,1,distance/endFadeLength);
                    opacity *= tip;
                    height *= .25f+.75f*tip;
                    spread *= .35f+.65f*tip;
                }
                // Feather the landward attachment so depth-tested foam fades
                // into a neighbouring quay instead of ending as a hard cut.
                int start = vertices.Count;
                Point((n+outward*(spread*.08f)).normalized,0,opacity*.035f);
                Point((n+outward*(spread*.43f)).normalized*(1+height*.46f),.48f,opacity*.43f);
                Point((n+outward*spread).normalized*(1+height),1,opacity);
                if (j == 0) continue;
                int previous = start-3;
                for (int row=0; row<2; row++)
                {
                    int innerPrevious = previous+row, outerPrevious = previous+row+1;
                    int innerCurrent = start+row, outerCurrent = start+row+1;
                    indices.Add(innerPrevious); indices.Add(innerCurrent); indices.Add(outerPrevious);
                    indices.Add(outerPrevious); indices.Add(innerCurrent); indices.Add(outerCurrent);
                }
            }
        }

        private void Droplet(Vector3 n, Vector3 outward, float age)
        {
            float seed = Pattern(n,17);
            float t = (age-.026f)/(.36f+.17f*seed);
            if (t < 0) return;
            Vector3 up = (n+outward*((.15f+.119f*seed)*Mathf.Min(t+.045f,1))).normalized;
            Vector3 right = Vector3.Cross(up,outward).normalized;
            Vector3 forward = Vector3.Cross(right,up);
            if (t < 1)
            {
                Vector3 c = up*(1+.052f*(1-t)+(.113f+.103f*seed)*4*t*(1-t));
                float r = (.009f+.009f*seed)*Mathf.SmoothStep(0,1,t*10);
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
            if (impactMaterial && impactMaterial != material) Object.Destroy(impactMaterial);
            if (material) Object.Destroy(material);
        }
    }
}

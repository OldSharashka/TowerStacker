using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    // The fleet is visual only. A face can change its route while hidden behind the placement glass.
    internal sealed class HarborBoats
    {
        readonly float radius;
        readonly Mesh hull;
        readonly Material paint;
        readonly Transform[] boats = new Transform[Board.FaceCount];
        readonly Course[] routes = new Course[Board.FaceCount];
        readonly float[] visibility = new float[Board.FaceCount];
        int reserved = -1;

        internal HarborBoats(Transform parent, float radius, Shader shader)
        {
            this.radius = radius;
            paint = new Material(shader) { name = "Harbor cutters" };
            hull = BuildCutter();
            for (int f = 0; f < boats.Length; f++)
            {
                var go = new GameObject("Harbor cutter " + f, typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = parent.gameObject.layer;
                go.SetActive(false);
                boats[f] = go.transform;
                boats[f].SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = hull;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = paint;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        // Coordinates are on the cube before projection. Leave a margin inside the empty
        // rectangle for curved sea walls, adjoining faces, the bowsprit and the wake.
        internal readonly struct Course
        {
            internal readonly int mask;
            readonly Vector3 center, along, across;

            Course(int face, int mask, float x, float z, float a, float b)
            {
                this.mask = mask;
                center = PlanetBuildingSurface.CubePoint(face, x, z);
                along = PlanetBuildingSurface.CubePoint(face, x+a, z) - center;
                across = PlanetBuildingSurface.CubePoint(face, x, z+b) - center;
            }

            internal static Course Find(int face, int occupied)
            {
                // Prefer a 2x2 bay. Otherwise accept a whole clear row or column.
                for (int i = 0; i < 4; i++)
                {
                    int corner = (i + face) & 3;
                    int x = corner & 1, z = corner >> 1;
                    int area = 0b000_011_011 << (x + 3*z);
                    if ((occupied & area) == 0)
                        return new Course(face, area, (2*x-1)/3f, (2*z-1)/3f, .35f, .31f);
                }
                for (int i = 0; i < 3; i++)
                {
                    int row = 7 << (3*i), column = 0b001_001_001 << i;
                    float mid = (i-1)*2f/3;
                    if ((occupied & row) == 0) return new Course(face, row, 0, mid, .45f, .108f);
                    if ((occupied & column) == 0) return new Course(face, column, mid, 0, .108f, .45f);
                }
                return default;
            }

            internal void Pose(float angle, out Vector3 up, out Quaternion heading)
            {
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                up = (center + c*along + s*across).normalized;
                var tangent = Vector3.ProjectOnPlane(c*across - s*along, up);
                heading = Quaternion.LookRotation(tangent, up);
            }
        }

        internal void SetFace(FaceId face) => reserved = (int)face;

        internal void ClearPlacementFace()
        {
            if (reserved < 0 || visibility[reserved] == 0) return;
            visibility[reserved] = 0;
            boats[reserved].gameObject.SetActive(false);
        }

        internal void Refresh(int face, int occupied)
        {
            if (routes[face].mask != 0 && (routes[face].mask & occupied) == 0) return;
            routes[face] = Course.Find(face, occupied);
            visibility[face] = 0;
            boats[face].gameObject.SetActive(false);
        }

        internal void Reset(PlanetBuildingSurface surface, bool show)
        {
            reserved = -1;
            for (int f = 0; f < boats.Length; f++)
            {
                routes[f] = show ? Course.Find(f, surface.OccupiedMask(f)) : default;
                visibility[f] = 0;
                boats[f].gameObject.SetActive(false);
            }
        }

        // Keep the reserved face and routes current while animation is disabled.
        internal void HideAll()
        {
            for (int f = 0; f < boats.Length; f++)
            {
                visibility[f] = 0;
                if (boats[f]) boats[f].gameObject.SetActive(false);
            }
        }

        internal void Tick()
        {
            float time = Time.time;
            for (int f = 0; f < boats.Length; f++)
            {
                if (routes[f].mask == 0) continue;
                var boat = boats[f];
                // One boat per opposite pair. The far route takes over only when the
                // preferred bay is built up, so a face change cannot shuffle the fleet.
                bool preferred = f == (int)FaceId.Front || f == (int)FaceId.Right || f == (int)FaceId.Bottom;
                bool standby = !preferred && routes[f ^ 1].mask != 0;
                bool leave = f == reserved || standby;
                float size = visibility[f] = Mathf.MoveTowards(visibility[f], leave ? 0 : 1,
                    Time.deltaTime * (leave ? 6f : 1.6f));
                if (size == 0)
                {
                    if (boat.gameObject.activeSelf) boat.gameObject.SetActive(false);
                    continue;
                }
                float angle = f * 2.37f + time * (.29f + .026f * (f % 3));
                routes[f].Pose(angle, out var up, out var heading);
                float wave = time*2.4f + f*1.32f;
                boat.localPosition = up * (radius * (1.002f + .0017f*Mathf.Sin(wave)));
                boat.localRotation = heading * Quaternion.Euler(1.6f*Mathf.Sin(.7f*wave), 0, 4*Mathf.Sin(wave));
                boat.localScale = Vector3.one * (radius * Mathf.SmoothStep(0, 1, size));
                if (!boat.gameObject.activeSelf) boat.gameObject.SetActive(true);
            }
        }

        internal void Dispose()
        {
            foreach (var boat in boats)
                if (boat) Object.Destroy(boat.gameObject);
            Object.Destroy(hull);
            Object.Destroy(paint);
        }

        // One small shared mesh, measured in thousandths of the planet radius. Bow points along +Z.
        static Mesh BuildCutter()
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            var colors = new List<Color32>();
            const int Wood = 0x642F27, Deck = 0xDE8A46, Ivory = 0xFFF4D5, Red = 0xFA4626;
            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color, byte kind = 0)
            {
                int n = vertices.Count;
                vertices.Add(a*.001f); vertices.Add(b*.001f); vertices.Add(c*.001f); vertices.Add(d*.001f);
                var tint = new Color32((byte)(color>>16), (byte)(color>>8), (byte)color, kind);
                for (int j = 0; j < 4; j++) colors.Add(tint);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                if (d != c) { indices.Add(n); indices.Add(n+2); indices.Add(n+3); }
            }
            // A raised cap rail and recessed cockpit keep the hull readable from above.
            Vector3[] rail = { new(-21,20,-67), new(-32,18,-30), new(-31,18,17), new(-21,21,50),
                               new(0,27,83), new(21,21,50), new(31,18,17), new(32,18,-30), new(21,20,-67) };
            Vector3 Inset(Vector3 p, float scale, float y) => new(p.x*scale, y, p.z*scale);
            for (int i = 0; i < rail.Length; i++)
            {
                Vector3 a = rail[i], b = rail[(i+1)%rail.Length];
                Vector3 c = Inset(b,.91f,6), d = Inset(a,.91f,6);
                Panel(d,c,Inset(b,.64f,-9),Inset(a,.64f,-9),0x12334E);
                Panel(a,b,c,d,Red);
                Vector3 e = Inset(a,.81f,a.y), f = Inset(b,.81f,b.y);
                Panel(a,b,f,e,0xEFA457);
                Vector3 g = Inset(a,.76f,12), h = Inset(b,.76f,12);
                Panel(e,f,h,g,Wood);
                // Darken the recess at the foot of the rail.
                Panel(g,h,Vector3.up*12,Vector3.up*12,Deck);
                colors[colors.Count-4] = colors[colors.Count-3] = new Color32(116,55,36,0);
            }
            void Timber(float x, float z, float bottom, float top, int tint)
            {
                Vector3 a = new(-x,bottom,z), b = new(x,bottom,z);
                Vector3 rise = Vector3.up*(top-bottom), depth = Vector3.forward*7;
                Panel(a,b,b+rise,a+rise,tint);
                Panel(a+depth,b+depth,b+depth+rise,a+depth+rise,tint);
                Panel(a,a+depth,a+depth+rise,a+rise,tint);
                Panel(b,b+depth,b+depth+rise,b+rise,tint);
                Panel(a+rise,b+rise,b+depth+rise,a+depth+rise,0xFFBE62);
            }
            Timber(19,-42,12,19,Wood);
            Timber(21,-18,12,19,Wood);
            Timber(3,1,12,124,Wood);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Panel(new(25*sign,1,8),new(38*sign,1,-49),new(30*sign,1,-60),
                      new(22*sign,1,-19),0xA7E7EA,255);
                Panel(new(38*sign,1,-49),new(43*sign,1,-102),new(30*sign,1,-60),
                      new(30*sign,1,-60),0xC4F8F1,255);
            }

            // The boom swings off the centreline. Bow both sails out of their
            // mast planes so their colours still cover pixels at the zenith.
            for (int side = -1; side <= 1; side += 2)
            {
                bool main = side < 0;
                Vector3 Sail(float u, float v)
                {
                    float span = 1 - v;
                    float belly = 4*u*(1-u)*(1+.28f*Mathf.Sin(v*Mathf.PI));
                    return new Vector3(
                        main ? (56*span - 5*v)*u + (21 - 14*v)*belly : -span*(12*u + 30*belly),
                        31 + v*(main ? 80 : 63) + u*(main ? 6 - 18*v : -5*span),
                        main ? -(50 - 17*v)*u + 9*belly*span : 8 + span*60*u);
                }
                for (int j = 0; j < 5; j++)
                for (int i = 0; i < 6; i++)
                {
                    float u = i/6f, next = (i+1)/6f, v = j*.2f;
                    bool stripe = main ? j == 1 || j == 3 : j == 0;
                    int tint = stripe ? Red : Ivory;
                    Panel(Sail(u,v), Sail(next,v), Sail(next,v+.2f), Sail(u,v+.2f),tint,100);
                }
            }
            Panel(new(0,124,4),new(0,110,4),new(-18,119,-26),new(-18,119,-26),Red);
            var mesh = new Mesh { name = "Striped harbor cutter" };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
            return mesh;
        }
    }
}

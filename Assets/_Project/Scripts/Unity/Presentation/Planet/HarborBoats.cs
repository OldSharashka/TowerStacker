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
            const int Wood = 0x9B4933, Deck = 0xEDAB5F, Ivory = 0xFFF1C8, Red = 0xE75035;
            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color, byte kind = 0)
            {
                int n = vertices.Count;
                vertices.Add(a*.001f); vertices.Add(b*.001f); vertices.Add(c*.001f); vertices.Add(d*.001f);
                var tint = new Color32((byte)(color>>16), (byte)(color>>8), (byte)color, kind);
                for (int j = 0; j < 4; j++) colors.Add(tint);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                if (d != c) { indices.Add(n); indices.Add(n+2); indices.Add(n+3); }
            }
            Vector3[] rail = { new(-17,13,-58), new(-26,12,-22), new(-23,12,25), new(0,19,73),
                               new(23,12,25), new(26,12,-22), new(17,13,-58) };
            Vector3 Keel(Vector3 p) => new(p.x*.68f, -10, p.z*.89f);
            for (int i = 0; i < rail.Length; i++)
            {
                Vector3 a = rail[i], b = rail[(i+1)%rail.Length];
                Vector3 c = Vector3.Lerp(b, Keel(b), .29f), d = Vector3.Lerp(a, Keel(a), .29f);
                Panel(a,b,c,d,Ivory);
                Panel(d,c,Keel(b),Keel(a),Wood);
                Panel(a,b,Vector3.up*11,Vector3.up*11,Deck);
            }
            Panel(new(-2,10,4), new(2,10,4), new(1,115,4), new(-1,115,4), Wood);
            Panel(new(0,10,2), new(0,10,6), new(0,115,5), new(0,115,3), Wood);
            for (int sign = -1; sign <= 1; sign += 2)
                Panel(new(19*sign,1,-14), new(37*sign,1,-58), new(43*sign,1,-102),
                      new(27*sign,1,-58), 0xC4F8F1, 255);
            // Curved mainsail, two red bands and a smaller cream jib.
            for (int side = -1; side <= 1; side += 2)
            {
                float span = side < 0 ? 58 : 49;
                Vector3 Sail(float u, float v) => new(
                    (1-v)*(u*(side < 0 ? 27 : -16) + 13*Mathf.Sin(u*Mathf.PI)),
                    24 + v*(side < 0 ? 84 : 58) + u*4*(1-v), 4 + side*(4 + span*u*(1-v)));
                for (int j = 0; j < 5; j++)
                for (int i = 0; i < 4; i++)
                {
                    float u = i*.25f, v = j*.2f;
                    Panel(Sail(u,v), Sail(u+.25f,v), Sail(u+.25f,v+.2f), Sail(u,v+.2f),
                        side < 0 && (j == 1 || j == 4) ? Red : Ivory, 100);
                }
            }
            Panel(new(0,115,4),new(0,104,4),new(8,111,-22),new(8,111,-22),Red);
            var mesh = new Mesh { name = "Striped harbor cutter" };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
            return mesh;
        }
    }
}

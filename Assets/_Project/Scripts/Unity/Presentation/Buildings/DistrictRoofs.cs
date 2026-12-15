using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    // One district per logical cell. Each side owns exactly half the shared street.
    internal sealed partial class DistrictRoofs
    {
        const float Deck = 1.102f;
        const float Rise = .46f; // cell-local heights in planet radii
        const float HalfStreet = .05f;
        const float Curb = .5f - HalfStreet;
        const int Ink = 0x46596A, Stone = 0xF0C895;
        const int Steel = 0x53687E, Slate = 0x39465E, Copper = 0xE6894D;
        const int Jade = 0x277161, Leaf = 0x86B949;
        const int Water = 0x58BCB8;
        const int Clay = 0xBC8765;

        readonly Transform parent;
        readonly float radius;
        readonly Material material;
        readonly MeshFilter[] roofs = new MeshFilter[Board.CellCount];
        readonly int[] types = new int[Board.CellCount];
        readonly int[] turns = new int[Board.CellCount];
        readonly int[,] adjacent = new int[Board.CellCount, 4];
        readonly int[,] opposite = new int[Board.CellCount, 4];
        readonly List<Vector3> points = new(16384);
        readonly List<Color32> colors = new(16384);
        readonly List<Vector4> uv = new(16384);
        readonly List<int> indices = new(32768);
        ulong seed;
        int cell, type, rotation;
        Vector3 origin, axisX, axisZ;
        bool alternate;

        public DistrictRoofs(Transform parent, float radius, Shader shader)
        {
            this.parent = parent;
            this.radius = radius;
            ReadKit();
            material = new Material(shader) { name = "District roofs" };
            material.SetTexture("_HarborShade", shadeAtlas);
            // Integer edge midpoints are identical on both faces, even when a seam reverses direction.
            var edges = new Dictionary<Vector3Int, (int id, int side)>();
            for (int id = 0; id < Board.CellCount; id++)
                for (int side = 0; side < 4; side++)
                {
                    var d = Rotate(new Vector3(0, 0, 1), side);
                    var key = Vector3Int.RoundToInt(PlanetBuildingSurface.CubePoint((int)Board.FaceOf(id),
                        (2 * Board.ColOf(id) - 2 + d.x) / 3, (2 * Board.RowOf(id) - 2 + d.z) / 3) * 3);
                    if (!edges.TryGetValue(key, out var other)) { edges.Add(key, (id, side)); continue; }
                    adjacent[id, side] = other.id;
                    adjacent[other.id, other.side] = id;
                    opposite[id, side] = other.side;
                    opposite[other.id, other.side] = side;
                }
        }

        public void Place(int id, int value)
        {
            types[id] = value;
            turns[id] = (int)(Style(id) & 3);
            RefreshArea(id);
        }

        uint Style(int id)
        {
            unchecked
            {
                uint h = (uint)types[id] * 0x85ebca6bu ^ (uint)seed ^ (uint)(seed >> 32) ^ (uint)(id + 1) * 0x9e3779b9u;
                h = (h ^ (h >> 16)) * 0x7feb352du;
                h = (h ^ (h >> 15)) * 0x846ca68bu;
                return h ^ (h >> 16);
            }
        }

        public void AddOutlineTargets(HashSet<int> sources, List<BuildingScoreOutlineFeature.Target> targets)
        {
            foreach (int id in sources)
                if (roofs[id]) targets.Add(new BuildingScoreOutlineFeature.Target(roofs[id], Vector4.one));
        }

        public void Clear(ulong nextSeed)
        {
            seed = nextSeed;
            System.Array.Clear(features,0,features.Length);
            System.Array.Clear(types, 0, types.Length);
            for (int i = 0; i < roofs.Length; i++)
            {
                if (!roofs[i]) continue;
                roofs[i].gameObject.SetActive(false);
                Object.Destroy(roofs[i].sharedMesh);
                Object.Destroy(roofs[i].gameObject);
                roofs[i] = null;
            }
        }

        public void Dispose()
        {
            Object.Destroy(shadeAtlas);
            Object.Destroy(QuayMaterials[0]);
            Object.Destroy(material);
        }

        // Directions in building space: front (+Z), right, back, left.
        static Vector3 Rotate(Vector3 p, int side)
        {
            switch (side & 3)
            {
                case 1: return new Vector3(p.z, p.y, -p.x);
                case 2: return new Vector3(-p.x, p.y, -p.z);
                case 3: return new Vector3(-p.z, p.y, p.x);
                default: return p;
            }
        }

        void Rebuild(int id)
        {
            cell = id; type = types[id]; rotation = turns[id]; alternate = (Style(id) & 4) != 0;
            points.Clear(); colors.Clear(); uv.Clear(); indices.Clear();
            var frame = Layout(id);
            origin = frame.origin; axisX = frame.axisX; axisZ = frame.axisZ;
            normal = frame.normal; east = frame.east; north = frame.north; lot = frame.lot;
            space = Space.Edge;
            Box(0, -.071f, 0, 1, .071f, 1, 0x99A2A2);
            Box(0, 0, 0, 1, (Floor - Deck) / Rise, 1,
                type == 1 ? 0x798D9C : type == 2 ? 0x7DA876 : 0xD7B18C);
            if (type == 1) Factory();
            else if (type == 2) Farm();
            else Market();
            JoinDistrict(frame);
            CommitShade();
            if (!roofs[id])
            {
                var go = new GameObject("District " + id, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.layer = parent.gameObject.layer;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                roofs[id] = go.GetComponent<MeshFilter>();
                roofs[id].sharedMesh = new Mesh { name = "District roof " + id };
            }
            Mesh mesh = roofs[id].sharedMesh;
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
        }

        // The plan uses 100 drawing units across the centre lot. Only ground features
        // follow the sphere. A whole house or tank shares one orthonormal frame.
        enum Space { Edge, Ground, Building }
        enum Lot { Centre, Edge, Corner }
        Space space;
        Lot lot;
        Vector3 normal, east, north, up, right, forward;
        const float Floor = Deck + .008f;
        const float Width = Floor / 150f;
        const float Foot = Width * .91f;
        const float Level = .0061f;

        Vector3 Direction(float x, float z) =>
            (normal + (east * (x - 50) + north * (z - 50)) / 150f).normalized;

        void Site(float x, float z)
        {
            space = Space.Building;
            up = Direction(x, z);
            right = Vector3.ProjectOnPlane(east, up).normalized;
            forward = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(north, up), right).normalized;
        }

        void Vertex(Vector3 p, Color32 tint, float surface)
        {
            Vector3 position;
            if (space == Space.Building)
                position = up * (Floor + p.y * Level) + (right * p.x + forward * p.z) * Foot;
            else if (space == Space.Ground)
                position = Direction(p.x, p.z) * (Floor + p.y * Level);
            else
            {
                var q = Rotate(p, rotation);
                position = (origin + axisX * q.x + axisZ * q.z).normalized * (Deck + Rise * p.y);
            }
            if (space == Space.Building)
                uv.Add(new Vector4(p.x, p.z, surface, p.y));
            else
            {
                float scale = 150f / Vector3.Dot(position, normal);
                float x = scale * Vector3.Dot(position, east);
                float z = scale * Vector3.Dot(position, north);
                uv.Add(new Vector4((x + OffsetX + 50) / Size, (z + OffsetZ + 50) / Size,
                    surface, space == Space.Ground ? p.y : (p.y * Rise + Deck - Floor) / Level));
            }
            points.Add(position * radius);
            colors.Add(tint);
        }

        int Steps(Vector3 a, Vector3 b)
        {
            if (space == Space.Building) return 1;
            float span = Mathf.Max(Mathf.Abs(a.x-b.x), Mathf.Abs(a.z-b.z));
            return Mathf.Max(1, Mathf.CeilToInt(span * (space == Space.Edge ? 12 : .12f)));
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int rgb, int minRows = 1, int columns = 0)
        {
            int nx = columns>0 ? columns : Mathf.Max(Steps(a, b), Steps(d, c));
            int nz = Mathf.Max(minRows, Mathf.Max(Steps(a, d), Steps(b, c)));
            var tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            // The fourth UV component carries height for the wall and glass gradients.
            float surface = rgb switch
            {
                Water => 5,
                0xAC7965 or 0xCEB695 or 0x84969E => 6,
                Copper => 7,
                _ => 0
            };
            int start = points.Count;
            for (int j = 0; j <= nz; j++)
            {
                float t = (float)j / nz;
                Vector3 left = Vector3.LerpUnclamped(a, d, t), right = Vector3.LerpUnclamped(b, c, t);
                for (int i = 0; i <= nx; i++)
                {
                    Vertex(Vector3.LerpUnclamped(left, right, (float)i / nx), tint, surface);
                    if (i == 0 || j == 0) continue;
                    int q = start + j * (nx + 1) + i;
                    indices.Add(q - nx - 2); indices.Add(q - nx - 1); indices.Add(q);
                    if (j == nz && c == d) continue;
                    indices.Add(q); indices.Add(q - 1); indices.Add(q - nx - 2);
                }
            }
        }

        void Box(float x, float y, float z, float w, float h, float depth, int color)
        {
            var a = new Vector3(x - w / 2, y, z - depth / 2);
            var b = a + Vector3.right * w;
            var c = b + Vector3.forward * depth;
            var d = a + Vector3.forward * depth;
            var up = Vector3.up * h;
            Quad(a + up, b + up, c + up, d + up, color);
            Quad(a, b, b + up, a + up, color); Quad(b, c, c + up, b + up, color);
            Quad(c, d, d + up, c + up, color); Quad(d, a, a + up, d + up, color);
        }

        void Tube(Vector3 a, Vector3 b, float r, int color, int sides = 10)
        {
            var dir = (b - a).normalized;
            var u = Vector3.Cross(dir, Mathf.Abs(dir.y) < .95f ? Vector3.up : Vector3.right).normalized * r;
            var v = Vector3.Cross(dir, u);
            // Use the same radial subdivisions for every cap sector. Otherwise the
            // sphere projection can pull a midpoint away from the next sector's edge.
            int rows = Steps(Vector3.zero, Vector3.right*r);
            Vector3 prev = u;
            for (int i = 1; i <= sides; i++)
            {
                float ang = i * (2 * Mathf.PI / sides);
                Vector3 next = i == sides ? u : u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
                Quad(a + prev, a + next, b + next, b + prev, color);
                Quad(a + next, a + prev, a, a, color, rows);
                Quad(b + prev, b + next, b, b, color, rows);
                prev = next;
            }
        }

        void Post(float x, float y, float z, float r, float height, int color, int sides = 10)
            => Tube(new Vector3(x, y, z), new Vector3(x, y + height, z), r, color, sides);

        // Horizontal pipe bends share complete rings with both straight runs.
        // The tangent points along the pipe, so the section stays circular through a turn.
        const int PipeSides = 8;
        const float PipeRadius = 1.83f;
        struct Section
        {
            public readonly Vector3 Center;
            readonly Vector3 across;
            public Section(Vector3 center, Vector3 tangent)
            {
                Center = center;
                across = Vector3.Cross(Vector3.up, tangent.normalized);
            }

            public Vector3 Point(int index)
            {
                float angle = index % PipeSides * (2 * Mathf.PI / PipeSides);
                return Center + (across * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * PipeRadius;
            }
        }

        void Seal(Section ring)
        {
            for (int i = 0; i < PipeSides; i++)
                Quad(ring.Point(i), ring.Point(i + 1), ring.Center, ring.Center, Copper);
        }

        void Extend(ref Section from, Section to)
        {
            for (int i = 0; i < PipeSides; i++)
                Quad(from.Point(i), from.Point(i + 1), to.Point(i + 1), to.Point(i), Copper);
            from = to;
        }

        void Elbow(ref Section ring, Vector3 corner, Vector3 incoming, Vector3 outgoing)
        {
            const float radius = 3.5f;
            var pivot = corner + (outgoing - incoming) * radius;
            Extend(ref ring, new Section(corner - incoming * radius, incoming));
            for (int i = 1; i <= 5; i++)
            {
                float a = i * Mathf.PI / 10;
                var position = pivot + radius * (incoming * Mathf.Sin(a) - outgoing * Mathf.Cos(a));
                var tangent = incoming * Mathf.Cos(a) + outgoing * Mathf.Sin(a);
                Extend(ref ring, new Section(position, tangent));
            }
        }

        // All plan coordinates below use the same scale as the design sheets.
        void Strip(float x, float z, float w, float d, int color, float y = .56f)
        {
            space = Space.Ground;
            Quad(new Vector3(x,y,z), new Vector3(x+w,y,z),
                new Vector3(x+w,y,z+d), new Vector3(x,y,z+d), color);
        }

        void Tree(float x, float z) => Stamp("Orchard", x, z, 5, 5, 0, alternate ? 1.06f : .96f);

        // A round sweep at each bend keeps the copper run closed on the curved ground.
        void Pipe(Vector2 a, Vector2 corner, Vector2 b)
        {
            space = Space.Ground;
            Vector3 P(Vector2 p) => new Vector3(p.x,2.7f,p.y);
            Vector3 from = P(a), mid = P(corner), to = P(b);
            ports.Add((from+mid)*.5f);
            ports.Add((mid+to)*.5f);
            void Joint(Vector3 start, Vector3 end)
            {
                float span = (end - start).magnitude;
                if (span < 13) return;
                var dir = (end-start) / span;
                var p = start + dir * 6;
                Tube(p, p+dir*1.38f, 2.10f, 0xA85B36, 10);
                Tube(p+dir*.26f, p+dir*.89f, 2.16f, 0xF7B866, 10);
                var support = (start+end)*.5f;
                Shade(support.x,support.z,Mathf.Abs(end.x-start.x)+2,Mathf.Abs(end.z-start.z)+2);
            }
            Joint(mid,from);
            Joint(mid,to);
            var ring = new Section(from,mid-from);
            Seal(ring);
            Elbow(ref ring,mid,(mid-from).normalized,(to-mid).normalized);
            Extend(ref ring,new Section(to,to-mid));
            Seal(ring);
        }

        void Hall(float x, float z, bool stack)
        {
            ports.Add(new Vector3(x+15,2.7f,z+12));
            Stamp("Workshop", x+15, z+12, 30, 24);
            if (stack) Stamp("Funnel", x+7, z+8, 0, 0, 0, alternate ? 1.06f : 1);
        }

        void Tank(float x, float z)
        {
            ports.Add(new Vector3(x+5.5f,2.7f,z+5.5f));
            Stamp("Cistern", x+5.5f, z+5.5f, 11, 11);
        }

        void Crate(float x, float z, bool gold) => Stamp("Cargo", x+5, z+3, 10, 6, gold ? 1 : 0);

        void Factory()
        {
            ports.Clear();
            if (lot == Lot.Centre)
            {
                Strip(40,1,12,98,Slate);
                Strip(46,1,1,98,0xEAC779,.77f);
                Hall(7,6,true); Hall(7,38,false); Hall(7,70,false);
                Hall(55,6,alternate); Hall(55,38,!alternate);
                Tank(55,69); Tank(69,69); Tank(55,83); Tank(69,83);
                Crate(84,70,false); Crate(84,79,true); Crate(84,88,false);
                Pipe(new(14,18),new(4,18),new(4,60));
                Pipe(new(4,60),new(4,82),new(14,82));
                Pipe(new(25,48),new(46,48),new(46,60));
                Pipe(new(46,60),new(46,75),new(61,75));
                Pipe(new(70,18),new(90,18),new(90,44));
                Pipe(new(90,44),new(90,56),new(77,56));
            }
            else if (lot == Lot.Edge)
            {
                Strip(15,42,69,9,Slate);
                Hall(18,14,true); Hall(51,17,false); Hall(18,54,alternate);
                Tank(54,54); Tank(68,54); Tank(54,68); Tank(68,68);
                Crate(21,82,false); Crate(34,82,true);
                Pipe(new(32,30),new(32,46),new(49,46));
                Pipe(new(62,30),new(62,46),new(49,46));
                Pipe(new(34,62),new(46,62),new(46,46));
                Pipe(new(52,46),new(52,60),new(59,60));
            }
            else
            {
                Strip(56,21,8,52,Slate);
                Hall(24,25,true); Hall(24,55,false);
                Tank(67,26); Tank(67,40);
                Crate(66,56,false); Crate(65,63,true);
                Pipe(new(43,36),new(60,36),new(60,54));
                Pipe(new(60,54),new(60,67),new(43,67));
                Pipe(new(72,33),new(72,46),new(60,46));
            }
        }

        // One stepped tower, several lower blocks, then a narrow street of shopfronts.
        void Block(float x, float z, bool tower = false)
        {
            if (tower) Stamp("Lantern", x+11.5f, z+11, 23, 22);
            else Stamp("Apartment", x+9.5f, z+8, 19, 16, 0, alternate ? .94f : 1);
        }

        int Cloth(int variant) => ((variant + (alternate ? 1 : 0)) % 3) switch
        {
            0 => 0xDB5943, 1 => 0x288C85, _ => 0xE8A03A
        };

        void Shop(float x, float z, int variant)
        {
            Stamp("Store", x+7.5f, z+5.4f, 15, 12, variant);
        }

        void Stall(float x, float z, int variant)
        {
            Stamp("Stall", x+4, z+3, 8, 6, variant);
        }

        void Market()
        {
            // The main and side streets are laid out together with their neighbours.
            if (lot == Lot.Centre)
            {
                Block(36,31,true); Block(5,6); Block(5,26);
                Block(37,6); Block(60,6);
                Shop(5,43,2); Shop(66,27,1); Shop(66,43,0);
                Shop(82,6,2); Shop(82,27,0); Shop(82,43,1);
                Shop(5,80,0); Shop(22,80,1); Shop(39,80,2); Shop(77,80,0);
                Stall(6,68,0); Stall(16,68,1); Stall(32,68,2);
                Stall(42,68,0); Stall(77,68,1); Stall(87,68,2);
                Tree(27,72); Tree(57,71); Tree(72,72); Tree(57,88); Tree(92,22);
            }
            else if (lot == Lot.Edge)
            {
                Block(42,26,true); Block(18,13); Block(18,32);
                Shop(66,19,1); Shop(66,36,0); Shop(20,64,2);
                Shop(20,79,0); Shop(65,69,1);
                Stall(46,14,0); Stall(57,15,1); Stall(52,69,0);
                Stall(52,78,1); Stall(65,61,2); Stall(74,61,0);
                Tree(38,70);
            }
            else
            {
                Block(43,24,true); Block(20,29);
                Shop(66,22,2); Shop(65,35,1);
                Shop(24,59,2); Shop(48,59,0);
                Stall(65,59,0); Stall(33,75,1);
                Tree(29,78);
            }
        }

        void House(float x, float z)
        {
            Stamp("Glasshouse", x+10, z+15.5f, 20, 31);
        }

        void Grow(int index, int crop)
        {
            Rect bed=Beds[(int)lot][index];
            float x=bed.x, z=bed.y, w=bed.width, d=bed.height;
            space = Space.Ground;
            Box(x+w/2,-.2f,z+d/2,w,1.3f,d,0x875734);
            int rows = Mathf.Max(2,Mathf.FloorToInt(d/5));
            int leaves=CropColor(crop,false), tops=CropColor(crop,true);
            float step = (d-1)/rows;
            for (int r=0; r<rows; r++)
            {
                float center = z+1+(r+.5f)*step;
                float rise = 2.8f + .3f * ((r + crop) % 3);
                Box(x+w/2,1,center,w-2,1.25f,step-1,leaves);
                for (int side=-1; side<=1; side+=2)
                {
                    var a=new Vector3(x+1,2.25f,center+side*(step-1)*.5f);
                    var b=new Vector3(x+1.5f,rise,center+side*.68f);
                    Quad(a,a+Vector3.right*(w-2),b+Vector3.right*(w-3),b,leaves);
                }
                Strip(x+1.5f,center-.7f,w-3,1.4f,tops,rise);
            }
        }

        void Barn(float x, float z)
        {
            Stamp("Shed", x+7, z+6, 14, 12);
        }

        void Bridge(float x, float z)
        {
            Site(x,z);
            Box(0,-.5f,0,7,2,11,0xAD6738);
            for (int i=-2; i<=2; i++) Box(0,1.4f,i*2,7.5f,.6f,1.8f,0xEDBB71);
        }

        void Farm()
        {
            if (lot == Lot.Centre)
            {
                Bridge(24,44);
                House(5,6); House(27,6); House(49,6); Barn(76,8);
                Tree(78,31); Tree(88,30); Tree(94,36);
            }
            else if (lot == Lot.Edge)
            {
                Bridge(35,50);
                House(19,13); House(42,13); Barn(66,23);
                Tree(73,41); Tree(69,16);
            }
            else
            {
                Bridge(38,63);
                House(22,27);
                Tree(56,70); Tree(66,21);
            }
        }

    }
}

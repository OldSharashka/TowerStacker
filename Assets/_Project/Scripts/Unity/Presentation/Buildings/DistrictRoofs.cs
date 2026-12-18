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
        readonly MeshRenderer[] districtRenderers = new MeshRenderer[Board.CellCount];
        readonly MaterialPropertyBlock landingBlock = new();
        static readonly int Landing = Shader.PropertyToID("_Landing");
        static readonly int HeightChange = Shader.PropertyToID("_HeightChange");
        static readonly int Accent = Shader.PropertyToID("_DistrictAccent");
        readonly Vector3[] chimneys = new Vector3[Board.CellCount];
        readonly Vector3[] secondStacks = new Vector3[Board.CellCount];
        internal Vector3 Chimney(int id, bool second = false) => second ? secondStacks[id] : chimneys[id];
        ulong moving;

        // Stone modules straddle lots and cube faces. The same cube-space falloff
        // moves their upper trim, the backing and the corresponding district deck.
        static readonly int DeckLower = Shader.PropertyToID("_DeckLower");
        static readonly int DeckUpper = Shader.PropertyToID("_DeckUpper");
        static readonly int QuayCount = Shader.PropertyToID("_QuayCount");
        static readonly int QuayLower = Shader.PropertyToID("_QuayLower");
        static readonly int QuayUpper = Shader.PropertyToID("_QuayUpper");
        readonly Vector4[] lower = new Vector4[Board.CellCount];
        readonly Vector4[] upper = new Vector4[Board.CellCount];
        static readonly int DeckCorners = Shader.PropertyToID("_DeckCorners");
        static readonly int QuayCorners = Shader.PropertyToID("_QuayCorners");
        readonly Vector4[] corners = new Vector4[Board.CellCount];
        int lastQuayCount;

        void DeckLimits(int id, float offset, out Vector4 lo, out Vector4 hi, out Vector4 corner)
        {
            Frame frame = Layout(id);
            int mask = 0;
            // An open seawall sticks out slightly past the mathematical cell.
            // At a joined edge both sides instead meet at zero displacement.
            Vector3 min = frame.origin - Vector3.one * .11f;
            Vector3 max = frame.origin + Vector3.one * .11f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 d = Rotate(Vector3.forward, side);
                Vector3 axis = frame.axisX*d.x + frame.axisZ*d.z;
                float reach = types[adjacent[id,side]] == 0 ? .72f : .5f;
                Vector3 end = frame.origin + axis*reach;
                min = Vector3.Min(min, end);
                max = Vector3.Max(max, end);

                // At a diagonal-only contact the masonry shares a corner post.
                int next = (side + 1) & 3;
                if (types[adjacent[id,side]] != 0 || types[adjacent[id,next]] != 0) continue;
                int diagonal = adjacent[adjacent[id,side], (opposite[id,side] + 3) & 3];
                if (types[diagonal] == 0) continue;
                Vector3 other = Rotate(Vector3.forward, next);
                Vector3 dir = axis + frame.axisX*other.x + frame.axisZ*other.z;
                // Pack the signs of the two varying cube components in XYZ order.
                float first = dir.x != 0 ? dir.x : dir.y;
                float last = dir.z != 0 ? dir.z : dir.y;
                mask |= 1 << ((first > 0 ? 1 : 0) + (last > 0 ? 2 : 0));
            }
            lo = new Vector4(min.x, min.y, min.z, offset);
            hi = new Vector4(max.x, max.y, max.z, DeckRise);
            corner = new Vector4(frame.origin.x, frame.origin.y, frame.origin.z, mask);
        }

        void ApplyQuays(int count)
        {
            if (count == 0 && lastQuayCount == 0) return;
            Material quay = QuayMaterials[0];
            if (count != 0)
            {
                quay.SetVectorArray(QuayLower, lower);
                quay.SetVectorArray(QuayUpper, upper);
                quay.SetVectorArray(QuayCorners, corners);
            }
            quay.SetInt(QuayCount, count);
            lastQuayCount = count;
        }

        private static readonly int Finale = Shader.PropertyToID("_Finale");
        internal void SetFinale(float elapsed) => material.SetFloat(Finale, elapsed);

        public void ApplyLanding(float[] lift, float[] light, float[] phase)
        {
            int count = 0;
            for (int i = 0; i < roofs.Length; i++)
            {
                ulong bit = 1UL << i;
                if (!districtRenderers[i]) continue;
                if (lift[i] == 0 && light[i] == 0 && phase[i] == 0)
                {
                    if ((moving & bit) != 0) districtRenderers[i].SetPropertyBlock(null);
                    moving &= ~bit;
                    continue;
                }
                Vector3 offset = PlanetBuildingSurface.CellDirection(i) * (radius * lift[i]);
                landingBlock.SetVector(Landing, new Vector4(offset.x, offset.y, offset.z, light[i]));
                // Seconds from release, independent of the source glow on this same cell.
                bool landing = phase[i] > 0 || lift[i] > 0;
                float lateLift = landing && types[i] == 1 ? PlacementLanding.Approach(phase[i] - .025f) : 0f;
                landingBlock.SetVector(Accent, new Vector4(landing ? radius : 0, phase[i], lateLift, types[i]));
                float offsetY = landing ? PlacementLanding.DeckOffset(phase[i], types[i]) : 0f;
                landingBlock.SetFloat(HeightChange, PlacementLanding.HeightChange(phase[i], offsetY));
                if (offsetY != 0)
                {
                    DeckLimits(i, offsetY, out lower[count], out upper[count], out corners[count]);
                    landingBlock.SetVector(DeckLower, lower[count]);
                    landingBlock.SetVector(DeckUpper, upper[count]);
                    landingBlock.SetVector(DeckCorners, corners[count]);
                    count++;
                }
                else landingBlock.SetVector(DeckLower, Vector4.zero);
                districtRenderers[i].SetPropertyBlock(landingBlock);
                moving |= bit;
            }
            ApplyQuays(count);
        }

        readonly int[] turns = new int[Board.CellCount];
        readonly int[,] adjacent = new int[Board.CellCount, 4];
        readonly int[,] opposite = new int[Board.CellCount, 4];
        readonly List<Vector3> points = new(16384);
        readonly List<Color32> colors = new(16384);
        readonly List<Vector4> uv = new(16384);
        readonly List<int> indices = new(32768);
        // UV2.xyz = rigid module up axis or crop travel, UV2.w = action in TowerDistrictRoof.
        enum ActionTag { Static, SecondHall, Shop, Stall, Tree, Crop, Glass, Pipe, Tower, Canvas, Fixture, Pennant }
        readonly List<Vector4> actions = new();
        static byte Phase(float t) => (byte)Mathf.RoundToInt(240 * Mathf.Clamp01(t));
        bool secondHall;
        bool growingRow;
        Vector2 rowStart, rowEnd;
        byte rowPhase;
        bool joinedRow;

        // All faces of a furrow share a clock, including tapered rows at a seam.
        void BeginRow(Vector2 start, Vector2 end, int row, int count, Vector2 bedCenter, bool joined = false)
        {
            growingRow = true;
            joinedRow = joined;
            rowStart = start;
            rowEnd = end;
            float bed = (bedCenter.x * .58f + bedCenter.y * .42f) / 100;
            rowPhase = Phase(.42f * bed + .58f * row / (count - 1));
        }
        bool insideKit;
        ulong seed;
        int cell, type, rotation;
        Vector3 origin, axisX, axisZ;
        // The layout and small colour variations use independent bits of the stable cell hash.
        bool secondPlan, alternate;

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

        // Only the layout builder sees the proposed cell. Never change types,
        // turns, landmark ownership, chimney anchors or the committed meshes.
        int proposedCell = -1, proposedType;
        int LayoutType(int id) => id == proposedCell ? proposedType : types[id];
        int LayoutTurn(int id) => id == proposedCell ? (int)(Style(id) & 3) : turns[id];

        Mesh previewMesh;
        MeshRenderer previewRenderer;
        Material previewMaterial;
        int cachedCell = -1, cachedType;

        internal bool PreviewDistrict(int id, int value)
        {
            if ((uint)id >= Board.CellCount || types[id] != 0 || value < 1 || value > 3)
            {
                HideDistrict();
                return false;
            }
            if (!previewRenderer)
            {
                var shader = Resources.Load<Shader>("TowerDistrictPreview");
                if (!shader || !shader.isSupported) return false;
                var go = new GameObject("District preview", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.layer = parent.gameObject.layer;
                previewMesh = new Mesh { name = "District preview" };
                previewMesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh = previewMesh;
                previewRenderer = go.GetComponent<MeshRenderer>();
                previewRenderer.enabled = false;
                previewRenderer.shadowCastingMode = ShadowCastingMode.Off;
                previewRenderer.receiveShadows = false;
                previewMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                previewRenderer.sharedMaterial = previewMaterial;
            }
            if (cachedCell != id || cachedType != value)
            {
                previewRenderer.enabled = false;
                cachedCell = -1;
                proposedCell = id;
                proposedType = value;
                try
                {
                    BuildGeometry(id);
                    WriteMesh(previewMesh);
                    // Match the raised street and pinned seams at release.
                    DeckLimits(id, PlacementLanding.DeckOffset(0, value), out var lo, out var hi, out var corners);
                    previewMaterial.SetVector(DeckLower, lo);
                    previewMaterial.SetVector(DeckUpper, hi);
                    previewMaterial.SetVector(DeckCorners, corners);
                    previewMaterial.SetFloat("_PlanetRadius", radius);
                    previewMaterial.SetVector("_Approach", PlanetBuildingSurface.CellDirection(id) * PlacementLanding.Approach(0));
                    cachedCell = id;
                    cachedType = value;
                }
                finally { proposedCell = -1; }
            }
            previewRenderer.enabled = true;
            return true;
        }

        internal void HideDistrict()
        {
            if (previewRenderer) previewRenderer.enabled = false;
        }

        void InvalidatePreview()
        {
            HideDistrict();
            cachedCell = -1;
        }

        public void Place(int id, int value)
        {
            InvalidatePreview();
            types[id] = value;
            turns[id] = (int)(Style(id) & 3);
            RefreshArea(id);
            if (value == 1) AddVents(id);
        }

        // One stationary batch for all factories. Only the shader advances the
        // puffs. A neighbouring lot can rebuild a roof without restarting its clock.
        readonly List<Vector3> vents = new(Board.CellCount * 16);
        readonly List<Vector4> ventData = new(Board.CellCount * 16);
        readonly List<int> ventTriangles = new(Board.CellCount * 24);
        Mesh steam;
        MeshRenderer steamRenderer;
        Material steamMaterial;

        void AddVents(int id)
        {
            if (!steam)
            {
                var shader = Resources.Load<Shader>("TowerLandingTrace");
                if (!shader) return;
                var go = new GameObject("Harbor steam", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.layer = parent.gameObject.layer;
                steam = new Mesh { name = "Harbor steam" };
                go.GetComponent<MeshFilter>().sharedMesh = steam;
                steamRenderer = go.GetComponent<MeshRenderer>();
                steamRenderer.shadowCastingMode = ShadowCastingMode.Off;
                steamRenderer.receiveShadows = false;
                steamMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                steamRenderer.sharedMaterial = steamMaterial;
            }
            float phase = (Style(id) >> 16) / 65536f;
            for (int j = 0; j < 2; j++)
            {
                Vector3 lip = Chimney(id, j == 1);
                if (lip == Vector3.zero) continue;
                AddPlume(lip, Time.time + 1.3f + phase * 2.4f + j * 2.55f);
            }
            steam.SetVertices(vents);
            steam.SetUVs(0, ventData);
            steam.SetTriangles(ventTriangles, 0);
            var bounds = steam.bounds;
            bounds.Expand(.62f * radius);
            steam.bounds = bounds;
            steamRenderer.enabled = vents.Count > 0;
        }

        void AddPlume(Vector3 lip, float start)
        {
            for (int puff = 0; puff < 2; puff++)
            {
                int k = vents.Count;
                for (int i = 0; i < 4; i++)
                {
                    vents.Add(lip * radius);
                    // Negative w selects ambient steam. z holds the first emission time.
                    ventData.Add(new Vector4((i & 1) * 2 - 1, (i & 2) - 1,
                        start + puff * .42f, -radius));
                }
                ventTriangles.Add(k); ventTriangles.Add(k+1); ventTriangles.Add(k+2);
                ventTriangles.Add(k+2); ventTriangles.Add(k+1); ventTriangles.Add(k+3);
            }
        }

        uint Style(int id)
        {
            unchecked
            {
                uint h = (uint)LayoutType(id) * 0x85ebca6bu ^ (uint)seed ^ (uint)(seed >> 32) ^ (uint)(id + 1) * 0x9e3779b9u;
                h = (h ^ (h >> 16)) * 0x7feb352du;
                h = (h ^ (h >> 15)) * 0x846ca68bu;
                return h ^ (h >> 16);
            }
        }

        static bool SecondPlan(uint style) => (style & 8) != 0;

        public void AddOutlineTargets(HashSet<int> sources, List<BuildingScoreOutlineFeature.Target> targets)
        {
            foreach (int id in sources)
                if (roofs[id]) targets.Add(new BuildingScoreOutlineFeature.Target(roofs[id], Vector4.one));
        }

        public void Clear(ulong nextSeed)
        {
            InvalidatePreview();
            vents.Clear();
            ventData.Clear();
            ventTriangles.Clear();
            if (steam) steam.Clear();
            if (steamRenderer) steamRenderer.enabled = false;
            seed = nextSeed;
            moving = 0;
            ApplyQuays(0);
            System.Array.Clear(features,0,features.Length);
            System.Array.Clear(types, 0, types.Length);
            System.Array.Clear(chimneys, 0, chimneys.Length);
            System.Array.Clear(secondStacks, 0, secondStacks.Length);
            for (int i = 0; i < roofs.Length; i++)
            {
                if (!roofs[i]) continue;
                roofs[i].gameObject.SetActive(false);
                Object.Destroy(roofs[i].sharedMesh);
                Object.Destroy(roofs[i].gameObject);
                roofs[i] = null;
                districtRenderers[i] = null;
            }
        }

        public void Dispose()
        {
            if (previewRenderer) Object.Destroy(previewRenderer.gameObject);
            if (previewMesh) Object.Destroy(previewMesh);
            if (previewMaterial) Object.Destroy(previewMaterial);
            if (steamRenderer) Object.Destroy(steamRenderer.gameObject);
            if (steam) Object.Destroy(steam);
            if (steamMaterial) Object.Destroy(steamMaterial);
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

        void BuildGeometry(int id)
        {
            cell = id; type = LayoutType(id); rotation = LayoutTurn(id);
            uint style = Style(id);
            alternate = (style & 4) != 0;
            secondPlan = SecondPlan(style);
            actions.Clear();
            points.Clear(); colors.Clear(); uv.Clear(); indices.Clear();
            var frame = Layout(id);
            origin = frame.origin; axisX = frame.axisX; axisZ = frame.axisZ;
            normal = frame.normal; east = frame.east; north = frame.north; lot = frame.lot;
            space = Space.Edge;
            Box(0, -.071f, 0, 1, .071f, 1, 0x99A2A2);
            Box(0, 0, 0, 1, (Floor - Deck) / Rise, 1,
                type == 1 ? 0x798D9C : type == 2 ? 0x7DA876 : 0xD7B18C);
            if (proposedCell < 0) chimneys[id] = secondStacks[id] = Vector3.zero;
            insideKit = true;
            if (type == 1) Factory();
            else if (type == 2) Farm();
            else Market();
            DistrictLamps();
            insideKit = false;
            JoinDistrict(frame);
        }

        void Rebuild(int id)
        {
            BuildGeometry(id);
            CommitShade();
            if (!roofs[id])
            {
                var go = new GameObject("District " + id, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.layer = parent.gameObject.layer;
                var renderer = go.GetComponent<MeshRenderer>();
                districtRenderers[id] = renderer;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                roofs[id] = go.GetComponent<MeshFilter>();
                roofs[id].sharedMesh = new Mesh { name = "District roof " + id };
            }
            WriteMesh(roofs[id].sharedMesh);
        }

        void WriteMesh(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(2, actions);
            mesh.SetTriangles(indices, 0);
            // Allow for the vertex shader's maximum outward travel during a drop.
            Bounds bounds = mesh.bounds;
            bounds.Expand(.34f * radius);
            mesh.bounds = bounds;
        }

        // The plan uses 100 drawing units across the centre lot. Only ground features
        // follow the sphere. A whole house or tank shares one orthonormal frame.
        enum Space { Edge, Ground, Building }
        enum Lot { Centre, Edge, Corner }
        Space space;
        Lot lot;
        Vector3 normal, east, north, up, right, forward;
        const float Floor = Deck + .008f;
        internal const float DeckRise = Floor - 1;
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

        void Vertex(Vector3 p, Color32 tint, float surface, ActionTag role = ActionTag.Static)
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
            // The kit's stall canopy is a separate strip above the posts. Store its
            // travel back to the ridge in UV0; leave the frame and counter rigid.
            if (role == ActionTag.Stall && p.y > 4.9f && Mathf.Abs(p.z) > .30f)
            {
                role = ActionTag.Canvas;
                Vector3 fold = up * ((7.55f - p.y) * Level) - forward * (p.z * Foot);
                uv.Add(new Vector4(fold.x, fold.y, surface, fold.z));
            }
            else if (space == Space.Building)
                uv.Add(new Vector4(p.x, p.z, surface, p.y));
            else
            {
                float scale = 150f / Vector3.Dot(position, normal);
                float x = scale * Vector3.Dot(position, east);
                float z = scale * Vector3.Dot(position, north);
                uv.Add(new Vector4((x + OffsetX + 50) / Size, (z + OffsetZ + 50) / AtlasHeight,
                    surface, space == Space.Ground ? p.y : (p.y * Rise + Deck - Floor) / Level));
            }
            points.Add(position * radius);
            Vector3 axis = space == Space.Building ? up : Vector3.zero;
            if (growingRow)
            {
                role = ActionTag.Crop;
                // Pin the outermost part of merged beds at the common boundary.
                Vector3 radial = position.normalized;
                Vector3 q = radial / Mathf.Max(Mathf.Abs(radial.x), Mathf.Abs(radial.y), Mathf.Abs(radial.z));
                Vector3 local = q - origin;
                float edge = Mathf.Max(Mathf.Abs(Vector3.Dot(local, axisX)), Mathf.Abs(Vector3.Dot(local, axisZ)));
                float weight = Mathf.InverseLerp(2f / 9, .18f, edge);
                // Store the travel from a narrow shoot beneath the soil to the
                // mature leaf. Leave roots in the soil and pin the common lip.
                Vector2 plan = new(p.x, p.z);
                Vector2 line = rowEnd - rowStart;
                float t = Vector2.Dot(plan - rowStart, line) / Mathf.Max(.001f, line.sqrMagnitude);
                Vector2 shoot = Vector2.Lerp(plan, rowStart + t * line, .72f);
                Vector3 buried = Direction(shoot.x, shoot.y) * (Floor + .67f * Level);
                axis = (position - buried) * (joinedRow ? weight : 1f);
                tint.a = rowPhase;
            }
            else if (surface == 7 && insideKit && space == Space.Ground)
            {
                role = ActionTag.Pipe;
                tint.a = Phase((p.z * .72f + p.x * .28f) / 100);
            }
            // Copper collar lamps use the same ground motion as the tube.
            if (surface == 4) tint.a = jointOrder;
            colors.Add(tint);
            actions.Add(new Vector4(axis.x, axis.y, axis.z, (int)role));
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
                0xF7B866 when insideKit => 4,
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
        byte jointOrder;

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
                jointOrder = Phase(Mathf.Repeat(p.x*.135f + p.z*.057f + .29f, 1));
                Tube(p+dir*.26f, p+dir*.89f, 2.16f, 0xF7B866, 10);
                if (proposedCell < 0) Pool(p.x, p.z, 7, jointOrder, 0);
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
            secondHall = lot == Lot.Corner || (lot == Lot.Edge && !secondPlan && alternate) ? z > 40 : x > 40;
            Stamp("Workshop", x+15, z+12, 30, 24);
            if (stack) Stamp("Funnel", x+7, z+8, 0, 0, 0, alternate ? 1.06f : 1);
        }

        void Tank(float x, float z)
        {
            ports.Add(new Vector3(x+5.5f,2.7f,z+5.5f));
            Stamp("Cistern", x+5.5f, z+5.5f, 11, 11);
        }

        void Crate(float x, float z, bool gold) => Stamp("Cargo", x+5, z+3, 10, 6, gold ? 1 : 0);

        // Short headers run from tank centre to tank centre. Their end rings
        // are hidden inside the equipment and never double as public ports.
        void Header(float x, float z, bool across)
        {
            space = Space.Ground;
            var from = new Vector3(x+5.5f, 3.4f, z+5.5f);
            var axis = across ? Vector3.right : Vector3.forward;
            var ring = new Section(from, axis);
            Extend(ref ring, new Section(from + axis*14, axis));
        }

        void TankPair(float x, float z)
        {
            Tank(x, z);
            Tank(x + 14, z);
            Header(x,z,true);
        }

        void Factory()
        {
            // Processing keeps the long barrel roofs. Storage exchanges a bay for
            // tanks by the loading lane. Both plans retain at least two workshops.
            ports.Clear();
            bool storage = secondPlan;
            if (lot == Lot.Centre)
            {
                Strip(40,1,12,98,Slate);
                Strip(46,1,1,98,0xEAC779,.77f);
                Hall(7,6,true); Hall(7,38,false);
                Hall(55,6,storage || alternate);
                if (storage)
                {
                    TankPair(9,69); TankPair(9,83); Header(23,69,false);
                    TankPair(56,37); TankPair(56,51); Header(56,37,false);
                    Crate(84,70,false); Crate(84,79,true); Crate(84,88,false);
                }
                else
                {
                    Hall(7,70,false); Hall(55,38,!alternate);
                }
                Pipe(new(70,18),new(90,18),new(90,44));
                Pipe(new(90,44),new(90,56),new(76,56));
                TankPair(55,69);
                if (storage)
                {
                    TankPair(55,83);
                    Header(69,69,false);
                }
                else
                {
                    Crate(56,85,true); Crate(69,85,false); Crate(84,70,false);
                }
                Pipe(new(14,18),new(4,18),new(4,60));
                Pipe(new(4,60),new(4,75),new(14,75));
                Pipe(new(25,48),new(46,48),new(46,60));
                Pipe(new(46,60),new(46,75),new(61,75));
            }
            else if (lot == Lot.Edge)
            {
                Strip(15,42,69,9,Slate);
                Hall(18,14,true); Hall(51,17,storage || !alternate);
                if (storage)
                {
                    TankPair(19,54); TankPair(19,68);
                    TankPair(54,68);
                    Header(19,54,false); Header(68,54,false);
                }
                else
                {
                    Hall(18,54,alternate);
                    Crate(54,69,false); Crate(67,69,true);
                }
                TankPair(54,54);
                Crate(21,82,false); Crate(34,82,true);
                Pipe(new(32,30),new(32,46),new(49,46));
                Pipe(new(62,30),new(62,46),new(49,46));
                Pipe(new(37,60),new(46,60),new(46,46));
                Pipe(new(52,46),new(52,60),new(59,60));
            }
            else
            {
                Strip(56,21,8,52,Slate);
                Hall(24,25,true); Hall(24,55,true);
                Tank(67,26);
                if (storage)
                {
                    Tank(67,40); Tank(66,54);
                    Pipe(new(72,32),new(72,59),new(60,59));
                }
                else
                {
                    Crate(67,43,false); Crate(66,52,true); Crate(65,61,false);
                    Pipe(new(72,32),new(72,39),new(60,39));
                }
                Pipe(new(43,36),new(60,36),new(60,54));
                Pipe(new(60,54),new(60,67),new(43,67));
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
            Lamp(x+1.5f, z+6.5f, 3.75f, Phase(Mathf.Repeat(.092f*x+.157f*z,1)), true);
        }

        void StallPair(float x, float z, int variant)
        {
            Stall(x, z, variant);
            Stall(x + 10, z, variant + 1);
        }

        void Market()
        {
            // A continuous residential roofline or two rows of market awnings.
            // Keep the shared street mouths and a clear route to the tower.
            bool bazaar = secondPlan;
            if (lot == Lot.Centre)
            {
                Block(36,31,true); Block(5,6); Block(5,26);
                Shop(5,43,2); Shop(82,6,2);
                if (bazaar)
                {
                    Shop(37,6,0); Shop(54,6,1);
                    StallPair(38,20,1); StallPair(59,20,0);
                    Shop(66,28,1); Shop(66,43,0);
                    Shop(82,28,0); Shop(82,43,1);
                    Shop(5,80,0); Shop(22,80,1); Shop(39,80,2); Shop(77,80,0);
                    StallPair(6,68,0); StallPair(32,68,2); StallPair(77,68,1);
                    Tree(27,72); Tree(57,71); Tree(57,88);
                }
                else
                {
                    Block(37,6); Block(60,6);
                    Block(64,26); Shop(83,27,0);
                    Shop(66,43,0); Shop(82,43,1);
                    Block(5,77); Block(28,77); Block(74,77);
                    StallPair(32,68,2);
                    Tree(10,70); Tree(21,70); Tree(55,85); Tree(85,70);
                }
                Tree(72,72); Tree(92,22);
            }
            else if (lot == Lot.Edge)
            {
                Block(42,26,true); Block(18,13);
                Shop(66,19,1); Shop(66,36,0);
                if (bazaar)
                {
                    Shop(20,32,2); StallPair(19,45,0);
                    Shop(20,64,2); Shop(20,79,0); Shop(65,69,1);
                    StallPair(46,14,0); StallPair(62,61,2);
                    Stall(52,69,0); Stall(52,78,1);
                    Tree(38,70);
                }
                else
                {
                    Block(18,32); Block(20,66); Block(59,64);
                    StallPair(46,14,0);
                    Tree(25,87); Tree(35,85); Tree(53,73);
                }
            }
            else
            {
                Block(43,24,true); Block(20,29);
                Shop(66,22,2); Shop(65,35,1);
                if (bazaar)
                {
                    Shop(24,59,2); Shop(48,59,0);
                    Stall(65,59,0); StallPair(24,74,1); Stall(49,72,0);
                }
                else
                {
                    Block(23,58); Block(48,58);
                    Stall(67,58,0); Stall(33,76,1);
                }
                Tree(28,81);
            }
        }

        void House(float x, float z)
        {
            Stamp("Glasshouse", x+10, z+15.5f, 20, 31);
        }

        void Grow(int index, int crop)
        {
            Grow(Plot(lot,index,secondPlan), crop);
        }

        void Grow(Rect bed, int crop)
        {
            float x=bed.x, z=bed.y, w=bed.width, d=bed.height;
            space = Space.Ground;
            Box(x+w/2,-.2f,z+d/2,w,1.3f,d,0x875734);
            int rows = Mathf.Max(2,Mathf.FloorToInt(d/5));
            int leaves=CropColor(crop,false), tops=CropColor(crop,true);
            float step = (d-1)/rows;
            for (int r=0; r<rows; r++)
            {
                float center = z+1+(r+.5f)*step;
                BeginRow(new Vector2(x,center), new Vector2(x+w,center), r, rows, bed.center);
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
            growingRow = false;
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

        void OrchardRow(float x, float z)
        {
            Tree(x,z); Tree(x+9,z); Tree(x+18,z);
        }

        void Farm()
        {
            // Extra plots are inside the nursery footprint. Only the outer beds
            // in DistrictConnections participate in cross-boundary irrigation.
            bool orchard = secondPlan;
            if (lot == Lot.Centre)
            {
                Bridge(24,44);
                House(5,6); Barn(76,8);
                if (orchard)
                {
                    for (int z=11; z<=31; z+=10)
                    {
                        Tree(32,z); Tree(41,z);
                    }
                    Grow(new Rect(55,6,16,30),1);
                }
                else
                {
                    House(27,6); House(49,6);
                }
                Tree(78,31); Tree(88,30); Tree(94,36);
            }
            else if (lot == Lot.Edge)
            {
                Bridge(35,50);
                House(19,13); Barn(66,23);
                if (orchard)
                {
                    Tree(46,19); Tree(56,19); Tree(46,28); Tree(56,28);
                    Grow(new Rect(42,33,19,11),1);
                }
                else House(42,13);
                Tree(73,41); Tree(69,16);
            }
            else
            {
                Bridge(38,63);
                House(22,27);
                if (orchard)
                {
                    OrchardRow(53,25);
                }
                else Tree(66,21);
                Tree(56,70);
            }
        }

    }
}

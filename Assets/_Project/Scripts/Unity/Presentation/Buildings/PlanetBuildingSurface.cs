using System;
using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower.Unity.View
{
    internal sealed class PlanetBuildingSurface
    {
        private const int Side = 9;
        private const int GroupSize = 3;
        private const float Story = .181818f;
        private const float Base = .92409f;
        private readonly Transform parent;
        private readonly PlanetBuildingProfile profile;
        private readonly float radius;
        private readonly int[,,] cells = new int[Board.FaceCount, Side + 2, Side + 2];
        private readonly int[,,,] signatures = new int[Board.FaceCount, Side + 1, Side + 1, 2];
        private readonly GameObject[,,,] rendered = new GameObject[Board.FaceCount, Side + 1, Side + 1, 2];
        private readonly float[,,] coastBirth = new float[Board.FaceCount, Side + 1, Side + 1];
        private readonly Template[] templates = new Template[256];
        private readonly Dictionary<Vector3Int, List<Vector3Int>> seams = new();
        private static readonly Vector2Int[] ModuleCorners =
        {
            Vector2Int.zero, Vector2Int.up, Vector2Int.one, Vector2Int.right
        };

        private readonly HashSet<int> scoreSources = new HashSet<int>();
        private readonly HashSet<Vector3Int> scoreModules = new HashSet<Vector3Int>();
        private readonly List<BuildingScoreOutlineFeature.Target> outlined = new List<BuildingScoreOutlineFeature.Target>();
        private readonly Mesh[] scoreHalos = new Mesh[Board.CellCount];
        private readonly List<Mesh> visibleScoreHalos = new List<Mesh>();
        private readonly int[] outlineOwners = new int[4];

        public IReadOnlyList<BuildingScoreOutlineFeature.Target> ScoreOutlineTargets => outlined;
        public IReadOnlyList<Mesh> ScoreHalos => visibleScoreHalos;
        private readonly DistrictRoofs districts;

        private Mesh seamMesh;
        private GameObject seamObject;
        private readonly List<Vector3> seamVertices = new();
        private readonly List<int> seamTriangles = new();

        public PlanetBuildingSurface(Transform parent, PlanetBuildingProfile profile, float radius, bool useDistrictRoofs)
        {
            this.parent = parent;
            this.profile = profile;
            this.radius = radius;
            CacheTemplates();
            var roofShader = useDistrictRoofs ? Resources.Load<Shader>("TowerDistrictRoof") : null;
            if (roofShader && roofShader.isSupported)
            {
                districts = new DistrictRoofs(parent,radius,roofShader);
            }
            for (int f = 0; f < Board.FaceCount; f++)
            for (int x = 0; x <= Side + 1; x++)
            for (int z = 0; z <= Side + 1; z++)
            {
                if (x >= 1 && x <= Side && z >= 1 && z <= Side) continue;
                var key = Vector3Int.RoundToInt(CubePoint(f, (2*x-10)/10f, (2*z-10)/10f) * 10);
                if (!seams.TryGetValue(key, out var entries))
                    seams.Add(key, entries = new List<Vector3Int>(3));
                entries.Add(new Vector3Int(f,x,z));
            }
        }

        internal int OccupiedMask(int face)
        {
            int mask = 0;
            for (int i = 0; i < Board.CellsPerFace; i++)
                if (cells[face, 2 + (i%3)*GroupSize, 2 + (i/3)*GroupSize] != 0) mask |= 1 << i;
            return mask;
        }

        internal bool PreviewDistrict(int cell, int type) => districts?.PreviewDistrict(cell, type) ?? false;
        internal void HideDistrict() => districts?.HideDistrict();

        internal Vector3 Chimney(int id, bool second = false) => districts?.Chimney(id, second) ?? Vector3.zero;
        internal void SetFinale(float elapsed) => districts?.SetFinale(elapsed);
        internal void ApplyLanding(float[] lift, float[] light, float[] phase) =>
            districts?.ApplyLanding(lift, light, phase);

        public void Place(int cellId, int type, float contactDelay = 0f)
        {
            ClearScoreSources();
            int f = (int)Board.FaceOf(cellId);
            int x0 = Board.ColOf(cellId) * GroupSize + 1;
            int z0 = Board.RowOf(cellId) * GroupSize + 1;
            for (int x = x0; x < x0 + GroupSize; x++)
            for (int z = z0; z < z0 + GroupSize; z++)
                cells[f,x,z] = type;

            int dirty = 1 << f;
            foreach (var entries in seams.Values)
            {
                bool joined = entries.Count > 1;
                foreach (var p in entries)
                    joined &= InteriorType(p) > 0;
                foreach (var p in entries)
                {
                    int next = joined ? InteriorType(p) : 0;
                    if (cells[p.x,p.y,p.z] == next) continue;
                    cells[p.x,p.y,p.z] = next;
                    dirty |= 1 << p.x;
                }
            }

            for (int face = 0; face < Board.FaceCount; face++)
                if ((dirty & (1 << face)) != 0)
                    RebuildFace(face, Time.time + contactDelay);
            RebuildCoast();
            UpdateSeamMesh();
            districts?.Place(cellId,type);
        }

        public void Clear(ulong seed = 0)
        {
            districts?.Clear(seed);
            ClearScoreSources();
            coast.Clear();
            Array.Clear(cells,0,cells.Length);
            Array.Clear(signatures,0,signatures.Length);
            for (int f = 0; f < Board.FaceCount; f++)
            for (int x = 0; x <= Side; x++)
            for (int z = 0; z <= Side; z++)
            for (int y = 0; y < 2; y++)
            {
                Release(rendered[f,x,z,y]);
                rendered[f,x,z,y] = null;
            }
            if (seamObject) seamObject.SetActive(false);
        }

        public void Dispose()
        {
            Clear();
            districts?.Dispose();
            if (seamMesh) UnityEngine.Object.Destroy(seamMesh);
            foreach (Mesh halo in scoreHalos)
                if (halo) UnityEngine.Object.Destroy(halo);
        }

        public void ShowScoreSources(int target, IReadOnlyList<ScoreContribution> contributions)
        {
            ClearScoreSources();
            PlacementScoreGlow.CollectSources(target, contributions, scoreSources);
            scoreModules.Clear();
            foreach (int cell in scoreSources)
            {
                if (!scoreHalos[cell]) scoreHalos[cell] = BuildScoreHalo(cell);
                visibleScoreHalos.Add(scoreHalos[cell]);
                int face = (int)Board.FaceOf(cell);
                int left = Board.ColOf(cell) * GroupSize;
                int top = Board.RowOf(cell) * GroupSize;
                // Nearby parts of joined buildings also write their coverage to the mask.
                for (int x = Mathf.Max(0, left - 1); x <= Mathf.Min(Side, left + GroupSize + 1); x++)
                for (int z = Mathf.Max(0, top - 1); z <= Mathf.Min(Side, top + GroupSize + 1); z++)
                    scoreModules.Add(new Vector3Int(face, x, z));
            }

            districts?.AddOutlineTargets(scoreSources,outlined);
            foreach (Vector3Int module in scoreModules)
                ApplyScoreOutline(module.x, module.y, module.z);
        }

        public void ClearScoreSources()
        {
            outlined.Clear();
            visibleScoreHalos.Clear();
        }

        private Mesh BuildScoreHalo(int cell)
        {
            const int perimeterSegments = 80;
            const int heightSegments = 10;
            const int stride = perimeterSegments + 1;
            const float halfCell = 1f / Board.CellsPerRow;
            // Sit just above the paving, then wrap down the exposed sides.
            const float lip = 1.121f;
            float centerX = (Board.ColOf(cell) - 1) * 2f * halfCell;
            float centerZ = (Board.RowOf(cell) - 1) * 2f * halfCell;
            int face = (int)Board.FaceOf(cell);
            var vertices = new Vector3[stride * (heightSegments + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[perimeterSegments * heightSegments * 6];

            for (int row = 0; row <= heightSegments; row++)
            for (int column = 0; column <= perimeterSegments; column++)
            {
                float rise = row / (float)heightSegments;
                float around = column / (float)perimeterSegments;
                float angle = around * 2 * Mathf.PI;
                var circle = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 square = circle / Mathf.Max(Mathf.Abs(circle.x), Mathf.Abs(circle.y));
                float reach = Mathf.Lerp(.77f, .998f, rise / .7f);
                float height = Mathf.Lerp(lip, 1.022f, (rise - .7f) / .3f);
                Vector2 offset = Vector2.Lerp(square, circle, .12f) * (halfCell * reach);
                Vector3 direction = CubePoint(face, centerX + offset.x, centerZ + offset.y).normalized;
                int index = row * stride + column;
                vertices[index] = direction * (radius * height);
                uv[index] = new Vector2(around, rise);

                if (row == heightSegments || column == perimeterSegments) continue;
                int triangle = (row * perimeterSegments + column) * 6;
                triangles[triangle] = index;
                triangles[triangle + 1] = index + 1;
                triangles[triangle + 2] = index + stride;
                triangles[triangle + 3] = index + 1;
                triangles[triangle + 4] = index + stride + 1;
                triangles[triangle + 5] = index + stride;
            }

            return new Mesh { name = "Building Score Halo", vertices = vertices, uv = uv, triangles = triangles };
        }

        private void ApplyScoreOutline(int face, int x, int z)
        {
            for (int i = 0; i < ModuleCorners.Length; i++)
            {
                Vector2Int corner = ModuleCorners[i];
                int fineX = x + corner.x;
                int fineZ = z + corner.y;
                outlineOwners[i] = cells[face, fineX, fineZ] > 0
                    ? Board.CellId((FaceId)face, (Mathf.Clamp(fineZ, 1, Side) - 1) / GroupSize,
                        (Mathf.Clamp(fineX, 1, Side) - 1) / GroupSize)
                    : -1;
            }

            Vector4 selection = Vector4.zero;
            for (int i = 0; i < outlineOwners.Length; i++)
            {
                int owner = outlineOwners[i];
                if (owner < 0) owner = FindNearestOwner(i);
                if (scoreSources.Contains(owner)) selection[i] = 1f;
            }

            for (int story = 0; story < 2; story++)
            {
                GameObject module = rendered[face, x, z, story];
                if (module)
                    outlined.Add(new BuildingScoreOutlineFeature.Target(module.GetComponent<MeshFilter>(), selection));
            }
        }

        // Eaves can extend into an unoccupied quadrant. Use the closest occupied owner for that geometry.
        private int FindNearestOwner(int corner)
        {
            int clockwise = outlineOwners[(corner + 1) % 4];
            if (clockwise >= 0) return clockwise;
            int counterclockwise = outlineOwners[(corner + 3) % 4];
            return counterclockwise >= 0 ? counterclockwise : outlineOwners[(corner + 2) % 4];
        }

        private int InteriorType(Vector3Int p) =>
            cells[p.x,Mathf.Clamp(p.y,1,Side),Mathf.Clamp(p.z,1,Side)];

        private void CacheTemplates()
        {
            var prefabs = new Dictionary<string, (GameObject prefab, MeshFilter geometry)>();
            foreach (var prefab in profile.ModulePrefabs)
            {
                // Match Planet's prefab contract. Window lights also have a MeshFilter.
                MeshFilter geometry = null;
                foreach (Transform child in prefab.transform)
                {
                    if (!child.CompareTag("CanBeModified")) continue;
                    geometry = child.GetComponent<MeshFilter>();
                    break;
                }

                if (!geometry || !geometry.sharedMesh)
                {
                    Debug.LogError($"Building module {prefab.name} is missing its CanBeModified mesh.", prefab);
                    continue;
                }

                prefabs.Add(prefab.name, (prefab, geometry));
            }
            foreach (var line in profile.ModuleMap.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var entry = line.Trim().Split(',');
                int pattern = Convert.ToInt32(entry[0],2);
                if (!prefabs.TryGetValue(entry[1],out var module)) continue;
                var (prefab, filter) = module;
                bool mirrored = bool.Parse(entry[3]);
                var source = filter.sharedMesh;
                var scale = prefab.transform.localScale;
                if (mirrored) scale.x *= -1;
                var rotation = Quaternion.Euler(0,int.Parse(entry[2]) + (mirrored ? 180 : 0),0);
                var orient = Matrix4x4.TRS(Vector3.zero,rotation,scale);
                var affine = orient * prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var normalMatrix = affine.inverse.transpose;
                var points = source.vertices;
                var normals = source.normals;
                var uv = source.uv;
                var tangents = source.tangents;
                var result = new BuildingVertex[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 p = affine.MultiplyVector(points[i]) * .2f + Vector3.one * .5f;
                    // Snap the imported foundation's tiny seam overshoots
                    // before each face applies its own projection.
                    if (pattern < 16)
                    {
                        if (p.x > -.006f && p.x < 1.006f) p.x = Mathf.Clamp01(p.x);
                        if (p.z > -.006f && p.z < 1.006f) p.z = Mathf.Clamp01(p.z);
                    }
                    Vector3 n = normalMatrix.MultiplyVector(normals[i]).normalized;
                    var tangent = tangents.Length == points.Length ? tangents[i] : new Vector4(1,0,0,1);
                    Vector3 t = affine.MultiplyVector(tangent).normalized;
                    result[i] = new BuildingVertex(p,n,new Vector4(t.x,t.y,t.z,tangent.w*(mirrored?-1:1)),uv[i]);
                }
                var triangles = source.triangles;
                if (mirrored)
                    for (int i = 0; i < triangles.Length; i += 3)
                        (triangles[i+1],triangles[i+2]) = (triangles[i+2],triangles[i+1]);
                var lights = new List<Vector3>();
                foreach (Transform child in prefab.transform)
                    if (child.tag == "CannotBeModified_Light")
                        lights.Add(orient.MultiplyPoint3x4(child.localPosition)*.2f + Vector3.one*.5f);
                var template = new Template(result,triangles,lights.ToArray());
                templates[pattern] = template;
            }
            float crossing = templates[3]?.WallCrossing() ?? .322f;
            for (int bits=1; bits<15; bits++) templates[bits]?.FitWaterline(bits,crossing);
        }

        private void RebuildFace(int f, float contactTime)
        {
            for (int x = 0; x <= Side; x++)
            for (int z = 0; z <= Side; z++)
            {
                int a = cells[f,x,z], b = cells[f,x,z+1], c = cells[f,x+1,z+1], d = cells[f,x+1,z];
                int signature = a | b << 2 | c << 4 | d << 6;
                int bits = (a > 0 ? 8 : 0) | (b > 0 ? 4 : 0) | (c > 0 ? 2 : 0) | (d > 0 ? 1 : 0);
                for (int y = 0; y < (districts == null ? 2 : 1); y++)
                {
                    if (signatures[f,x,z,y] == signature) continue;
                    if (y == 0) coastBirth[f,x,z] = contactTime;
                    signatures[f,x,z,y] = signature;
                    Release(rendered[f,x,z,y]);
                    var template = templates[y == 0 ? bits : bits << 4];
                    rendered[f,x,z,y] = template == null ? null :
                        BuildModule(f,x,z,y,template,new[] { a,b,c,d });
                }
            }
        }

        private struct CoastEdge
        {
            public Vector3 a, b, outward;
            public Vector3Int ka, kb;
            public float birth;
            public int mask;
            public bool drop;
        }
        private readonly List<CoastEdge> coast = new();
        private readonly Dictionary<Vector3Int,Vector3> normals = new();
        private readonly HashSet<Vector3Int> diagonalCorners = new();

        // Cube coordinates give both faces the same key, including reversed
        // axes. Snap before projection to avoid even sub-pixel cracks.
        private static Vector3Int CoastKey(Vector3 p) => Vector3Int.RoundToInt(p*10000f);

        private void AddCoast(Vector3 p, Vector3 q, float birth, int mask, Vector3 sea, bool drop)
        {
            Vector3Int ka = CoastKey(p), kb = CoastKey(q);
            Vector3 a = ((Vector3)ka).normalized, b = ((Vector3)kb).normalized;
            Vector3 outward = Vector3.Cross(a,b).normalized;
            if (Vector3.Dot(outward,sea) < 0) outward = -outward;
            normals.TryGetValue(ka,out var na);
            normals.TryGetValue(kb,out var nb);
            normals[ka] = na + outward;
            normals[kb] = nb + outward;
            coast.Add(new CoastEdge { a=a,b=b,ka=ka,kb=kb,outward=outward,birth=birth,mask=mask,drop=drop });
        }

        private readonly Dictionary<Vector3Int,Vector3> offsets = new();
        private readonly Dictionary<Vector3Int,Vector3> backingOffsets = new();

        private void JoinCoast()
        {
            // The two bisectors meet on the inside of a bend. Restrict the
            // depth at BOTH ends before that intersection, including in short
            // modules next to a cube corner. The liner faces the other way.
            backingOffsets.Clear();
            foreach (var edge in coast)
            {
                Vector3 tangent = (edge.b-edge.a).normalized;
                Vector3 Miter(Vector3Int key)
                {
                    Vector3 n = normals[key].normalized;
                    return n/Mathf.Max(.001f,Vector3.Dot(n,edge.outward));
                }
                Vector3 left = Miter(edge.ka), right = Miter(edge.kb);
                float converge = Vector3.Dot(left-right,tangent);
                float span = .80f*Vector3.Distance(edge.a,edge.b);
                float depth = converge > 0 ? Mathf.Min(CoastalWater.Reach,span/converge) : CoastalWater.Reach;
                float inset = converge < 0 ? Mathf.Min(.061f,-span/converge) : .061f;
                Limit(offsets,edge.ka,left*(depth/CoastalWater.Reach),1.38f);
                Limit(offsets,edge.kb,right*(depth/CoastalWater.Reach),1.38f);
                Limit(backingOffsets,edge.ka,left*inset,.095f);
                Limit(backingOffsets,edge.kb,right*inset,.095f);
            }
        }

        private static void Limit(Dictionary<Vector3Int,Vector3> map, Vector3Int key, Vector3 value, float cap)
        {
            if (!map.TryGetValue(key,out var old) || value.sqrMagnitude < old.sqrMagnitude)
                map[key] = Vector3.ClampMagnitude(value,cap);
        }

        public void WriteWaterline(CoastalWater water)
        {
            foreach (var e in coast)
                water.CountImpactEnds(e.a,e.b,e.birth);
            foreach (var e in coast)
                water.AddSegment(e.a,e.b,e.birth,e.mask,e.outward,e.drop,offsets[e.ka],offsets[e.kb]);
        }

        // Use the same seam-adjusted footprints and projection as BuildModule.
        // A fully surrounded module has no exposed waterline.
        private void RebuildCoast()
        {
            coast.Clear();
            normals.Clear();
            diagonalCorners.Clear();
            offsets.Clear();
            for (int f = 0; f < Board.FaceCount; f++)
            for (int x = 0; x <= Side; x++)
            for (int z = 0; z <= Side; z++)
            {
                int bits = WaterlineMask(f,x,z);
                var line = templates[bits]?.Waterline;
                if (line == null) continue;
                // Extend the junction type onto the short wall sections on both sides.
                int cornerX = ((x + GroupSize/2) / GroupSize) * GroupSize;
                int cornerZ = ((z + GroupSize/2) / GroupSize) * GroupSize;
                int cornerMask = WaterlineMask(f,cornerX,cornerZ);
                Vector3 origin = CubePoint(f,Anchor(x),Anchor(z));
                Vector3 dx = CubePoint(f,Anchor(x+1),Anchor(z)) - origin;
                Vector3 dz = CubePoint(f,Anchor(x),Anchor(z+1)) - origin;
                Vector3 Project(Vector3 p) => origin + dx*p.x + dz*p.z;
                // Occupancy gradient points inland in template space. Its
                // projection identifies the water side even on mirrored faces.
                int a = (bits>>3)&1, b = (bits>>2)&1, c = (bits>>1)&1, d = bits&1;
                float birth = coastBirth[f,x,z];
                int longest = -1;
                float best = 0;
                if (Time.time-birth < .96f && (x+z+f)%2 == 0 && cornerMask != 5 && cornerMask != 10)
                {
                    for (int i = 0; i < line.Count; i += 2)
                    {
                        float length = (line[i]-line[i+1]).sqrMagnitude;
                        if (length > best) { best = length; longest = i; }
                    }
                }
                for (int i = 0; i < line.Count; i += 2)
                {
                    var mid = (line[i]+line[i+1])*.5f;
                    Vector3 sea = dx*Mathf.Lerp(a-d,b-c,mid.z)+dz*Mathf.Lerp(a-b,d-c,mid.x);
                    Vector3 start = Project(line[i]), end = Project(line[i+1]);
                    AddCoast(start,end,birth,cornerMask,sea,i == longest);
                    // FitWaterline emits two legs per bend, meeting at this endpoint.
                    if ((bits == 5 || bits == 10) && i % 4 == 0)
                        diagonalCorners.Add(CoastKey(end));
                }
            }
            JoinCoast();
        }

        private int WaterlineMask(int f, int x, int z)
        {
            return (cells[f,x,z] > 0 ? 8 : 0) | (cells[f,x,z+1] > 0 ? 4 : 0) |
                           (cells[f,x+1,z+1] > 0 ? 2 : 0) | (cells[f,x+1,z] > 0 ? 1 : 0);
        }

        private GameObject BuildModule(int face, int x, int z, int story, Template template, int[] types)
        {
            Vector3 origin = CubePoint(face,Anchor(x),Anchor(z));
            Vector3 dx = CubePoint(face,Anchor(x+1),Anchor(z)) - origin;
            Vector3 dz = CubePoint(face,Anchor(x),Anchor(z+1)) - origin;
            float baseRadius = radius * (Base + story*Story);
            float height = radius * Story;

            Vector3 Project(Vector3 p) => (origin + dx*p.x + dz*p.z).normalized * (baseRadius + p.y*height);

            var mesh = BuildingMaterialSplit.CreateMesh(template.Vertices,template.Triangles,types,Project);
            var go = new GameObject($"Building_{face}_{x}_{z}_{story}",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = districts?.QuayMaterials ?? profile.TypeMaterials;
            if (profile.WindowLight)
                foreach (var point in template.Lights)
                {
                    var light = UnityEngine.Object.Instantiate(profile.WindowLight,go.transform);
                    light.transform.localPosition = Project(point);
                    light.transform.localScale *= radius / 40;
                    foreach (var l in light.GetComponentsInChildren<Light>())
                        l.range *= radius * parent.lossyScale.x / 20;
                }
            return go;
        }

        private void UpdateSeamMesh()
        {
            seamVertices.Clear();
            seamTriangles.Clear();
            foreach (var entries in seams.Values)
            foreach (var p in entries)
            {
                if (cells[p.x,p.y,p.z] == 0) continue;
                AddSeamPatch(p);
            }
            foreach (var e in coast) AddWallBacking(e);
            foreach (var key in diagonalCorners) AddCornerPost(key);
            if (seamVertices.Count == 0)
            {
                if (seamObject) seamObject.SetActive(false);
                return;
            }
            if (!seamObject)
            {
                seamObject = new GameObject("Building Seam Backing",typeof(MeshFilter),typeof(MeshRenderer));
                seamObject.transform.SetParent(parent,false);
                seamMesh = new Mesh {name = "Building Seam Backing"};
                seamObject.GetComponent<MeshFilter>().sharedMesh = seamMesh;
                var renderer = seamObject.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = districts != null ? districts.QuayMaterials[0] : profile.SeamMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            seamMesh.Clear();
            seamMesh.SetVertices(seamVertices);
            seamMesh.SetTriangles(seamTriangles,0);
            seamMesh.RecalculateNormals();
            seamObject.SetActive(true);
        }

        // Diagonal lots leave two open ends above the arch. Close each with
        // a recessed faceted post, without filling the water between the lots.
        private void AddCornerPost(Vector3Int key)
        {
            Vector3 n = ((Vector3)key).normalized;
            Vector3 dir = normals[key].normalized;
            Vector3 centre = (n-dir*.043f).normalized;
            Vector3 x = Vector3.Cross(centre,dir).normalized;
            Vector3 z = Vector3.Cross(x,centre);
            int start = seamVertices.Count;
            for (int ring=0; ring<4; ring++)
            {
                float width = ring == 0 || ring == 3 ? .019f : .016f;
                float height = ring == 0 ? 1.012f : ring == 1 ? 1.022f : ring == 2 ? 1.074f : 1.084f;
                for (int i=0; i<8; i++)
                {
                    float angle = (i+.5f)*Mathf.PI/4;
                    Vector3 p = centre + width*(x*Mathf.Cos(angle)+z*Mathf.Sin(angle));
                    seamVertices.Add(p.normalized*(radius*height));
                    if (ring == 0) continue;
                    int k = start+ring*8+i;
                    int next = start+ring*8+((i+1)&7);
                    seamTriangles.Add(k-8); seamTriangles.Add(k); seamTriangles.Add(next-8);
                    seamTriangles.Add(next-8); seamTriangles.Add(k); seamTriangles.Add(next);
                }
            }
            for (int i=1; i<7; i++)
            {
                seamTriangles.Add(start); seamTriangles.Add(start+i); seamTriangles.Add(start+i+1);
                seamTriangles.Add(start+24); seamTriangles.Add(start+25+i); seamTriangles.Add(start+24+i);
            }
        }

        // Recess the liner behind the model. It only shows through open
        // joints between the stone base, its upper trim and the district deck.
        private void AddWallBacking(CoastEdge e)
        {
            int steps = Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(e.a,e.b)/.045f));
            bool reverse = Vector3.Dot(Vector3.Cross(e.a,e.b),e.outward) < 0;
            for (int i=0; i<=steps; i++)
            {
                float t = i/(float)steps;
                Vector3 p = Vector3.Lerp(e.a,e.b,t);
                Vector3 side = Vector3.Lerp(backingOffsets[e.ka],backingOffsets[e.kb],t);
                Vector3 n = (p-side).normalized;
                int k = seamVertices.Count;
                seamVertices.Add(n*radius*(reverse ? 1.079f : .994f));
                seamVertices.Add(n*radius*(reverse ? .994f : 1.079f));
                if (i == 0) continue;
                seamTriangles.Add(k-2); seamTriangles.Add(k-1); seamTriangles.Add(k);
                seamTriangles.Add(k); seamTriangles.Add(k-1); seamTriangles.Add(k+1);
            }
        }

        private void AddSeamPatch(Vector3Int p)
        {
            float minX = p.y == 0 ? 0 : -.5f, maxX = p.y == Side+1 ? 0 : .5f;
            float minZ = p.z == 0 ? 0 : -.5f, maxZ = p.z == Side+1 ? 0 : .5f;
            const int divisions = 4;
            int start = seamVertices.Count;
            for (int z = 0; z <= divisions; z++)
            for (int x = 0; x <= divisions; x++)
            {
                float u = InterpolatedAnchor(p.y + Mathf.Lerp(minX,maxX,x/(float)divisions));
                float v = InterpolatedAnchor(p.z + Mathf.Lerp(minZ,maxZ,z/(float)divisions));
                seamVertices.Add(CubePoint(p.x,u,v).normalized * radius * 1.033f);
            }
            for (int z = 0; z < divisions; z++)
            for (int x = 0; x < divisions; x++)
            {
                int a = start + z*(divisions+1)+x;
                int b = a+1, c = a+divisions+1;
                seamTriangles.Add(a); seamTriangles.Add(c); seamTriangles.Add(b);
                seamTriangles.Add(b); seamTriangles.Add(c); seamTriangles.Add(c+1);
            }
        }

        private static float Anchor(int i) =>
            i == 0 ? -1 : i == Side + 1 ? 1 : (2f*i-Side-1)/Side;

        private static float InterpolatedAnchor(float i)
        {
            int start = Mathf.Clamp(Mathf.FloorToInt(i),0,Side);
            return Mathf.Lerp(Anchor(start),Anchor(start+1),i-start);
        }

        internal static Vector3 CubePoint(int face, float x, float z)
        {
            var frame = FaceFrames.Get((FaceId)face);
            return ToVector(frame.Normal) + ToVector(frame.Right)*x - ToVector(frame.Up)*z;
        }

        internal static Vector3 CellDirection(int cellId) =>
            CubePoint((int)Board.FaceOf(cellId), (Board.ColOf(cellId)-1)*2f/3, (Board.RowOf(cellId)-1)*2f/3).normalized;

        private static Vector3 ToVector(Vec3 v) => new Vector3(v.X,v.Y,v.Z);

        private static void Release(GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            UnityEngine.Object.Destroy(go.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.Destroy(go);
        }

        private sealed class Template
        {
            public readonly BuildingVertex[] Vertices;
            public readonly int[] Triangles;
            public readonly Vector3[] Lights;
            public List<Vector3> Waterline { get; private set; }

            // Use the measured straight wall section as the shared crossing on
            // every module edge. Corner meshes also contain buried braces and
            // bevels whose independent slices cannot form a closed shoreline.
            public float WallCrossing()
            {
                const float seaLevel = (1f - Base) / Story;
                float sum = 0;
                int count = 0;
                for (int i = 0; i < Triangles.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 a = Vertices[Triangles[i+k]].Position;
                    Vector3 b = Vertices[Triangles[i+(k+1)%3]].Position;
                    if ((a.y < seaLevel) == (b.y < seaLevel)) continue;
                    sum += Mathf.Lerp(a.x,b.x,(seaLevel-a.y)/(b.y-a.y));
                    count++;
                }
                return count > 0 ? sum/count : .322f;
            }

            public void FitWaterline(int bits, float crossing)
            {
                Waterline = new List<Vector3>(8);
                // Corners run in template order: (0,0), (0,1), (1,1), (1,0).
                bool Land(int k) => (bits & (8 >> (k & 3))) != 0;
                Vector3 At(int k) => new Vector3(ModuleCorners[k & 3].x,0,ModuleCorners[k & 3].y);
                Vector3 Cut(int k) => Vector3.Lerp(At(k),At(k+1),Land(k) ? 1-crossing : crossing);
                if (bits == 3 || bits == 6 || bits == 9 || bits == 12)
                {
                    int edge = Land(0) != Land(1) ? 0 : 1;
                    Waterline.Add(Cut(edge));
                    Waterline.Add(Cut(edge+2));
                    return;
                }
                // Opposite occupied quadrants leave two distinct water pockets.
                for (int k=0; k<4; k++)
                {
                    if (Land(k) == Land(k+1) || Land(k) == Land(k+3)) continue;
                    if (Land(k) && Land(k+2)) continue;
                    Vector3 a = Cut(k+3), b = Cut(k), bend = a+b-At(k);
                    Waterline.Add(a); Waterline.Add(bend);
                    Waterline.Add(bend); Waterline.Add(b);
                }
            }

            public Template(BuildingVertex[] vertices,int[] triangles,Vector3[] lights)
            {
                Vertices = vertices; Triangles = triangles; Lights = lights;
            }
        }
    }
}

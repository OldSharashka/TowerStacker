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
        private readonly Template[] templates = new Template[256];
        private readonly Dictionary<Vector3Int, List<Vector3Int>> seams = new();
        private Mesh seamMesh;
        private GameObject seamObject;
        private readonly List<Vector3> seamVertices = new();
        private readonly List<int> seamTriangles = new();

        public PlanetBuildingSurface(Transform parent, PlanetBuildingProfile profile, float radius)
        {
            this.parent = parent;
            this.profile = profile;
            this.radius = radius;
            CacheTemplates();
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

        public void Place(int cellId, int type)
        {
            int f = (int)Board.FaceOf(cellId);
            int x0 = Board.ColOf(cellId) * GroupSize + 1;
            int z0 = Board.RowOf(cellId) * GroupSize + 1;
            for (int x = x0; x < x0 + GroupSize; x++)
            for (int z = z0; z < z0 + GroupSize; z++)
                cells[f,x,z] = type;

            int dirty = 1 << f;
            bool seamChanged = false;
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
                    seamChanged = true;
                }
            }

            for (int face = 0; face < Board.FaceCount; face++)
                if ((dirty & (1 << face)) != 0)
                    RebuildFace(face);
            if (seamChanged) UpdateSeamMesh();
        }

        public void Clear()
        {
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
            if (seamMesh) UnityEngine.Object.Destroy(seamMesh);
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
                templates[pattern] = new Template(result,triangles,lights.ToArray());
            }
        }

        private void RebuildFace(int f)
        {
            for (int x = 0; x <= Side; x++)
            for (int z = 0; z <= Side; z++)
            {
                int a = cells[f,x,z], b = cells[f,x,z+1], c = cells[f,x+1,z+1], d = cells[f,x+1,z];
                int signature = a | b << 2 | c << 4 | d << 6;
                int bits = (a > 0 ? 8 : 0) | (b > 0 ? 4 : 0) | (c > 0 ? 2 : 0) | (d > 0 ? 1 : 0);
                for (int y = 0; y < 2; y++)
                {
                    if (signatures[f,x,z,y] == signature) continue;
                    signatures[f,x,z,y] = signature;
                    Release(rendered[f,x,z,y]);
                    var template = templates[y == 0 ? bits : bits << 4];
                    rendered[f,x,z,y] = template == null ? null :
                        BuildModule(f,x,z,y,template,new[] { a,b,c,d });
                }
            }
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
            go.GetComponent<MeshRenderer>().sharedMaterials = profile.TypeMaterials;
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
                renderer.sharedMaterial = profile.SeamMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            seamMesh.Clear();
            seamMesh.SetVertices(seamVertices);
            seamMesh.SetTriangles(seamTriangles,0);
            seamMesh.RecalculateNormals();
            seamObject.SetActive(true);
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
            public Template(BuildingVertex[] vertices,int[] triangles,Vector3[] lights)
            {
                Vertices = vertices; Triangles = triangles; Lights = lights;
            }
        }
    }
}

using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace Tower.Unity.View
{
    [DisallowMultipleComponent]
    public sealed class PlanetArtPresentation : MonoBehaviour
    {
        [SerializeField] private PlanetMeshBuilder board;
        [SerializeField] private PlanetBuildingProfile buildings;
        [SerializeField] private Material gridMaterial;
        [FormerlySerializedAs("placementAreaGlowMaterial")]
        [SerializeField] private Material placementFaceGlassMaterial;
        [SerializeField] private PlanetPlacementEffects effects;
        private PlanetBuildingSurface surface;
        private Mesh gridMesh;
        private MeshRenderer gridRenderer;
        private PlacementFaceGlass placementFaceGlass;
        private Camera scoreOutlineCamera;
        public float WorldScale => transform.lossyScale.x;

        public Sprite BuildingIcon(int value)
        {
            var icons = buildings.TypeIcons;
            return icons != null && value > 0 && value <= icons.Length ? icons[value - 1] : null;
        }

        private void Awake()
        {
            surface = new PlanetBuildingSurface(transform,buildings,board.radius);
            CreateGrid();
            if (placementFaceGlassMaterial != null)
                placementFaceGlass = new PlacementFaceGlass(transform, placementFaceGlassMaterial, board.radius);
        }

        public void Place(PlacementResult placement)
        {
            surface.Place(placement.CellId,placement.Value);
            effects.Play(placement.CellId,PlanetBuildingSurface.CellDirection(placement.CellId),board.radius);
        }

        public void HighlightRegion(FaceId? face) => placementFaceGlass?.SetFace(face);

        public void ShowScoreSources(Camera camera, int target, IReadOnlyList<ScoreContribution> contributions)
        {
            if (surface == null) return;
            if (scoreOutlineCamera != camera) BuildingScoreOutlineFeature.ClearTargets(scoreOutlineCamera);
            scoreOutlineCamera = camera;
            surface.ShowScoreSources(target, contributions);
            BuildingScoreOutlineFeature.SetTargets(camera, surface.ScoreOutlineTargets, surface.ScoreHalos,
                transform, board.radius);
        }

        public void ClearScoreSources()
        {
            BuildingScoreOutlineFeature.ClearTargets(scoreOutlineCamera);
            scoreOutlineCamera = null;
            surface?.ClearScoreSources();
        }

        private void OnDisable() => ClearScoreSources();

        public void ShowTitle(Camera camera)
        {
            gridRenderer.enabled = false;
            HighlightRegion(null);
            effects.ShowTitle(camera, board.radius);
        }

        public void ResetArt()
        {
            gridRenderer.enabled = true;
            ClearScoreSources();
            surface?.Clear();
            HighlightRegion(null);
            effects.ResetEffects();
        }

        public int Pick(Ray ray)
        {
            Vector3 start = transform.InverseTransformPoint(ray.origin);
            Vector3 direction = transform.InverseTransformVector(ray.direction).normalized;
            float closest = -Vector3.Dot(start,direction);
            float discriminant = board.radius*board.radius - (start.sqrMagnitude-closest*closest);
            if (discriminant < 0) return -1;
            float hit = closest-Mathf.Sqrt(discriminant);
            if (hit < 0) return -1;

            Vector3 point = start+direction*hit;
            int face = 0;
            float best = -1;
            for (int f = 0; f < Board.FaceCount; f++)
            {
                float dot = Vector3.Dot(point,PlanetBuildingSurface.CubePoint(f,0,0));
                if (dot <= best+1e-5f) continue;
                best = dot;
                face = f;
            }
            var n = PlanetBuildingSurface.CubePoint(face,0,0);
            float u = Vector3.Dot(point,PlanetBuildingSurface.CubePoint(face,1,0)-n)/best;
            float v = Vector3.Dot(point,PlanetBuildingSurface.CubePoint(face,0,1)-n)/best;
            return Board.CellId((FaceId)face,ToIndex(v),ToIndex(u));
        }

        private static int ToIndex(float x) => Mathf.Clamp(Mathf.FloorToInt((x+1)*1.5f+1e-5f),0,2);

        private void CreateGrid()
        {
            var go = new GameObject("3×3 Surface Grid",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(transform,false);
            gridRenderer = go.GetComponent<MeshRenderer>();
            gridRenderer.sharedMaterial = gridMaterial;
            gridRenderer.shadowCastingMode = ShadowCastingMode.Off;
            gridMesh = new Mesh {name = "3×3 Surface Grid"};
            go.GetComponent<MeshFilter>().sharedMesh = gridMesh;
            var unique = new HashSet<(Vector3Int,Vector3Int)>();
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int f = 0; f < Board.FaceCount; f++)
            for (int i = 0; i <= 3; i++)
            for (int j = 0; j < 3; j++)
            {
                Add(f,i,j,i,j+1);
                Add(f,j,i,j+1,i);
            }
            gridMesh.SetVertices(vertices);
            gridMesh.SetTriangles(triangles,0);

            void Add(int f,int x,int z,int nx,int nz)
            {
                Vector3Int a = Point(f,x,z), b = Point(f,nx,nz);
                var key = a.x < b.x || a.x == b.x && (a.y < b.y || a.y == b.y && a.z < b.z) ? (a,b) : (b,a);
                if (!unique.Add(key)) return;
                const int segments = 12;
                Vector3 width = Vector3.Cross(a,b).normalized * board.radius*.0032f;
                int start = vertices.Count;
                for (int s = 0; s <= segments; s++)
                {
                    var point = Vector3.Lerp(a,b,s/(float)segments).normalized * board.radius*1.008f;
                    vertices.Add(point-width); vertices.Add(point+width);
                    if (s == segments) continue;
                    int index = start+2*s;
                    triangles.Add(index); triangles.Add(index+2); triangles.Add(index+1);
                    triangles.Add(index+1); triangles.Add(index+2); triangles.Add(index+3);
                }
            }
        }

        private static Vector3Int Point(int f,int x,int z) =>
            Vector3Int.RoundToInt(PlanetBuildingSurface.CubePoint(f,(2*x-3)/3f,(2*z-3)/3f)*3);

        private void OnDestroy()
        {
            surface?.Dispose();
            placementFaceGlass?.Dispose();
            if (gridMesh) Destroy(gridMesh);
        }
    }
}

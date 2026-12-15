using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.Serialization;

namespace Tower.Unity.View
{
    [DisallowMultipleComponent]
    public sealed class PlanetArtPresentation : MonoBehaviour
    {
        [SerializeField] private PlanetMeshBuilder board;
        [SerializeField] private PlanetBuildingProfile buildings;
        [FormerlySerializedAs("placementAreaGlowMaterial")]
        [SerializeField] private Material placementFaceGlassMaterial;
        [SerializeField] private PlanetPlacementEffects effects;
        private PlanetBuildingSurface surface;
        private CoastalWater shore;
        [SerializeField] private bool showShallows = true;
        [SerializeField] private bool useDistrictRoofs = true;
        private PlacementFaceGlass placementFaceGlass;
        private Camera scoreOutlineCamera;
        [SerializeField] private bool showScoreRelations = true;
        private PlacementRelations relations;
        public float WorldScale => transform.lossyScale.x;

        public Sprite BuildingIcon(int value)
        {
            var icons = buildings.TypeIcons;
            return icons != null && value > 0 && value <= icons.Length ? icons[value - 1] : null;
        }

        private void Awake()
        {
            surface = new PlanetBuildingSurface(transform,buildings,board.radius,useDistrictRoofs);
            var shader = Resources.Load<Shader>("TowerPlacementRelations");
            if (shader) relations = new PlacementRelations(transform, board.radius, shader);
            if (showShallows) shore = new CoastalWater(transform, board.radius);
            if (placementFaceGlassMaterial != null)
                placementFaceGlass = new PlacementFaceGlass(transform, placementFaceGlassMaterial, board.radius);
        }

        public void Place(PlacementResult placement)
        {
            surface.Place(placement.CellId,placement.Value);
            shore?.Rebuild(surface);
            placementFaceGlass?.RefreshCells(placement.TurnCompleted);
            effects.Play(placement.CellId,PlanetBuildingSurface.CellDirection(placement.CellId),board.radius);
        }

        public void HighlightRegion(FaceId face, FaceState cells) => placementFaceGlass?.SetFace(face, cells);
        public void HideRegion() => placementFaceGlass?.SetFace(null, null);
        public void UpdateRegionCue(bool rotating, bool dragging) => placementFaceGlass?.UpdateCue(rotating, dragging);

        public void PreviewCell(int cell) => relations?.Preview(cell);
        public void ClearPreview() => relations?.Clear();

        private void LateUpdate()
        {
            shore?.UpdateImpact();
            if (scoreOutlineCamera) relations?.UpdateView(scoreOutlineCamera);
        }

        public void ShowScoreSources(Camera camera, int target, IReadOnlyList<ScoreContribution> contributions,
            BoardTopology topology)
        {
            if (surface == null) return;
            if (scoreOutlineCamera != camera) BuildingScoreOutlineFeature.ClearTargets(scoreOutlineCamera);
            scoreOutlineCamera = camera;
            surface.ShowScoreSources(target, contributions);
            if (showScoreRelations) relations?.Show(target, topology, contributions);
            BuildingScoreOutlineFeature.SetTargets(camera, surface.ScoreOutlineTargets, surface.ScoreHalos,
                transform, board.radius);
        }

        public void ClearScoreSources()
        {
            BuildingScoreOutlineFeature.ClearTargets(scoreOutlineCamera);
            scoreOutlineCamera = null;
            surface?.ClearScoreSources();
            relations?.Clear();
        }

        private void OnDisable() => ClearScoreSources();

        public void ShowTitle(Camera camera)
        {
            HideRegion();
            effects.ShowTitle(camera, board.radius);
        }

        public void ResetArt(ulong seed)
        {
            ClearScoreSources();
            surface?.Clear(seed);
            shore?.Clear();
            HideRegion();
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

        internal static Vector3Int Point(int f,int x,int z) =>
            Vector3Int.RoundToInt(PlanetBuildingSurface.CubePoint(f,(2*x-3)/3f,(2*z-3)/3f)*3);

        private void OnDestroy()
        {
            relations?.Dispose();
            shore?.Dispose();
            surface?.Dispose();
            placementFaceGlass?.Dispose();
        }
    }
}

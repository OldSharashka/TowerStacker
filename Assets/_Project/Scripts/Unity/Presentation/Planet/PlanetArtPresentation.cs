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
        private HarborBoats boats;
        private PlacementLanding landing;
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

        [Tooltip("Automatic 在开始页循环昼夜，对局中随三轮换面转换时段。Fixed 保留原光照，其余选项锁定单个时段。")]
        [SerializeField] private HarborLighting.Preset lightingStudy = HarborLighting.Preset.Automatic;
        private readonly HarborLighting lighting = new HarborLighting();

        private const string MotionKey = "TowerStacker.HarborMotion";
        private const string FixedKey = "TowerStacker.FixedLight";
        private static readonly int StillHarbor = Shader.PropertyToID("_TowerStillHarbor");
        internal bool HarborMotion { get; private set; }
        internal bool FixedLight { get; private set; }
        private HarborLighting.Preset LightMode => FixedLight ? HarborLighting.Preset.Fixed : lightingStudy;

        private void OnEnable()
        {
            HarborMotion = PlayerPrefs.GetInt(MotionKey, 1) != 0;
            FixedLight = PlayerPrefs.GetInt(FixedKey, 0) != 0;
            Shader.SetGlobalFloat(StillHarbor, HarborMotion ? 0 : 1);
        }

        internal void SetHarborMotion(bool enabled)
        {
            HarborMotion = enabled;
            PlayerPrefs.SetInt(MotionKey, enabled ? 1 : 0);
            Shader.SetGlobalFloat(StillHarbor, enabled ? 0 : 1);
            if (!enabled) boats?.HideAll();
        }

        internal void SetFixedLight(bool fixedLight)
        {
            FixedLight = fixedLight;
            PlayerPrefs.SetInt(FixedKey, fixedLight ? 1 : 0);
            if (isActiveAndEnabled) lighting.Apply(LightMode, board ? board.transform : null);
        }

        private void Awake()
        {
            surface = new PlanetBuildingSurface(transform,buildings,board.radius,useDistrictRoofs);
            landing = new PlacementLanding(transform, surface, effects, board.radius);
            var shader = Resources.Load<Shader>("TowerPlacementRelations");
            if (shader) relations = new PlacementRelations(transform, board.radius, shader);
            var cutter = Resources.Load<Shader>("TowerHarborBoat");
            if (cutter && cutter.isSupported) boats = new HarborBoats(transform, board.radius, cutter);
            if (showShallows) shore = new CoastalWater(transform, board.radius);
            if (placementFaceGlassMaterial != null)
                placementFaceGlass = new PlacementFaceGlass(transform, placementFaceGlassMaterial, board.radius);
        }

        public void Place(PlacementResult placement, float resolveAt = 0f, bool animate = true)
        {
            surface.Place(placement.CellId, placement.Value, animate ? PlacementLanding.Contact : 0f);
            shore?.Rebuild(surface);
            int face = (int)Board.FaceOf(placement.CellId);
            boats?.Refresh(face, surface.OccupiedMask(face));
            placementFaceGlass?.RefreshCells(placement.TurnCompleted);
            if (animate) landing.Begin(placement, resolveAt);
        }

        public void HighlightRegion(FaceId face, FaceState cells)
        {
            boats?.SetFace(face);
            placementFaceGlass?.SetFace(face, cells);
        }

        public void HideRegion() => placementFaceGlass?.SetFace(null, null);
        public void UpdateRegionCue(bool rotating, bool dragging)
        {
            if (!rotating) boats?.ClearPlacementFace();
            placementFaceGlass?.UpdateCue(rotating, dragging);
        }

        public void PreviewCell(int cell) => relations?.Preview(cell);
        internal bool PreviewDistrict(int cell, int value)
        {
            bool projected = surface?.PreviewDistrict(cell, value) ?? false;
            relations?.SetDistrictVisible(projected);
            return projected;
        }

        public void ClearPreview()
        {
            surface?.HideDistrict();
            relations?.Clear();
        }
        internal Vector2 AvoidMarkers(Vector2 point, float halfIcon) =>
            relations?.AvoidMarkers(point, halfIcon) ?? point;

        private readonly float[] still = new float[Board.CellCount];
        private float finale = -1f;

        internal void ReviewLights(float[] lights) => surface.ApplyLanding(still, lights, still);
        internal void BeginFinale() => finale = 0;

        internal void FinishFinale()
        {
            finale = -1;
            surface?.SetFinale(0);
        }

        internal void SetLightingRound(int round, PlanetSpin spin)
        {
            lighting.SetRound(round, spin);
            if (isActiveAndEnabled) lighting.Apply(LightMode, board ? board.transform : null);
        }

        private void LateUpdate()
        {
            lighting.Apply(LightMode, board ? board.transform : null);
            if (finale >= 0)
            {
                finale += Time.deltaTime;
                if (finale < 2.6f) surface.SetFinale(finale);
                else FinishFinale();
            }
            if (HarborMotion) boats?.Tick();
            landing.Tick();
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
            ClearPreview();
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(StillHarbor, 0);
            boats?.HideAll();
            lighting.Restore();
            ClearScoreSources();
        }

        // Decorative only. These cells never enter a run or consume its random sequence.
        private static readonly (int cell, int type)[] TitleBlocks =
        {
            (0,2), (3,2), (4,3), (5,1),
            (10,2), (11,2), (14,3), (17,1),
            (22,1), (23,1), (25,2),
            (27,2), (30,3), (31,3),
            (37,2), (38,2), (47,1), (50,1)
        };

        public void ShowTitle(Camera camera, bool city = false)
        {
            SetLightingRound(-1, null);
            HideRegion();
            if (city)
            {
                surface.Clear(20261110UL);
                foreach (var block in TitleBlocks) surface.Place(block.cell, block.type);
                shore?.Rebuild(surface);
            }
            boats?.Reset(surface, city);
            effects.ShowTitle(camera, board.radius, !city);
        }

        public void ResetArt(ulong seed)
        {
            SetLightingRound(0, null);
            ClearScoreSources();
            FinishFinale();
            landing?.Clear();
            surface?.Clear(seed);
            boats?.Reset(surface, true);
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
            landing?.Dispose();
            relations?.Dispose();
            boats?.Dispose();
            shore?.Dispose();
            surface?.Dispose();
            placementFaceGlass?.Dispose();
        }
    }
}

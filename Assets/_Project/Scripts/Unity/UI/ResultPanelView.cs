using System;
using System.Collections.Generic;
using Tower.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    public sealed class ResultPanelView : MonoBehaviour
    {
        private const float Width = 506;
        private const float Height = 756;
        private RectTransform panel;
        private CanvasGroup layer;
        private Text total, target, verdict, best, reviewCaption, rounds;
        private RectTransform plot;
        private readonly List<Image> bars = new();
        private readonly RectTransform[] pins = new RectTransform[3];
        private readonly Image[] symbols = new Image[3];
        private Button review;
        private TurnRecord record;
        private float intro;
        private float revisit = -1f;
        private PlanetMeshBuilder planet;
        private PlanetSpin spin;
        private Camera cameraRef;
        private PlanetArtPresentation art;
        private readonly float[] lights = new float[Board.CellCount];

        public event Action ViewPlanetClicked;
        public event Action RestartSameClicked;
        public event Action RestartNewClicked;
        internal event Action ReviewClicked;
        public bool IsVisible => gameObject.activeInHierarchy;
        private static readonly Color Gold = UiFactory.Gold;
        private static readonly Color Ink = UiFactory.Paper;
        private static readonly Color Muted = UiFactory.Muted;
        private static readonly Color Mint = UiFactory.Mint;

        public static ResultPanelView Create(Transform canvasRoot)
        {
            var rect = UiFactory.CreateRect(canvasRoot, "ResultPanel", Vector2.zero, Vector2.one,
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var view = rect.gameObject.AddComponent<ResultPanelView>();
            view.Build();
            view.gameObject.SetActive(false);
            return view;
        }

        private static RectTransform Area(Transform root, string key, float x, float y, float w, float h)
            => UiFactory.CreateRect(root, key, Vector2.up, Vector2.up, Vector2.up,
                new Vector2(x, -y), new Vector2(w, h));

        private Text Line(string key, int size, Color color, float x, float y, float width, float h,
            string content = "", bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = UiFactory.CreateLabel(panel, key, content, size, color, align,
                new Vector2(x, -y), new Vector2(width, h));
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            return label;
        }

        private void Build()
        {
            Vector2 right = new Vector2(1, .5f);
            panel = UiFactory.CreateRect(transform, "Panel", right, right, right,
                new Vector2(-86, 0), new Vector2(Width, Height));
            layer = panel.gameObject.AddComponent<CanvasGroup>();
            UiFactory.Rounded(panel, "Frame", new Color32(201, 164, 105, 255)).raycastTarget = true;
            var inset = UiFactory.Rounded(panel, "Harbor", new Color32(18, 42, 62, 255)).rectTransform;
            inset.offsetMin = Vector2.one * 2;
            inset.offsetMax = -inset.offsetMin;
            Line("Title", 25, Ink, 36, 28, 230, 45, "本局结算", true);
            verdict = Line("Verdict", 25, Mint, 256, 28, 214, 45, "", true, TextAnchor.MiddleRight);
            Line("Total Label", 20, Muted, 36, 93, 206, 34, "总分");
            total = Line("Total", 68, Gold, 32, 117, 428, 94, "", true);
            target = Line("Target", 22, Ink, 36, 211, 414, 36);
            UiFactory.CreateImage(Area(panel, "Divider", 36, 274, 434, 2), "Rule", UiFactory.Slate);
            Line("Trend", 20, Muted, 36, 293, 200, 34, "每回合得分");
            rounds = Line("Rounds", 19, Muted, 238, 293, 232, 34, "", false, TextAnchor.MiddleRight);
            plot = Area(panel, "Scores", 36, 348, 434, 94);
            best = Line("Best", 23, Ink, 36, 455, 434, 43, "", true);
            review = MakeButton(panel, "回看最佳回合", new Vector2(0, 193), 434,
                () => ReviewClicked?.Invoke());
            reviewCaption = review.GetComponentInChildren<Text>();
            MakeButton(panel, "观赏星球", new Vector2(0, 107), 434, () => ViewPlanetClicked?.Invoke(), true);
            MakeButton(panel, "同种子重开", new Vector2(-112, 38), 210, () => RestartSameClicked?.Invoke());
            MakeButton(panel, "换种子重开", new Vector2(112, 38), 210, () => RestartNewClicked?.Invoke());

            for (int i = 0; i < pins.Length; i++)
            {
                var pin = pins[i] = UiFactory.CreateRect(transform, "Placement "+(i+1),
                    Vector2.one*.5f, Vector2.one*.5f, new Vector2(.5f, .5f), Vector2.zero, new Vector2(87, 54));
                UiFactory.Rounded(pin, "Edge", Gold);
                UiFactory.Rounded(Area(pin, "Inset", 2, 2, 83, 50), "Fill", UiFactory.Navy);
                UiFactory.CreateLabel(pin, "Order", (i+1).ToString(), 24, Gold, TextAnchor.MiddleCenter,
                    new Vector2(4, -3), new Vector2(28, 48)).fontStyle = FontStyle.Bold;
                symbols[i] = UiFactory.CreateImage(Area(pin, "Art", 31, 2, 50, 50), "Type", Color.white);
                symbols[i].preserveAspect = true;
                pin.gameObject.SetActive(false);
            }
        }

        private static Button MakeButton(Transform parent, string label, Vector2 position, float width,
            Action onClick, bool primary = false)
        {
            RectTransform rect = UiFactory.CreateRect(
                parent, label,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                position, new Vector2(width, primary ? 54f : 48f));

            Image background = UiFactory.Rounded(rect, "Bg", Color.white);
            background.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            var fill = primary ? UiFactory.Gold : UiFactory.Slate;
            var colors = button.colors;
            colors.normalColor = fill;
            colors.highlightedColor = Color.Lerp(fill, Color.white, .16f);
            colors.pressedColor = Color.Lerp(fill, Color.black, .22f);
            colors.selectedColor = Color.Lerp(fill, Color.white, .10f);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());

            Text text = UiFactory.CreateLabel(rect, "Text", label, primary ? UiFactory.ButtonSize : UiFactory.BodySize,
                primary ? UiFactory.Navy : UiFactory.Paper, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            if (primary) text.fontStyle = FontStyle.Bold;
            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            return button;
        }

        internal void Show(TowerRun run, PlanetMeshBuilder board, PlanetSpin turntable,
            Camera camera, PlanetArtPresentation presentation)
        {
            planet = board;
            spin = turntable;
            cameraRef = camera;
            art = presentation;
            var history = run.State.History;
            record = null;
            foreach (var turn in history)
                if (record == null || turn.Score > record.Score ||
                    (turn.Score == record.Score && record.PlacedCells.Count == 0 && turn.PlacedCells.Count > 0))
                    record = turn;

            total.text = run.State.TotalScore.ToString();
            target.text = $"目标  {run.State.TargetScore} 分";
            verdict.text = run.IsSuccess ? "达标" : "未达标";
            verdict.color = run.IsSuccess ? Mint : new Color32(250, 168, 134, 255);
            rounds.text = $"共 {history.Count} 回合";
            best.text = record == null ? "暂无回合记录" : $"最佳回合    第 {record.TurnIndex+1} 回合   ·   {record.Score} 分";
            review.interactable = record != null && record.PlacedCells.Count > 0 && spin && planet && cameraRef;
            reviewCaption.text = "回看最佳回合";

            while (bars.Count < history.Count)
                bars.Add(UiFactory.Rounded(Area(plot, "Turn "+(bars.Count+1), 0, 0, 1, 1), "Fill", Mint));
            float step = plot.rect.width / Mathf.Max(1, history.Count);
            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                bar.transform.parent.gameObject.SetActive(i < history.Count);
                if (i >= history.Count) continue;
                var r = (RectTransform)bar.transform.parent;
                float ratio = record.Score > 0 ? (float)(history[i].Score*1000/record.Score) / 1000f : 0;
                float height = Mathf.Max(4, ratio*plot.rect.height);
                r.sizeDelta = new Vector2(Mathf.Max(2, step-6), height);
                r.anchoredPosition = new Vector2(i*step+3, height-plot.rect.height);
                bar.color = history[i] == record ? Gold : Color.Lerp(UiFactory.Slate, Mint, .4f+.6f*ratio);
            }
            intro = 0;
            gameObject.SetActive(true);
            DrawPanel();
        }

        private void DrawPanel()
        {
            float t = Mathf.SmoothStep(0, 1, (intro-.16f)/.58f);
            layer.alpha = t;
            layer.interactable = layer.blocksRaycasts = t >= .95f;
            panel.anchoredPosition = new Vector2(-86+106*(1-t), 0);
        }

        internal void FinishIntro()
        {
            intro = 1;
            DrawPanel();
        }

        internal void Review()
        {
            if (!review.interactable) return;
            StopReview();
            FinishIntro();
            spin.FocusFace(record.Face, cameraRef);
            revisit = 0;
            reviewCaption.text = "重新查看落点";
        }

        private void LateUpdate()
        {
            if (intro < 1)
            {
                intro += Time.deltaTime;
                DrawPanel();
            }
            if (revisit < 0 || spin.IsTransitioning || Time.deltaTime <= 0) return;
            revisit += Time.deltaTime;
            if (revisit > 4.8f) { StopReview(); return; }
            float fade = Mathf.Clamp01((4.8f-revisit)/.35f);
            int count = Mathf.Min(record.PlacedCells.Count, pins.Length);
            for (int i = 0; i < count; i++)
            {
                float t = revisit - .46f*i;
                if (t < 0) continue;
                int cell = record.PlacedCells[i];
                float scale = Mathf.SmoothStep(0, 1, t/.17f) * fade;
                lights[cell] = scale * (.72f + 1.4f * Mathf.Clamp01(1-t/.55f));
                Vector3 direction = PlanetBuildingSurface.CellDirection(cell);
                var world = planet.transform.TransformPoint(direction * (planet.radius * 1.18f));
                Vector2 screen = cameraRef.WorldToScreenPoint(world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                    screen, null, out var local);
                var pin = pins[i];
                if (!pin.gameObject.activeSelf)
                {
                    if (art && i < record.PlacedValues.Count) symbols[i].sprite = art.BuildingIcon(record.PlacedValues[i]);
                    symbols[i].enabled = symbols[i].sprite != null;
                    pin.gameObject.SetActive(true);
                }
                pin.anchoredPosition = local;
                pin.localScale = Vector3.one * scale;
            }
            if (art) art.ReviewLights(lights);
        }

        private void StopReview()
        {
            if (revisit < 0) return;
            revisit = -1;
            Array.Clear(lights, 0, lights.Length);
            if (art) art.ReviewLights(lights);
            foreach (var pin in pins) pin.gameObject.SetActive(false);
            reviewCaption.text = "回看最佳回合";
        }

        internal void Restore()
        {
            FinishIntro();
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            StopReview();
            gameObject.SetActive(false);
        }
    }
}

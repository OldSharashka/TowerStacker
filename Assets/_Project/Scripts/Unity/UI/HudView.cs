using Tower.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    public sealed class HudView : MonoBehaviour
    {
        internal const string PlacementHint = "拖动金框内的建筑，放入高亮面空格";
        private const float BarWidth = 286f;
        private static readonly Vector2 Left = new Vector2(0,1);
        private static readonly Vector2 Right = Vector2.one;
        private static readonly Vector2 Bottom = new Vector2(.5f,0);
        private static readonly string[] Faces = { "正面", "背面", "右侧", "左侧", "顶部", "底部" };

        private Text score, target, turn, region, instructions, helpLabel, hint;
        private RectTransform panel, bar, help, rules, strip;
        private TowerRun currentRun;
        private string actionText = PlacementHint;
        private string notice = string.Empty;

        public static HudView Create(Transform root)
        {
            var rt = UiFactory.CreateRect(root, "Hud", Vector2.zero, Vector2.one,
                new Vector2(.5f,.5f), Vector2.zero, Vector2.zero);
            var view = rt.gameObject.AddComponent<HudView>();
            view.Build();
            return view;
        }

        private RectTransform Box(string name, Vector2 corner, float x, float y, float w, float h)
        {
            var rect = UiFactory.CreateRect(transform,name,corner,corner,corner,new Vector2(x,y),new Vector2(w,h));
            UiFactory.Rounded(rect,"Background",UiFactory.Navy).raycastTarget = true;
            return rect;
        }

        private static Text Label(Transform parent, string name, string value, int size, Color color,
            float x, float y, float w, float h, TextAnchor align = TextAnchor.MiddleLeft)
        {
            return UiFactory.CreateLabel(parent,name,value,size,color,align,new Vector2(x,-y),new Vector2(w,h));
        }

        private void Build()
        {
            const float margin = UiFactory.Margin;
            panel = Box("Status",Left,margin,-margin,330,144);
            score = Label(panel,"Score","",42,UiFactory.Gold,22,10,153,55);
            score.fontStyle = FontStyle.Bold;
            target = Label(panel,"Target","",UiFactory.BodySize,UiFactory.Paper,169,18,139,38,TextAnchor.MiddleRight);
            var track = UiFactory.CreateRect(panel,"Progress",Left,Left,Left,new Vector2(22,-74),new Vector2(BarWidth,8));
            UiFactory.Rounded(track,"Track",UiFactory.Slate);
            bar = UiFactory.CreateRect(track,"Fill",Left,Left,Left,Vector2.zero,new Vector2(0,8));
            UiFactory.Rounded(bar,"Line",UiFactory.Gold);
            turn = Label(panel,"Turn","",UiFactory.BodySize,UiFactory.Paper,22,94,156,34);
            region = Label(panel,"Region","",20,UiFactory.Mint,152,94,156,34,TextAnchor.MiddleRight);

            help = Box("Help",Right,-156,-margin,120,50);
            helpLabel = Label(help,"Title","帮助",UiFactory.ButtonSize,UiFactory.Paper,0,0,120,50,TextAnchor.MiddleCenter);
            helpLabel.fontStyle = FontStyle.Bold;
            var button = help.gameObject.AddComponent<Button>();
            button.targetGraphic = help.GetComponentInChildren<Image>();
            button.onClick.AddListener(() => SetHelp(!rules.gameObject.activeSelf));
            rules = Box("Rules",Right,-margin,-88,464,348);
            Label(rules,"Title","建造与计分",25,UiFactory.Gold,24,15,416,38).fontStyle = FontStyle.Bold;
            instructions = Label(rules,"Instructions","",UiFactory.BodySize,UiFactory.Paper,24,62,416,262,TextAnchor.UpperLeft);
            instructions.lineSpacing = 1.24f;
            instructions.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetHelp(false);

            strip = Box("Action",Bottom,0,DiceTrayView.TopOffset+10,400,44);
            strip.GetComponentInChildren<Image>().raycastTarget = false;
            hint = Label(strip,"Hint",PlacementHint,UiFactory.BodySize,UiFactory.Paper,0,0,0,0,TextAnchor.MiddleCenter);
            var rt = hint.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(16,4);
            rt.offsetMax = new Vector2(-16,-4);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            BuildReceipt();
            UpdateStrip();
        }

        // Fixed canvas size keeps the numbers readable at both zoom limits.
        internal sealed class ScoreTag
        {
            internal readonly RectTransform Rect;
            private readonly CanvasGroup group;
            private readonly Text amount;
            private readonly RectTransform root;

            internal ScoreTag(RectTransform parent)
            {
                root = parent;
                var center = new Vector2(.5f, .5f);
                Rect = UiFactory.CreateRect(parent, "Source score", center, center, center, Vector2.zero, new Vector2(68, 46));
                group = Rect.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
                UiFactory.Rounded(Rect, "Ink", new Color32(16, 42, 62, 223));
                amount = Label(Rect, "Amount", "", 32, UiFactory.Gold, 0, 0, 0, 0, TextAnchor.MiddleCenter);
                amount.fontStyle = FontStyle.Bold;
                var rt = amount.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = center;
                rt.anchoredPosition = new Vector2(0, 2);
            }

            internal void Bind(string text, bool ordinary)
            {
                amount.text = text;
                amount.color = ordinary ? new Color32(255, 224, 146, 255) : UiFactory.Mint;
                Rect.sizeDelta = new Vector2(Mathf.Max(68, amount.preferredWidth + 20), 46);
                Rect.gameObject.SetActive(false);
            }

            internal void Animate(Vector3 screen, float lane, float t)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var point);
                float rise = 1 - (1 - t) * (1 - t);
                point += new Vector2(lane * 90, 12 + 62 * rise);
                point.x = Mathf.Clamp(point.x, root.rect.xMin + 58, root.rect.xMax - 58);
                point.y = Mathf.Clamp(point.y, root.rect.yMin + 225, root.rect.yMax - 210);
                Rect.anchoredPosition = point;
                Rect.localScale = Vector3.one * (1 + .13f * Mathf.Sin(Mathf.Clamp01(t * 2.4f) * Mathf.PI));
                group.alpha = Mathf.Clamp01((1 - t) / .36f);
            }
        }

        private readonly System.Collections.Generic.Stack<ScoreTag> tags = new();

        internal ScoreTag GetTag(string text, bool ordinary)
        {
            var tag = tags.Count == 0 ? new ScoreTag((RectTransform)transform) : tags.Pop();
            tag.Bind(text, ordinary);
            return tag;
        }

        internal void ReturnTag(ScoreTag tag)
        {
            tag.Rect.gameObject.SetActive(false);
            tags.Push(tag);
        }


        private CanvasGroup receipt;
        private Text receiptLabel, receiptTotal;
        private Image rim;

        private void BuildReceipt()
        {
            var row = UiFactory.CreateRect(transform, "Placement score", Bottom, Bottom, Bottom,
                new Vector2(0, DiceTrayView.TopOffset + 10), new Vector2(244, 62));
            receipt = row.gameObject.AddComponent<CanvasGroup>();
            receipt.blocksRaycasts = false;
            receipt.interactable = false;
            rim = UiFactory.Rounded(row, "Trim", UiFactory.Mint);
            var fill = UiFactory.Rounded(row, "Ink", UiFactory.Navy).rectTransform;
            fill.offsetMin = Vector2.one * 2;
            fill.offsetMax = -Vector2.one * 2;
            receiptLabel = Label(row, "Subtotal", "", 23, UiFactory.Paper, 0, 0, 0, 56, TextAnchor.MiddleCenter);
            receiptTotal = Label(row, "Amount", "", 34, UiFactory.Gold, 0, 0, 0, 56, TextAnchor.MiddleCenter);
            foreach (var text in new[] {receiptLabel, receiptTotal})
            {
                var rect = text.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            }
            receiptTotal.fontStyle = FontStyle.Bold;
            HideReceipt();
        }

        internal void SetReceipt(string label, string amount, bool multiply, bool final, ScoreSequence.Tier tier)
        {
            receipt.gameObject.SetActive(true);
            receiptLabel.text = multiply && final ? label + "  =" : label;
            receiptLabel.color = multiply ? UiFactory.Mint : UiFactory.Paper;
            receiptLabel.fontSize = multiply ? 28 : 22;
            receiptTotal.text = amount;
            receiptTotal.fontSize = final ? (tier == ScoreSequence.Tier.Converge ? 40 : 34) : 29;
            receiptTotal.color = final ? UiFactory.Gold : UiFactory.Paper;
            rim.color = final && tier >= ScoreSequence.Tier.Spark ? UiFactory.Gold : UiFactory.Mint;
            float left = receiptLabel.preferredWidth;
            float right = receiptTotal.preferredWidth;
            float gap = amount.Length > 0 ? 20 : 0;
            receiptLabel.rectTransform.anchoredPosition = new Vector2(-(right + gap) * .5f, 2);
            receiptTotal.rectTransform.anchoredPosition = new Vector2((left + gap) * .5f, 3);
            ((RectTransform)receipt.transform).sizeDelta = new Vector2(Mathf.Max(232, left + gap + right + 60), 62);
        }

        internal void AnimateReceipt(float alpha, float scale)
        {
            receipt.alpha = alpha;
            receiptTotal.transform.localScale = Vector3.one * scale;
            receiptLabel.transform.localScale = receiptTotal.text.Length == 0 ? Vector3.one * scale : Vector3.one;
        }

        internal void HideReceipt() => receipt.gameObject.SetActive(false);

        private void SetHelp(bool open)
        {
            rules.gameObject.SetActive(open);
            helpLabel.text = open ? "收起" : "帮助";
            helpLabel.color = open ? UiFactory.Mint : UiFactory.Paper;
        }

        public void CloseHelp() => SetHelp(false);

        public bool Contains(Vector2 point)
        {
            bool Hit(RectTransform r) => r.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(r,point,null);
            // The hint changes width during a preview. It must not cancel its own hover.
            return Hit(panel) || Hit(help) || Hit(rules);
        }

        public void Refresh(TowerRun run, bool pending, FaceId lastFace)
        {
            if (run == null) return;
            if (currentRun != run)
            {
                currentRun = run;
                CloseHelp();
                instructions.text =
                    $"每回合按顺序放下 {run.Settings.DicePerTurn} 栋建筑。首栋落地前\n" +
                    $"按 R 可整组重掷 {run.Settings.RerollsPerTurn} 次。铺满并达标即获胜。\n\n" +
                    $"同类贴边 +{run.Scoring.EdgeSamePoints}  ·  异类斜角 +{run.Scoring.DiagDiffPoints}\n" +
                    $"逐栋累计，跨面也算。每 {TowerRun.CardChoiceInterval} 回合选牌。\n\n" +
                    "拖动星球旋转，滚轮缩放，N 查看展开图。\n按 Esc 取消拖动。每回合计分后自动换面。";
            }
            if (pending || run.IsFinished || run.HasPendingCardChoice) CloseHelp();
            int number = Mathf.Clamp(run.State.TurnIndex + (pending ? 0 : 1),1,run.Settings.TurnsPerRun);
            int face = (int)(pending ? lastFace : run.CurrentFace);
            score.text = run.State.TotalScore.ToString();
            target.text = $"目标  {run.State.TargetScore}";
            turn.text = $"回合  {number:00} / {run.Settings.TurnsPerRun}";
            region.text = $"{Faces[face]}  ·  余 {run.State.Faces[face].EmptyCount} 格";
            float ratio = run.State.TargetScore > 0 ? Mathf.Clamp01((float)run.State.TotalScore / run.State.TargetScore) : 0;
            bar.sizeDelta = new Vector2(BarWidth * ratio,8);
        }

        public void SetHint(string value)
        {
            if (actionText == value) return;
            actionText = value;
            UpdateStrip();
        }

        public void SetMessage(string value)
        {
            if (notice == value) return;
            notice = value;
            UpdateStrip();
        }

        private void UpdateStrip()
        {
            bool showNotice = !string.IsNullOrEmpty(notice) && actionText == PlacementHint;
            hint.text = showNotice ? notice : actionText;
            hint.color = showNotice || actionText.StartsWith("预览") ? UiFactory.Gold : UiFactory.Paper;
            strip.gameObject.SetActive(hint.text.Length > 0);
            float width = Mathf.Clamp(hint.preferredWidth + 42,240,900);
            strip.sizeDelta = new Vector2(width,44);
            strip.sizeDelta = new Vector2(width,Mathf.Max(44,hint.preferredHeight + 14));
        }
    }
}

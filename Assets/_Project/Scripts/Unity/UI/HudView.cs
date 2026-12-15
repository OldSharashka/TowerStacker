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
            UpdateStrip();
        }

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
                    "拖动星球旋转，滚轮缩放，N 查看展开图。\n按 Esc 取消拖动，空格加速计分。";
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

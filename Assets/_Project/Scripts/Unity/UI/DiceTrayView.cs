using System;
using TMPro;
using Tower.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    /// <summary>图标、命中框及非法松手的回弹位置均使用同一个槽位。</summary>
    public sealed class DiceTrayView : MonoBehaviour
    {
        private const int SlotCount = 3;
        private const float ButtonWidth = 112f;
        private const float ButtonX = Pad + SlotCount * (SlotSize + SlotGap) + 6f;
        private const float PanelWidth = ButtonX + ButtonWidth + Pad;
        private const float PanelHeight = SlotSize + 2f * Pad;
        private const float BottomMargin = 18f;
        internal const float TopOffset = BottomMargin + PanelHeight;
        private const float SlotSize = 76f;
        private const float SlotGap = 12f;
        private const float Pad = 14f;

        private RectTransform _panel;
        private Button _rerollButton;
        private Text _rerollLabel;

        private readonly RectTransform[] _slots = new RectTransform[SlotCount];
        private readonly Image[] _bodies = new Image[SlotCount];
        private readonly Image[] _icons = new Image[SlotCount];
        private Func<int, Sprite> _buildingIcon;
        private readonly Image[] _borders = new Image[SlotCount];
        private readonly TextMeshProUGUI[] _texts = new TextMeshProUGUI[SlotCount];

        /// <summary>点「重掷」按钮。选哪几颗由 GameLoop 传给逻辑层。</summary>
        public event Action RerollClicked;

        private static readonly Color BodyCurrent = UiFactory.Paper;
        private static readonly Color BodyPending = new Color32(97,139,154,255);
        private static readonly Color BodyUsed = UiFactory.Slate;
        private static readonly Color TextDark = UiFactory.Navy;
        private static readonly Color TextDim = UiFactory.Muted;
        private static readonly Color BorderCurrent = UiFactory.Gold;
        private static readonly Color BorderNone = Color.clear;

        public static DiceTrayView Create(Transform canvasRoot, Func<int, Sprite> buildingIcon = null)
        {
            var go = new GameObject("DiceTray", typeof(RectTransform));
            go.transform.SetParent(canvasRoot, false);

            var view = go.AddComponent<DiceTrayView>();
            view._buildingIcon = buildingIcon;
            view.Build();
            return view;
        }

        private void Build()
        {
            _panel = GetComponent<RectTransform>();
            var bottomCenter = new Vector2(0.5f, 0f);
            _panel.anchorMin = bottomCenter;
            _panel.anchorMax = bottomCenter;
            _panel.pivot = bottomCenter;
            _panel.anchoredPosition = new Vector2(0f, BottomMargin);
            _panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            UiFactory.Rounded(_panel,"Bg",UiFactory.Navy).raycastTarget = true;

            for (int i = 0; i < SlotCount; i++)
            {
                float x = Pad + i * (SlotSize + SlotGap);
                RectTransform slot = UiFactory.CreateRect(
                    _panel, $"Die{i}",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, -Pad), new Vector2(SlotSize, SlotSize));
                _slots[i] = slot;

                // 描边：比骰位大 3px 的底图，只露出一圈边
                Image border = UiFactory.Rounded(slot, "Border", BorderNone);
                border.rectTransform.offsetMin = new Vector2(-3f, -3f);
                border.rectTransform.offsetMax = new Vector2(3f, 3f);
                _borders[i] = border;

                Image body = UiFactory.Rounded(slot, "Body", BodyPending);
                _bodies[i] = body;
                if (_buildingIcon != null) _icons[i] = UiFactory.CreateBuildingIcon(slot);

                _texts[i] = UiFactory.CreateText(slot, "Value", "1", 30f, TextDark,
                    TextAlignmentOptions.Center);
                _texts[i].fontStyle = FontStyles.Bold;
            }

            RectTransform buttonRect = UiFactory.CreateRect(
                _panel, "Reroll",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(ButtonX, Pad), new Vector2(ButtonWidth, SlotSize));

            Image buttonBackground = UiFactory.Rounded(buttonRect, "Bg", UiFactory.Slate);
            buttonBackground.raycastTarget = true;

            _rerollButton = buttonRect.gameObject.AddComponent<Button>();
            _rerollButton.targetGraphic = buttonBackground;
            var colors = _rerollButton.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
            colors.pressedColor = new Color(.75f, .75f, .75f);
            _rerollButton.colors = colors;
            _rerollButton.onClick.AddListener(() => RerollClicked?.Invoke());

            _rerollLabel = UiFactory.CreateLabel(buttonRect,"Label","重掷",UiFactory.BodySize,
                UiFactory.Mint,TextAnchor.MiddleCenter, Vector2.zero,buttonRect.sizeDelta);
        }

        public void Refresh(TowerRun run)
        {
            if (run == null) return;
            bool placing = run.Phase == TurnPhase.Placing;
            int current = run.PlacedThisTurn;

            for (int i = 0; i < SlotCount; i++)
            {
                if (_bodies[i] == null) continue;

                bool hasDie = i < run.Dice.Count;
                bool used = !hasDie || i < current || run.IsFinished;
                bool isCurrent = placing && hasDie && i == current;

                _bodies[i].color = used ? BodyUsed : (isCurrent ? BodyCurrent : BodyPending);
                if (_icons[i] != null)
                {
                    var icon = hasDie ? _buildingIcon(run.Dice[i]) : null;
                    _icons[i].sprite = icon;
                    _icons[i].enabled = icon != null;
                    _icons[i].color = new Color(1f, 1f, 1f, used ? .35f : isCurrent ? 1f : .82f);
                    _texts[i].enabled = icon == null;
                }

                _texts[i].text = hasDie ? run.Dice[i].ToString() : "-";
                _texts[i].color = used ? TextDim : TextDark;
                _texts[i].fontStyle = isCurrent ? FontStyles.Bold : FontStyles.Normal;
                _borders[i].color = isCurrent ? BorderCurrent : BorderNone;
            }

            bool canReroll = placing && !run.HasPendingCardChoice && current == 0 && run.RerollsLeft > 0;
            _rerollButton.interactable = canReroll;
            _rerollLabel.color = canReroll ? UiFactory.Mint : TextDim;
            _rerollLabel.text = canReroll ? $"重掷 ×{run.RerollsLeft}\n[ R ]" :
                run.RerollsLeft == 0 ? "已重掷" : "已锁定";
        }

        /// <summary>鼠标下的骰位下标，-1 = 不在任何骰位上。</summary>
        public int HitDie(Vector2 screenPosition)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null &&
                    RectTransformUtility.RectangleContainsScreenPoint(_slots[i], screenPosition, null))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>鼠标是否落在托盘面板上（面板空白处也不该转球）。</summary>
        public bool Contains(Vector2 screenPosition)
        {
            return _panel != null &&
                   RectTransformUtility.RectangleContainsScreenPoint(_panel, screenPosition, null);
        }

        /// <summary>非法松手时 Ghost 飞回去的目标点。</summary>
        public Vector2 SlotScreenPosition(int index)
        {
            if (index < 0 || index >= _slots.Length || _slots[index] == null) return Vector2.zero;
            return RectTransformUtility.WorldToScreenPoint(null, _slots[index].TransformPoint(_slots[index].rect.center));
        }
    }
}

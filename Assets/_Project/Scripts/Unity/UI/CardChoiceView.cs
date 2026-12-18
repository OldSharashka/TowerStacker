using System;
using Tower.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Tower.Unity.View
{
    public sealed class CardChoiceView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private Text _title;
        private readonly RuleCardView[] _cards = new RuleCardView[3];

        public event Action<int> CardPicked;
        public bool IsVisible => gameObject.activeSelf;

        public static CardChoiceView Create(Transform canvasRoot)
        {
            RectTransform root = UiFactory.CreateRect(canvasRoot, "CardChoice", Vector2.zero, Vector2.one,
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var view = root.gameObject.AddComponent<CardChoiceView>();
            view.Build();
            root.gameObject.SetActive(false);
            return view;
        }

        private CanvasGroup _panel;
        private Image _backdrop;
        private RectTransform _peek;
        private Text _hint;
        private bool _held;
        private bool _keyboard;
        private bool _peeking;

        private void Build()
        {
            _backdrop = UiFactory.CreateImage(transform, "Backdrop", new Color32(8, 12, 27, 145), true);
            Vector2 center = new Vector2(.5f, .5f);
            const float width = 884f;
            RectTransform panel = UiFactory.CreateRect(transform, "Panel", center, center, center,
                Vector2.zero, new Vector2(width, 562f));
            _panel = panel.gameObject.AddComponent<CanvasGroup>();
            UiFactory.Rounded(panel, "Frame", RuleCardView.Gold);
            Image interior = UiFactory.Rounded(panel, "Felt", new Color32(21, 47, 65, 255));
            interior.rectTransform.offsetMin = Vector2.one * 2f;
            interior.rectTransform.offsetMax = -Vector2.one * 2f;

            _title = RuleCardView.Label(panel, "Title", 29, RuleCardView.Gold, TextAnchor.MiddleCenter,
                new Vector2(0f, -19f), new Vector2(width, 46f));
            _title.fontStyle = FontStyle.Bold;
            _hint = RuleCardView.Label(panel, "Hint", 20, UiFactory.Paper, TextAnchor.MiddleCenter,
                new Vector2(16f, -407f), new Vector2(width-32, 64f));
            _peek = UiFactory.CreateRect(panel, "Peek", center, center, center,
                new Vector2(0,-221f),new Vector2(294f,46f));
            UiFactory.Rounded(_peek, "Fill", UiFactory.Slate).raycastTarget = true;
            RuleCardView.Label(_peek, "Label", 19, UiFactory.Mint, TextAnchor.MiddleCenter,
                Vector2.zero, _peek.sizeDelta).text = "按住查看星球  ·  空格";
            for (int i = 0; i < _cards.Length; i++)
            {
                RuleCardView card = RuleCardView.Create(panel, $"Card{i}", center,
                    new Vector2((i - 1) * 263f, 42f), 300f, SetHint);
                _cards[i] = card;
                int index = i;
                var button = card.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() =>
                {
                    if (!_peeking) CardPicked?.Invoke(index);
                });
            }
        }

        private void SetHint(string example)
        {
            _hint.text = example ?? "选择一张规则卡　·　牌面显示选后生效等级";
        }

        // Keep the full-screen hit target and pending choice alive while looking
        // at the planet. Only the original press can release the peek.
        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || _peeking ||
                !RectTransformUtility.RectangleContainsScreenPoint(_peek, e.position, e.pressEventCamera)) return;
            _held = true;
            UpdatePeek();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            _held = false;
            UpdatePeek();
        }

        private void Update()
        {
            if (Time.timeScale == 0f) { ResetPeek(); return; }
            if (Input.GetKeyDown(KeyCode.Space)) _keyboard = true;
            if (Input.GetKeyUp(KeyCode.Space)) _keyboard = false;
            UpdatePeek();
        }

        private void UpdatePeek()
        {
            bool show = _held || _keyboard;
            if (show == _peeking) return;
            _peeking = show;
            _panel.alpha = show ? 0f : 1f;
            _panel.interactable = _panel.blocksRaycasts = !show;
            _backdrop.color = new Color32(8, 12, 27, (byte)(show ? 0 : 145));
            SetHint(null);
        }

        private void ResetPeek()
        {
            _held = _keyboard = false;
            UpdatePeek();
        }

        private void OnDisable() => ResetPeek();
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ResetPeek();
        }


        public void Show(TowerRun run)
        {
            _title.text = $"选择规则卡牌 · 第 {run.CardChoicesMade + 1} 次";
            for (int i = 0; i < _cards.Length; i++)
            {
                RuleCardView view = _cards[i];
                view.gameObject.SetActive(i < run.OfferedCards.Count);
                if (i >= run.OfferedCards.Count) continue;

                CardDefinition card = run.OfferedCards[i];
                int currentLevel = run.EffectiveCardLevel(card.Id);
                int resultLevel = run.PreviewCardLevel(card);
                view.Bind(card, resultLevel, currentLevel);
            }

            SetHint(null);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide() => gameObject.SetActive(false);
    }
}

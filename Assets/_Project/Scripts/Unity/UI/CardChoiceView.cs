using System;
using Tower.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    public sealed class CardChoiceView : MonoBehaviour
    {
        private Text _title;
        private readonly RuleCardView[] _cards = new RuleCardView[3];

        private readonly Text[] _resultLevels = new Text[3];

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

        private void Build()
        {
            UiFactory.CreateImage(transform, "Backdrop", new Color32(8, 12, 27, 159), true);
            Vector2 center = new Vector2(.5f, .5f);
            const float width = 884f;
            RectTransform panel = UiFactory.CreateRect(transform, "Panel", center, center, center,
                Vector2.zero, new Vector2(width, 524f));
            RuleCardView.Rounded(panel, "Frame", new Color32(142, 109, 82, 255));
            Image interior = RuleCardView.Rounded(panel, "Felt", new Color32(24, 43, 59, 255));
            interior.rectTransform.offsetMin = Vector2.one * 2f;
            interior.rectTransform.offsetMax = -Vector2.one * 2f;

            _title = RuleCardView.Label(panel, "Title", 29, RuleCardView.Gold, TextAnchor.MiddleCenter,
                new Vector2(0f, -23f), new Vector2(width, 46f));
            _title.fontStyle = FontStyle.Bold;

            for (int i = 0; i < _cards.Length; i++)
            {
                RuleCardView card = RuleCardView.Create(panel, $"Card{i}", center,
                    new Vector2((i - 1) * 235f, 30f), 250f, detailOffset: 53f);
                _cards[i] = card;

                Vector2 bottomCenter = new Vector2(.5f, 0f);
                Vector2 labelSize = new Vector2(160f, 24f);
                RectTransform levelSlot = UiFactory.CreateRect(card.transform, "Result Level", bottomCenter,
                    bottomCenter, new Vector2(.5f, 1f), new Vector2(0f, -17f), labelSize);
                _resultLevels[i] = RuleCardView.Label(levelSlot, "Label", 18, RuleCardView.Gold,
                    TextAnchor.MiddleCenter, Vector2.zero, labelSize);

                int index = i;
                var button = card.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => CardPicked?.Invoke(index));
            }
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
                _resultLevels[i].text = $"选后等级 {resultLevel}";
                string detailTitle = currentLevel == 0 ? $"等级 {resultLevel}" : $"等级 {currentLevel} → {resultLevel}";
                view.Bind(card.Name, card.Kind, detailTitle, card.Describe(resultLevel));
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide() => gameObject.SetActive(false);
    }
}

using System.Collections.Generic;
using Tower.Core;
using UnityEngine;

namespace Tower.Unity.View
{
    public sealed class CardBarView : MonoBehaviour
    {
        private const float Width = 618f;
        private const float Height = 152f;
        private const float CardHeight = 132f;
        private const float CardPitch = 120f;
        private const float SidePadding = 8f;

        private readonly List<RuleCardView> _cards = new List<RuleCardView>();
        private IReadOnlyList<ICardEffect> _ownedCards;
        private RectTransform _root;

        public static CardBarView Create(Transform canvasRoot)
        {
            Vector2 top = new Vector2(.5f, 1f);
            RectTransform root = UiFactory.CreateRect(canvasRoot, "CardBar", top, top, top,
                new Vector2(0f, -16f), new Vector2(Width, Height));

            var bar = root.gameObject.AddComponent<CardBarView>();
            bar._root = root;
            RuleCardView.Rounded(root, "Rail", new Color32(16, 24, 44, 218));

            root.gameObject.SetActive(false);
            return bar;
        }

        public bool Contains(Vector2 screenPoint)
        {
            return isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(_root, screenPoint);
        }

        public void Refresh(TowerRun run)
        {
            IReadOnlyList<ICardEffect> cards = _ownedCards = run.OwnedCards;
            gameObject.SetActive(cards.Count > 0);
            float width = Width + CardPitch * Mathf.Max(0, cards.Count - 5);
            _root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            while (_cards.Count < cards.Count)
            {
                _cards.Add(RuleCardView.Create(_root, $"OwnedCard{_cards.Count}", new Vector2(.5f, 1f),
                    Vector2.zero, CardHeight));
            }

            for (int i = 0; i < _cards.Count; i++)
            {
                RuleCardView tile = _cards[i];
                tile.gameObject.SetActive(i < cards.Count);
                if (i >= cards.Count) continue;

                ICardEffect card = cards[i];
                var rect = (RectTransform)tile.transform;
                float availableSpan = width - rect.rect.width - 2f * SidePadding;
                float pitch = Mathf.Min(CardPitch, availableSpan / Mathf.Max(1, cards.Count - 1));
                rect.anchoredPosition = new Vector2((i - (cards.Count - 1) * .5f) * pitch, -Height * .5f);
                int level = run.EffectiveCardLevel(card.Id);
                tile.Bind(card.Name, card.Kind, $"等级 {level}", card.Describe(level));
            }
        }

        public void HighlightTriggeredCards(IReadOnlyList<string> cardIds)
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                string id = i < _ownedCards.Count ? _ownedCards[i].Id : null;
                bool highlighted = false;
                if (id != null && cardIds != null)
                {
                    foreach (string triggered in cardIds)
                        if (id == triggered)
                        {
                            highlighted = true;
                            break;
                        }
                }

                _cards[i].SetTriggered(highlighted, id == CardCatalog.ReinforcementId);
            }
        }
    }
}

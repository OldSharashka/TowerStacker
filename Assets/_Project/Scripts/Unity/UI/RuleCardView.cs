using Tower.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    internal sealed class RuleCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float CardAspect = 63f / 88f;
        private static readonly Vector2 Center = new Vector2(.5f, .5f);
        private static readonly Color Ink = new Color32(31, 37, 59, 255);
        private static readonly Color Paper = new Color32(248, 232, 204, 255);
        internal static readonly Color Gold = new Color32(228, 187, 122, 255);
        internal static readonly Color Night = new Color32(25, 34, 58, 250);

        private RectTransform _face;
        private RectTransform _details;
        private Text _name;
        private Text _detailTitle;
        private Text _detailBody;
        private Image _frame;
        private Image _triggerGlow;
        private Image _detailAccent;
        private bool _hovered;
        private float _hoverAmount;
        private float _triggerScale;

        private Image _icon;
        private Image _gainPlate;
        private Image _mark;
        private Text _category;
        private Text _level;
        private Text _condition;
        private Text _gain;
        private string _example;
        private string _boundId;
        private System.Action<string> _hint;
        private bool Compact => _hint == null;

        public static RuleCardView Create(Transform parent, string name, Vector2 anchor,
            Vector2 position, float height, System.Action<string> hint = null)
        {
            var size = new Vector2(height * CardAspect, height);
            RectTransform root = UiFactory.CreateRect(parent, name, anchor, anchor, Center, position, size);
            var card = root.gameObject.AddComponent<RuleCardView>();
            card._hint = hint;
            UiFactory.CreateImage(root, "Hit Area", Color.clear, true);
            card.Build(root, size);
            return card;
        }

        public void Bind(CardDefinition card, int level, int current = 0)
        {
            if (_boundId != card.Id)
            {
                _boundId = card.Id;
                _icon.sprite = Resources.Load<Sprite>("HarborCards/" + card.Id);
                _icon.enabled = _icon.sprite != null;
            }
            Color accent = KindColor(card.Kind);
            _name.text = card.Name;
            _level.text = current > 0 ? $"Lv.{current} → {level}" : $"Lv.{level}";
            _category.color = _mark.color = accent;
            _mark.rectTransform.localRotation = Quaternion.Euler(0, 0,
                card.Kind == CardKind.ModifyRule || card.Kind == CardKind.Multiply ? 45 : 0);
            if (Compact)
            {
                _category.text = CardFaceText.Gain(card, level, current, true);
                _detailTitle.text = $"{card.Name}　·　生效等级 {level}";
                _detailBody.text = card.Describe(level);
                _detailAccent.color = accent;
            }
            else
            {
                _category.text = CardFaceText.Category(card.Kind);
                _condition.text = CardFaceText.Condition(card);
                _gain.text = CardFaceText.Gain(card, level, current, false);
                _gainPlate.color = accent;
                _example = CardFaceText.Example(card, level);
            }
        }

        private void Build(RectTransform root, Vector2 size)
        {
            _face = UiFactory.CreateRect(root, "Face", Center, Center, Center, Vector2.zero, size);
            RectTransform shadow = UiFactory.CreateRect(_face, "Shadow", Center, Center, Center,
                new Vector2(0f, -5f), size);
            Rounded(shadow, "Shadow Fill", new Color32(6, 11, 24, 145));
            _triggerGlow = Rounded(_face, "Triggered Glow", Color.clear);
            _triggerGlow.rectTransform.offsetMin = -Vector2.one * 4f;
            _triggerGlow.rectTransform.offsetMax = Vector2.one * 4f;
            _triggerGlow.enabled = false;
            _frame = Rounded(_face, "Edge", Gold);
            void Layer(string key, Color tint, int inset)
            {
                var edge = Rounded(_face, key, tint).rectTransform;
                edge.offsetMin = Vector2.one * inset;
                edge.offsetMax = -edge.offsetMin;
            }
            Layer("Border", new Color32(255,248,221,255), 2);
            Layer("Inlay", new Color32(208,167,101,255), Compact ? 3 : 5);
            Layer("Paper", new Color32(252,237,203,255), Compact ? 4 : 6);

            // Positions in the local, top-left coordinate system of each face.
            RectTransform Area(string key, float x, float y, float w, float h) =>
                UiFactory.CreateRect(_face, key, Vector2.up, Vector2.up, Vector2.up,
                    new Vector2(x, -y), new Vector2(w, h));
            Text Line(string key, int font, float x, float y, float w, float h, TextAnchor align,
                bool bold = true)
            {
                var label = Label(_face, key, font, Ink, align, new Vector2(x,-y), new Vector2(w,h));
                label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                label.resizeTextForBestFit = true;
                label.resizeTextMaxSize = font;
                label.resizeTextMinSize = 12;
                return label;
            }
            var mark = Compact ? Area("Mark",9,14,7,7) : Area("Mark",18,19,9,9);
            mark.pivot = Center;
            mark.anchoredPosition += mark.sizeDelta * new Vector2(.5f,-.5f);
            _mark = UiFactory.CreateImage(mark, "Ink", Ink);
            var art = Compact ? Area("Art",2,25,size.x-4,67) : Area("Art",5,32,size.x-10,137);
            _icon = UiFactory.CreateImage(art, "District", Color.white);
            _icon.preserveAspect = true;

            if (!Compact)
            {
                _category = Line("Category",16,33,10,86,27,TextAnchor.MiddleLeft);
                _level = Line("Level",17,116,10,size.x-132,27,TextAnchor.MiddleRight);
                _name = Line("Name",25,8,169,size.x-16,36,TextAnchor.MiddleCenter);
                _condition = Line("Condition",17,10,201,size.x-20,44,TextAnchor.MiddleCenter,false);
                _gainPlate = Rounded(Area("Effect",31,249,size.x-62,36),"Fill",Ink);
                _gain = Line("Gain",22,36,247,size.x-72,36,TextAnchor.MiddleCenter);
                _gain.color = new Color32(255,249,222,255);
                return;
            }

            _category = Line("Value",16,19,5,34,24,TextAnchor.MiddleLeft);
            _level = Line("Level",15,51,5,size.x-59,24,TextAnchor.MiddleRight);
            _name = Line("Name",17,5,92,size.x-10,29,TextAnchor.MiddleCenter);
            const float detailOffset = 19f;

            const float detailWidth = 322f;
            const float detailHeight = 106f;
            _details = UiFactory.CreateRect(root, "Details", Center, Center, new Vector2(.5f, 1f),
                new Vector2(0f, -size.y * .5f - detailOffset), new Vector2(detailWidth, detailHeight));
            Rounded(_details, "Border", Gold);
            Image panel = Rounded(_details, "Panel", Night);
            panel.rectTransform.offsetMin = Vector2.one;
            panel.rectTransform.offsetMax = -Vector2.one;

            var accentRect = UiFactory.CreateRect(_details, "Accent", Vector2.up, Vector2.up, Vector2.up,
                new Vector2(12f, -14f), new Vector2(4f, 19f));
            _detailAccent = UiFactory.CreateImage(accentRect, "Color", Gold);
            _detailTitle = Label(_details, "Title", 17, Gold, TextAnchor.MiddleLeft,
                new Vector2(23f, -10f), new Vector2(detailWidth - 35f, 29f));
            _detailTitle.fontStyle = FontStyle.Bold;
            _detailBody = Label(_details, "Effect", 19, Paper, TextAnchor.UpperLeft,
                new Vector2(13f, -45f), new Vector2(detailWidth - 26f, 52f));
            _detailBody.resizeTextForBestFit = true;
            _detailBody.resizeTextMinSize = 12;
            _detailBody.resizeTextMaxSize = 19;
            _details.gameObject.SetActive(false);
        }

        public void SetTriggered(bool highlighted, bool passive)
        {
            _triggerGlow.color = passive ? new Color32(166, 215, 255, 200) : new Color32(255, 214, 124, 255);
            _triggerGlow.enabled = highlighted;
            _triggerScale = highlighted ? (passive ? .09f : .13f) : 0f;
            UpdateFaceTransform();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (Compact) _details.gameObject.SetActive(true);
            else _hint(_example);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            if (Compact) _details.gameObject.SetActive(false);
            else _hint(null);
        }

        private void OnDisable()
        {
            _hovered = false;
            _hoverAmount = 0f;
            _triggerScale = 0f;
            if (_triggerGlow != null) _triggerGlow.enabled = false;
            if (_face != null)
            {
                _face.localScale = Vector3.one;
                _face.anchoredPosition = Vector2.zero;
                _frame.color = Gold;
            }

            if (_details != null) _details.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            float target = _hovered ? 1f : 0f;
            if (_hoverAmount == target) return;
            _hoverAmount = Mathf.MoveTowards(_hoverAmount, target, Time.unscaledDeltaTime * 9f);
            UpdateFaceTransform();
        }

        private void UpdateFaceTransform()
        {
            float eased = Mathf.SmoothStep(0f, 1f, _hoverAmount);
            float scale = Mathf.Max((Compact ? .13f : .065f) * eased, _triggerScale);
            _face.localScale = Vector3.one * (1f + scale);
            _face.anchoredPosition = new Vector2(0f, 4f * scale / .13f);
            _frame.color = Color.Lerp(Gold, new Color32(255, 248, 210, 255), eased);
        }

        internal static Text Label(Transform parent, string name, int size, Color color,
            TextAnchor alignment, Vector2 position, Vector2 extent)
        {
            Text label = UiFactory.CreateLabel(parent, name, string.Empty, size, color, alignment, position, extent);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        internal static Image Rounded(Transform parent, string name, Color color) =>
            UiFactory.Rounded(parent, name, color);

        private static Color KindColor(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.AddRule: return new Color32(29, 102, 91, 255);
                case CardKind.Multiply: return new Color32(149, 69, 33, 255);
                case CardKind.Support: return new Color32(109, 67, 139, 255);
                default: return new Color32(35, 88, 115, 255);
            }
        }
    }
}

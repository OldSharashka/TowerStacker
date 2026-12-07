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

        private static Sprite _roundedSprite;
        private RectTransform _face;
        private RectTransform _details;
        private Text _name;
        private Text _detailTitle;
        private Text _detailBody;
        private Image _frame;
        private Image _triggerGlow;
        private Image _detailAccent;
        private readonly Image[] _ornaments = new Image[2];
        private bool _hovered;
        private float _hoverAmount;
        private float _triggerScale;

        public static RuleCardView Create(Transform parent, string name, Vector2 anchor,
            Vector2 position, float height, float detailOffset = 19f)
        {
            float width = height * CardAspect;
            var size = new Vector2(width, height);
            RectTransform root = UiFactory.CreateRect(parent, name, anchor, anchor, Center, position, size);
            var card = root.gameObject.AddComponent<RuleCardView>();
            UiFactory.CreateImage(root, "Hit Area", Color.clear, true);
            card.Build(root, size, detailOffset);
            return card;
        }

        public void Bind(string name, CardKind kind, string detailTitle, string detailBody)
        {
            _name.text = name;
            _detailTitle.text = detailTitle;
            _detailBody.text = detailBody;

            Color accent = KindColor(kind);
            foreach (Image ornament in _ornaments) ornament.color = accent;
            _detailAccent.color = accent;
        }

        private void Build(RectTransform root, Vector2 size, float detailOffset)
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
            Image paper = Rounded(_face, "Paper", Paper);
            paper.rectTransform.offsetMin = new Vector2(2f, 3f);
            paper.rectTransform.offsetMax = new Vector2(-2f, -2f);

            float padding = Mathf.Round(size.x * .11f);
            float motif = Mathf.Round(size.x * .085f);
            for (int i = 0; i < _ornaments.Length; i++)
            {
                Vector2 corner = i == 0 ? Vector2.up : Vector2.right;
                float direction = i == 0 ? 1f : -1f;
                var rect = UiFactory.CreateRect(_face, $"Corner{i}", corner, corner, Center,
                    new Vector2(padding * direction, -padding * direction), Vector2.one * motif);
                rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _ornaments[i] = UiFactory.CreateImage(rect, "Diamond", Ink);
            }

            int fontSize = Mathf.RoundToInt(size.x * .22f);
            _name = Label(_face, "Name", fontSize, Ink, TextAnchor.MiddleCenter,
                new Vector2(padding, -size.y * .22f), new Vector2(size.x - 2 * padding, size.y * .56f));
            _name.fontStyle = FontStyle.Bold;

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
            _details.gameObject.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _details.gameObject.SetActive(false);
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
            float scale = Mathf.Max(.13f * eased, _triggerScale);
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

        internal static Image Rounded(Transform parent, string name, Color color)
        {
            Image image = UiFactory.CreateImage(parent, name, color);
            if (_roundedSprite == null)
            {
                const int size = 32;
                const int radius = 9;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + .5f - size * .5f) - (size * .5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + .5f - size * .5f) - (size * .5f - radius));
                    float alpha = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }

                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Rule Card Rounded Mask",
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _roundedSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), Center, 100f,
                    0, SpriteMeshType.FullRect, Vector4.one * radius);
                _roundedSprite.hideFlags = HideFlags.HideAndDontSave;
            }

            image.sprite = _roundedSprite;
            image.type = Image.Type.Sliced;
            return image;
        }

        private static Color KindColor(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.AddRule: return new Color32(80, 126, 120, 255);
                case CardKind.Multiply: return new Color32(129, 88, 144, 255);
                case CardKind.Support: return new Color32(174, 104, 70, 255);
                default: return new Color32(78, 112, 157, 255);
            }
        }
    }
}

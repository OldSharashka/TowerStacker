using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    /// <summary>
    /// 对局 HUD、托盘、菜单与卡牌共享的 uGUI 控件和色板。
    /// 画布用 Screen Space - Overlay + 1920×1080 基准，和文档 3.1 的分辨率一致。
    /// </summary>
    internal static class UiFactory
    {
        internal static readonly Color Navy = new Color32(19,44,66,244);
        internal static readonly Color Slate = new Color32(33,70,91,255);
        internal static readonly Color Paper = new Color32(245,242,232,255);
        internal static readonly Color Muted = new Color32(171,199,211,255);
        internal static readonly Color Gold = new Color32(245,199,107,255);
        internal static readonly Color Mint = new Color32(121,205,196,255);
        internal const int BodySize = 21;
        internal const int ButtonSize = 23;
        internal const float Margin = 24f;
        private static Sprite _roundedSprite;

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
                    name = "Rounded UI Mask",
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _roundedSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(.5f,.5f), 100f,
                    0, SpriteMeshType.FullRect, Vector4.one * radius);
                _roundedSprite.hideFlags = HideFlags.HideAndDontSave;
            }

            image.sprite = _roundedSprite;
            image.type = Image.Type.Sliced;
            return image;
        }

        public static RectTransform EnsureUiRoot()
        {
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            EnsureEventSystem();
            if (canvas.GetComponentInChildren<UiSafeArea>() is UiSafeArea existing)
                return (RectTransform)existing.transform;

            var safeArea = CreateRect(canvas.transform, "Safe Area", Vector2.zero, Vector2.one,
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            safeArea.gameObject.AddComponent<UiSafeArea>();
            return safeArea;
        }

        /// <summary>uGUI 按钮要靠 EventSystem 派发点击。</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        public static RectTransform CreateRect(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>纯色矩形。sprite 留空时 Image 会画一个实心方块，白盒够用。</summary>
        public static Image CreateImage(Transform parent, string name, Color color, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        public static Image CreateBuildingIcon(Transform parent)
        {
            var image = CreateImage(parent, "Building Icon", Color.white);
            image.preserveAspect = true;
            image.rectTransform.offsetMin = Vector2.one * 3f;
            image.rectTransform.offsetMax = Vector2.one * -3f;
            image.enabled = false;
            return image;
        }

        public static TextMeshProUGUI CreateText(
            Transform parent, string name, string content,
            float fontSize, Color color, TextAlignmentOptions alignment)
        {            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var text = go.GetComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            return text;
        }

        private static Font _uiFont;

        /// <summary>
        /// HUD 用的中文字体：TMP 默认字体没有中文字形，白盒阶段先走系统动态字体。
        /// 找不到系统字体时退回 Unity 内置字体（那样中文会缺字，但不会崩）。
        /// </summary>
        public static Font UiFont
        {
            get
            {
                if (_uiFont != null) return _uiFont;

                _uiFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Arial" }, 24);

                if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return _uiFont;
            }
        }

        /// <summary>uGUI 传统 Text（支持中文动态字形），锚点默认左上。</summary>
        public static Text CreateLabel(
            Transform parent, string name, string content,
            int fontSize, Color color, TextAnchor alignment,
            Vector2 anchoredPosition, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;

            var text = go.GetComponent<Text>();
            text.font = UiFont;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    /// <summary>
    /// 拖数字时跟随鼠标的那一块（文档 3.7.3 的 DragGhost）。
    /// 只管“画在哪、什么颜色”，落不落子由 GameLoop 决定。
    /// 非法松手时飞回托盘，0.15s。
    /// </summary>
    public sealed class DragGhostView : MonoBehaviour
    {
        private const float FlyDuration = 0.15f;

        private RectTransform _rect;
        private Image _body;
        private Image _trim;
        private Image _icon;
        private TextMeshProUGUI _value;

        private RectTransform _invalidBadge;
        private bool _flying;
        private Vector2 _flyFrom;
        private Vector2 _flyTo;
        private float _flyElapsed;

        private static readonly Color ValidBody = new Color32(255, 249, 229, 255);
        private static readonly Color InvalidBody = new Color(0.86f, 0.30f, 0.28f, 0.85f);
        private static readonly Color TextDark = new Color(0.08f, 0.09f, 0.12f);
        private static readonly Color TextLight = new Color(0.98f, 0.98f, 1f, 0.95f);

        public static DragGhostView Create(Transform canvasRoot)
        {
            var go = new GameObject("DragGhost", typeof(RectTransform));
            go.transform.SetParent(canvasRoot, false);

            var view = go.AddComponent<DragGhostView>();
            view.Build();
            return view;
        }

        private void Build()
        {
            _rect = GetComponent<RectTransform>();
            _rect.anchorMin = new Vector2(0.5f, 0.5f);
            _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.sizeDelta = new Vector2(76f, 76f);

            _trim = UiFactory.Rounded(transform, "Honey trim", new Color32(239, 170, 66, 255));
            _body = UiFactory.Rounded(transform, "Body", ValidBody);
            _body.rectTransform.sizeDelta = new Vector2(-5, -5);
            _icon = UiFactory.CreateBuildingIcon(transform);
            _value = UiFactory.CreateText(transform, "Value", "1", 44f, TextDark, TextAlignmentOptions.Center);
            _value.fontStyle = FontStyles.Bold;

            _invalidBadge = UiFactory.Rounded(transform, "Drop status", new Color32(218, 65, 60, 255)).rectTransform;
            _invalidBadge.anchorMin = _invalidBadge.anchorMax = new Vector2(.5f, .5f);
            _invalidBadge.sizeDelta = new Vector2(36f, 36f);
            _invalidBadge.anchoredPosition = new Vector2(28, 28);
            AddStroke(-45f);
            AddStroke(45f);

            gameObject.SetActive(false);
        }

        private void AddStroke(float angle)
        {
            var rect = UiFactory.CreateImage(_invalidBadge, "Stroke", Color.white).rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(24, 4);
            rect.localRotation = Quaternion.Euler(0, 0, angle);
        }

        public void Show(int value, Sprite icon = null)
        {
            _flying = false;
            gameObject.SetActive(true);
            _value.text = value.ToString();
            _icon.sprite = icon;
            _icon.enabled = icon != null;
            _value.enabled = icon == null;
            SetValid(true);
            transform.localScale = Vector3.one * 0.85f;
            transform.SetAsLastSibling();
        }

        /// <summary>跟随屏幕指针，同时让拖拽影子留在安全区内。</summary>
        public void SetPosition(Vector2 screenPosition)
        {
            if (_flying) return;
            MoveToScreenPoint(screenPosition);
        }

        // Near the limb the entire projected lot can be narrower than the icon.
        // Keep the cursor on the true pick point and park the icon toward the ocean.
        public void ShowAtTarget(Vector2 point, Vector2 centre, float facing, PlanetArtPresentation art = null)
        {
            float shift = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.43f, .69f, facing));
            transform.localScale = Vector3.one * Mathf.Lerp(.68f, .52f, shift);
            Vector2 pos = point + (centre - point).normalized * (shift * Screen.height * .078f);
            float halfIcon = _rect.rect.width * .5f * _rect.lossyScale.x;
            MoveToScreenPoint(art ? art.AvoidMarkers(pos, halfIcon) : pos);
        }

        private void MoveToScreenPoint(Vector2 screenPosition)
        {
            var parent = (RectTransform)_rect.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, null, out var point))
                return;

            var bounds = parent.rect;
            var halfSize = _rect.rect.size * _rect.localScale.x * 0.5f;
            float halfWidth = Mathf.Min(halfSize.x, bounds.width * 0.5f);
            float halfHeight = Mathf.Min(halfSize.y, bounds.height * 0.5f);
            _rect.localPosition = new Vector3(
                Mathf.Clamp(point.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth),
                Mathf.Clamp(point.y, bounds.yMin + halfHeight, bounds.yMax - halfHeight), 0f);
        }

        public void SetValid(bool valid)
        {
            transform.localScale = Vector3.one * .85f;
            _invalidBadge.gameObject.SetActive(!valid);
            _trim.enabled = valid;
            _body.color = valid ? ValidBody : InvalidBody;
            _value.color = valid ? TextDark : TextLight;
        }

        /// <summary>非法松手：飞回托盘里的骰位。</summary>
        public void FlyBack(Vector2 screenTarget)
        {
            _flying = true;
            _flyFrom = _rect.position;
            _flyTo = screenTarget;
            _flyElapsed = 0f;
        }

        public void Hide()
        {
            _flying = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_flying) return;

            _flyElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_flyElapsed / FlyDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            float arc = 4f * t * (1f - t) * Mathf.Min(Screen.height * .036f,
                Vector2.Distance(_flyFrom, _flyTo) * .14f);

            transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 0.45f, eased);
            MoveToScreenPoint(Vector2.Lerp(_flyFrom, _flyTo, eased) + Vector2.up * arc);

            if (t >= 1f) Hide();
        }
    }
}

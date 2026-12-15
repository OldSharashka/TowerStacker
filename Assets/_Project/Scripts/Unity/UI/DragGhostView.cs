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
        private Image _icon;
        private TextMeshProUGUI _value;

        private RectTransform _badge;
        private Image _badgeBody;
        private RectTransform _shortStroke;
        private RectTransform _longStroke;
        private float _successTime;
        private Vector2 _pointer;
        private bool _flying;
        private Vector2 _flyFrom;
        private Vector2 _flyTo;
        private float _flyElapsed;

        private static readonly Color ValidBody = UiFactory.Paper;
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

            _body = UiFactory.Rounded(transform, "Body", ValidBody);
            _icon = UiFactory.CreateBuildingIcon(transform);
            _value = UiFactory.CreateText(transform, "Value", "1", 44f, TextDark, TextAlignmentOptions.Center);
            _value.fontStyle = FontStyles.Bold;

            _badgeBody = UiFactory.Rounded(transform, "Drop status", InvalidBody);
            _badge = _badgeBody.rectTransform;
            _badge.anchorMin = _badge.anchorMax = new Vector2(.5f, .5f);
            _badge.sizeDelta = new Vector2(36f, 36f);
            _shortStroke = Stroke();
            _longStroke = Stroke();

            gameObject.SetActive(false);
        }

        private RectTransform Stroke()
        {
            var rect = UiFactory.CreateImage(_badge, "Stroke", Color.white).rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            return rect;
        }

        private void SetBadge(bool success)
        {
            _badgeBody.color = success ? new Color32(28, 149, 110, 255) : new Color32(218, 65, 60, 255);
            _badge.anchoredPosition = success ? Vector2.zero : new Vector2(28, 28);
            _shortStroke.sizeDelta = new Vector2(success ? 12 : 24, 4);
            _shortStroke.anchoredPosition = success ? new Vector2(-6, -2) : Vector2.zero;
            _shortStroke.localRotation = Quaternion.Euler(0, 0, -45);
            _longStroke.sizeDelta = new Vector2(success ? 20 : 24, 4);
            _longStroke.anchoredPosition = success ? new Vector2(4, 1) : Vector2.zero;
            _longStroke.localRotation = Quaternion.Euler(0, 0, 45);
            _badge.gameObject.SetActive(true);
        }

        public void ShowZeroSuccess()
        {
            _body.enabled = _value.enabled = _icon.enabled = false;
            transform.localScale = Vector3.one;
            MoveToScreenPoint(_pointer);
            SetBadge(true);
            _successTime = .34f;
        }

        public void Show(int value, Sprite icon = null)
        {
            _flying = false;
            gameObject.SetActive(true);
            _successTime = 0f;
            _body.enabled = true;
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
            _pointer = screenPosition;
            MoveToScreenPoint(screenPosition);
        }

        // Near the limb the entire projected lot can be narrower than the icon.
        // Keep the cursor on the true pick point and park the icon toward the ocean.
        public void ShowAtTarget(Vector2 point, Vector2 centre, float facing)
        {
            float shift = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.43f, .69f, facing));
            transform.localScale = Vector3.one * Mathf.Lerp(.68f, .52f, shift);
            MoveToScreenPoint(point + (centre - point).normalized * (shift * Screen.height * .078f));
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
            if (valid) _badge.gameObject.SetActive(false);
            else if (!_badge.gameObject.activeSelf) SetBadge(false);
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
            if (_successTime > 0f)
            {
                _successTime -= Time.unscaledDeltaTime;
                if (_successTime <= 0f) Hide();
                return;
            }
            if (!_flying) return;

            _flyElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_flyElapsed / FlyDuration);
            float eased = 1f - (1f - t) * (1f - t);

            transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 0.45f, eased);
            MoveToScreenPoint(Vector2.Lerp(_flyFrom, _flyTo, eased));

            if (t >= 1f) Hide();
        }
    }
}

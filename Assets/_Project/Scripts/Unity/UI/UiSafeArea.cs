using UnityEngine;

namespace Tower.Unity.View
{
    [RequireComponent(typeof(RectTransform))]
    internal sealed class UiSafeArea : MonoBehaviour
    {
        private RectTransform area;
        private Canvas canvas;

        private void OnEnable()
        {
            area = (RectTransform)transform;
            canvas = area.parent.GetComponent<Canvas>();
            UpdateBounds();
        }

        private void LateUpdate() => UpdateBounds();

        private void UpdateBounds()
        {
            var viewport = canvas.pixelRect;
            if (viewport.width <= 0 || viewport.height <= 0) return;

            var safe = Screen.safeArea;
            var min = new Vector2(
                Mathf.Clamp01((safe.xMin - viewport.xMin) / viewport.width),
                Mathf.Clamp01((safe.yMin - viewport.yMin) / viewport.height));
            var max = new Vector2(
                Mathf.Clamp01((safe.xMax - viewport.xMin) / viewport.width),
                Mathf.Clamp01((safe.yMax - viewport.yMin) / viewport.height));

            if (min.x >= max.x || min.y >= max.y)
            {
                min = Vector2.zero;
                max = Vector2.one;
            }

            if (area.anchorMin == min && area.anchorMax == max &&
                area.offsetMin == Vector2.zero && area.offsetMax == Vector2.zero) return;
            area.anchorMin = min;
            area.anchorMax = max;
            area.offsetMin = Vector2.zero;
            area.offsetMax = Vector2.zero;
        }
    }
}

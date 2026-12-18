using UnityEngine;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    // Keep the existing scrim at dusk and night. In daylight reserve contrast for the two UI bands.
    [DefaultExecutionOrder(100)]
    internal sealed class TitleBackdrop : BaseMeshEffect
    {
        private static readonly int Weights = Shader.PropertyToID("_TowerHarborLight");
        private static readonly float[] Rows = { 0, .09f, .235f, .765f, .905f, 1 };
        private static readonly float[] Opacity = { .68f, .50f, 0, 0, .85f, 1.08f };
        private float daylight;

        private void LateUpdate()
        {
            float next = Shader.GetGlobalVector(Weights).x;
            if (daylight == next) return;
            daylight = next;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || daylight <= 0) return;
            Rect rect = graphic.GetPixelAdjustedRect();
            vh.Clear();
            for (int i = 0; i < Rows.Length; i++)
            {
                float y = Mathf.Lerp(rect.yMin, rect.yMax, Rows[i]);
                Color tint = graphic.color;
                tint.a *= Mathf.Lerp(1, Opacity[i], daylight);
                vh.AddVert(new Vector3(rect.xMin, y), tint, Vector2.zero);
                vh.AddVert(new Vector3(rect.xMax, y), tint, Vector2.zero);
                if (i == 0) continue;
                int start = (i-1)*2;
                vh.AddTriangle(start, start+2, start+1);
                vh.AddTriangle(start+1, start+2, start+3);
            }
        }
    }
}
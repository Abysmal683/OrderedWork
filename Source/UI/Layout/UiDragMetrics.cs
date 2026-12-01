using UnityEngine;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Derives drag thresholds from the rendered item size instead of fixed
    /// screen pixels. This follows UI scale and works for cards, rows and chips.
    /// </summary>
    public static class UiDragMetrics
    {
        public static float ThresholdFor(Rect item)
        {
            float size = Mathf.Min(item.width, item.height);
            return Mathf.Clamp(size * 0.22f, 6f, 16f);
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace CGD.UI
{
    public static class ScrollRectExtensions
    {
        // Scrolls a vertical list just far enough that `item` is fully inside the viewport, for
        // controls reached by D-pad or keyboard navigation rather than the mouse wheel.
        public static void ScrollIntoView(this ScrollRect scroll, RectTransform item)
        {
            RectTransform content  = scroll.content;
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            if (content == null || !item.IsChildOf(content)) return;

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, item);
            Rect   view   = viewport.rect;

            float shift;
            if (bounds.max.y > view.yMax)      shift = bounds.max.y - view.yMax;
            else if (bounds.min.y < view.yMin) shift = bounds.min.y - view.yMin;
            else return;

            content.anchoredPosition -= new Vector2(0f, shift);
            scroll.velocity = Vector2.zero;
        }
    }
}

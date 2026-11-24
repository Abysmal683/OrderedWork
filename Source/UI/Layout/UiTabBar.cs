using System;
using OrderedWork.UI;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Tab strip whose body starts at the same Y as the native TabDrawer base.
    /// TabDrawer paints the rounded tabs above that base, so callers pass the
    /// content/body top and keep their own inner inset.
    /// </summary>
    public static class UiTabBar
    {
        public static float TabHeight => TabDrawer.TabHeight;

        public static void Draw(Rect bodyTop, string[] labels, int selected, Action<int> onSelect, bool[]? highlights = null)
        {
            OrderedTabStrip.Draw(bodyTop, labels, selected, onSelect, highlights);
        }

        public static void DrawScrollable(Rect bodyTop, string[] labels, int selected,
            Action<int> onSelect, ref int startIndex, int maxVisible = 7, bool[]? highlights = null)
        {
            OrderedTabStrip.DrawScrollable(bodyTop, labels, selected, onSelect, ref startIndex, maxVisible, highlights);
        }
    }
}

using System;
using System.Collections.Generic;
using OrderedWork.UI.Layout;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Thin wrapper around RimWorld's native TabDrawer so ordered Work uses the
    /// same rounded atlas, colors and selected state as vanilla inspect dialogs.
    /// </summary>
    internal static class OrderedTabStrip
    {
        public static void Draw(Rect rect, string[] labels, int selected, Action<int> onSelect, bool[]? highlights = null)
        {
            if (labels == null || labels.Length == 0)
            {
                return;
            }
            List<TabRecord> tabs = new List<TabRecord>(labels.Length);
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                tabs.Add(new TabRecord(labels[i], delegate { onSelect?.Invoke(index); }, i == selected));
            }
            TabDrawer.DrawTabs(rect, tabs, 200f);
            AddTooltips(rect, labels, 0, labels.Length);
            DrawHighlights(rect, highlights, 0, labels.Length);
        }

        private static void DrawHighlights(Rect rect, bool[]? highlights, int startIndex, int count)
        {
            if (highlights == null || highlights.Length == 0 || rect.width <= 0f)
            {
                return;
            }

            if (count <= 0)
            {
                return;
            }

            float tabWidth = rect.width / count;
            for (int index = 0; index < count; index++)
            {
                int source = startIndex + index;
                if (source < 0 || source >= highlights.Length || !highlights[source])
                {
                    continue;
                }

                Widgets.DrawBoxSolid(new Rect(rect.x + tabWidth * index + 3f, rect.yMax - 3f,
                    Mathf.Max(1f, tabWidth - 6f), 3f), UiColors.AvailableHighlight);
            }
        }

        private static void AddTooltips(Rect rect, string[] labels, int startIndex, int count)
        {
            if (labels == null || labels.Length == 0 || count <= 0)
            {
                return;
            }

            float tabWidth = rect.width / count;
            for (int i = 0; i < count; i++)
            {
                int index = startIndex + i;
                if (index < 0 || index >= labels.Length)
                {
                    continue;
                }

                Rect tabRect = new Rect(rect.x + tabWidth * i, rect.y, tabWidth, rect.height);
                TooltipHandler.TipRegion(tabRect,
                    new TipSignal(labels[index], labels[index].GetHashCode()) { delay = 0.35f });
            }
        }

        public static void DrawScrollable(
            Rect rect,
            string[] labels,
            int selected,
            Action<int> onSelect,
            ref int startIndex,
            int maxVisible = 7,
            bool[]? highlights = null)
        {
            if (labels == null || labels.Length == 0)
            {
                return;
            }

            int visibleCount = Mathf.Clamp(maxVisible, 1, labels.Length);
            if (labels.Length <= visibleCount)
            {
                startIndex = 0;
                Draw(rect, labels, selected, onSelect, highlights);
                return;
            }

            startIndex = Mathf.Clamp(startIndex, 0, labels.Length - visibleCount);
            if (selected < startIndex)
            {
                startIndex = selected;
            }
            else if (selected >= startIndex + visibleCount)
            {
                startIndex = selected - visibleCount + 1;
            }

            const float arrowWidth = 24f;
            Rect previous = new Rect(rect.x, rect.y, arrowWidth, rect.height);
            Rect next = new Rect(rect.xMax - arrowWidth, rect.y, arrowWidth, rect.height);
            Rect tabsRect = new Rect(rect.x + arrowWidth + 4f, rect.y,
                Mathf.Max(1f, rect.width - (arrowWidth + 4f) * 2f), rect.height);

            bool moved = false;
            if (Widgets.ButtonText(previous, "◀"))
            {
                startIndex--;
                moved = true;
            }
            if (Widgets.ButtonText(next, "▶"))
            {
                startIndex++;
                moved = true;
            }
            startIndex = Mathf.Clamp(startIndex, 0, labels.Length - visibleCount);
            if (moved)
            {
                OrderedWorkMod.DebugLog("[Tabs] carousel start=" + startIndex + " visible=" + visibleCount
                    + " total=" + labels.Length, OrderedWorkLogCategory.Equipment);
            }

            List<TabRecord> tabs = new List<TabRecord>(visibleCount);
            for (int i = 0; i < visibleCount; i++)
            {
                int index = startIndex + i;
                tabs.Add(new TabRecord(labels[index], delegate { onSelect?.Invoke(index); }, index == selected));
            }
            TabDrawer.DrawTabs(tabsRect, tabs, 200f);

            AddTooltips(tabsRect, labels, startIndex, visibleCount);
            DrawHighlights(tabsRect, highlights, startIndex, visibleCount);
        }
    }
}
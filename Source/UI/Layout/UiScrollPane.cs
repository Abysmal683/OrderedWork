using System;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Shared scroll pane. Tracks are reserved only when the content actually
    /// overflows; otherwise the viewport uses the full module width/height.
    /// </summary>
    internal static class UiScrollPane
    {
        internal static void Draw(Rect outer, ref Vector2 scroll, float contentHeight,
            object owner, Action<Rect> draw, bool handleWheel = true,
            float contentWidth = 0f, bool ctrlWheel = false, bool blockDrag = false)
        {
            // A module drag owns the pointer. Consume MouseDrag before the scroll
            // view can turn it into a panel scroll; child hit-tests still run.
            if (blockDrag && Event.current.type == EventType.MouseDrag)
            {
                Event.current.Use();
            }
            float track = WorkGridScrollView.Thickness;
            const float gap = 4f;
            float width = outer.width;
            float height = outer.height;

            bool vertical = contentHeight > height + 0.1f;
            if (vertical)
            {
                width -= track + gap;
            }

            // Horizontal is determined against the full outer width. The vertical
            // bar must reduce the viewport without inventing horizontal overflow.
            bool horizontal = contentWidth > 0f && contentWidth > outer.width + 0.1f;
            if (horizontal)
            {
                height -= track + gap;
                if (!vertical && contentHeight > height + 0.1f)
                {
                    vertical = true;
                    width -= track + gap;
                    horizontal = contentWidth > outer.width + 0.1f;
                }
            }

            Rect viewport = new Rect(outer.x, outer.y,
                Mathf.Max(0f, width), Mathf.Max(0f, height));
            Rect verticalTrack = new Rect(outer.xMax - track, outer.y, track, viewport.height);
            Rect horizontalTrack = new Rect(outer.x, outer.yMax - track, viewport.width, track);
            Rect view = new Rect(
                0f,
                0f,
                Mathf.Max(viewport.width, horizontal ? contentWidth : viewport.width),
                Mathf.Max(viewport.height, contentHeight));

            if (handleWheel)
            {
                WorkGridScrollView.HandleWheel(outer, viewport, view, ref scroll, ctrlWheel);
            }
            if (vertical)
            {
                WorkGridScrollView.HandleVertical(verticalTrack, viewport, view, ref scroll, owner);
            }
            if (horizontal)
            {
                WorkGridScrollView.HandleHorizontal(horizontalTrack, viewport, view, ref scroll, owner);
            }

            Widgets.BeginScrollView(viewport, ref scroll, view, false);
            try
            {
                draw?.Invoke(view);
            }
            finally
            {
                Widgets.EndScrollView();
            }

            if (vertical)
            {
                WorkGridScrollView.DrawVertical(verticalTrack, viewport, view, ref scroll);
            }
            if (horizontal)
            {
                WorkGridScrollView.DrawHorizontal(horizontalTrack, viewport, view, ref scroll);
            }
        }
    }
}

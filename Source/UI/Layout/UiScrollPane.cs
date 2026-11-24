using System;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Shared scroll pane with independent vertical and optional horizontal tracks.
    /// The tracks live outside the viewport, so they never cover the last row or column.
    /// </summary>
    internal static class UiScrollPane
    {
        internal static void Draw(Rect outer, ref Vector2 scroll, float contentHeight,
            object owner, Action<Rect> draw, bool handleWheel = true, float contentWidth = 0f, bool ctrlWheel = false)
        {
            float track = WorkGridScrollView.Thickness;
            const float gap = 4f;
            bool horizontal = contentWidth > 0f;
            Rect viewport = new Rect(
                outer.x,
                outer.y,
                Mathf.Max(0f, outer.width - track - gap),
                Mathf.Max(0f, outer.height - (horizontal ? track + gap : 0f)));
            Rect verticalTrack = new Rect(outer.xMax - track, outer.y, track, viewport.height);
            Rect horizontalTrack = new Rect(outer.x, outer.yMax - track, viewport.width, track);
            Rect view = new Rect(
                0f,
                0f,
                Mathf.Max(viewport.width, contentWidth),
                Mathf.Max(viewport.height, contentHeight));

            if (handleWheel)
            {
                WorkGridScrollView.HandleWheel(outer, viewport, view, ref scroll, ctrlWheel);
            }
            WorkGridScrollView.HandleVertical(verticalTrack, viewport, view, ref scroll, owner);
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
            WorkGridScrollView.DrawVertical(verticalTrack, viewport, view, ref scroll);
            if (horizontal)
            {
                WorkGridScrollView.DrawHorizontal(horizontalTrack, viewport, view, ref scroll);
            }
        }
    }
}

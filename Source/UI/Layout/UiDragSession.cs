using System;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    public sealed class UiDragSource
    {
        public string Surface = "";
        public string Key = "";
        public int Index = -1;
        public int VisualIndex = -1;
        public Rect Rect;
        public Texture2D? Icon;
        public string Label = "";
    }

    public sealed class UiDragTarget
    {
        public string Surface = "";
        public string Key = "";
        public int Index = -1;
        public int VisualIndex = -1;
        public Rect Rect;
        public bool Valid = true;
        public bool Before;
    }

    /// <summary>
    /// One pointer-owning drag transaction. Surfaces only report geometry and
    /// targets; the session owns arming, threshold, ghost state, parent lock and
    /// the single drop commit.
    /// </summary>
    public sealed class UiDragSession
    {
        public const float MovementThreshold = 8f;
        private const float AutoScrollEdge = 28f;
        private const float AutoScrollSpeed = 260f;

        private UiDragSource? pendingSource;
        private UiDragSource? source;
        private UiDragTarget? target;
        private Vector2 startMouse;
        private Action<float>? scrollBy;
        private Rect scrollViewport;
        private bool hasScrollViewport;

        public bool Armed { get; private set; }
        public bool Active { get; private set; }
        public bool IsAny => Armed || Active;
        public UiDragSource? Source => source;
        public int SourceIndex => source?.Index ?? pendingSource?.Index ?? -1;
        public UiDragTarget? Target => target;
        public bool HasTarget => target != null && target.Valid;
        public Action<UiDragSource, UiDragTarget>? OnDrop { get; set; }
        public UiDragVisualMode VisualMode { get; set; } = UiDragVisualMode.Both;

        public bool Begin(UiDragSource next, Vector2 mouse)
        {
            if (IsAny || next == null || string.IsNullOrEmpty(next.Surface)
                || string.IsNullOrEmpty(next.Key))
            {
                return false;
            }
            pendingSource = next;
            Log.Message("[OrderedWork][Drag] pending " + next.Surface + ":" + next.Key
                + " visual=" + next.VisualIndex + " exec=" + next.Index);
            source = null;
            target = null;
            startMouse = mouse;
            Armed = true;
            Active = false;
            return true;
        }

        public void Hover(UiDragTarget next)
        {
            if (!Armed || (pendingSource == null && source == null) || next == null
                || string.IsNullOrEmpty(next.Surface)
                || string.IsNullOrEmpty(next.Key))
            {
                return;
            }
            UiDragSource origin = source ?? pendingSource!;
            if (!string.Equals(origin.Surface, next.Surface, StringComparison.Ordinal))
            {
                return;
            }
            if ((Event.current.mousePosition - startMouse).sqrMagnitude
                < MovementThreshold * MovementThreshold)
            {
                return;
            }
            if (string.Equals(origin.Key, next.Key, StringComparison.Ordinal)
                && origin.Index == next.Index)
            {
                target = null;
                Active = false;
                source = null;
                pendingSource = null;
                return;
            }
            if (source == null)
            {
                Log.Message("[OrderedWork][Drag] activate " + origin.Surface + ":" + origin.Key
                    + " visual=" + origin.VisualIndex + " exec=" + origin.Index
                    + " -> " + next.Key + " visual=" + next.VisualIndex
                    + " exec=" + next.Index + " before=" + next.Before);
                source = pendingSource;
                pendingSource = null;
            }
            if (target == null || !string.Equals(target.Key, next.Key, StringComparison.Ordinal)
                || target.Index != next.Index || target.Before != next.Before)
            {
                Log.Message("[OrderedWork][Drag] target " + next.Surface + ":" + next.Key
                    + " visual=" + next.VisualIndex + " exec=" + next.Index
                    + " before=" + next.Before);
            }
            target = next;
            Active = true;
        }

        public void Update(Vector2 mouse)
        {
            if (!Armed)
            {
                return;
            }
            if (!Active && Event.current.type == EventType.MouseDrag
                && (mouse - startMouse).sqrMagnitude >= MovementThreshold * MovementThreshold)
            {
                Active = true;
            }
            if (Active)
            {
                AutoScroll(mouse);
            }
        }

        public void BindAutoScroll(Rect viewport, Action<float> scroll)
        {
            scrollViewport = viewport;
            scrollBy = scroll;
            hasScrollViewport = true;
        }

        public bool Complete()
        {
            bool committed = false;
            if (Active && source != null && target != null && target.Valid
                && !(string.Equals(source.Surface, target.Surface, StringComparison.Ordinal)
                    && string.Equals(source.Key, target.Key, StringComparison.Ordinal)
                    && source.Index == target.Index))
            {
                OnDrop?.Invoke(source, target);
                committed = true;
            }
            Log.Message("[OrderedWork][Drag] complete committed=" + committed
                + " armed=" + Armed + " active=" + Active);
            Clear();
            return committed;
        }

        public void Cancel()
        {
            if (IsAny) Log.Message("[OrderedWork][Drag] cancel");
            Clear();
        }

        public bool IsSource(string surface, string key, int index = -1)
        {
            return source != null
                && string.Equals(source.Surface, surface, StringComparison.Ordinal)
                && string.Equals(source.Key, key, StringComparison.Ordinal)
                && (index < 0 || source.Index == index);
        }

        public bool IsTarget(string surface, string key, int index = -1)
        {
            return target != null && target.Valid
                && string.Equals(target.Surface, surface, StringComparison.Ordinal)
                && string.Equals(target.Key, key, StringComparison.Ordinal)
                && (index < 0 || target.Index == index);
        }

        public void DrawFloatingGhost(Vector2 mouse)
        {
            if (!Active || source == null)
            {
                return;
            }
            UiDragGhost.DrawFloating(source.Icon, source.Label, mouse);
        }

        private void AutoScroll(Vector2 mouse)
        {
            if (!hasScrollViewport || scrollBy == null || !scrollViewport.Contains(mouse))
            {
                return;
            }
            float delta = 0f;
            if (mouse.y < scrollViewport.y + AutoScrollEdge)
            {
                delta = -AutoScrollSpeed * Time.unscaledDeltaTime;
            }
            else if (mouse.y > scrollViewport.yMax - AutoScrollEdge)
            {
                delta = AutoScrollSpeed * Time.unscaledDeltaTime;
            }
            if (delta != 0f)
            {
                scrollBy(delta);
            }
        }

        private void Clear()
        {
            pendingSource = null;
            source = null;
            target = null;
            Armed = false;
            Active = false;
            scrollBy = null;
            hasScrollViewport = false;
        }
    }

    public enum UiDragVisualMode
    {
        Floating,
        DropSlot,
        Both
    }
}

using System;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Minimal row drag: only tracks source/target indices and before/after.
    /// Content, visuals and commit live outside this class.
    /// </summary>
    public sealed class UiDragState
    {
        private readonly string name;
        private int sourceIndex = -1;
        private int targetIndex = -1;
        private string? sourceKey;
        private string? targetKey;
        private bool targetBefore;
        private bool active;

        public UiDragState(string name = "row")
        {
            this.name = name;
        }

        public bool IsAny => sourceIndex >= 0;
        public bool Active => active;
        public int SourceIndex => sourceIndex;
        public int TargetIndex => targetIndex;
        public string? SourceKey => sourceKey;
        public string? TargetKey => targetKey;
        public bool TargetBefore => targetBefore;

        public bool Begin(int index, string key, Vector2 mouse)
        {
            if (IsAny)
            {
                return false;
            }
            sourceIndex = index;
            sourceKey = key;
            targetIndex = -1;
            targetKey = null;
            active = false;
            Log.Message("[OrderedWork][RowDrag:" + name + "] begin index=" + index
                + " key=" + key);
            return true;
        }

        public bool Begin(int index, Vector2 mouse)
        {
            return Begin(index, "", mouse);
        }

        public void Hover(int index, bool before, Vector2 mouse)
        {
            Hover(index, "", before, mouse);
        }

        public void Hover(int index, string key, bool before, Vector2 mouse)
        {
            if (sourceIndex < 0)
            {
                return;
            }
            if (index == sourceIndex || (!string.IsNullOrEmpty(key)
                && string.Equals(key, sourceKey, StringComparison.Ordinal)))
            {
                targetIndex = -1;
                targetKey = null;
                active = false;
                return;
            }
            if (!active || targetIndex != index || targetBefore != before)
            {
                Log.Message("[OrderedWork][RowDrag:" + name + "] target index=" + index
                    + " key=" + key + " before=" + before);
            }
            targetIndex = index;
            targetKey = key;
            targetBefore = before;
            active = true;
        }

        public bool Complete(out int source, out int target, out bool before)
        {
            bool moved = Complete(out source, out target, out _, out _, out before);
            return moved;
        }

        public bool Complete(out int source, out int target, out string? sourceValue,
            out string? targetValue, out bool before)
        {
            source = sourceIndex;
            target = targetIndex;
            sourceValue = sourceKey;
            targetValue = targetKey;
            before = targetBefore;
            bool keysDiffer = string.IsNullOrEmpty(sourceKey)
                || string.IsNullOrEmpty(targetKey)
                || !string.Equals(sourceKey, targetKey, StringComparison.Ordinal);
            bool moved = active && sourceIndex >= 0 && targetIndex >= 0
                && sourceIndex != targetIndex && keysDiffer;
            if (sourceIndex >= 0)
            {
                Log.Message("[OrderedWork][RowDrag:" + name + "] complete moved=" + moved
                    + " source=" + source + ":" + sourceValue
                    + " target=" + target + ":" + targetValue + " before=" + before);
            }
            Clear();
            return moved;
        }

        public void Cancel()
        {
            if (IsAny)
            {
                Log.Message("[OrderedWork][RowDrag:" + name + "] cancel source=" + sourceIndex);
            }
            Clear();
        }

        public bool IsSource(int index)
        {
            return sourceIndex == index;
        }

        public bool IsTarget(int index)
        {
            return active && targetIndex == index;
        }

        private void Clear()
        {
            sourceIndex = -1;
            targetIndex = -1;
            sourceKey = null;
            targetKey = null;
            targetBefore = false;
            active = false;
        }
    }
}

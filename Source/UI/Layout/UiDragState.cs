using System;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    public readonly struct UiDragTarget
    {
        public readonly int Index;
        public readonly string Key;
        public readonly bool Before;

        public UiDragTarget(int index, string key, bool before)
        {
            Index = index;
            Key = key;
            Before = before;
        }
    }

    /// <summary>Immutable outcome of one completed drag transaction.</summary>
    public readonly struct UiDragResult
    {
        public readonly int SourceIndex;
        public readonly string SourceKey;
        public readonly int TargetIndex;
        public readonly string TargetKey;
        public readonly bool Before;
        public readonly bool Moved;

        public UiDragResult(int sourceIndex, string sourceKey, int targetIndex,
            string targetKey, bool before, bool moved)
        {
            SourceIndex = sourceIndex;
            SourceKey = sourceKey;
            TargetIndex = targetIndex;
            TargetKey = targetKey;
            Before = before;
            Moved = moved;
        }
    }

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
            OrderedWorkMod.DebugLog("[OrderedWork][RowDrag:" + name + "] begin index=" + index
                + " key=" + key, OrderedWorkLogCategory.WorkControl);
            return true;
        }

        public void Hover(UiDragTarget target, Vector2 mouse)
        {
            if (sourceIndex < 0)
            {
                return;
            }
            if (target.Index == sourceIndex || (!string.IsNullOrEmpty(target.Key)
                && string.Equals(target.Key, sourceKey, StringComparison.Ordinal)))
            {
                targetIndex = -1;
                targetKey = null;
                active = false;
                return;
            }
            if (!active || targetIndex != target.Index || targetBefore != target.Before)
            {
                OrderedWorkMod.DebugLog("[OrderedWork][RowDrag:" + name + "] target index=" + target.Index
                    + " key=" + target.Key + " before=" + target.Before, OrderedWorkLogCategory.WorkControl);
            }
            targetIndex = target.Index;
            targetKey = target.Key;
            targetBefore = target.Before;
            active = true;
        }

        public bool TryComplete(out UiDragResult result)
        {
            int source = sourceIndex;
            int target = targetIndex;
            string? sourceValue = sourceKey;
            string? targetValue = targetKey;
            bool before = targetBefore;
            bool keysDiffer = string.IsNullOrEmpty(sourceValue)
                || string.IsNullOrEmpty(targetValue)
                || !string.Equals(sourceValue, targetValue, StringComparison.Ordinal);
            bool moved = active && source >= 0 && target >= 0
                && source != target && keysDiffer;
            result = new UiDragResult(source, sourceValue ?? "", target,
                targetValue ?? "", before, moved);
            if (source >= 0)
            {
                OrderedWorkMod.DebugLog("[OrderedWork][RowDrag:" + name + "] complete moved=" + moved
                    + " source=" + source + ":" + sourceValue
                    + " target=" + target + ":" + targetValue + " before=" + before, OrderedWorkLogCategory.WorkControl);
            }
            Clear();
            return moved;
        }

        public void Cancel()
        {
            if (IsAny)
            {
                OrderedWorkMod.DebugLog("[OrderedWork][RowDrag:" + name + "] cancel source=" + sourceIndex, OrderedWorkLogCategory.WorkControl);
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

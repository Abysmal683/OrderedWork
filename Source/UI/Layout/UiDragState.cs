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
        public bool TargetBefore => targetBefore;

        public bool Begin(int index, Vector2 mouse)
        {
            if (IsAny)
            {
                return false;
            }
            sourceIndex = index;
            targetIndex = -1;
            active = false;
            Log.Message("[OrderedWork][RowDrag:" + name + "] begin index=" + index);
            return true;
        }

        public void Hover(int index, bool before, Vector2 mouse)
        {
            if (sourceIndex < 0)
            {
                return;
            }
            if (index == sourceIndex)
            {
                targetIndex = -1;
                active = false;
                return;
            }
            if (!active || targetIndex != index || targetBefore != before)
            {
                Log.Message("[OrderedWork][RowDrag:" + name + "] target index=" + index
                    + " before=" + before);
            }
            targetIndex = index;
            targetBefore = before;
            active = true;
        }

        public bool Complete(out int source, out int target, out bool before)
        {
            source = sourceIndex;
            target = targetIndex;
            before = targetBefore;
            bool moved = active && sourceIndex >= 0 && targetIndex >= 0
                && sourceIndex != targetIndex;
            if (sourceIndex >= 0)
            {
                Log.Message("[OrderedWork][RowDrag:" + name + "] complete moved=" + moved
                    + " source=" + source + " target=" + target + " before=" + before);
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
            targetBefore = false;
            active = false;
        }
    }
}

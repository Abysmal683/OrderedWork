using UnityEngine;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Shared quantity-button modifier: x1, Shift x10, Ctrl x100, both x1000.
    /// Every inventory counter uses this so editor and pawn views cannot drift.
    /// </summary>
    public static class UiQuantityStep
    {
        public static int Current()
        {
            int step = 1;
            if (Event.current.shift)
            {
                step *= 10;
            }
            if (Event.current.control)
            {
                step *= 100;
            }
            return step;
        }
    }
}

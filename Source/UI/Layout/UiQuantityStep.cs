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
            if (UiKeyBindings.Shift)
            {
                step *= 10;
            }
            if (UiKeyBindings.Control)
            {
                step *= 100;
            }
            return step;
        }
    }
}

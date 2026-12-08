using UnityEngine;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Shared quantity-button modifier: x1, Increment10x, Increment100x, both x1000.
    /// Every inventory counter uses this so editor and pawn views cannot drift.
    /// </summary>
    public static class UiQuantityStep
    {
        public static int Current()
        {
            int step = 1;
            if (UiKeyBindings.Increment10x)
            {
                step *= 10;
            }
            if (UiKeyBindings.Increment100x)
            {
                step *= 100;
            }
            return step;
        }
    }
}

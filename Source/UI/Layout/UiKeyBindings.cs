using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Central access to vanilla key bindings. UI code must never hardcode WASD,
    /// digits or modifier keys; KeyPrefs keeps user remaps working.
    /// </summary>
    internal static class UiKeyBindings
    {
        internal static bool IsDown(KeyBindingDef? def)
        {
            if (def == null || KeyPrefs.KeyPrefsData == null) return false;
            return IsBoundDown(def, KeyPrefs.BindingSlot.A)
                || IsBoundDown(def, KeyPrefs.BindingSlot.B);
        }

        internal static bool IsEvent(Event? current, KeyBindingDef? def)
        {
            if (current == null || def == null || KeyPrefs.KeyPrefsData == null)
            {
                return false;
            }
            return IsBoundEvent(current, def, KeyPrefs.BindingSlot.A)
                || IsBoundEvent(current, def, KeyPrefs.BindingSlot.B);
        }

        internal static bool QueueOrder => IsDown(KeyBindingDefOf.QueueOrder);

        internal static bool Increment10x => IsDown(KeyBindingDefOf.ModifierIncrement_10x);

        internal static bool Increment100x => IsDown(KeyBindingDefOf.ModifierIncrement_100x);

        /// <summary>Actual Shift modifier used by vanilla multi-selection.</summary>
        internal static bool SelectMultiple => Event.current != null && Event.current.shift;

        private static bool IsBoundDown(KeyBindingDef def, KeyPrefs.BindingSlot slot)
        {
            KeyCode key = KeyPrefs.KeyPrefsData.GetBoundKeyCode(def, slot);
            return key != KeyCode.None && Input.GetKey(key);
        }

        private static bool IsBoundEvent(Event current, KeyBindingDef def,
            KeyPrefs.BindingSlot slot)
        {
            KeyCode key = KeyPrefs.KeyPrefsData.GetBoundKeyCode(def, slot);
            return key != KeyCode.None && current.keyCode == key;
        }
    }
}

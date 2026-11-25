using System;

namespace OrderedWork.Core
{
    /// <summary>
    /// Exclusive selection context of the equipment editor.
    /// Only one source can drive the Available panel at a time.
    /// </summary>
    public enum EquipmentEditorContextKind
    {
        None = 0,
        Cell = 1,
        Weapon = 2,
        Inventory = 3
    }

    /// <summary>
    /// Single owner of the editor's exclusive selection context.
    /// Exactly one of Cell, Weapon or Inventory may be active, so every panel reads
    /// this state instead of keeping its own copy of the reset rules.
    /// </summary>
    public sealed class EquipmentEditorContext
    {
        public EquipmentEditorContextKind Kind { get; private set; } = EquipmentEditorContextKind.None;

        /// <summary>Selected non-cell entry (weapon or inventory), or null.</summary>
        public string? GlobalEntryKey { get; private set; }

        /// <summary>True when the Added panel shows the global execution order.</summary>
        public bool AddedGlobal { get; private set; } = true;

        public bool IsCell => Kind == EquipmentEditorContextKind.Cell;
        public bool IsWeapon => Kind == EquipmentEditorContextKind.Weapon;
        public bool IsInventory => Kind == EquipmentEditorContextKind.Inventory;

        /// <summary>Full reset: no context, no entry and the global Added scope.</summary>
        public void Reset()
        {
            Kind = EquipmentEditorContextKind.None;
            GlobalEntryKey = null;
            AddedGlobal = true;
        }

        /// <summary>
        /// Tab changes drop the exclusive context but keep the Added scope, matching
        /// the editor: the user can stay on the Local list between tabs.
        /// </summary>
        public void ResetForTabChange()
        {
            Kind = EquipmentEditorContextKind.None;
            GlobalEntryKey = null;
        }

        /// <summary>Clears the exclusive context and sets the Added scope.</summary>
        public void ClearSelection(bool addedGlobal)
        {
            Kind = EquipmentEditorContextKind.None;
            GlobalEntryKey = null;
            AddedGlobal = addedGlobal;
        }

        /// <summary>
        /// Applies a cell selection result. Selecting a cell clears any stale weapon or
        /// inventory entry; selecting no cell falls back to the global Added scope.
        /// </summary>
        public void SelectCell(bool anyCells)
        {
            Kind = anyCells ? EquipmentEditorContextKind.Cell : EquipmentEditorContextKind.None;
            GlobalEntryKey = null;
            AddedGlobal = !anyCells;
        }

        public void SelectWeapon(string? entryKey)
        {
            Kind = EquipmentEditorContextKind.Weapon;
            GlobalEntryKey = entryKey;
            AddedGlobal = false;
        }

        public void SelectInventory(string? entryKey)
        {
            Kind = EquipmentEditorContextKind.Inventory;
            GlobalEntryKey = entryKey;
            AddedGlobal = false;
        }

        /// <summary>Toggles the weapon picker. Returns true when it is now active.</summary>
        public bool ToggleWeapon(string? entryKey)
        {
            if (Kind == EquipmentEditorContextKind.Weapon)
            {
                Kind = EquipmentEditorContextKind.None;
                GlobalEntryKey = null;
                AddedGlobal = true;
                return false;
            }

            SelectWeapon(entryKey);
            return true;
        }

        /// <summary>Toggles the inventory picker. Returns true when it is now active.</summary>
        public bool ToggleInventory()
        {
            if (Kind == EquipmentEditorContextKind.Inventory)
            {
                Kind = EquipmentEditorContextKind.None;
                GlobalEntryKey = null;
                AddedGlobal = true;
                return false;
            }

            SelectInventory(null);
            return true;
        }

        /// <summary>
        /// Selects an entry from the global Added list. Cell entries become the cell
        /// context; weapon and inventory entries become their own exclusive context.
        /// </summary>
        public void SelectGlobalEntry(EquipmentEditorContextKind kind, string? entryKey)
        {
            if (kind != EquipmentEditorContextKind.Cell
                && kind != EquipmentEditorContextKind.Weapon
                && kind != EquipmentEditorContextKind.Inventory)
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            Kind = kind;
            GlobalEntryKey = entryKey;
            AddedGlobal = false;
        }

        /// <summary>Re-derives the cell context after cells were removed from the set.</summary>
        public void SyncCellKind(bool anyCells)
        {
            if (Kind == EquipmentEditorContextKind.Cell)
            {
                Kind = anyCells ? EquipmentEditorContextKind.Cell : EquipmentEditorContextKind.None;
            }

            if (!anyCells)
            {
                AddedGlobal = true;
            }
        }

        /// <summary>Clears the weapon picker after its slot was removed.</summary>
        public void ClearWeaponContext(bool anyCells)
        {
            if (Kind == EquipmentEditorContextKind.Weapon)
            {
                Kind = anyCells ? EquipmentEditorContextKind.Cell : EquipmentEditorContextKind.None;
                GlobalEntryKey = null;
            }

            AddedGlobal = true;
        }

        public void SetAddedGlobal(bool value)
        {
            AddedGlobal = value;
        }
    }
}

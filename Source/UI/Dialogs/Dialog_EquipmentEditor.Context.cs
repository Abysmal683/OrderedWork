using System.Linq;
using OrderedWork.Core;

namespace OrderedWork.UI
{
    public sealed partial class Dialog_EquipmentEditor
    {
        // Single owner of the exclusive selection context. Panels read these proxies
        // instead of keeping their own weapon/inventory/global flags.
        private readonly EquipmentEditorContext context = new EquipmentEditorContext();

        private bool weaponPicker => context.IsWeapon;
        private bool inventoryPicker => context.IsInventory;
        private string? selectedGlobalEntryKey => context.GlobalEntryKey;
        private bool addedGlobal => context.AddedGlobal;

        private void ResetContextForSetLoad()
        {
            context.Reset();
            selectedGlobalRowKey = null;
            ClearInventoryDragState();
        }

        private void ResetContextForTabChange()
        {
            context.ResetForTabChange();
            ClearInventoryDragState();
        }

        /// <summary>
        /// Applies a cell selection. Selecting a cell clears any stale weapon or
        /// inventory entry so the Available panel cannot keep the wrong context.
        /// </summary>
        private void EnterCellContext(string? metadataDefName)
        {
            context.SelectCell(selectedCells.Count > 0);
            metadataState.SelectedDefName = metadataDefName;
            search = "";
        }

        private void ToggleWeaponContext(EquipmentEntry? entry, string? metadataDefName)
        {
            if (context.ToggleWeapon(entry?.Key))
            {
                selectedCells.Clear();
                weaponSearch = "";
                metadataState.SelectedDefName = metadataDefName;
            }
        }

        private void EnterInventoryContext(EquipmentEntry? entry, string? metadataDefName)
        {
            selectedCells.Clear();
            context.SelectInventory(entry?.Key);
            metadataState.SelectedDefName = metadataDefName;
        }

        private void ToggleInventoryContext()
        {
            context.ToggleInventory();
            inventorySearch = "";
        }

        private void EnterGlobalEntryContext(EquipmentEntry entry)
        {
            equipmentDrag.Cancel();
            if (entry.Kind == EquipmentEntryKind.ApparelCell)
            {
                selectedCells.Clear();
                selectedCells.Add(entry.Cell);
                context.SelectGlobalEntry(EquipmentEditorContextKind.Cell, null);
                SelectTabForCell(entry.Cell);
                CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                metadataState.SelectedDefName = rule?.Alternatives.OrderBy(value => value.Priority).FirstOrDefault()?.DefName;
            }
            else if (entry.Kind == EquipmentEntryKind.Weapon)
            {
                selectedCells.Clear();
                context.SelectGlobalEntry(EquipmentEditorContextKind.Weapon, entry.Key);
                metadataState.SelectedDefName = set?.PrimaryEquipmentAlternatives?.FirstOrDefault();
            }
            else
            {
                selectedCells.Clear();
                context.SelectGlobalEntry(EquipmentEditorContextKind.Inventory, entry.Key);
                metadataState.SelectedDefName = entry.DefName;
            }
        }

        private void ClearWeaponContextAfterRemoval()
        {
            context.ClearWeaponContext(selectedCells.Count > 0);
            metadataState.SelectedDefName = null;
        }

        private void SyncCellContextAfterRemoval()
        {
            context.SyncCellKind(selectedCells.Count > 0);
        }
    }
}

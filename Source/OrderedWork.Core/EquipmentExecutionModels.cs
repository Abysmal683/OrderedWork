using System;
using System.Collections.Generic;

namespace OrderedWork.Core
{
    public enum EquipmentEntryKind
    {
        ApparelCell = 0,
        Weapon = 1,
        InventoryItem = 2
    }

    /// <summary>
    /// One ordered execution entry. Apparel cells, the primary weapon and inventory
    /// items share this representation so the global list has one order.
    /// </summary>
    public sealed class EquipmentEntry
    {
        public EquipmentEntryKind Kind { get; set; }
        public ApparelSlotKey Cell { get; set; }
        public string DefName { get; set; } = "";

        public string Key
        {
            get
            {
                switch (Kind)
                {
                    case EquipmentEntryKind.ApparelCell:
                        return "cell:" + Cell.BodyDefName + "|" + Cell.BodyPartGroupDefName + "|" + Cell.ApparelLayerDefName;
                    case EquipmentEntryKind.Weapon:
                        return "weapon";
                    default:
                        return "inventory:" + (DefName ?? "");
                }
            }
        }

        public void Normalize()
        {
            DefName = (DefName ?? "").Trim();
            if (Kind == EquipmentEntryKind.ApparelCell && !Cell.IsValid)
            {
                Kind = EquipmentEntryKind.InventoryItem;
                DefName = "";
            }
            if (Kind == EquipmentEntryKind.Weapon)
            {
                Cell = default;
                DefName = "";
            }
        }
    }
}

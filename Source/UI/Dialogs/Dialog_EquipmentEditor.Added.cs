using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    public sealed partial class Dialog_EquipmentEditor
    {        private void DrawAdded(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, Mathf.Max(0f, area.width - 164f), 20f),
                T("OrderedWork.Equipment.Editor.Added", "Added"));
            Rect toggle = new Rect(area.xMax - 78f, area.y, 78f, 20f);
            if (UiButtonBar.Button(toggle, addedGlobal
                    ? T("OrderedWork.Equipment.Editor.Global", "Global")
                    : T("OrderedWork.Equipment.Editor.Local", "Local")))
            {
                ClearInventoryDragState();
                context.SetAddedGlobal(!context.AddedGlobal);
            }
            if (addedGlobal && set != null)
            {
                Rect groupButton = new Rect(area.xMax - 156f, area.y, 74f, 20f);
                bool grouped = EquipmentSetEditing.IsGroupedByPrimary(set);
                if (UiButtonBar.Button(groupButton, T("OrderedWork.Equipment.Editor.Group", "Group"), !grouped,
                    grouped ? T("OrderedWork.Equipment.Editor.GroupDone", "Already grouped by primary apparel.") : null))
                {
                    if (EquipmentSetEditing.GroupByPrimary(set))
                    {
                        dirty = true;
                        addedSearch = "";
                    }
                }
            }

            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            addedSearch = UiSearchField.Draw(searchRect, addedSearch,
                T("OrderedWork.Equipment.Editor.SearchAdded", "Search added apparel."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, Mathf.Max(0f, area.height - 50f));
            if (addedGlobal)
            {
                DrawAddedGlobal(list);
            }
            else
            {
                DrawAddedLocal(list);
            }
        }

        private readonly UiDragState addedGlobalDrag = new UiDragState("global");
        private readonly UiDragState addedLocalCellDrag = new UiDragState("cell");
        private readonly UiDragState addedLocalWeaponDrag = new UiDragState("weapon");
        private readonly UiDragState addedLocalGroupDrag = new UiDragState("group");
        private readonly UiDragState addedLocalGroupHeaderDrag = new UiDragState("group-header");
        private ApparelSlotKey? addedLocalGroupCell;
        private string? selectedGlobalRowKey;
        private float lastGlobalClickAt;
        private string? lastGlobalClickKey;
    }
}
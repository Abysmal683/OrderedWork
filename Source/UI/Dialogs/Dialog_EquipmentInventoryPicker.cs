using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Localization;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Generic def picker for the pawn's required-inventory view. It deliberately
    /// lists one row per ThingDef, unlike the real inventory view which keeps exact
    /// copies and quality/material identity.
    /// </summary>
    public sealed class Dialog_EquipmentInventoryPicker : Window
    {
        private readonly Action<string> onPick;
        private string search = "";
        private Vector2 scroll;

        public Dialog_EquipmentInventoryPicker(Action<string> onPick)
        {
            this.onPick = onPick;
            doCloseX = true;
            doCloseButton = false;
            resizeable = true;
            draggable = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize => new Vector2(560f, 460f);

        public override void DoWindowContents(Rect inRect)
        {
            Rect content = UiInset.All(inRect, 10f);
            UiRows rows = new UiRows(content, 24f, 6f);
            Text.Font = GameFont.Medium;
            Widgets.Label(rows.Next(28f),
                OrderedWorkText.T("OrderedWork.Equipment.InventoryAddRequired",
                    "Add required item"));
            Text.Font = GameFont.Small;

            search = UiSearchField.Draw(rows.Next(24f), search,
                OrderedWorkText.T("OrderedWork.Equipment.InventorySearchRequired",
                    "Search inventory items."));

            string term = (search ?? "").Trim();
            List<ThingDef> candidates = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def.EverHaulable && !def.IsCorpse)
                .Where(def => string.IsNullOrEmpty(term)
                    || def.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(def => def.label)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .Take(300)
                .ToList();

            Rect list = rows.Remaining;
            if (candidates.Count == 0)
            {
                Widgets.Label(list, OrderedWorkText.T("OrderedWork.Equipment.InventoryNoMatch",
                    "No inventory items match."));
                return;
            }

            float rowHeight = UiCard.RowHeight(false);
            UiScrollPane.Draw(list, ref scroll,
                Mathf.Max(list.height, candidates.Count * (rowHeight + 4f) + 4f), this,
                delegate(Rect view)
                {
                    UiRows listRows = new UiRows(view, rowHeight, 4f);
                    foreach (ThingDef def in candidates)
                    {
                        Rect row = listRows.Next();
                        string tip = def.LabelCap + "\n\n" + def.description
                            + "\n\n" + OrderedWorkText.T(
                                "OrderedWork.Equipment.InventoryPickRequiredTip",
                                "Add this item to the pawn's required inventory.");
                        if (UiCard.Draw(row, def.LabelCap.ToString(), def.defName, false,
                            def.uiIcon, tip))
                        {
                            onPick?.Invoke(def.defName);
                            Close();
                            return;
                        }
                    }
                });
        }
    }
}

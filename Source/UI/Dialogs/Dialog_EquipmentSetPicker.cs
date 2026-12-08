using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>Searchable set picker used when assigning a role from a pawn tab.</summary>
    public sealed class Dialog_EquipmentSetPicker : Window
    {
        private readonly List<EquipmentSet> sets;
        private readonly Action<EquipmentSet> onPick;
        private readonly Func<EquipmentSet?>? create;
        private readonly string title;
        private string search = "";
        private Vector2 scroll;

        public Dialog_EquipmentSetPicker(string title, IEnumerable<EquipmentSet> sets,
            Action<EquipmentSet> onPick, Func<EquipmentSet?>? create = null)
        {
            this.create = create;
            this.title = title;
            this.sets = sets?.Where(value => value != null).ToList() ?? new List<EquipmentSet>();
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
            Widgets.Label(rows.Next(28f), title);
            Text.Font = GameFont.Small;

            search = UiSearchField.Draw(rows.Next(24f), search,
                OrderedWorkText.T("OrderedWork.Equipment.SearchSets", "Search saved sets."));
            if (create != null)
            {
                Rect createRect = rows.Next(24f);
                if (UiButtonBar.Button(createRect,
                    OrderedWorkText.T("OrderedWork.Equipment.NewSet", "New set"), true,
                    OrderedWorkText.T("OrderedWork.Equipment.NewSetHint",
                        "Create and assign a new set here.")))
                {
                    EquipmentSet? created = create();
                    if (created != null)
                    {
                        onPick?.Invoke(created);
                        Close();
                        return;
                    }
                }
            }

            string term = (search ?? "").Trim();
            List<EquipmentSet> filtered = sets
                .Where(set => string.IsNullOrEmpty(term)
                    || set.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(set => set.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            Rect list = rows.Remaining;
            if (filtered.Count == 0)
            {
                Widgets.Label(list, OrderedWorkText.T("OrderedWork.Equipment.NoSets",
                    "No saved sets match."));
                return;
            }

            float rowHeight = UiCard.RowHeight(false);
            UiScrollPane.Draw(list, ref scroll,
                Mathf.Max(list.height, filtered.Count * (rowHeight + 4f) + 4f), this,
                delegate(Rect view)
                {
                    UiRows listRows = new UiRows(view, rowHeight, 4f);
                    foreach (EquipmentSet set in filtered)
                    {
                        Rect row = listRows.Next();
                        if (UiCard.Draw(row, set.Name, null, false, null,
                            OrderedWorkText.T("OrderedWork.Equipment.AssignSetHint",
                                "Assign this set to the role.")))
                        {
                            onPick?.Invoke(set);
                            Close();
                            return;
                        }
                    }
                });
        }
    }
}

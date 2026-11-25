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
    {        private void DrawAvailable(Rect area)
        {
            if (inventoryPicker)
            {
                DrawInventoryCandidates(area);
                return;
            }
            if (weaponPicker)
            {
                DrawWeaponCandidates(area);
                return;
            }

            Widgets.Label(new Rect(area.x, area.y, area.width, 20f), T("OrderedWork.Equipment.Editor.Available", "Available"));
            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            search = UiSearchField.Draw(searchRect, search, T("OrderedWork.Equipment.Editor.SearchTip", "Search apparel."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, area.height - 50f);

            bool hasCell = selectedCells.Count > 0;
            List<CellRule> rules = SelectedRules();
            HashSet<string> added = new HashSet<string>(
                rules.SelectMany(rule => rule.Alternatives).Select(value => value.DefName),
                StringComparer.Ordinal);
            string term = (search ?? "").Trim();
            List<ThingDef> candidates = catalog.Footprints.Values
                .Where(footprint => !hasCell || footprint.Cells.Any(selectedCells.Contains))
                .Where(footprint => catalog.AllowedApparel.Contains(footprint.DefName))
                .Where(footprint => !added.Contains(footprint.DefName))
                .Select(footprint => DefDatabase<ThingDef>.GetNamedSilentFail(footprint.DefName))
                .Where(def => def != null)
                .Where(def => string.IsNullOrEmpty(term)
                    || def.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(def => set == null || set.PrimaryEquipmentAlternatives == null
                    || !set.PrimaryEquipmentAlternatives.Contains(def.defName))
                .OrderBy(def => def.label)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .Take(200)
                .ToList();

            UiScrollPane.Draw(list, ref availableScroll, Mathf.Max(list.height, candidates.Count * 32f + 4f), availableScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                foreach (ThingDef def in candidates)
                {
                    Rect row = rows.Next();
                    if (Mouse.IsOver(row))
                    {
                        previewDefName = def.defName;
                        metadataState.HoverDefName = def.defName;
                        if (catalog.Footprints.TryGetValue(def.defName, out ApparelFootprint? footprint))
                        {
                            previewCells = new HashSet<ApparelSlotKey>(footprint.Cells);
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
                    {
                        AddAlternative(def.defName);
                        Event.current.Use();
                        break;
                    }
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                        && Event.current.clickCount >= 2 && row.Contains(Event.current.mousePosition))
                    {
                        AddAlternative(def.defName);
                        Event.current.Use();
                        break;
                    }

                    if (UiCard.Draw(row, def.LabelCap, null, false, ApparelIconResolver.IconOf(def.defName),
                        Mouse.IsOver(row) ? BuildApparelTooltip(def.defName, null, 0, 0) : null, ItemOutline(def.defName), ItemFill(def.defName)))
                    {
                        metadataState.SelectedDefName = def.defName;
                    }
                }
            }, true, Mathf.Max(list.width, 280f));
        }

        private void AddAlternative(string defName)
        {
            if (set == null || !catalog.Footprints.TryGetValue(defName, out ApparelFootprint? footprint))
            {
                return;
            }

            if (EquipmentSetEditing.AddByFootprint(set, footprint))
            {
                if (selectedCells.Count == 0)
                {
                    ApparelSlotKey? first = footprint.Cells.FirstOrDefault();
                    if (first.HasValue)
                    {
                        selectedCells.Add(first.Value);
                    }
                }
                dirty = true;
                search = "";
            }
        }

        private Color? ItemFill(string defName)
        {
            if (metadataState.Compare && string.Equals(metadataState.CompareDefName, defName, StringComparison.Ordinal))
            {
                return UiColors.CompareBlueFill;
            }
            return string.Equals(metadataState.SelectedDefName, defName, StringComparison.Ordinal)
                ? UiColors.PinnedGreen
                : null;
        }

        private Color? ItemOutline(string defName)
        {
            if (metadataState.Compare && string.Equals(metadataState.CompareDefName, defName, StringComparison.Ordinal))
            {
                return UiColors.CompareBlue;
            }
            if (string.Equals(metadataState.SelectedDefName, defName, StringComparison.Ordinal))
            {
                return UiColors.SelectionGreen;
            }
            if (string.Equals(metadataState.HoverDefName, defName, StringComparison.Ordinal))
            {
                return UiColors.AvailableHighlight;
            }
            return null;
        }

        private void DrawMetadata(Rect area)
        {
            EquipmentMetadataPanel.Draw(area, set, catalog, metadataState);
        }
    }
}

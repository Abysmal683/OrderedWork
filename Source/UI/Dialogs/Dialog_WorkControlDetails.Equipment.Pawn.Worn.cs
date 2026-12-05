using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private bool showWornView;
        private Vector2 equipmentWornScroll;
        private readonly object wornScrollOwner = new object();

        private void DrawWornView(Rect area, EquipmentCatalogSnapshot catalog)
        {
            List<Apparel> worn = (pawn.apparel?.WornApparel ?? new List<Apparel>())
                .Where(value => value != null)
                .OrderBy(value => value.def.apparel.LastLayer.drawOrder)
                .ThenBy(value => value.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (worn.Count == 0)
            {
                Widgets.Label(area, T("OrderedWork.Equipment.NoWornApparel",
                    "No worn apparel."));
                return;
            }

            float rowHeight = 52f;
            UiScrollPane.Draw(area, ref equipmentWornScroll,
                Mathf.Max(area.height, worn.Count * (rowHeight + 4f) + 4f), wornScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, rowHeight, 4f);
                    foreach (Apparel apparel in worn)
                    {
                        Rect row = rows.Next();
                        Widgets.DrawBoxSolid(row, UiColors.Card);
                        Widgets.DrawBox(row, 1);
                        bool hovered = Mouse.IsOver(row)
                            || row.Contains(Event.current.mousePosition);
                        if (hovered)
                        {
                            Color previous = GUI.color;
                            GUI.color = UiColors.AvailableHighlight;
                            Widgets.DrawBox(row, 2);
                            GUI.color = previous;
                        }

                        Rect icon = new Rect(row.x + 5f, row.y + 5f, 40f,
                            row.height - 10f);
                        Widgets.ThingIcon(icon, apparel, 1f, null, false, 1f, false);
                        float textX = icon.xMax + 7f;
                        float textWidth = Mathf.Max(0f, row.xMax - textX - 7f);
                        Widgets.LabelEllipses(new Rect(textX, row.y + 3f, textWidth, 20f),
                            apparel.LabelCap.ToString());
                        string details = QualityLabel(apparel);
                        Widgets.LabelEllipses(new Rect(textX, row.y + 22f, textWidth, 20f),
                            details);

                        string cells = WornCellsLabel(apparel, catalog);
                        bool forced = IsVanillaForced(apparel);
                        Text.Font = GameFont.Tiny;
                        Color oldColor = GUI.color;
                        if (forced)
                        {
                            GUI.color = UiColors.Forced;
                        }
                        Widgets.Label(new Rect(textX, row.y + 37f, textWidth, 12f),
                            cells + (forced ? "  ·  L" : ""));
                        GUI.color = oldColor;
                        Text.Font = GameFont.Small;

                        string tooltip = apparel.LabelCap + "\n" + details
                            + "\n" + cells;
                        if (forced)
                        {
                            tooltip += "\n" + T("OrderedWork.Equipment.Forced",
                                "Forced / locked");
                        }
                        TooltipHandler.TipRegion(row, tooltip);

                        if (Event.current.type == EventType.MouseDown
                            && Event.current.button == 1
                            && (Mouse.IsOver(row) || row.Contains(Event.current.mousePosition)))
                        {
                            OpenWornMenu(apparel, catalog);
                            Event.current.Use();
                            return;
                        }
                        if (Widgets.ButtonInvisible(row))
                        {
                            SelectWornCells(apparel, catalog);
                        }
                    }
                }, true);
        }

        private string WornCellsLabel(Apparel apparel, EquipmentCatalogSnapshot catalog)
        {
            if (!catalog.Footprints.TryGetValue(apparel.def.defName,
                out ApparelFootprint? footprint) || footprint == null)
            {
                return T("OrderedWork.Equipment.NoCells", "No apparel cells.");
            }
            return string.Join(", ", footprint.Cells.Select(CellName));
        }

        private void SelectWornCells(Apparel apparel, EquipmentCatalogSnapshot catalog)
        {
            selectedPawnCells.Clear();
            if (catalog.Footprints.TryGetValue(apparel.def.defName,
                out ApparelFootprint? footprint) && footprint != null)
            {
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    selectedPawnCells.Add(cell);
                }
            }
            addableMode = selectedPawnCells.Count > 0
                ? AddableMode.CellFilter
                : AddableMode.Wear;
            equipmentAddCandidates = null;
            equipmentAddCacheTick = -1;
        }

        private void OpenWornMenu(Apparel apparel, EquipmentCatalogSnapshot catalog)
        {
            bool forced = IsVanillaForced(apparel);
            string target = apparel.LabelCap.ToString();
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption(T("OrderedWork.Equipment.SelectWornCells",
                    "Select cells"), delegate { SelectWornCells(apparel, catalog); }),
                new FloatMenuOption(forced
                        ? string.Format(T("OrderedWork.Equipment.UnlockEquipment",
                            "Unlock {0}"), target)
                        : string.Format(T("OrderedWork.Equipment.LockEquipment",
                            "Lock {0}"), target),
                    delegate
                    {
                        pawn.outfits?.forcedHandler?.SetForced(apparel, !forced);
                        InventoriesChanged();
                    }),
                new FloatMenuOption(T("OrderedWork.Equipment.MoveWornToInventory",
                    "Move to inventory"),
                    delegate { RemoveWorn(apparel, true); }),
                new FloatMenuOption(T("OrderedWork.Equipment.DropWorn",
                    "Drop on the ground"),
                    delegate { RemoveWorn(apparel, false); }),
                new FloatMenuOption(T("OrderedWork.Equipment.InfoCard",
                    "Info card"),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_InfoCard(apparel, null));
                    })
            };
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}

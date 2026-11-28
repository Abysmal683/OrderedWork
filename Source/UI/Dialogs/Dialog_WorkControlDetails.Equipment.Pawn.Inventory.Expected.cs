using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Data;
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
        private sealed class ExpectedInventoryEntry
        {
            public ThingDef Def = null!;
            public int Sets;
            public int Override;
            public int Target;
            public int Actual;
            public InventoryRetentionMode Mode;
        }

        private bool equipmentInventoryExpectedView;
        private Vector2 equipmentInventoryExpectedScroll;
        private readonly object inventoryExpectedScrollOwner = new object();

        private void DrawExpectedInventory(Rect area, PawnWorkOrder? entry,
            EquipmentEffectivePlan? plan)
        {
            Rect viewToggle = new Rect(area.x, area.y, 68f, 20f);
            if (UiButtonBar.Button(viewToggle,
                T("OrderedWork.Equipment.InventoryView.Required", "Required"), true,
                T("OrderedWork.Equipment.InventoryView.RequiredTip",
                    "Show what the sets and this pawn require the pawn to retain.")))
            {
                equipmentInventoryExpectedView = false;
                equipmentInventoryScroll = Vector2.zero;
            }

            List<ExpectedInventoryEntry> entries = BuildExpectedInventory(plan, entry);
            Rect header = new Rect(area.x + 72f, area.y,
                Mathf.Max(0f, area.width - 76f), 22f);
            Widgets.Label(header,
                T("OrderedWork.Equipment.InventoryRequired", "Required inventory") + " · "
                + entries.Count);
            TooltipHandler.TipRegion(header,
                T("OrderedWork.Equipment.InventoryRequiredTip",
                    "Sets are summed first. The pawn override adjusts that total; Fixed trims surplus only while undrafted."));

            Rect list = new Rect(area.x, area.y + 24f, area.width,
                Mathf.Max(0f, area.height - 24f));
            float gridWidth = Mathf.Max(0f, list.width - 16f);
            Rect gridArea = new Rect(0f, 0f, gridWidth, list.height);
            int columns = UiFlowGrid.Columns(gridArea);
            float size = UiFlowGrid.CellSize(gridArea, columns);
            float contentHeight = UiFlowGrid.ContentHeight(entries.Count + 1, columns, size);
            UiScrollPane.Draw(list, ref equipmentInventoryExpectedScroll, contentHeight,
                inventoryExpectedScrollOwner, delegate(Rect view)
                {
                    DrawExpectedAddTile(UiFlowGrid.Cell(view, 0, columns, size), entry);
                    for (int i = 0; i < entries.Count; i++)
                    {
                        DrawExpectedInventoryCard(
                            UiFlowGrid.Cell(view, 1 + i, columns, size), entries[i], entry);
                    }
                });
        }

        private List<ExpectedInventoryEntry> BuildExpectedInventory(EquipmentEffectivePlan? plan,
            PawnWorkOrder? entry)
        {
            List<ExpectedInventoryEntry> result = new List<ExpectedInventoryEntry>();
            if (plan == null)
            {
                return result;
            }

            PruneOrphanInventoryOverrides(entry, plan);
            foreach (string defName in plan.Inventory.Keys.OrderBy(value => value,
                StringComparer.Ordinal))
            {
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def == null)
                {
                    continue;
                }
                int sets = plan.InventoryFromSets.TryGetValue(defName, out int setCount)
                    ? setCount
                    : 0;
                int value = plan.InventoryFromOverrides.TryGetValue(defName, out int delta)
                    ? delta
                    : 0;
                if (sets <= 0 && value <= 0)
                {
                    continue;
                }
                result.Add(new ExpectedInventoryEntry
                {
                    Def = def,
                    Sets = sets,
                    Override = value,
                    Target = Math.Max(0, sets + value),
                    Actual = pawn.inventory?.innerContainer?.TotalStackCountOfDef(def) ?? 0,
                    Mode = plan.InventoryModes.TryGetValue(defName, out InventoryRetentionMode mode)
                        ? mode
                        : InventoryRetentionMode.Dynamic
                });
            }
            return result;
        }

        private void PruneOrphanInventoryOverrides(PawnWorkOrder? entry,
            EquipmentEffectivePlan plan)
        {
            if (entry?.equipmentOverrides == null)
            {
                return;
            }
            int removed = entry.equipmentOverrides.RemoveAll(value => value != null
                && value.kind == "inventory"
                && value.count <= 0
                && !plan.InventoryFromSets.ContainsKey(value.defName));
            if (removed > 0)
            {
                TouchEquipmentOverrides(entry);
            }
        }

        private void DrawExpectedAddTile(Rect card, PawnWorkOrder? entry)
        {
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Color previous = GUI.color;
            bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
            GUI.color = hovered ? UiColors.AvailableHighlight : Color.white;
            Widgets.DrawBox(card, hovered ? 2 : 1);
            GUI.color = previous;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(card, "+");
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(card,
                T("OrderedWork.Equipment.InventoryAddRequiredTip",
                    "Add a required item. The pawn will search for the best available copy."));
            if (Widgets.ButtonInvisible(card) && entry != null)
            {
                Find.WindowStack.Add(new Dialog_EquipmentInventoryPicker(defName =>
                {
                    AddInventoryOverride(entry, defName);
                    equipmentInventoryExpectedScroll = Vector2.zero;
                }));
            }
        }

        private void DrawExpectedInventoryCard(Rect card, ExpectedInventoryEntry item,
            PawnWorkOrder? entry)
        {
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Widgets.DrawBox(card, 1);
            bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
            if (hovered)
            {
                Color hoverColor = GUI.color;
                GUI.color = UiColors.AvailableHighlight;
                Widgets.DrawBox(card, 2);
                GUI.color = hoverColor;
            }

            Rect icon = new Rect(card.x + 4f, card.y + 16f,
                Mathf.Max(0f, card.width - 8f), Mathf.Max(0f, card.height - 34f));
            GUI.DrawTexture(icon, item.Def.uiIcon, ScaleMode.ScaleToFit, true);
            string name = item.Def.LabelCap.ToString();
            string modeLabel = item.Mode == InventoryRetentionMode.Fixed
                ? T("OrderedWork.Equipment.InventoryMode.Fixed", "Fixed")
                : T("OrderedWork.Equipment.InventoryMode.Dynamic", "Dynamic");
            TooltipHandler.TipRegion(card, name
                + "\n" + T("OrderedWork.Equipment.InventorySets", "Sets") + ": " + item.Sets
                + "\n" + T("OrderedWork.Equipment.InventoryOverride", "Override") + ": "
                    + (item.Override >= 0 ? "+" : "") + item.Override
                + "\n" + T("OrderedWork.Equipment.InventoryTarget", "Target") + ": " + item.Target
                + "\n" + T("OrderedWork.Equipment.InventoryActual", "Actual") + ": " + item.Actual
                + "\n" + T("OrderedWork.Equipment.Quantity", "Quantity") + ": "
                    + T("OrderedWork.Equipment.QuantityStepTip",
                        "Shift x10 · Ctrl x100 · Ctrl+Shift x1000.")
                + "\n" + T("OrderedWork.Equipment.InventoryMode", "Mode") + ": " + modeLabel
                + "\n" + (item.Mode == InventoryRetentionMode.Fixed
                    ? T("OrderedWork.Equipment.InventoryMode.FixedTip",
                        "Keeps the exact target while undrafted and trims surplus.")
                    : T("OrderedWork.Equipment.InventoryMode.DynamicTip",
                        "Never trims surplus; only tops up the target while undrafted.")));

            Rect modeRect = new Rect(card.x + 2f, card.y + 2f, 18f, 14f);
            Color modeColor = item.Mode == InventoryRetentionMode.Fixed
                ? UiColors.SelectionGreen
                : UiColors.WarningText;
            Color previous = GUI.color;
            GUI.color = modeColor;
            Widgets.DrawBoxSolid(modeRect, modeColor);
            GUI.color = Color.black;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(modeRect, modeLabel.Substring(0, 1));
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = previous;
            Text.Font = GameFont.Small;
            if (Widgets.ButtonInvisible(modeRect) && entry != null)
            {
                SetInventoryMode(entry, item.Def.defName,
                    item.Mode == InventoryRetentionMode.Fixed
                        ? InventoryRetentionMode.Dynamic
                        : InventoryRetentionMode.Fixed);
                return;
            }

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperRight;
            Color countColor = GUI.color;
            GUI.color = item.Actual < item.Target
                ? UiColors.WarningText
                : UiColors.SelectionGreen;
            Widgets.Label(new Rect(card.xMax - 32f, card.y + 1f, 30f, 14f),
                CompactCount(item.Target));
            GUI.color = countColor;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            Rect minus = new Rect(card.x + 4f, card.yMax - 19f, 19f, 16f);
            Rect plus = new Rect(card.xMax - 23f, card.yMax - 19f, 19f, 16f);
            int step = UiQuantityStep.Current();
            if (UiButtonBar.Button(minus, "−", entry != null,
                T("OrderedWork.Equipment.InventoryDecrease",
                    "Decrease the pawn override. Shift x10, Ctrl x100, both x1000."))
                && entry != null)
            {
                AdjustInventoryOverride(entry, item.Def.defName, -step);
            }
            if (UiButtonBar.Button(plus, "+", entry != null,
                T("OrderedWork.Equipment.InventoryIncrease",
                    "Increase the pawn override. Shift x10, Ctrl x100, both x1000."))
                && entry != null)
            {
                AdjustInventoryOverride(entry, item.Def.defName, step);
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition))
                && entry != null)
            {
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption(
                        T("OrderedWork.Equipment.RemoveInventoryOverride",
                            "Remove pawn override"),
                        delegate { RemoveInventoryOverride(entry, item.Def.defName); }),
                    new FloatMenuOption(T("OrderedWork.Equipment.InfoCard", "Info card"),
                        delegate
                        {
                            Find.WindowStack.Add(new Dialog_InfoCard(item.Def));
                        })
                }));
                Event.current.Use();
            }
        }

        private static string CompactCount(int value)
        {
            if (value >= 10000)
            {
                return "9999+";
            }
            return value.ToString();
        }

        private PawnEquipmentOverride? FindInventoryOverride(PawnWorkOrder entry,
            string defName)
        {
            return entry.equipmentOverrides.FirstOrDefault(value => value != null
                && value.kind == "inventory"
                && string.Equals(value.defName, defName, StringComparison.Ordinal));
        }

        private void AddInventoryOverride(PawnWorkOrder entry, string defName)
        {
            PawnEquipmentOverride? value = FindInventoryOverride(entry, defName);
            if (value == null)
            {
                value = new PawnEquipmentOverride
                {
                    kind = "inventory",
                    defName = defName,
                    count = 1,
                    mode = InventoryRetentionMode.Dynamic
                };
                entry.equipmentOverrides.Add(value);
            }
            else
            {
                value.count++;
                value.forbidden = false;
            }
            TouchEquipmentOverrides(entry);
        }

        private void AdjustInventoryOverride(PawnWorkOrder entry, string defName, int delta)
        {
            PawnEquipmentOverride? value = FindInventoryOverride(entry, defName);
            if (value == null)
            {
                value = new PawnEquipmentOverride
                {
                    kind = "inventory",
                    defName = defName,
                    count = delta,
                    mode = InventoryRetentionMode.Dynamic
                };
                entry.equipmentOverrides.Add(value);
            }
            else
            {
                value.count += delta;
                value.forbidden = false;
            }
            TouchEquipmentOverrides(entry);
        }

        private void SetInventoryMode(PawnWorkOrder entry, string defName,
            InventoryRetentionMode mode)
        {
            PawnEquipmentOverride? value = FindInventoryOverride(entry, defName);
            if (value == null)
            {
                value = new PawnEquipmentOverride
                {
                    kind = "inventory",
                    defName = defName,
                    count = 0,
                    mode = mode
                };
                entry.equipmentOverrides.Add(value);
            }
            else
            {
                value.mode = mode;
            }
            TouchEquipmentOverrides(entry);
        }

        private void RemoveInventoryOverride(PawnWorkOrder entry, string defName)
        {
            entry.equipmentOverrides.RemoveAll(value => value != null
                && value.kind == "inventory"
                && string.Equals(value.defName, defName, StringComparison.Ordinal));
            TouchEquipmentOverrides(entry);
        }

        private void TouchEquipmentOverrides(PawnWorkOrder entry)
        {
            entry.NormalizePolicy();
            entry.orderVersion++;
            equipmentPawnPlanCache = null;
            equipmentPawnPlanTick = -1;
        }
    }
}

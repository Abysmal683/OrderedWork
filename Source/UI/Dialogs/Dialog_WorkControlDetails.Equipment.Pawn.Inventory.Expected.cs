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
        private readonly UiDragSession requiredInventoryDrag = new UiDragSession();

        private void ClearExpectedDragState()
        {
            requiredInventoryDrag.Cancel();
        }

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
                ClearExpectedDragState();
            }

            List<ExpectedInventoryEntry> entries = BuildExpectedInventory(plan);
            if (entry != null && entry.inventoryOrder.Count == 0)
            {
                entry.inventoryOrder = entries.Select(value => value.Def.defName).ToList();
            }
            requiredInventoryDrag.Update(Event.current.mousePosition);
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
                }, true, 0f, false, requiredInventoryDrag.IsAny);
            if (Event.current.type != EventType.MouseUp)
            {
                requiredInventoryDrag.DrawFloatingGhost(Event.current.mousePosition);
            }
        }

        private List<ExpectedInventoryEntry> BuildExpectedInventory(EquipmentEffectivePlan? plan)
        {
            List<ExpectedInventoryEntry> result = new List<ExpectedInventoryEntry>();
            if (plan == null)
            {
                return result;
            }

            foreach (InventoryPlanEntry item in plan.InventoryEntries)
            {
                if (item == null || string.IsNullOrEmpty(item.DefName))
                {
                    continue;
                }
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(item.DefName);
                if (def == null || (item.FromSets <= 0 && item.Delta <= 0 && !item.Forbidden))
                {
                    continue;
                }
                result.Add(new ExpectedInventoryEntry
                {
                    Def = def,
                    Sets = item.FromSets,
                    Override = item.Delta,
                    Target = item.Target,
                    Actual = pawn.inventory?.innerContainer?.TotalStackCountOfDef(def) ?? 0,
                    Mode = item.Mode
                });
            }
            return result;
        }

        private void DrawExpectedAddTile(Rect card, PawnWorkOrder? entry)
        {
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Color previous = GUI.color;
            bool hovered = Mouse.IsOver(card);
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
            if (Mouse.IsOver(card))
            {
                windowDragBlocked = true;
            }
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Widgets.DrawBox(card, 1);
            bool hovered = Mouse.IsOver(card);
            bool dragTarget = requiredInventoryDrag.IsTarget(
                "required-inventory", item.Def.defName);
            if (hovered || dragTarget)
            {
                Color hoverColor = GUI.color;
                GUI.color = dragTarget ? UiColors.SelectionGreen : UiColors.AvailableHighlight;
                Widgets.DrawBox(card, 2);
                GUI.color = hoverColor;
            }
            if (dragTarget)
            {
                UiDragGhost.DrawVerticalInsertion(card,
                    requiredInventoryDrag.Target?.Before ?? true);
            }

            Rect icon = new Rect(card.x + 4f, card.y + 16f,
                Mathf.Max(0f, card.width - 8f), Mathf.Max(0f, card.height - 34f));
            if (item.Def.uiIcon != null)
            {
                GUI.DrawTexture(icon, item.Def.uiIcon, ScaleMode.ScaleToFit, true);
            }
            string name = item.Def.LabelCap.ToString();
            string modeLabel = item.Mode == InventoryRetentionMode.Fixed
                ? T("OrderedWork.Equipment.InventoryMode.Fixed", "Fixed")
                : T("OrderedWork.Equipment.InventoryMode.Dynamic", "Dynamic");
            if (!requiredInventoryDrag.Active)
            {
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
            }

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
            bool overControls = Mouse.IsOver(modeRect) || Mouse.IsOver(minus)
                || Mouse.IsOver(plus);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                && Mouse.IsOver(card) && !overControls && entry != null
                && !requiredInventoryDrag.IsAny)
            {
                requiredInventoryDrag.Begin(new UiDragSource
                {
                    Surface = "required-inventory",
                    Key = item.Def.defName,
                    Index = 0,
                    Rect = card,
                    Icon = item.Def.uiIcon,
                    Label = item.Def.LabelCap.ToString()
                }, Event.current.mousePosition);
            }
            else if (requiredInventoryDrag.Armed && Mouse.IsOver(card)
                && !requiredInventoryDrag.IsSource("required-inventory", item.Def.defName))
            {
                requiredInventoryDrag.Hover(new UiDragTarget
                {
                    Surface = "required-inventory",
                    Key = item.Def.defName,
                    Index = 0,
                    Rect = card,
                    Before = Mouse.IsOver(new Rect(card.x, card.y,
                        card.width / 2f, card.height))
                });
            }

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
                && (Mouse.IsOver(card))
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
            // Register the card as a GUI control so the parent Window's whole-panel
            // drag cannot steal the pointer. The return value is intentionally unused.
            Widgets.ButtonInvisible(card);
        }

        private void CompleteExpectedDrag(PawnWorkOrder? entry)
        {
            if (entry != null && requiredInventoryDrag.Active
                && requiredInventoryDrag.Source != null
                && requiredInventoryDrag.Target != null)
            {
                MoveExpectedInventoryOrder(entry,
                    requiredInventoryDrag.Source.Key,
                    requiredInventoryDrag.Target.Key,
                    requiredInventoryDrag.Target.Before);
            }
            requiredInventoryDrag.Cancel();
        }

        private void MoveExpectedInventoryOrder(PawnWorkOrder? entry, string from,
            string to, bool before)
        {
            if (entry == null || string.Equals(from, to, StringComparison.Ordinal))
            {
                return;
            }
            List<string> order = entry.inventoryOrder;
            if (!order.Contains(from))
            {
                order.Add(from);
            }
            if (!order.Contains(to))
            {
                order.Add(to);
            }
            int fromIndex = order.IndexOf(from);
            int toIndex = order.IndexOf(to);
            if (fromIndex < 0 || toIndex < 0)
            {
                return;
            }
            if (!before)
            {
                toIndex++;
            }
            if (fromIndex < toIndex)
            {
                toIndex--;
            }
            if (toIndex < 0 || toIndex > order.Count)
            {
                return;
            }
            string value = order[fromIndex];
            order.RemoveAt(fromIndex);
            order.Insert(toIndex, value);
            TouchEquipmentOverrides(entry);
        }

        private static string CompactCount(int value)
        {
            return value >= 10000 ? "9999+" : value.ToString();
        }
    }
}

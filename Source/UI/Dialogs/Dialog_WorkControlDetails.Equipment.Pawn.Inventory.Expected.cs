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
            public int Equipped;
            public bool HasDemand;
            public bool IsPrimary;
            public InventoryRetentionMode Mode;
        }

        private bool equipmentInventoryExpectedView;
        private Vector2 equipmentInventoryExpectedScroll;
        private readonly object inventoryExpectedScrollOwner = new object();
        private readonly UiDragState requiredCardDrag = new UiDragState("required-card");

        private void ClearExpectedDragState()
        {
            requiredCardDrag.Cancel();
        }

        private void DrawExpectedInventory(Rect area, PawnWorkOrder? entry,
            EquipmentEffectivePlan? plan)
        {
            float modeWidth = Mathf.Min(68f, Mathf.Max(0f, area.width));
            Rect viewToggle = new Rect(area.x, area.y, modeWidth, 20f);
            if (UiButtonBar.ButtonEllipsis(viewToggle,
                T("OrderedWork.Equipment.InventoryView.Required", "Required"), true,
                T("OrderedWork.Equipment.InventoryView.RequiredTip",
                    "Show what the sets and this pawn require the pawn to retain.")))
            {
                equipmentInventoryExpectedView = false;
                equipmentInventoryScroll = Vector2.zero;
                ClearExpectedDragState();
            }

            List<ExpectedInventoryEntry> entries = BuildExpectedInventory(plan);
            if (Event.current.type == EventType.MouseUp
                && requiredCardDrag.TryComplete(out UiDragResult requiredDrop))
            {
                if (entry != null)
                {
                    MoveExpectedInventoryOrder(entry, requiredDrop);
                }
            }
            if (entry != null && entry.inventoryOrder.Count == 0)
            {
                entry.inventoryOrder = entries.Select(value => value.Def.defName).ToList();
            }
            Rect header = new Rect(area.x + modeWidth + 4f, area.y,
                Mathf.Max(0f, area.width - modeWidth - 4f), 22f);
            if (header.width > 0f)
            {
                Widgets.LabelEllipses(header,
                    T("OrderedWork.Equipment.InventoryRequired", "Required inventory") + " · "
                    + entries.Count);
            }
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
                            UiFlowGrid.Cell(view, 1 + i, columns, size), 1 + i,
                            entries[i], entry);
                    }
                }, true, 0f, false, requiredCardDrag.IsAny);

            if (requiredCardDrag.Active && requiredCardDrag.SourceKey != null)
            {
                ThingDef? dragDef = DefDatabase<ThingDef>.GetNamedSilentFail(
                    requiredCardDrag.SourceKey);
                if (dragDef != null)
                {
                    UiDragGhost.DrawFloating(dragDef.uiIcon, dragDef.LabelCap.ToString(),
                        Event.current.mousePosition);
                }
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
                bool isPrimary = item.Equipped > 0
                    || string.Equals(plan.PrimaryEquipmentDefName, item.DefName,
                        StringComparison.Ordinal);
                if (def == null || (!item.HasDemand && !isPrimary))
                {
                    continue;
                }
                result.Add(new ExpectedInventoryEntry
                {
                    Def = def,
                    Sets = item.Tags,
                    Override = item.Override,
                    Target = item.Target,
                    Actual = item.Carried + item.Equipped,
                    Equipped = item.Equipped,
                    HasDemand = item.HasDemand,
                    IsPrimary = isPrimary,
                    Mode = item.Mode
                });
            }
            string? primaryDef = plan.PrimaryEquipmentDefName
                ?? pawn.equipment?.Primary?.def?.defName;
            if (!string.IsNullOrWhiteSpace(primaryDef)
                && !result.Any(value => string.Equals(value.Def.defName, primaryDef,
                    StringComparison.Ordinal)))
            {
                ThingDef? primaryThing = DefDatabase<ThingDef>.GetNamedSilentFail(primaryDef);
                if (primaryThing != null)
                {
                    bool equipped = string.Equals(pawn.equipment?.Primary?.def?.defName,
                        primaryDef, StringComparison.Ordinal);
                    result.Add(new ExpectedInventoryEntry
                    {
                        Def = primaryThing,
                        Target = 0,
                        Actual = equipped ? 1 : 0,
                        Equipped = equipped ? 1 : 0,
                        IsPrimary = true
                    });
                }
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

        private void DrawExpectedInventoryCard(Rect card, int index,
            ExpectedInventoryEntry item, PawnWorkOrder? entry)
        {
            if (Mouse.IsOver(card))
            {
                windowDragBlocked = true;
            }
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Widgets.DrawBox(card, 1);
            bool hovered = Mouse.IsOver(card);
            bool dragTarget = requiredCardDrag.IsTarget(index);
            if (hovered || dragTarget)
            {
                Color hoverColor = GUI.color;
                GUI.color = dragTarget ? UiColors.SelectionGreen : UiColors.AvailableHighlight;
                Widgets.DrawBox(card, 2);
                GUI.color = hoverColor;
            }

            Rect icon = new Rect(card.x + 4f, card.y + 16f,
                Mathf.Max(0f, card.width - 8f), Mathf.Max(0f, card.height - 34f));
            if (item.Def.uiIcon != null)
            {
                GUI.DrawTexture(icon, item.Def.uiIcon, ScaleMode.ScaleToFit, true);
            }
            string name = item.Def.LabelCap.ToString();
            string marker = item.IsPrimary
                ? (item.Equipped > 0 ? "P" : "G")
                : "F";
            if (!requiredCardDrag.Active)
            {
                TooltipHandler.TipRegion(card, name
                + "\n" + T("OrderedWork.Equipment.InventorySets", "Sets") + ": " + item.Sets
                + "\n" + T("OrderedWork.Equipment.InventoryOverride", "Override") + ": "
                    + (item.Override >= 0 ? "+" : "") + item.Override
                + "\n" + T("OrderedWork.Equipment.InventoryTarget", "Target") + ": " + item.Target
                + "\n" + T("OrderedWork.Equipment.InventoryActual", "Actual") + ": " + item.Actual
                + "\n" + T("OrderedWork.Equipment.InventoryEquipped", "Equipped") + ": "
                    + item.Equipped
                + "\n" + T("OrderedWork.Equipment.Quantity", "Quantity") + ": "
                    + T("OrderedWork.Equipment.QuantityStepTip",
                        "Shift x10 · Ctrl x100 · Ctrl+Shift x1000.")
                + "\n" + (item.IsPrimary
                    ? T("OrderedWork.Equipment.InventoryPrimaryMarker",
                        "P: primary equipped. G: primary ghost; the equipped primary counts toward the target.")
                    : T("OrderedWork.Equipment.InventoryMode.FixedTip",
                        "Fixed: keeps the exact target while undrafted and trims surplus.")));
            }

            Rect modeRect = new Rect(card.x + 2f, card.y + 2f, 18f, 14f);
            Color modeColor = item.IsPrimary
                ? (item.Equipped > 0 ? UiColors.SelectionGreen : UiColors.WarningText)
                : UiColors.SelectionGreen;
            Color previous = GUI.color;
            GUI.color = modeColor;
            Widgets.DrawBoxSolid(modeRect, modeColor);
            GUI.color = Color.black;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(modeRect, marker);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = previous;
            Text.Font = GameFont.Small;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperRight;
            Color countColor = GUI.color;
            GUI.color = item.Actual < item.Target
                ? UiColors.WarningText
                : UiColors.SelectionGreen;
            if (item.Target > 0)
            {
                Widgets.Label(new Rect(card.xMax - 32f, card.y + 1f, 30f, 14f),
                    CompactCount(item.Target));
            }
            GUI.color = countColor;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            Rect minus = new Rect(card.x + 4f, card.yMax - 19f, 19f, 16f);
            Rect plus = new Rect(card.xMax - 23f, card.yMax - 19f, 19f, 16f);
            bool overControls = Mouse.IsOver(modeRect) || Mouse.IsOver(minus)
                || Mouse.IsOver(plus);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                && Mouse.IsOver(card) && !overControls && entry != null
                && !requiredCardDrag.IsAny)
            {
                requiredCardDrag.Begin(index, item.Def.defName,
                    Event.current.mousePosition);
            }
            else if (requiredCardDrag.IsAny && Mouse.IsOver(card)
                && index != requiredCardDrag.SourceIndex)
            {
                requiredCardDrag.Hover(new UiDragTarget(index, item.Def.defName,
                        Event.current.mousePosition.x < card.center.x),
                    Event.current.mousePosition);
                if (Event.current.type == EventType.MouseDrag)
                {
                    Event.current.Use();
                }
            }
            if (dragTarget)
            {
                UiDragGhost.DrawInsertion(card, UiDragAxis.Vertical, requiredCardDrag.TargetBefore);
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

        private void MoveExpectedInventoryOrder(PawnWorkOrder? entry,
            UiDragResult result)
        {
            int sourceIndex = result.SourceIndex;
            int targetIndex = result.TargetIndex;
            if (entry == null || sourceIndex < 0 || targetIndex < 0
                || string.Equals(result.SourceKey, result.TargetKey, StringComparison.Ordinal))
            {
                return;
            }
            string from = result.SourceKey;
            string to = result.TargetKey;
            if (from.Length == 0 || to.Length == 0)
            {
                return;
            }
            List<string> order = entry.inventoryOrder;
            if (!order.Contains(from)) order.Add(from);
            if (!order.Contains(to)) order.Add(to);
            int fromIndex = order.IndexOf(from);
            int toIndex = order.IndexOf(to);
            if (fromIndex < 0 || toIndex < 0 || fromIndex == toIndex)
            {
                return;
            }
            int insert = result.Before ? toIndex : toIndex + 1;
            if (fromIndex < insert) insert--;
            string value = order[fromIndex];
            order.RemoveAt(fromIndex);
            order.Insert(insert, value);
            TouchEquipmentOverrides(entry);
            Log.Message("[OrderedWork][RowDrag:required-card] apply moved=True"
                + " source=" + from + ":" + sourceIndex
                + " target=" + to + ":" + targetIndex
                + " before=" + result.Before);
        }

        private static string CompactCount(int value)
        {
            return value >= 10000 ? "9999+" : value.ToString();
        }
    }
}

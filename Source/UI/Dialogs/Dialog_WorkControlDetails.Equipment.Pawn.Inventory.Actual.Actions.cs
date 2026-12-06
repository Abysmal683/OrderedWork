using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Data;
using OrderedWork.Localization;
using OrderedWork.Services;
using RimWorld;
using UnityEngine;
using OrderedWork.UI.Layout;
using Verse;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private void OpenInventoryMenu(InventoryEntry entry)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (entry.IsWeapon)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.EquipInventoryWeapon", "Equip weapon"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipFromInventory(pawn,
                                (ThingWithComps)entry.Thing, UiKeyBindings.QueueOrder,
                                lockAfterEquip: true))
                        {
                            Messages.Message(T("OrderedWork.Equipment.InventoryEquipFailed",
                                "Could not equip that inventory weapon."),
                                MessageTypeDefOf.RejectInput, false);
                            return;
                        }

                    }));
            }
            if (entry.Thing is Apparel apparel)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.EquipInventoryApparel", "Wear apparel"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipApparelFromInventory(pawn, apparel, true, UiKeyBindings.QueueOrder))
                        {
                            Messages.Message(T("OrderedWork.Equipment.EquipDirectFailed",
                                "Could not queue the Wear job."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.WearAndDrop", "Wear and drop replaced"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipApparelFromInventory(pawn, apparel, false, UiKeyBindings.QueueOrder))
                        {
                            Messages.Message(T("OrderedWork.Equipment.EquipDirectFailed",
                                "Could not queue the Wear job."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    }));
            }
            CompUsable? usable = entry.Thing.TryGetComp<CompUsable>();
            if (usable != null)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.Use", "Use"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropInventory(pawn, entry.Thing, 1)
                            || !usable.CanBeUsedBy(pawn, true, true).Accepted)
                        {
                            Messages.Message(T("OrderedWork.Equipment.UseFailed",
                                "Could not use that item."), MessageTypeDefOf.RejectInput, false);
                            return;
                        }
                        usable.TryStartUseJob(pawn, usable.GetExtraTarget(pawn), true);
                    }));
            }
            if (entry.Thing.def.IsIngestible
                && FoodUtility.WillIngestFromInventoryNow(pawn, entry.Thing))
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.Consume", "Consume"),
                    delegate { FoodUtility.IngestFromInventoryNow(pawn, entry.Thing); }));
            }
            options.Add(new FloatMenuOption(
                T("OrderedWork.Equipment.InfoCard", "Info card"),
                delegate
                {
                    Find.WindowStack.Add(new Dialog_InfoCard(entry.Thing, null));
                }));
            if (entry.Count > 1)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.DropOne", "Drop 1"),
                    delegate { DropEntry(entry, 1); }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.DropX", "Drop X..."),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_Slider(
                            amount => string.Format(
                                T("OrderedWork.Equipment.DropXTitle", "Drop {0} x {1}"),
                                amount, entry.Thing.LabelCap),
                            1, entry.Count, amount => DropEntry(entry, amount), entry.Count, 1f));
                    }));
            }
            options.Add(new FloatMenuOption(
                entry.Count > 1
                    ? T("OrderedWork.Equipment.DropAll", "Drop all")
                    : T("OrderedWork.Equipment.DropInventory", "Drop on the ground"),
                delegate { DropEntry(entry, entry.Count); }));
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.NoActions", "No actions."),
                    null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void OpenCarryMenu(InventoryEntry entry)
        {
            bool canStore = entry.Thing is not Pawn && entry.Thing is not Corpse;
            int count = entry.Thing.stackCount;
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (canStore)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.MoveCarriedToInventory", "Move to inventory"),
                    delegate
                    {
                        if (pawn.carryTracker?.innerContainer == null
                            || pawn.inventory?.innerContainer == null
                            || pawn.carryTracker.innerContainer.TryTransferToContainer(
                                entry.Thing, pawn.inventory.innerContainer,
                                entry.Thing.stackCount) <= 0)
                        {
                            Messages.Message(T("OrderedWork.Equipment.CarryStoreFailed",
                                "Could not move that carried item into inventory."),
                                MessageTypeDefOf.RejectInput, false);
                            return;
                        }
                        OpenInventoryMenu(entry);
                    }));
            }
            options.Add(new FloatMenuOption(T("OrderedWork.Equipment.InfoCard", "Info card"),
                delegate
                {
                    Find.WindowStack.Add(new Dialog_InfoCard(entry.Thing, null));
                }));
            if (count > 1)
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.DropOne", "Drop 1"),
                    delegate { DropCarried(1); }));
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.DropX", "Drop X..."),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_Slider(
                            amount => string.Format(
                                T("OrderedWork.Equipment.DropXTitle", "Drop {0} x {1}"),
                                amount, entry.Thing.LabelCap),
                            1, count, DropCarried, count, 1f));
                    }));
            }
            options.Add(new FloatMenuOption(
                count > 1
                    ? T("OrderedWork.Equipment.DropAll", "Drop all")
                    : T("OrderedWork.Equipment.DropCarried", "Drop on the ground"),
                delegate { DropCarried(count); }));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void DropCarried(int count)
        {
            if (pawn.MapHeld == null
                || pawn.carryTracker == null
                || !pawn.carryTracker.TryDropCarriedThing(pawn.PositionHeld,
                    Mathf.Max(1, count), ThingPlaceMode.Near, out _))
            {
                Messages.Message(T("OrderedWork.Equipment.CarryDropFailed",
                    "Could not drop that carried item."),
                    MessageTypeDefOf.RejectInput, false);
            }
        }

        private void OpenInventoryMoreMenu(List<InventoryEntry> entries,
            PawnWorkOrder? order, EquipmentEffectivePlan? plan)
        {
            List<InventoryEntry> stock = entries
                .Where(value => value.Kind == InventoryCellKind.Stock)
                .ToList();
            bool canFill = plan?.InventoryEntries.Any(value => value.Missing > 0) == true;
            HashSet<string> required = new HashSet<string>(
                plan?.InventoryEntries.Where(value => value.Target > 0)
                    .Select(value => value.DefName) ?? Enumerable.Empty<string>(),
                StringComparer.Ordinal);
            bool canDropNonRequired = stock.Any(value =>
                !required.Contains(value.Thing.def.defName));
            bool canDropAll = stock.Count > 0;
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption(T("OrderedWork.Equipment.FillRequired", "Fill required"),
                    canFill
                        ? (Action)delegate
                        {
                            EquipmentExecutionService.FillRequiredInventory(pawn, order,
                                GetEquipmentCatalog(), GetEquipmentSets(), UiKeyBindings.QueueOrder);
                        }
                        : null),
                new FloatMenuOption(T("OrderedWork.Equipment.DropNonRequired", "Drop non-required"),
                    canDropNonRequired
                        ? (Action)delegate
                        {
                            EquipmentExecutionService.DropNonRequiredInventory(pawn, order,
                                GetEquipmentCatalog(), GetEquipmentSets());
                        }
                        : null),
                new FloatMenuOption(T("OrderedWork.Equipment.DropAllInventory", "Drop all"),
                    canDropAll ? (Action)delegate { DropAllInventory(stock); } : null)
            };
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void DropAllInventory(List<InventoryEntry> entries)
        {
            EquipmentJobScheduler.CancelAllAndForced(pawn);
            foreach (InventoryEntry entry in entries.ToList())
            {
                DropEntry(entry, entry.Count);
            }
        }

        private void DropEntry(InventoryEntry entry, int count)
        {
            EquipmentJobScheduler.CancelTarget(pawn, entry.Thing);
            if (!EquipmentExecutionService.DropInventory(pawn, entry.Thing, count))
            {
                Messages.Message(T("OrderedWork.Equipment.DropFailed",
                    "Could not drop the item."), MessageTypeDefOf.RejectInput, false);
            }
        }

    }
}

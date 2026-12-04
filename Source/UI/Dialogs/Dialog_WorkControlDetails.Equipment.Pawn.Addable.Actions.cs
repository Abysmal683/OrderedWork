using System.Collections.Generic;
using OrderedWork.Data;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private void AddCandidate(Thing copy, AddableCandidate candidate)
        {
            if (!IsAddableThingAvailable(copy))
            {
                equipmentAddCandidates = null;
                Messages.Message(T("OrderedWork.Equipment.CopyUnavailable",
                    "That copy is no longer available."), MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (copy.IsForbidden(pawn))
            {
                copy.SetForbidden(false, false);
            }

            bool queued;
            if (addableMode == AddableMode.Primary && copy is ThingWithComps equipment)
            {
                queued = EquipmentExecutionService.EquipPrimaryNow(pawn, equipment, UiKeyBindings.QueueOrder,
                    lockAfterEquip: true);
            }
            else if (addableMode == AddableMode.Inventory && copy.stackCount > 1)
            {
                Find.WindowStack.Add(new Dialog_Slider(
                    amount => string.Format(
                        T("OrderedWork.Equipment.TakeXTitle", "Take {0} x {1}"),
                        amount, copy.LabelCap),
                    1, copy.stackCount,
                    amount => CompleteInventoryTake(copy, candidate, amount),
                    copy.stackCount, 1f));
                return;
            }
            else if (addableMode == AddableMode.Inventory)
            {
                queued = EquipmentExecutionService.TakeInventoryNow(pawn, copy, 1,
                    UiKeyBindings.QueueOrder);
            }
            else if (copy is Apparel apparel)
            {
                queued = EquipmentExecutionService.EquipApparelNow(pawn, apparel);
            }
            else
            {
                queued = false;
            }

            FinishAdd(candidate, queued);
            ShowPrimaryLockMessage(copy, queued);
        }

        private void ShowPrimaryLockMessage(Thing copy, bool queued)
        {
            if (!queued || addableMode != AddableMode.Primary
                || OrderedWorkMod.Settings?.lockManualPrimary != true)
            {
                return;
            }
            var entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (entry == null
                || !PrimaryEquipmentPolicy.IsLocked(entry, copy.def.defName))
            {
                return;
            }
            Messages.Message(string.Format(
                T("OrderedWork.Equipment.PrimaryLocked",
                    "Primary locked: {0}. This pawn will not change primary automatically. Right-click the primary to unlock."),
                copy.LabelCap), MessageTypeDefOf.TaskCompletion, false);
        }

        private void CompleteInventoryTake(Thing copy, AddableCandidate candidate,
            int amount)
        {
            bool queued = EquipmentExecutionService.TakeInventoryNow(pawn, copy,
                amount, UiKeyBindings.QueueOrder);
            FinishAdd(candidate, queued);
        }

        private void FinishAdd(AddableCandidate candidate, bool queued)
        {
            if (!queued)
            {
                Messages.Message(T("OrderedWork.Equipment.EquipDirectFailed",
                    "Could not queue the equipment job."), MessageTypeDefOf.RejectInput, false);
                return;
            }
            equipmentAddCandidates = null;
            Messages.Message(string.Format(T("OrderedWork.Equipment.EquipDirectQueued",
                "Queued {0}."), candidate.Label), MessageTypeDefOf.TaskCompletion, false);
        }

        private void OpenAddableMenu(Thing copy)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            options.Add(new FloatMenuOption(
                T("OrderedWork.Equipment.InfoCard", "Info card"),
                delegate { Find.WindowStack.Add(new Dialog_InfoCard(copy, null)); }));
            CompUsable? usable = copy.TryGetComp<CompUsable>();
            if (usable != null)
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.Use", "Use"), delegate
                {
                    if (!usable.CanBeUsedBy(pawn, true, true).Accepted)
                    {
                        Messages.Message(T("OrderedWork.Equipment.UseFailed",
                            "Could not use that item."), MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    usable.TryStartUseJob(pawn, usable.GetExtraTarget(pawn), true);
                }));
            }
            else if (copy.def.IsIngestible)
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.Consume", "Consume"), delegate
                {
                    Job job = JobMaker.MakeJob(JobDefOf.Ingest, copy);
                    pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}

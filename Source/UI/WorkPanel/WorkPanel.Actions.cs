using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Data;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    public sealed partial class WorkPanel
    {        private void DrawHeader(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(rect.x, rect.y, 150f, 26f), OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Work.Title", "Work"));
            Text.Font = GameFont.Small;

            Rect load = new Rect(rect.xMax - 136f, rect.y + 2f, 64f, 24f);
            Rect save = new Rect(rect.xMax - 68f, rect.y + 2f, 64f, 24f);
            Rect clipboard = new Rect(rect.xMax - 224f, rect.y + 2f, 82f, 24f);
            if (UiButtonBar.ButtonEllipsis(clipboard,
                OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.Clipboard", "Clipboard"),
                true,
                OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.ClipboardTip",
                    "Copy or paste WorkType order and giver order independently.")))
            {
                OpenClipboardMenu();
            }
            if (UiButtonBar.Button(load, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.Load", "Load"), true, "Load a named Work preset and replace this pawn's Work policy."))
            {
                Find.WindowStack.Add(new Dialog_WorkPreset(true, null, ApplyPreset));
            }
            if (UiButtonBar.Button(save, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.Save", "Save"), true, "Save this pawn's WorkType and WorkGiver order as a named preset."))
            {
                Find.WindowStack.Add(new Dialog_WorkPreset(false, CapturePreset, null, pawn.LabelShort));
            }
        }

        private void OpenClipboardMenu()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.CopyWorkTypes", "Copy WorkTypes"),
                    delegate { CopyClipboard(true, false); }),
                new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.CopyGivers", "Copy givers"),
                    delegate { CopyClipboard(false, true); }),
                new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.CopyBoth", "Copy WorkTypes + givers"),
                    delegate { CopyClipboard(true, true); })
            };
            if (WorkClipboard.HasWorkTypes)
            {
                options.Add(new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.PasteWorkTypes", "Paste WorkTypes"),
                    delegate { PasteClipboard(true, false); }));
            }
            if (WorkClipboard.HasGivers)
            {
                options.Add(new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.PasteGivers", "Paste givers"),
                    delegate { PasteClipboard(false, true); }));
            }
            if (WorkClipboard.HasWorkTypes && WorkClipboard.HasGivers)
            {
                options.Add(new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.PasteBoth", "Paste WorkTypes + givers"),
                    delegate { PasteClipboard(true, true); }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private Dictionary<string, List<string>> CaptureGiverClipboard()
        {
            Dictionary<string, List<string>> result =
                new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string workType in workDraft)
            {
                if (giverDrafts.TryGetValue(workType, out List<string>? order)
                    && order != null)
                {
                    result[workType] = new List<string>(order);
                }
            }
            return result;
        }

        private void CopyClipboard(bool workTypes, bool givers)
        {
            WorkClipboard.Store(pawn,
                workTypes ? workDraft : new List<string>(),
                givers ? CaptureGiverClipboard() : new Dictionary<string, List<string>>());
            Messages.Message(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.ClipboardCopied", "Work clipboard updated."),
                MessageTypeDefOf.TaskCompletion, false);
        }

        private void PasteClipboard(bool workTypes, bool givers)
        {
            if (workTypes)
            {
                List<string>? paste = WorkClipboard.BuildPasteWorkTypes(pawn);
                if (paste == null || paste.Count == 0)
                {
                    Messages.Message(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.PasteCompatibleNone",
                        "No compatible WorkTypes to paste."), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                WorkOrderService.SaveAndApply(pawn, paste);
            }
            if (givers)
            {
                List<string> targetTypes = WorkOrderService.GetOrder(pawn);
                int count = WorkClipboard.PasteGivers(pawn, targetTypes);
                if (count == 0)
                {
                    Messages.Message(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.PasteGiversNone",
                        "No compatible giver orders to paste."), MessageTypeDefOf.RejectInput, false);
                }
            }
            workDraft = WorkOrderService.GetOrder(pawn) ?? new List<string>();
            selectedWorkType = workDraft.FirstOrDefault();
            giverDrafts.Clear();
            giverBaselines.Clear();
            LoadAllGiverDrafts();
            InvalidateTooltips();
            Messages.Message(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.ClipboardPasted", "Work clipboard pasted."),
                MessageTypeDefOf.TaskCompletion, false);
        }

        private WorkPreset CapturePreset()
        {
            WorkPreset preset = new WorkPreset
            {
                WorkTypes = new List<string>(workDraft)
            };
            foreach (string workTypeName in workDraft)
            {
                WorkTypeDef workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(workTypeName);
                if (workType == null)
                {
                    continue;
                }
                preset.WorkTypeLabels[workTypeName] = workType.labelShort;
                int workTypeMod = ModIndex(preset, workType);
                if (workTypeMod >= 0)
                {
                    preset.WorkTypeMods[workTypeName] = workTypeMod;
                }
                List<string>? order;
                if (!giverDrafts.TryGetValue(workTypeName, out order))
                {
                    order = WorkGiverOrderService.GetEffectiveOrder(pawn, workType);
                }
                preset.Givers[workTypeName] = new List<string>(order ?? new List<string>());
                foreach (string giverName in preset.Givers[workTypeName])
                {
                    WorkGiverDef giver = DefDatabase<WorkGiverDef>.GetNamedSilentFail(giverName);
                    int giverMod = ModIndex(preset, giver);
                    if (giverMod >= 0)
                    {
                        preset.GiverMods[giverName] = giverMod;
                    }
                }
            }
            return preset;
        }

        private static int ModIndex(WorkPreset preset, Def def)
        {
            if (def == null || def.modContentPack == null)
            {
                return -1;
            }
            string packageId = def.modContentPack.PackageId;
            if (string.IsNullOrEmpty(packageId))
            {
                return -1;
            }
            int index = preset.Mods.IndexOf(packageId);
            if (index < 0)
            {
                index = preset.Mods.Count;
                preset.Mods.Add(packageId);
            }
            return index;
        }

        private void ApplyPreset(WorkPreset preset)
        {
            if (preset == null)
            {
                return;
            }
            List<string> order = (preset.WorkTypes ?? new List<string>())
                .Where(name =>
                {
                    WorkTypeDef def = DefDatabase<WorkTypeDef>.GetNamedSilentFail(name);
                    return def != null && !WorkOrderService.IsIncapable(pawn, def);
                })
                .Distinct(StringComparer.Ordinal)
                .ToList();
            WorkOrderService.SaveAndApply(pawn, order);
            WorkGiverOrderService.ResetAll(pawn);
            foreach (KeyValuePair<string, List<string>> pair in preset.Givers ?? new Dictionary<string, List<string>>())
            {
                WorkTypeDef workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(pair.Key);
                if (workType == null || pair.Value == null || pair.Value.Count == 0)
                {
                    continue;
                }
                List<string> valid = pair.Value
                    .Where(name =>
                    {
                        WorkGiverDef giver = DefDatabase<WorkGiverDef>.GetNamedSilentFail(name);
                        return giver != null && giver.workType == workType;
                    })
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                if (valid.Count > 0)
                {
                    WorkGiverOrderService.SaveOrder(pawn, workType, valid);
                }
            }
            workDraft = WorkOrderService.GetOrder(pawn) ?? order;
            selectedWorkType = workDraft.FirstOrDefault();
            giverDrafts.Clear();
            giverBaselines.Clear();
            LoadAllGiverDrafts();
            InvalidateTooltips();
        }

        private void InvalidateTooltips()
        {
            workTypeTooltipCache.Clear();
            giverTooltipCache.Clear();
            skillTooltipCache.Clear();
            skillTooltipCacheTick = -1;
        }

        private void CommitWork()
        {
            InvalidateTooltips();
            WorkOrderService.SaveAndApply(pawn, workDraft);
        }

        private static bool SameOrder(List<string> left, List<string> right)
        {
            if (left == null || right == null || left.Count != right.Count)
            {
                return false;
            }
            for (int i = 0; i < left.Count; i++)
            {
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }
    }
}

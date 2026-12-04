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
using Verse.AI;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {        private enum AddableMode
        {
            Wear,
            Primary,
            Inventory,
            CellFilter
        }

        private sealed class AddableCandidate
        {
            public string DefName = "";
            public string Label = "";
            public string Details = "";
            public string Tooltip = "";
            public Thing? Thing;
            public readonly List<Thing> Copies = new List<Thing>();
            public int Count;
            public bool IsWeapon;
            public bool IsForbidden;
            public bool Available;
            public Thing? AvailableCopy;
            public int FreeCount;
            public EquipmentCandidateColor Color;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
        }

        private void DrawAddable(Rect area, EquipmentEffectivePlan? plan, EquipmentCatalogSnapshot catalog)
        {
            Rect header = new Rect(area.x, area.y, area.width, 22f);
            Widgets.Label(header, T("OrderedWork.Equipment.Addable", "Addable"));
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(header, AddableContextLabel());
            Text.Anchor = TextAnchor.UpperLeft;

            Rect searchRect = new Rect(area.x, area.y + 26f, area.width, 24f);
            equipmentAddSearch = UiSearchField.Draw(searchRect, equipmentAddSearch,
                T("OrderedWork.Equipment.AddSearchTip", "Search apparel, weapons or materials."));

            Rect list = new Rect(area.x, area.y + 54f, area.width, Mathf.Max(0f, area.height - 54f));
            List<AddableCandidate> candidates = GetAddableCandidates(plan, catalog);
            if (!string.IsNullOrWhiteSpace(equipmentAddSearch))
            {
                string search = equipmentAddSearch.Trim();
                candidates = candidates
                    .Where(candidate => candidate.Label.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                        || candidate.DefName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                        || candidate.Details.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
            }
            candidates = candidates
                .Where(candidate => candidate.Available)
                .ToList();
            if (candidates.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.NoAddable", "No available copies."));
                return;
            }

            float rowHeight = 52f;
            UiScrollPane.Draw(list, ref equipmentAddScroll,
                Mathf.Max(list.height, candidates.Count * (rowHeight + 4f) + 4f), addScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, rowHeight, 4f);
                    foreach (AddableCandidate candidate in candidates)
                    {
                        Thing? copy = candidate.AvailableCopy;
                        if (copy == null)
                        {
                            continue;
                        }
                        int freeCount = candidate.FreeCount;
                        Rect row = rows.Next();
                        Widgets.DrawBoxSolid(row, UiColors.Card);
                        Widgets.DrawBox(row, 1);
                        bool hovered = Mouse.IsOver(row) || row.Contains(Event.current.mousePosition);
                        if (hovered)
                        {
                            Color hoverColor = GUI.color;
                            GUI.color = UiColors.AvailableHighlight;
                            Widgets.DrawBox(row, 2);
                            GUI.color = hoverColor;
                        }
                        Rect icon = new Rect(row.x + 5f, row.y + 5f, 40f, row.height - 10f);
                        Widgets.ThingIcon(icon, copy, 1f, null, false, 1f, false);
                        float textX = icon.xMax + 7f;
                        float textRight = row.xMax - 34f;
                        string details = candidate.Details;
                        Widgets.LabelEllipses(new Rect(textX, row.y + 3f,
                            Mathf.Max(0f, textRight - textX), 20f), candidate.Label);
                        Widgets.LabelEllipses(new Rect(textX, row.y + 22f,
                            Mathf.Max(0f, textRight - textX), 20f), details);
                        Text.Font = GameFont.Tiny;
                        Color previous = GUI.color;
                        GUI.color = UiColors.WarningText;
                        Widgets.Label(new Rect(row.xMax - 30f, row.y + 4f, 26f, 12f),
                            "x" + freeCount);
                        if (candidate.IsForbidden || copy.IsForbidden(pawn))
                        {
                            GUI.color = UiColors.WarningText;
                            Widgets.Label(new Rect(row.xMax - 30f, row.yMax - 15f, 26f, 12f), "F");
                        }
                        GUI.color = previous;
                        Text.Font = GameFont.Small;

                        if (string.IsNullOrEmpty(candidate.Tooltip))
                        {
                            candidate.Tooltip = AddableTooltip(copy);
                        }
                        string tooltip = candidate.Tooltip
                            + "\n" + T("OrderedWork.Equipment.EquipDirect",
                                "Click to use this exact copy.");
                        TooltipHandler.TipRegion(row, tooltip);

                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && (Mouse.IsOver(row) || row.Contains(Event.current.mousePosition)))
                        {
                            OpenAddableMenu(copy);
                            Event.current.Use();
                            return;
                        }
                        if (Widgets.ButtonInvisible(row))
                        {
                            AddCandidate(copy, candidate);
                        }
                    }
                });
        }

        private bool IsAddableThingAvailable(Thing thing)
        {
            bool stored = thing?.ParentHolder is ThingOwner
                || thing?.ParentHolder is Building;
            if (thing == null || thing.Destroyed || thing is Corpse
                || thing is Pawn || thing is Building
                || (!stored && (!thing.Spawned || thing.Map != pawn.Map))
                || thing.ParentHolder is Pawn_InventoryTracker
                || thing.ParentHolder is Pawn_EquipmentTracker
                || thing.ParentHolder is Pawn_ApparelTracker
                || pawn.inventory.innerContainer.Contains(thing))
            {
                return false;
            }
            if (stored && thing.ParentHolder is ThingOwner storedOwner
                && storedOwner.Owner is Thing container
                && !pawn.CanReach(container, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                return false;
            }
            if (thing is Apparel apparel && apparel.Wearer != null)
            {
                return false;
            }
            if (EquipmentDressTracker.PendingApparel(pawn).Any(value => value == thing)
                || EquipmentDressTracker.PendingEquip(pawn).Any(value => value == thing)
                || EquipmentDressTracker.PendingInventory(pawn).Any(value => value.Thing == thing))
            {
                return false;
            }
            return stored || (pawn.CanReserve(thing)
                && pawn.CanReach(thing, PathEndMode.ClosestTouch, Danger.Deadly));
        }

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
                queued = EquipmentExecutionService.EquipPrimaryNow(pawn, equipment, UiKeyBindings.QueueOrder);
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

        private List<AddableCandidate> GetAddableCandidates(EquipmentEffectivePlan? plan,
            EquipmentCatalogSnapshot catalog)
        {
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            string cellKey = string.Join(",", selectedPawnCells
                .OrderBy(cell => cell.BodyDefName, StringComparer.Ordinal)
                .ThenBy(cell => cell.BodyPartGroupDefName, StringComparer.Ordinal)
                .ThenBy(cell => cell.ApparelLayerDefName, StringComparer.Ordinal)
                .Select(cell => cell.BodyDefName + ":" + cell.BodyPartGroupDefName + ":"
                    + cell.ApparelLayerDefName));
            string cacheKey = addableMode + "|" + cellKey;
            if (equipmentAddCandidates != null && equipmentAddCachePawn == pawn
                && equipmentAddCacheKey == cacheKey
                && ReferenceEquals(equipmentAddCachePlan, plan)
                && tick - equipmentAddCacheTick < 300)
            {
                return equipmentAddCandidates;
            }

            if (!addableScanActive || addableScanKey != cacheKey)
            {
                StartAddableScan(plan, catalog, cacheKey);
            }
            ProcessAddableScan();
            return equipmentAddCandidates ?? new List<AddableCandidate>();
        }

        private void StartAddableScan(EquipmentEffectivePlan? plan,
            EquipmentCatalogSnapshot catalog, string cacheKey)
        {
            ThingRequestGroup group = addableMode == AddableMode.Primary
                ? ThingRequestGroup.Weapon
                : addableMode == AddableMode.Inventory
                    ? ThingRequestGroup.HaulableEver
                    : ThingRequestGroup.Apparel;
            List<Thing> source = pawn.Map?.listerThings?.ThingsInGroup(group)
                ?? new List<Thing>();
            if (pawn.Map != null)
            {
                foreach (Thing holderThing in pawn.Map.listerThings.AllThings)
                {
                    if (holderThing is Building
                        && holderThing is IThingHolder holder)
                    {
                        ThingOwner? held = holder.GetDirectlyHeldThings();
                        if (held != null)
                        {
                            source.AddRange(held);
                        }
                    }
                }
            }
            addableScanThings = source
                .Where(thing => thing != null)
                .GroupBy(thing => thing.thingIDNumber)
                .Select(group => group.First())
                .ToList();
            addableScanIndex = 0;
            addableScanActive = true;
            addableScanKey = cacheKey;
            addableScanGroups = new Dictionary<string, AddableCandidate>(StringComparer.Ordinal);
            addableScanPlan = plan;
            addableScanCatalog = catalog;
            if (equipmentAddCacheKey != cacheKey)
            {
                equipmentAddCandidates = new List<AddableCandidate>();
            }
            equipmentAddCandidates ??= new List<AddableCandidate>();
        }

        private void ProcessAddableScan()
        {
            if (!addableScanActive || addableScanThings == null || addableScanGroups == null)
            {
                return;
            }
            const int batch = 32;
            int end = Mathf.Min(addableScanThings.Count, addableScanIndex + batch);
            for (; addableScanIndex < end; addableScanIndex++)
            {
                ScanAddableThing(addableScanThings[addableScanIndex]);
            }
            if (addableScanIndex < addableScanThings.Count)
            {
                // Keep the last completed list visible while the next batch
                // scans; replacing it with a partial list causes flicker.
                return;
            }
            foreach (AddableCandidate candidate in addableScanGroups.Values)
            {
                candidate.Available = false;
                candidate.AvailableCopy = null;
                candidate.FreeCount = 0;
                foreach (Thing copy in candidate.Copies)
                {
                    if (!IsAddableThingAvailable(copy))
                    {
                        continue;
                    }
                    candidate.Available = true;
                    if (candidate.AvailableCopy == null)
                    {
                        candidate.AvailableCopy = copy;
                    }
                    candidate.FreeCount += copy.stackCount;
                }
            }
            equipmentAddCandidates = addableScanGroups.Values
                .OrderBy(candidate => CandidateRank(candidate.Color))
                .ThenBy(candidate => candidate.Label, StringComparer.OrdinalIgnoreCase)
                .Take(400)
                .ToList();
            equipmentAddCachePawn = pawn;
            equipmentAddCachePlan = addableScanPlan;
            equipmentAddCacheKey = addableScanKey;
            equipmentAddCacheTick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            addableScanActive = false;
            addableScanThings = null;
            addableScanGroups = null;
        }

        private void ScanAddableThing(Thing? thing)
        {
            bool stored = thing?.ParentHolder is ThingOwner
                || thing?.ParentHolder is Building;
            if (thing == null || thing.Destroyed || thing is Corpse
                || thing is Pawn || thing is Building
                || (!stored && (!thing.Spawned || thing.Map != pawn.Map))
                || thing.ParentHolder is Pawn_InventoryTracker
                || thing.ParentHolder is Pawn_EquipmentTracker
                || thing.ParentHolder is Pawn_ApparelTracker
                || pawn.inventory.innerContainer.Contains(thing)
                || (thing is Apparel worn && worn.Wearer != null))
            {
                return;
            }
            if (stored && thing.ParentHolder is ThingOwner storedOwner
                && storedOwner.Owner is Thing container
                && !pawn.CanReach(container, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                return;
            }
            if (!stored && (!pawn.CanReserve(thing)
                || !pawn.CanReach(thing, PathEndMode.ClosestTouch, Danger.Deadly)))
            {
                return;
            }

            bool isWeapon = thing is ThingWithComps equipment
                && equipment.def.equipmentType == EquipmentType.Primary;
            if (addableMode == AddableMode.Primary && !isWeapon)
            {
                return;
            }
            if ((addableMode == AddableMode.Wear || addableMode == AddableMode.CellFilter)
                && !(thing is Apparel))
            {
                return;
            }

            List<ApparelSlotKey> cells = new List<ApparelSlotKey>();
            if (thing is Apparel
                && addableScanCatalog!.Footprints.TryGetValue(thing.def.defName,
                    out ApparelFootprint? footprint)
                && footprint != null)
            {
                cells.AddRange(footprint.Cells);
            }
            if (addableMode == AddableMode.CellFilter
                && (selectedPawnCells.Count == 0 || !cells.Any(selectedPawnCells.Contains)))
            {
                return;
            }
            if (addableMode == AddableMode.Wear && !(thing is Apparel))
            {
                return;
            }

            string identity = AddableIdentity(thing);
            if (!addableScanGroups!.TryGetValue(identity, out AddableCandidate? candidate))
            {
                string bookTitle = thing is Book book ? book.Title : "";
                candidate = new AddableCandidate
                {
                    DefName = thing.def.defName,
                    Label = string.IsNullOrWhiteSpace(bookTitle)
                        ? thing.LabelCap.ToString() : bookTitle,
                    Details = QualityLabel(thing),
                    Tooltip = "",
                    Thing = thing,
                    IsWeapon = isWeapon,
                    IsForbidden = thing.IsForbidden(pawn),
                    Color = addableScanPlan?.EvaluateCandidate(thing.def.defName).Color
                        ?? EquipmentCandidateColor.Gray,
                    Cells = cells
                };
                addableScanGroups[identity] = candidate;
            }
            if (candidate.Copies.Any(value => value.thingIDNumber == thing.thingIDNumber))
            {
                return;
            }
            candidate.Copies.Add(thing);
            candidate.Count += thing.stackCount;
            candidate.IsForbidden |= thing.IsForbidden(pawn);
        }

        private static string AddableIdentity(Thing thing)
        {
            string quality = thing.TryGetQuality(out QualityCategory qualityCategory)
                ? QualityUtility.GetLabel(qualityCategory)
                : "";
            string bookTitle = thing is Book book ? book.Title : "";
            return thing.def.defName + "|" + (thing.Stuff?.defName ?? "") + "|"
                + (thing.StyleDef?.defName ?? "") + "|"
                + (thing.OverrideGraphicIndex?.ToString() ?? "") + "|" + quality + "|"
                + bookTitle + "|" + thing.HitPoints + "|" + thing.stackCount;
        }
        private static int CandidateRank(EquipmentCandidateColor color)
        {
            return color switch
            {
                EquipmentCandidateColor.Green => 0,
                EquipmentCandidateColor.Blue => 1,
                EquipmentCandidateColor.Yellow => 2,
                _ => 3
            };
        }


    }
}

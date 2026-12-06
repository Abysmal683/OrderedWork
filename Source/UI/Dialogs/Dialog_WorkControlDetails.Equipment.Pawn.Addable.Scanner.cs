using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Services;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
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
                // Only player-owned buildings: no full-map AllThings scan,
                // no enemy/neutral stock, and no pawn/corpse inventories.
                foreach (Building holderThing in pawn.Map.listerBuildings.allBuildingsColonist)
                {
                    // Keep Addable to real storage/outfit/bookcase buildings;
                    // no pawn, corpse, shuttle or arbitrary holder scan.
                    if (holderThing is not Building_Storage
                        && holderThing is not Building_OutfitStand
                        && holderThing is not Building_Bookcase)
                    {
                        continue;
                    }
                    if (holderThing is IThingHolder holder)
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

            Thing? storedContainer = thing.ParentHolder as Thing
                ?? (thing.ParentHolder as ThingOwner)?.Owner as Thing;
            if (storedContainer is Pawn || storedContainer is Corpse)
            {
                storedContainer = null;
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
                    Cells = cells,
                    Container = storedContainer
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

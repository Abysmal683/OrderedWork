using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Jobs;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    internal static partial class EquipmentExecutionService
    {
        public static List<Job> BuildDressJobs(
            Pawn pawn,
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            WorkTypeDef? activeWorkOverride,
            int? searchRadiusOverride,
            bool wholeMap,
            bool storeReplaced,
            out EquipmentPlan plan,
            bool primaryOnly = false,
            Job? sourceJob = null)
        {
            return EquipmentJobPlanner.BuildDressJobs(pawn, entry, catalog, sets,
                activeWorkOverride, searchRadiusOverride, wholeMap, storeReplaced,
                out plan, primaryOnly, sourceJob);
        }
        internal static bool CanExecute(Pawn? pawn, PawnWorkOrder? entry)
        {
            return pawn != null && entry != null && pawn.Map != null && pawn.jobs != null
                && OrderedWorkMod.Settings != null && OrderedWorkMod.Settings.equipmentEnabled;
        }
    }
}
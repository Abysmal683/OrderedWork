using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Services;
using RimWorld;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Editor-facing adapter over the single Core planner. The same resolver that
    /// drives the real equip produces the items, direct coverage, interference and
    /// conflicts shown by the summary and the persistent cell colors.
    /// </summary>
    internal sealed class EquipmentEffectivePlan
    {
        internal sealed class Item
        {
            public string DefName = "";
            public ThingDef Def = null!;
            public ThingDef? Stuff;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
        }

        public List<Item> Items { get; } = new List<Item>();

        public Dictionary<ApparelSlotKey, EquipmentCellState> Cells { get; } =
            new Dictionary<ApparelSlotKey, EquipmentCellState>();

        public Dictionary<ApparelSlotKey, EquipmentSelection> ByCell { get; } =
            new Dictionary<ApparelSlotKey, EquipmentSelection>();

        public EquipmentPlanAnalysisResult Analysis { get; private set; } = new EquipmentPlanAnalysisResult();

        private EquipmentSet? previewSet;
        private EquipmentPlan? resolvedPlan;
        private EquipmentCatalogSnapshot? sourceCatalog;
        private readonly Dictionary<string, EquipmentCandidateEvaluation> candidateStates =
            new Dictionary<string, EquipmentCandidateEvaluation>(StringComparer.Ordinal);

        public EquipmentCandidateEvaluation EvaluateCandidate(string defName)
        {
            if (string.IsNullOrWhiteSpace(defName))
            {
                return new EquipmentCandidateEvaluation { Color = EquipmentPieceColor.Gray };
            }

            if (candidateStates.TryGetValue(defName, out EquipmentCandidateEvaluation? cached) && cached != null)
            {
                return cached;
            }

            EquipmentCandidateEvaluation evaluation = new EquipmentCandidateEvaluation
            {
                Color = EquipmentPieceColor.Gray
            };
            if (sourceCatalog != null &&
                sourceCatalog.Footprints.TryGetValue(defName, out ApparelFootprint? footprint))
            {
                evaluation = EquipmentPlanAnalysis.EvaluateCandidate(
                    previewSet,
                    resolvedPlan,
                    footprint,
                    (left, right) => CanWearTogether(left, right, sourceCatalog.Body));
            }

            candidateStates[defName] = evaluation;
            return evaluation;
        }

        public static EquipmentEffectivePlan Build(EquipmentSet? set, EquipmentCatalogSnapshot? catalog)
        {
            EquipmentEffectivePlan plan = new EquipmentEffectivePlan();
            if (set == null || catalog == null)
            {
                return plan;
            }

            EquipmentSet preview = new EquipmentSet
            {
                Id = set.Id,
                Name = set.Name,
                ModifiedUtc = set.ModifiedUtc,
                SchemaVersion = set.SchemaVersion,
                Role = EquipmentSetRole.Principal,
                Order = set.Order,
                PrimaryEquipmentAlternatives = new List<string>(
                    set.PrimaryEquipmentAlternatives ?? new List<string>()),
                Cells = set.Cells,
                ExecutionOrder = set.ExecutionOrder,
                Inventory = set.Inventory
            };

            EquipmentResolutionContext context = new EquipmentResolutionContext(
                catalog.Footprints,
                catalog.AllowedApparel,
                new[] { preview },
                null,
                false,
                new EquipmentOverrides(),
                null,
                (left, right) => CanWearTogether(left, right, catalog.Body));
            EquipmentPlan resolved = EquipmentResolver.Resolve(context);

            foreach (EquipmentSelection selection in resolved.Selections)
            {
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(selection.DefName);
                if (def?.apparel == null)
                {
                    continue;
                }

                Item item = new Item
                {
                    DefName = selection.DefName,
                    Def = def,
                    Stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null
                };
                item.Cells.AddRange(selection.Cells);
                plan.Items.Add(item);
            }

            foreach (KeyValuePair<ApparelSlotKey, EquipmentCellState> pair in resolved.CellStates)
            {
                plan.Cells[pair.Key] = pair.Value;
            }

            foreach (KeyValuePair<ApparelSlotKey, EquipmentSelection> pair in resolved.ByCell)
            {
                plan.ByCell[pair.Key] = pair.Value;
            }

            plan.Analysis = EquipmentPlanAnalysis.Analyze(preview, resolved, catalog.Footprints);
            plan.previewSet = preview;
            plan.resolvedPlan = resolved;
            plan.sourceCatalog = catalog;
            return plan;
        }

        private static bool CanWearTogether(string left, string right, BodyDef body)
        {
            ThingDef? leftDef = DefDatabase<ThingDef>.GetNamedSilentFail(left);
            ThingDef? rightDef = DefDatabase<ThingDef>.GetNamedSilentFail(right);
            if (leftDef?.apparel == null || rightDef?.apparel == null)
            {
                return true;
            }

            return ApparelUtility.CanWearTogether(leftDef, rightDef, body);
        }
    }
}

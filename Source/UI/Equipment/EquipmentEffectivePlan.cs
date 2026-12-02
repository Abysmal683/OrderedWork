using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Services;
using RimWorld;
using UnityEngine;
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
            public Thing? ActualThing;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
        }

        internal sealed class MannequinPiece
        {
            public Graphic? Graphic;
        }

        internal sealed class MannequinLayer
        {
            public Item Item = null!;
            public Graphic? Graphic;
            public bool IsHead;
            public bool IsBack;
            public bool BodyVisible;
            public int LayerOrder;
            public int BodyPartOrder;
        }

        public List<Item> Items { get; } = new List<Item>();

        public Dictionary<ApparelSlotKey, EquipmentCellState> Cells { get; } =
            new Dictionary<ApparelSlotKey, EquipmentCellState>();

        public Dictionary<ApparelSlotKey, EquipmentSelection> ByCell { get; } =
            new Dictionary<ApparelSlotKey, EquipmentSelection>();

        public EquipmentPlanAnalysisResult Analysis { get; private set; } = new EquipmentPlanAnalysisResult();
        public string? PrimaryEquipmentDefName { get; private set; }
        public Dictionary<string, int> Inventory { get; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> InventoryFromSets { get; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> InventoryFromOverrides { get; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, InventoryRetentionMode> InventoryModes { get; } =
            new Dictionary<string, InventoryRetentionMode>(StringComparer.Ordinal);
        public List<InventoryPlanEntry> InventoryEntries { get; } =
            new List<InventoryPlanEntry>();
        public List<EquipmentTagState> TagStates { get; } = new List<EquipmentTagState>();
        public List<EquipmentSet> ActiveSets { get; } = new List<EquipmentSet>();
        public EquipmentPlan? ResolvedPlan => resolvedPlan;

        private EquipmentSet? previewSet;
        private EquipmentPlan? resolvedPlan;
        private EquipmentCatalogSnapshot? sourceCatalog;
        private readonly Dictionary<string, EquipmentCandidateEvaluation> candidateStates =
            new Dictionary<string, EquipmentCandidateEvaluation>(StringComparer.Ordinal);
        private readonly Dictionary<string, MannequinPiece> mannequinPieces =
            new Dictionary<string, MannequinPiece>(StringComparer.Ordinal);
        private readonly List<MannequinLayer> mannequinLayers = new List<MannequinLayer>();
        private bool mannequinLayersBuilt;

        public IReadOnlyList<MannequinLayer> GetMannequinLayers()
        {
            EnsureMannequinLayers();
            return mannequinLayers;
        }

        private void EnsureMannequinLayers()
        {
            if (mannequinLayersBuilt)
            {
                return;
            }

            mannequinLayersBuilt = true;
            foreach (Item item in Items)
            {
                bool utilityOnly = IsUtilityOnly(item);
                bool back = !utilityOnly && IsBackUtility(item);
                bool head = !back && IsHeadApparel(item);
                bool bodyVisible = !utilityOnly && (back || HasVisibleBodyGroups(item));
                MannequinPiece piece = GetMannequinPiece(item, BodyTypeDefOf.Male);
                MannequinLayer layer = new MannequinLayer
                {
                    Item = item,
                    Graphic = piece.Graphic,
                    IsHead = head,
                    IsBack = back,
                    BodyVisible = bodyVisible,
                    LayerOrder = LayerOrder(item),
                    BodyPartOrder = BodyPartOrder(item)
                };
                mannequinLayers.Add(layer);
            }

            mannequinLayers.Sort((left, right) =>
            {
                int result = left.LayerOrder.CompareTo(right.LayerOrder);
                if (result != 0)
                {
                    return result;
                }

                result = left.BodyPartOrder.CompareTo(right.BodyPartOrder);
                return result != 0
                    ? result
                    : string.CompareOrdinal(left.Item.DefName, right.Item.DefName);
            });
        }

        private MannequinPiece GetMannequinPiece(Item item, BodyTypeDef bodyType)
        {
            string key = item.DefName + "|" + (item.Stuff?.defName ?? "");
            if (mannequinPieces.TryGetValue(key, out MannequinPiece? cached) && cached != null)
            {
                return cached;
            }

            MannequinPiece piece = new MannequinPiece();
            mannequinPieces[key] = piece;
            if (item.Def.apparel == null)
            {
                return piece;
            }

            try
            {
                ThingDef? stuff = item.Def.MadeFromStuff ? (item.Stuff ?? GenStuff.DefaultStuffFor(item.Def)) : null;
                Apparel apparel = (Apparel)ThingMaker.MakeThing(item.Def, stuff);
                if (ApparelGraphicRecordGetter.TryGetGraphicApparel(apparel, bodyType, false,
                        out ApparelGraphicRecord record) &&
                    record.graphic != null)
                {
                    piece.Graphic = record.graphic;
                    return piece;
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Ordered Work] Mannequin apparel graphic failed for " + item.DefName + ": "
                    + ex.Message, item.Def.shortHash + 77231);
            }

            try
            {
                string? path = item.Def.apparel?.wornGraphicPath;
                if (!string.IsNullOrWhiteSpace(path))
                {
                    GraphicData? data = item.Def.graphicData;
                    Vector2 drawSize = data?.drawSize ?? Vector2.one;
                    Color color = data?.color ?? Color.white;
                    Type? graphicClass = data?.graphicClass;
                    piece.Graphic = graphicClass != null && typeof(Graphic_Multi).IsAssignableFrom(graphicClass)
                        ? GraphicDatabase.Get<Graphic_Multi>(path, ShaderDatabase.CutoutComplexUI, drawSize, color)
                        : GraphicDatabase.Get<Graphic_Single>(path, ShaderDatabase.CutoutComplexUI, drawSize, color);
                    return piece;
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Ordered Work] Mannequin fallback graphic failed for " + item.DefName + ": "
                    + ex.Message, item.Def.shortHash + 77232);
            }

            return piece;
        }

        public EquipmentCandidateEvaluation EvaluateCandidate(string defName)
        {
            if (string.IsNullOrWhiteSpace(defName))
            {
                return new EquipmentCandidateEvaluation { Color = EquipmentCandidateColor.Gray };
            }

            if (candidateStates.TryGetValue(defName, out EquipmentCandidateEvaluation? cached) && cached != null)
            {
                return cached;
            }

            EquipmentCandidateEvaluation evaluation = new EquipmentCandidateEvaluation
            {
                Color = EquipmentCandidateColor.Gray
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

            plan.PopulateFromPlan(resolved, catalog);
            plan.Analysis = EquipmentPlanAnalysis.Analyze(preview, resolved, catalog.Footprints);
            plan.TagStates.AddRange(EquipmentTagAnalysis.Analyze(new[] { preview }, resolved));
            plan.previewSet = preview;
            plan.resolvedPlan = resolved;
            plan.ActiveSets.Add(preview);
            plan.sourceCatalog = catalog;
            return plan;
        }

        public static EquipmentEffectivePlan FromResolvedPlan(
            EquipmentPlan resolved,
            IEnumerable<EquipmentSet>? activeSets,
            EquipmentCatalogSnapshot catalog,
            IEnumerable<EquipmentTagState>? tagStates = null)
        {
            EquipmentEffectivePlan plan = new EquipmentEffectivePlan();
            if (resolved == null || catalog == null)
            {
                return plan;
            }

            plan.PopulateFromPlan(resolved, catalog);
            plan.Analysis = EquipmentPlanAnalysis.Analyze(activeSets, resolved, catalog.Footprints);
            plan.TagStates.AddRange(tagStates ?? EquipmentTagAnalysis.Analyze(activeSets, resolved));
            plan.previewSet = null;
            plan.resolvedPlan = resolved;
            plan.ActiveSets.AddRange(activeSets ?? new List<EquipmentSet>());
            plan.sourceCatalog = catalog;
            return plan;
        }

        private void PopulateFromPlan(EquipmentPlan resolved, EquipmentCatalogSnapshot catalog)
        {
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
                Items.Add(item);
            }

            foreach (KeyValuePair<ApparelSlotKey, EquipmentCellState> pair in resolved.CellStates)
            {
                Cells[pair.Key] = pair.Value;
            }

            foreach (KeyValuePair<ApparelSlotKey, EquipmentSelection> pair in resolved.ByCell)
            {
                ByCell[pair.Key] = pair.Value;
            }

            PrimaryEquipmentDefName = resolved.PrimaryEquipmentDefName;
            Inventory.Clear();
            foreach (KeyValuePair<string, int> pair in resolved.Inventory)
            {
                Inventory[pair.Key] = pair.Value;
            }
            InventoryFromSets.Clear();
            foreach (KeyValuePair<string, int> pair in resolved.InventoryFromSets)
            {
                InventoryFromSets[pair.Key] = pair.Value;
            }
            InventoryFromOverrides.Clear();
            foreach (KeyValuePair<string, int> pair in resolved.InventoryFromOverrides)
            {
                InventoryFromOverrides[pair.Key] = pair.Value;
            }
            InventoryModes.Clear();
            foreach (KeyValuePair<string, InventoryRetentionMode> pair in resolved.InventoryModes)
            {
                InventoryModes[pair.Key] = pair.Value;
            }
            InventoryEntries.Clear();
            foreach (InventoryPlanEntry entry in resolved.InventoryEntries)
            {
                InventoryEntries.Add(new InventoryPlanEntry
                {
                    DefName = entry.DefName,
                    FromSets = entry.FromSets,
                    Delta = entry.Delta,
                    Target = entry.Target,
                    Mode = entry.Mode,
                    Forbidden = entry.Forbidden
                });
            }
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

        private static readonly HashSet<string> VisibleBodyGroups =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "Head", "FullHead", "UpperHead", "Neck", "Torso", "Shoulders", "Arms", "Legs"
            };

        private static bool HasVisibleBodyGroups(Item item)
        {
            List<BodyPartGroupDef>? groups = item.Def.apparel?.bodyPartGroups;
            if (groups == null)
            {
                return false;
            }

            foreach (BodyPartGroupDef group in groups)
            {
                if (group != null && VisibleBodyGroups.Contains(group.defName))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsHeadApparel(Item item)
        {
            List<BodyPartGroupDef>? groups = item.Def.apparel?.bodyPartGroups;
            if (groups == null)
            {
                return false;
            }

            foreach (BodyPartGroupDef group in groups)
            {
                if (group == null)
                {
                    continue;
                }

                if (group.defName == "Head" ||
                    group.defName == "FullHead" ||
                    group.defName == "UpperHead")
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsBackUtility(Item item)
        {
            if (IsUtilityOnly(item))
            {
                return false;
            }

            WornGraphicData? data = item.Def.apparel?.wornGraphicData;
            return data != null && data.renderUtilityAsPack;
        }

        private static bool IsUtilityOnly(Item item)
        {
            if (item.Def.defName.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (item.Def.comps != null)
            {
                foreach (CompProperties comp in item.Def.comps)
                {
                    if (comp != null &&
                        comp.GetType().Name.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static int LayerOrder(Item item)
        {
            float baseLayer = item.Def.apparel?.layers?.Max(layer => layer.drawOrder) ?? 0f;
            Verse.DrawData? data = item.Def.apparel?.drawData;
            return data != null ? (int)data.LayerForRot(Rot4.South, baseLayer) : (int)baseLayer;
        }

        private static int BodyPartOrder(Item item)
        {
            return (int)(BodyPartY(item) * 100f);
        }

        private static float BodyPartY(Item item)
        {
            BodyPartGroupDef? first = item.Def.apparel?.bodyPartGroups?.FirstOrDefault();
            string name = first?.defName ?? "";
            if (name.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return EquipmentMannequinMetrics.HeadAnchorY;
            }
            if (name.IndexOf("Neck", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return EquipmentMannequinMetrics.NeckAnchorY;
            }
            if (name.IndexOf("Shoulder", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return EquipmentMannequinMetrics.ShoulderAnchorY;
            }
            if (name.IndexOf("Arm", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return EquipmentMannequinMetrics.ArmAnchorY;
            }
            if (name.IndexOf("Torso", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return EquipmentMannequinMetrics.TorsoAnchorY;
            }
            if (name.IndexOf("Leg", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return EquipmentMannequinMetrics.LegsAnchorY;
            }
            if (name.IndexOf("Foot", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return EquipmentMannequinMetrics.FeetAnchorY;
            }
            return EquipmentMannequinMetrics.DefaultAnchorY;
        }
    }
}

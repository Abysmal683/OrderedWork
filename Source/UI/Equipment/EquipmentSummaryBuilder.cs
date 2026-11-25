using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class EquipmentSummaryRow
    {
        public string Section = "";
        public string Label = "";
        public string SubLabel = "";
        public string DefName = "";
        public string Tooltip = "";
        public List<string> Sources = new List<string>();
        public Color? TextColor;
        public bool SingleLine;
        public string? IconDefName;
    }

    /// <summary>
    /// Builds the equipment summary from the effective plan: cells in execution
    /// order, first alternative, first item wins on footprint conflicts. Weapons and
    /// inventory are only part of the total weight; they are not summary rows.
    /// </summary>
    internal static class EquipmentSummaryBuilder
    {
        private sealed class EffectiveItem
        {
            public string DefName = "";
            public ThingDef Def = null!;
            public ThingDef? Stuff;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
        }

        private sealed class ArmorPiece
        {
            public EffectiveItem Item = null!;
            public float Sharp;
            public float Blunt;
            public float Heat;
            public bool HasArmor => Sharp > 0f || Blunt > 0f || Heat > 0f;
        }

        public static List<EquipmentSummaryRow> Build(EquipmentSet set, EquipmentCatalogSnapshot catalog, Pawn? pawn)
        {
            List<EquipmentSummaryRow> rows = new List<EquipmentSummaryRow>();
            if (set == null)
            {
                return rows;
            }

            List<EffectiveItem> items = EffectiveItems(set, catalog);
            AddWeight(rows, set, items, pawn);
            AddGeneralBenefits(rows, items);
            AddFeatures(rows, items);
            AddBodyGroups(rows, items);
            return rows;
        }

        private static void AddWeight(List<EquipmentSummaryRow> rows, EquipmentSet set,
            List<EffectiveItem> items, Pawn? pawn)
        {
            float weight = EquipmentWeightCalculator.ExpectedWeight(
                items.Select(item => item.DefName),
                set.PrimaryEquipmentAlternatives?.FirstOrDefault(),
                set.Inventory,
                MassOf);
            float capacity = pawn != null ? pawn.GetStatValue(StatDefOf.CarryingCapacity) : ReferenceCapacity();
            bool over = capacity > 0f && weight > capacity;
            string weightText = "≈ " + weight.ToString("0.#") + " kg";
            if (capacity > 0f)
            {
                weightText += " / " + capacity.ToString("0.#") + " kg";
            }
            rows.Add(new EquipmentSummaryRow
            {
                Section = "General",
                Label = OrderedWorkText.T("OrderedWork.Equipment.Metadata.Weight", "Expected weight") + "  " + weightText,
                SubLabel = "",
                Tooltip = pawn != null
                    ? OrderedWorkText.T("OrderedWork.Equipment.Metadata.WeightTip",
                        "Approximate gear weight (apparel, weapon and inventory). It never blocks equipment; yellow means it exceeds the pawn's carrying capacity.")
                    : OrderedWorkText.T("OrderedWork.Equipment.Metadata.WeightTipReference",
                        "Approximate gear weight (apparel, weapon and inventory). It never blocks equipment; yellow means it exceeds a baseline colono's carrying capacity."),
                TextColor = over ? UiColors.WarningText : (Color?)null,
                SingleLine = true
            });
        }

        private static void AddGeneralBenefits(List<EquipmentSummaryRow> rows, List<EffectiveItem> items)
        {
            Dictionary<StatDef, float> totals = new Dictionary<StatDef, float>();
            Dictionary<StatDef, List<string>> sources = new Dictionary<StatDef, List<string>>();
            foreach (EffectiveItem item in items)
            {
                if (item.Def.equippedStatOffsets == null)
                {
                    continue;
                }
                foreach (StatModifier offset in item.Def.equippedStatOffsets)
                {
                    if (offset?.stat == null)
                    {
                        continue;
                    }
                    totals[offset.stat] = (totals.TryGetValue(offset.stat, out float value) ? value : 0f) + offset.value;
                    if (!sources.TryGetValue(offset.stat, out List<string>? list) || list == null)
                    {
                        list = new List<string>();
                        sources[offset.stat] = list;
                    }
                    if (Math.Abs(offset.value) > 0.0001f)
                    {
                        list.Add(item.DefName);
                    }
                }
            }

            foreach (KeyValuePair<StatDef, float> pair in totals
                .OrderBy(value => value.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                if (Math.Abs(pair.Value) < 0.0001f)
                {
                    continue;
                }
                StatDrawEntry entry = new StatDrawEntry(StatCategoryDefOf.EquippedStatOffsets,
                    pair.Key, pair.Value, StatRequest.ForEmpty(), ToStringNumberSense.Offset);
                rows.Add(new EquipmentSummaryRow
                {
                    Section = "General",
                    Label = pair.Key.LabelCap.ToString(),
                    SubLabel = entry.ValueString,
                    Tooltip = pair.Key.description,
                    Sources = sources.TryGetValue(pair.Key, out List<string>? list) && list != null
                        ? list.Distinct(StringComparer.Ordinal).ToList()
                        : new List<string>()
                });
            }
        }

        private static void AddFeatures(List<EquipmentSummaryRow> rows, List<EffectiveItem> items)
        {
            foreach (EffectiveItem item in items)
            {
                if (item.Def.comps == null)
                {
                    continue;
                }
                foreach (CompProperties comp in item.Def.comps)
                {
                    if (comp is CompProperties_ApparelReloadable apparelReloadable)
                    {
                        AddFeature(rows, item, apparelReloadable.chargeNoun, apparelReloadable.maxCharges,
                            apparelReloadable.destroyOnEmpty, apparelReloadable.ammoDef,
                            apparelReloadable.ammoCountToRefill, apparelReloadable.ammoCountPerCharge);
                    }
                    else if (comp is CompProperties_EquippableAbilityReloadable abilityReloadable)
                    {
                        AddFeature(rows, item, abilityReloadable.chargeNoun, abilityReloadable.maxCharges,
                            false, abilityReloadable.ammoDef,
                            abilityReloadable.ammoCountToRefill, abilityReloadable.ammoCountPerCharge);
                    }
                }
            }
        }

        private static void AddFeature(List<EquipmentSummaryRow> rows, EffectiveItem item, string? chargeNoun,
            int maxCharges, bool destroyOnEmpty, ThingDef? ammoDef, int ammoCountToRefill, int ammoCountPerCharge)
        {
            string label = string.IsNullOrWhiteSpace(chargeNoun)
                ? OrderedWorkText.T("OrderedWork.Equipment.Metadata.Charges", "Charges")
                : chargeNoun.CapitalizeFirst();
            string value = maxCharges.ToString();
            if (ammoDef != null)
            {
                int amount = ammoCountToRefill > 0 ? ammoCountToRefill : ammoCountPerCharge;
                value += " · " + ammoDef.LabelCap.ToString() + (amount > 0 ? " x" + amount : "");
            }
            if (destroyOnEmpty)
            {
                value += " · " + OrderedWorkText.T("OrderedWork.Equipment.Metadata.DestroyOnEmpty", "destroy on empty");
            }
            rows.Add(new EquipmentSummaryRow
            {
                Section = "Features",
                Label = label,
                SubLabel = value,
                DefName = item.DefName,
                IconDefName = item.DefName,
                Tooltip = "",
                Sources = new List<string>()
            });
        }

        private static void AddBodyGroups(List<EquipmentSummaryRow> rows, List<EffectiveItem> items)
        {
            Dictionary<string, List<EffectiveItem>> groups = new Dictionary<string, List<EffectiveItem>>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            foreach (EffectiveItem item in items)
            {
                foreach (string key in item.Cells
                    .Select(cell => cell.BodyPartGroupDefName)
                    .Distinct(StringComparer.Ordinal))
                {
                    if (!groups.TryGetValue(key, out List<EffectiveItem>? list) || list == null)
                    {
                        list = new List<EffectiveItem>();
                        groups[key] = list;
                        order.Add(key);
                    }
                    list.Add(item);
                }
            }

            foreach (string key in order)
            {
                List<EffectiveItem> groupItems = groups[key];
                List<ArmorPiece> pieces = groupItems
                    .Select(ArmorOf)
                    .Where(piece => piece.HasArmor)
                    .ToList();
                EffectiveItem first = pieces.Count > 0 ? pieces[0].Item : groupItems[0];
                string firstArmor = pieces.Count > 0 ? FormatArmor(pieces[0]) : "—";
                rows.Add(new EquipmentSummaryRow
                {
                    Section = "Body",
                    Label = GroupLabel(key),
                    SubLabel = firstArmor,
                    IconDefName = first.DefName,
                    DefName = first.DefName,
                    Tooltip = GroupTooltip(key, pieces),
                    Sources = (pieces.Count > 0
                            ? pieces.Select(piece => piece.Item)
                            : groupItems)
                        .Skip(1)
                        .Select(item => item.DefName)
                        .Distinct(StringComparer.Ordinal)
                        .ToList()
                });
            }
        }

        private static List<EffectiveItem> EffectiveItems(EquipmentSet set, EquipmentCatalogSnapshot catalog)
        {
            List<CellRule> rules = OrderedRules(set);
            BodyDef body = ThingDefOf.Human.race.body;
            HashSet<string> selected = new HashSet<string>(StringComparer.Ordinal);
            List<ThingDef> selectedDefs = new List<ThingDef>();
            List<EffectiveItem> result = new List<EffectiveItem>();
            foreach (CellRule rule in rules)
            {
                if (rule.Alternatives.Count == 0)
                {
                    continue;
                }
                string defName = rule.Alternatives.OrderBy(value => value.Priority).First().DefName;
                if (selected.Contains(defName)
                    || !catalog.Footprints.TryGetValue(defName, out ApparelFootprint? footprint))
                {
                    continue;
                }
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def == null || def.apparel == null
                    || selectedDefs.Any(value => !ApparelUtility.CanWearTogether(def, value, body)))
                {
                    continue;
                }
                EffectiveItem item = new EffectiveItem
                {
                    DefName = defName,
                    Def = def,
                    Stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null
                };
                item.Cells.AddRange(footprint.Cells);
                result.Add(item);
                selected.Add(defName);
                selectedDefs.Add(def);
            }
            return result;
        }

        private static List<CellRule> OrderedRules(EquipmentSet set)
        {
            List<CellRule> rules = new List<CellRule>();
            HashSet<ApparelSlotKey> seen = new HashSet<ApparelSlotKey>();
            if (set.ExecutionOrder != null)
            {
                foreach (EquipmentEntry entry in set.ExecutionOrder)
                {
                    if (entry == null || entry.Kind != EquipmentEntryKind.ApparelCell)
                    {
                        continue;
                    }
                    CellRule? rule = set.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                    if (rule != null && seen.Add(rule.Cell))
                    {
                        rules.Add(rule);
                    }
                }
            }
            foreach (CellRule rule in set.Cells)
            {
                if (seen.Add(rule.Cell))
                {
                    rules.Add(rule);
                }
            }
            return rules;
        }

        private static ArmorPiece ArmorOf(EffectiveItem item)
        {
            return new ArmorPiece
            {
                Item = item,
                Sharp = item.Def.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp, item.Stuff),
                Blunt = item.Def.GetStatValueAbstract(StatDefOf.ArmorRating_Blunt, item.Stuff),
                Heat = item.Def.GetStatValueAbstract(StatDefOf.ArmorRating_Heat, item.Stuff)
            };
        }

        private static string FormatArmor(ArmorPiece piece)
        {
            return "S " + piece.Sharp.ToStringPercent() + ", B " + piece.Blunt.ToStringPercent()
                + ", H " + piece.Heat.ToStringPercent();
        }

        private static string GroupTooltip(string key, List<ArmorPiece> pieces)
        {
            List<string> lines = new List<string> { GroupLabel(key) };
            foreach (ArmorPiece piece in pieces)
            {
                lines.Add(piece.Item.Def.LabelCap + ": " + FormatArmor(piece));
            }
            return string.Join("\n", lines);
        }

        private static string GroupLabel(string key)
        {
            BodyPartGroupDef? group = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail(key);
            return group == null ? key : group.LabelCap.ToString();
        }

        private static float MassOf(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                return 0f;
            }
            ThingDef? stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
            return def.GetStatValueAbstract(StatDefOf.Mass, stuff);
        }

        private static float ReferenceCapacity()
        {
            return ThingDefOf.Human != null
                ? ThingDefOf.Human.GetStatValueAbstract(StatDefOf.CarryingCapacity)
                : StatDefOf.CarryingCapacity.defaultBaseValue;
        }
    }
}

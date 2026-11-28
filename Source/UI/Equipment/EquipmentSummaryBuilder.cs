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
        private sealed class ArmorPiece
        {
            public EquipmentEffectivePlan.Item Item = null!;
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

            EquipmentEffectivePlan plan = EquipmentEffectivePlan.Build(set, catalog);
            return Build(
                plan,
                catalog,
                pawn,
                plan.PrimaryEquipmentDefName ?? set.PrimaryEquipmentAlternatives?.FirstOrDefault(),
                plan.Inventory.Count > 0 ? plan.Inventory : null,
                set.Inventory);
        }

        public static List<EquipmentSummaryRow> BuildActual(Pawn? pawn)
        {
            List<EquipmentSummaryRow> rows = new List<EquipmentSummaryRow>();
            if (pawn?.apparel == null)
            {
                return rows;
            }

            List<EquipmentEffectivePlan.Item> items = new List<EquipmentEffectivePlan.Item>();
            foreach (Apparel apparel in pawn.apparel.WornApparel)
            {
                ThingDef? def = apparel?.def;
                if (def?.apparel == null)
                {
                    continue;
                }
                EquipmentEffectivePlan.Item item = new EquipmentEffectivePlan.Item
                {
                    DefName = def.defName,
                    Def = def,
                    Stuff = apparel!.Stuff,
                    ActualThing = apparel
                };
                string bodyDefName = pawn.RaceProps.body.defName;
                foreach (BodyPartGroupDef group in def.apparel.bodyPartGroups
                    ?? new List<BodyPartGroupDef>())
                {
                    foreach (ApparelLayerDef layer in def.apparel.layers
                        ?? new List<ApparelLayerDef>())
                    {
                        ApparelSlotKey cell = new ApparelSlotKey(bodyDefName, group.defName,
                            layer.defName);
                        if (cell.IsValid)
                        {
                            item.Cells.Add(cell);
                        }
                    }
                }
                items.Add(item);
            }
            AddGeneralBenefits(rows, items);
            AddFeatures(rows, items, false);
            AddResistances(rows, items);
            return rows;
        }

        public static List<EquipmentSummaryRow> Build(
            EquipmentEffectivePlan plan,
            EquipmentCatalogSnapshot catalog,
            Pawn? pawn,
            string? primaryDefName,
            IReadOnlyDictionary<string, int>? inventory,
            IReadOnlyCollection<InventoryTarget>? fallbackInventory = null,
            bool includeWeight = true)
        {
            List<EquipmentSummaryRow> rows = new List<EquipmentSummaryRow>();
            if (plan == null)
            {
                return rows;
            }

            List<InventoryTarget> weightInventory = inventory != null
                ? inventory.Select(pair => new InventoryTarget { DefName = pair.Key, Expected = pair.Value }).ToList()
                : (fallbackInventory != null ? fallbackInventory.ToList() : new List<InventoryTarget>());
            if (includeWeight)
            {
                AddWeight(rows, plan.Items, primaryDefName, weightInventory, pawn);
            }
            AddGeneralBenefits(rows, plan.Items);
            AddFeatures(rows, plan.Items);
            AddBodyGroups(rows, plan.Items);
            return rows;
        }

        private static void AddWeight(List<EquipmentSummaryRow> rows,
            List<EquipmentEffectivePlan.Item> items, string? primaryDefName,
            IEnumerable<InventoryTarget>? inventory, Pawn? pawn)
        {
            float weight = EquipmentWeightCalculator.ExpectedWeight(
                items.Select(item => item.DefName),
                primaryDefName,
                inventory,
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

        private static void AddGeneralBenefits(List<EquipmentSummaryRow> rows, List<EquipmentEffectivePlan.Item> items)
        {
            Dictionary<StatDef, float> totals = new Dictionary<StatDef, float>();
            Dictionary<StatDef, List<string>> sources = new Dictionary<StatDef, List<string>>();
            foreach (EquipmentEffectivePlan.Item item in items)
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
                List<string> rowSources = sources.TryGetValue(pair.Key, out List<string>? list) && list != null
                    ? list.Distinct(StringComparer.Ordinal).ToList()
                    : new List<string>();
                rows.Add(new EquipmentSummaryRow
                {
                    Section = "General",
                    Label = pair.Key.LabelCap.ToString(),
                    SubLabel = entry.ValueString,
                    Tooltip = pair.Key.description,
                    Sources = rowSources,
                    IconDefName = rowSources.FirstOrDefault()
                });
            }
        }

        private static void AddFeatures(List<EquipmentSummaryRow> rows, List<EquipmentEffectivePlan.Item> items,
            bool includeWeaponLines = true)
        {
            foreach (EquipmentEffectivePlan.Item item in items)
            {
                List<string> lines = includeWeaponLines
                    ? new List<string>(EquipmentItemDetails.WeaponLines(item.Def))
                    : new List<string>();
                if (item.Def.comps != null)
                {
                    StatRequest request = StatRequest.For(item.Def, item.Stuff, QualityCategory.Normal);
                    foreach (CompProperties comp in item.Def.comps)
                    {
                        IEnumerable<StatDrawEntry> source = comp.SpecialDisplayStats(request)
                            ?? Enumerable.Empty<StatDrawEntry>();
                        List<StatDrawEntry> entries = source.Where(entry => entry != null).ToList();
                        if (comp is CompProperties_ApparelReloadable apparelReloadable)
                        {
                            lines.Add(ChargeLine(apparelReloadable.chargeNoun, apparelReloadable.maxCharges,
                                apparelReloadable.destroyOnEmpty, apparelReloadable.ammoDef,
                                apparelReloadable.ammoCountToRefill, apparelReloadable.ammoCountPerCharge));
                        }
                        else if (comp is CompProperties_EquippableAbilityReloadable abilityReloadable)
                        {
                            lines.Add(ChargeLine(abilityReloadable.chargeNoun, abilityReloadable.maxCharges,
                                false, abilityReloadable.ammoDef,
                                abilityReloadable.ammoCountToRefill, abilityReloadable.ammoCountPerCharge));
                        }
                        else if (comp is CompProperties_ApparelVerbOwnerCharged charged)
                        {
                            string label = string.IsNullOrWhiteSpace(charged.chargeNoun)
                                ? OrderedWorkText.T("OrderedWork.Equipment.Metadata.Charges", "Charges")
                                : charged.chargeNoun.CapitalizeFirst();
                            string value = charged.maxCharges.ToString();
                            if (charged.destroyOnEmpty)
                            {
                                value += " · " + OrderedWorkText.T("OrderedWork.Equipment.Metadata.DestroyOnEmpty", "destroy on empty");
                            }
                            lines.Add(label + " " + value);
                        }
                        else
                        {
                            foreach (StatDrawEntry entry in entries)
                            {
                                lines.Add(entry.LabelCap + ": " + entry.ValueString);
                            }
                        }
                    }
                }
                if (lines.Count == 0)
                {
                    continue;
                }
                rows.Add(new EquipmentSummaryRow
                {
                    Section = "Features",
                    Label = item.Def.LabelCap.ToString(),
                    SubLabel = lines[0],
                    Tooltip = string.Join("\n", lines),
                    DefName = item.DefName,
                    IconDefName = item.DefName,
                    Sources = new List<string>()
                });
            }
        }

        private static string ChargeLine(string? chargeNoun, int maxCharges, bool destroyOnEmpty,
            ThingDef? ammoDef, int ammoCountToRefill, int ammoCountPerCharge)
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
            return label + " " + value;
        }

        private static void AddBodyGroups(List<EquipmentSummaryRow> rows, List<EquipmentEffectivePlan.Item> items)
        {
            Dictionary<string, List<EquipmentEffectivePlan.Item>> groups = new Dictionary<string, List<EquipmentEffectivePlan.Item>>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            foreach (EquipmentEffectivePlan.Item item in items)
            {
                foreach (string key in item.Cells
                    .Select(cell => cell.BodyPartGroupDefName)
                    .Distinct(StringComparer.Ordinal))
                {
                    if (!groups.TryGetValue(key, out List<EquipmentEffectivePlan.Item>? list) || list == null)
                    {
                        list = new List<EquipmentEffectivePlan.Item>();
                        groups[key] = list;
                        order.Add(key);
                    }
                    list.Add(item);
                }
            }

            foreach (string key in order)
            {
                List<EquipmentEffectivePlan.Item> groupItems = groups[key];
                List<ArmorPiece> pieces = groupItems
                    .Select(ArmorOf)
                    .Where(piece => piece.HasArmor)
                    .ToList();
                EquipmentEffectivePlan.Item first = pieces.Count > 0 ? pieces[0].Item : groupItems[0];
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

        private static void AddResistances(List<EquipmentSummaryRow> rows,
            List<EquipmentEffectivePlan.Item> items)
        {
            Dictionary<string, List<EquipmentEffectivePlan.Item>> groups =
                new Dictionary<string, List<EquipmentEffectivePlan.Item>>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            foreach (EquipmentEffectivePlan.Item item in items)
            {
                foreach (string key in item.Cells
                    .Select(cell => cell.BodyPartGroupDefName)
                    .Distinct(StringComparer.Ordinal))
                {
                    if (!groups.TryGetValue(key, out List<EquipmentEffectivePlan.Item>? list)
                        || list == null)
                    {
                        list = new List<EquipmentEffectivePlan.Item>();
                        groups[key] = list;
                        order.Add(key);
                    }
                    list.Add(item);
                }
            }

            foreach (string key in order)
            {
                List<ArmorPiece> pieces = groups[key]
                    .Select(ArmorOf)
                    .Where(piece => piece.HasArmor)
                    .ToList();
                if (pieces.Count == 0)
                {
                    continue;
                }
                ArmorPiece best = BestArmor(pieces);
                EquipmentEffectivePlan.Item first = best.Item;
                rows.Add(new EquipmentSummaryRow
                {
                    Section = "Resistances",
                    Label = GroupLabel(key),
                    SubLabel = FormatArmor(best),
                    IconDefName = first.DefName,
                    DefName = first.DefName,
                    Tooltip = GroupTooltip(key, pieces),
                    Sources = new[] { best.Item.DefName }
                        .Concat(pieces.Select(piece => piece.Item.DefName))
                        .Distinct(StringComparer.Ordinal)
                        .ToList()
                });
            }
        }
        private static ArmorPiece BestArmor(List<ArmorPiece> pieces)
        {
            return pieces
                .OrderByDescending(piece => piece.Sharp + piece.Blunt + piece.Heat)
                .ThenByDescending(piece => piece.Sharp)
                .ThenByDescending(piece => piece.Blunt)
                .ThenByDescending(piece => piece.Heat)
                .ThenBy(piece => piece.Item.DefName, StringComparer.Ordinal)
                .First();
        }

        private static ArmorPiece ArmorOf(EquipmentEffectivePlan.Item item)
        {
            Thing? actual = item.ActualThing;
            bool useActual = actual != null && !actual.Destroyed;
            return new ArmorPiece
            {
                Item = item,
                Sharp = useActual
                    ? actual!.GetStatValue(StatDefOf.ArmorRating_Sharp)
                    : item.Def.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp, item.Stuff),
                Blunt = useActual
                    ? actual!.GetStatValue(StatDefOf.ArmorRating_Blunt)
                    : item.Def.GetStatValueAbstract(StatDefOf.ArmorRating_Blunt, item.Stuff),
                Heat = useActual
                    ? actual!.GetStatValue(StatDefOf.ArmorRating_Heat)
                    : item.Def.GetStatValueAbstract(StatDefOf.ArmorRating_Heat, item.Stuff)
            };
        }

        private static string FormatArmor(ArmorPiece piece)
        {
            return "S " + piece.Sharp.ToStringPercent() + ", B " + piece.Blunt.ToStringPercent()
                + ", H " + piece.Heat.ToStringPercent();
        }

        private static string GroupTooltip(string key, List<ArmorPiece> pieces)
        {
            List<string> lines = new List<string>
            {
                GroupLabel(key),
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.Layers", "Layers") + ": " + pieces.Count
            };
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

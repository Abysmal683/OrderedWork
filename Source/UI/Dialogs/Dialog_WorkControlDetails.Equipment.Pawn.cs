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
    {
        private enum AddableMode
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
            public EquipmentCandidateColor Color;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
        }

        private sealed class InventoryEntry
        {
            public Thing Thing = null!;
            public int Count;
            public string Key = "";
            public bool Carried;

            public bool IsWeapon => Thing is ThingWithComps comp
                && comp.def.equipmentType == EquipmentType.Primary;
        }

        private readonly HashSet<ApparelSlotKey> selectedPawnCells = new HashSet<ApparelSlotKey>();
        private int selectedPawnLayerTab;
        private AddableMode addableMode = AddableMode.Wear;
        private string equipmentAddSearch = "";
        private EquipmentViewLayout? equipmentPawnCellLayout;
        private EquipmentCatalogSnapshot? equipmentPawnCellLayoutCatalog;
        private Vector2 equipmentCellsScroll;
        private Vector2 equipmentAddScroll;
        private Vector2 equipmentWeaponsScroll;
        private Vector2 equipmentSummaryScroll;
        private Vector2 equipmentInventoryScroll;
        private readonly object cellsScrollOwner = new object();
        private readonly object addScrollOwner = new object();
        private readonly object weaponsScrollOwner = new object();
        private readonly object summaryScrollOwner = new object();
        private readonly object inventoryScrollOwner = new object();
        private readonly List<string> inventoryOrder = new List<string>();
        private string? dragInventoryDef;
        private List<AddableCandidate>? equipmentAddCandidates;
        private int equipmentAddCacheTick = -1;
        private string equipmentAddCacheKey = "";
        private Pawn? equipmentAddCachePawn;
        private EquipmentEffectivePlan? equipmentAddCachePlan;
        private List<Thing>? addableScanThings;
        private int addableScanIndex;
        private bool addableScanActive;
        private string addableScanKey = "";
        private Dictionary<string, AddableCandidate>? addableScanGroups;
        private EquipmentEffectivePlan? addableScanPlan;
        private EquipmentCatalogSnapshot? addableScanCatalog;

        private void ToggleAddableMode(AddableMode mode)
        {
            SetAddableMode(addableMode == mode ? AddableMode.Wear : mode);
        }

        private void SetAddableMode(AddableMode mode)
        {
            addableMode = mode;
            if (mode != AddableMode.CellFilter)
            {
                selectedPawnCells.Clear();
            }
            equipmentAddCandidates = null;
            equipmentAddCacheTick = -1;
        }

        private void ResetPawnWorkspaceState()
        {
            selectedPawnCells.Clear();
            selectedPawnLayerTab = 0;
            addableMode = AddableMode.Wear;
            equipmentAddSearch = "";
            equipmentPawnCellLayout = null;
            equipmentPawnCellLayoutCatalog = null;
            equipmentCellsScroll = Vector2.zero;
            equipmentAddScroll = Vector2.zero;
            equipmentWeaponsScroll = Vector2.zero;
            equipmentSummaryScroll = Vector2.zero;
            equipmentAddCandidates = null;
            equipmentAddCacheTick = -1;
            equipmentAddCachePawn = null;
            equipmentAddCachePlan = null;
        }

        private void DrawPawnHeader(Rect area, PawnWorkOrder? entry, EquipmentEffectivePlan? plan,
            List<EquipmentSet> sets)
        {
            float capacity = pawn.GetStatValue(StatDefOf.CarryingCapacity);
            float gearMass = MassUtility.GearAndInventoryMass(pawn);
            string weight = gearMass.ToString("0.#") + " / " + capacity.ToString("0.#") + " kg";
            string carrying = pawn.carryTracker?.CarriedThing?.LabelCap.ToString() ?? "—";

            Rect portrait = new Rect(area.x, area.y, EquipmentUiMetrics.PawnPortraitWidth,
                EquipmentUiMetrics.PawnPortraitHeight);
            GUI.DrawTexture(portrait,
                PortraitsCache.Get(pawn, new Vector2(128f, 192f), Rot4.South),
                ScaleMode.ScaleToFit, true);

            float textX = portrait.xMax + EquipmentUiMetrics.PawnPortraitGap;
            float textWidth = Mathf.Max(0f, area.width - portrait.width - EquipmentUiMetrics.PawnPortraitGap);
            Widgets.Label(new Rect(textX, area.y, textWidth, 22f),
                OrderedWorkText.T("OrderedWork.Equipment.CurrentGear", "Current gear"));
            Widgets.Label(new Rect(textX, area.y + 22f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Weight", "Weight") + ": " + weight);

            float barX = textX + Mathf.Min(210f, Mathf.Max(0f, textWidth * 0.45f));
            float barWidth = Mathf.Max(0f, textWidth - (barX - textX) - 4f);
            if (barWidth > 30f)
            {
                Rect bar = new Rect(barX, area.y + 26f, Mathf.Min(barWidth, 260f), 10f);
                Widgets.DrawBoxSolid(bar, UiColors.Card);
                float ratio = capacity > 0f ? Mathf.Clamp01(gearMass / capacity) : 0f;
                Widgets.DrawBoxSolid(new Rect(bar.x, bar.y, bar.width * ratio, bar.height),
                    ratio >= 1f ? UiColors.WarningText : UiColors.PreviewFill);
                Widgets.DrawBox(bar, 1);
            }
            Widgets.Label(new Rect(textX, area.y + 42f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Carrying", "Carrying") + ": " + carrying);

            if (area.width > 620f)
            {
                float rightX = area.xMax - 300f;
                WorkTypeSetBinding? active = GetWorkTypeSetBindings(sets)
                    .FirstOrDefault(binding => binding.Active);
                int forcedCount = entry?.equipmentOverrides?.Count(value =>
                    value != null && string.Equals(value.kind, "forced_apparel", StringComparison.Ordinal)) ?? 0;
                int wornCount = pawn.apparel?.WornApparel.Count ?? 0;
                Widgets.Label(new Rect(rightX, area.y, 300f, 20f),
                    OrderedWorkText.T("OrderedWork.Equipment.ActiveWork", "Active Work") + ": "
                    + (active != null
                        ? active.Set.Name + " · " + DefLabel(active.WorkTypeDefName)
                        : "—"));
                Widgets.Label(new Rect(rightX, area.y + 22f, 300f, 20f),
                    OrderedWorkText.T("OrderedWork.Equipment.Worn", "Worn") + ": " + wornCount
                    + "  ·  " + OrderedWorkText.T("OrderedWork.Equipment.ForcedShort", "Forced") + ": "
                    + forcedCount);
                Widgets.Label(new Rect(rightX, area.y + 42f, 300f, 20f),
                    OrderedWorkText.T("OrderedWork.Equipment.PlanPieces", "Plan pieces") + ": "
                    + (plan?.ByCell.Count ?? 0));
            }
        }


        private void DrawPawnWeapons(Rect area)
        {
            UiRows rows = new UiRows(area, 22f, 4f);
            Widgets.Label(rows.Next(22f),
                T("OrderedWork.Equipment.WeaponsEquipables", "Weapons & equipables"));

            ThingWithComps? primary = pawn.equipment?.Primary;
            ThingWithComps? pending = EquipmentDressTracker.PendingEquip(pawn).FirstOrDefault();
            ThingWithComps? display = primary ?? pending;
            Rect card = rows.Next(Mathf.Min(UiCard.RowHeight(true), Mathf.Max(44f, rows.Remaining.height)));
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Widgets.DrawBox(card, 1);
            bool primarySelected = addableMode == AddableMode.Primary;
            bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
            if (primarySelected || hovered)
            {
                Color previousHover = GUI.color;
                GUI.color = primarySelected ? UiColors.SelectionGreen : UiColors.AvailableHighlight;
                Widgets.DrawBox(card, 2);
                GUI.color = previousHover;
            }

            Rect iconRect = new Rect(card.x + 6f, card.y + 5f, 38f,
                Mathf.Max(34f, card.height - 10f));
            if (primary != null)
            {
                Widgets.ThingIcon(iconRect, primary, 1f, null, false, 1f, false);
            }
            else if (pending != null)
            {
                Widgets.ThingIcon(iconRect, pending, 0.35f, null, false, 1f, false);
            }

            Rect ghostRect = new Rect(card.xMax - 38f, card.y + 6f, 32f,
                Mathf.Max(28f, card.height - 12f));
            if (primary != null && pending != null)
            {
                Widgets.ThingIcon(ghostRect, pending, 0.35f, null, false, 1f, false);
            }

            float textX = iconRect.xMax + 8f;
            float textRight = primary != null ? ghostRect.x : card.xMax - 6f;
            float textWidth = Mathf.Max(0f, textRight - textX - 4f);
            string quality = QualityLabel(display);
            string durability = display != null
                ? display.HitPoints + "/" + display.MaxHitPoints
                : "—";
            Widgets.Label(new Rect(textX, card.y + 4f, textWidth, 22f), quality);
            Widgets.Label(new Rect(textX, card.y + 24f, textWidth, 20f), durability);

            string tooltip = T("OrderedWork.Equipment.PrimaryWeapon", "Primary weapon")
                + ": " + (primary?.LabelCap.ToString() ?? T("OrderedWork.Equipment.None", "None"));
            if (primary != null)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Quality", "Quality") + ": "
                    + QualityLabel(primary)
                    + "\n" + T("OrderedWork.Equipment.Metadata.Material", "Material") + ": "
                    + (primary.Stuff?.LabelCap.ToString() ?? "—")
                    + "\n" + T("OrderedWork.Equipment.Durability", "Durability") + ": "
                    + primary.HitPoints + "/" + primary.MaxHitPoints;
            }
            if (pending != null)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Equipping", "Equipping") + ": "
                    + pending.LabelCap;
            }
            TooltipHandler.TipRegion(card, tooltip);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
            {
                OpenPrimaryMenu(primary);
                Event.current.Use();
                return;
            }
            if (Widgets.ButtonInvisible(card))
            {
                ToggleAddableMode(AddableMode.Primary);
            }
        }

        private static string QualityLabel(Thing? thing)
        {
            return thing != null && thing.TryGetQuality(out QualityCategory quality)
                ? QualityUtility.GetLabel(quality).CapitalizeFirst()
                : "—";
        }

        private static string QualityShortLabel(Thing? thing)
        {
            return thing != null && thing.TryGetQuality(out QualityCategory quality)
                ? QualityUtility.GetLabelShort(quality).CapitalizeFirst()
                : "";
        }


        private void DrawPawnInventory(Rect area)
        {
            List<InventoryEntry> entries = GetInventoryEntries();
            List<EquipmentDressTracker.PendingInventoryJob> pending =
                EquipmentDressTracker.PendingInventory(pawn);
            Rect dropAll = new Rect(area.xMax - 70f, area.y, 70f, 20f);
            Rect inventoryHeader = new Rect(area.x, area.y, Mathf.Max(0f, area.width - 74f), 22f);
            Widgets.Label(inventoryHeader,
                T("OrderedWork.Equipment.Inventory", "Inventory") + " · " + entries.Count
                + (pending.Count > 0 ? " + " + pending.Count : ""));
            if (Widgets.ButtonInvisible(inventoryHeader))
            {
                ToggleAddableMode(AddableMode.Inventory);
            }
            if (UiButtonBar.Button(dropAll,
                T("OrderedWork.Equipment.DropAllInventory", "Drop all"),
                entries.Count > 0,
                T("OrderedWork.Equipment.DropAllInventoryTip", "Drop every inventory item.")))
            {
                DropAllInventory(entries);
            }
            if (entries.Count == 0 && pending.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 26f, area.width, 22f), "—");
                return;
            }
            foreach (InventoryEntry entry in entries)
            {
                if (!inventoryOrder.Contains(entry.Key))
                {
                    inventoryOrder.Add(entry.Key);
                }
            }
            entries = entries
                .OrderBy(entry => inventoryOrder.IndexOf(entry.Key))
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .ToList();

            Rect list = new Rect(area.x, area.y + 24f, area.width, Mathf.Max(0f, area.height - 24f));
            float gridWidth = Mathf.Max(0f, list.width - 16f);
            Rect gridArea = new Rect(0f, 0f, gridWidth, list.height);
            int columns = UiFlowGrid.Columns(gridArea);
            float size = UiFlowGrid.CellSize(gridArea, columns);
            float contentHeight = UiFlowGrid.ContentHeight(entries.Count + pending.Count + 1, columns, size);
            UiScrollPane.Draw(list, ref equipmentInventoryScroll, contentHeight, inventoryScrollOwner,
                delegate(Rect view)
                {
                    DrawInventoryAddTile(UiFlowGrid.Cell(view, 0, columns, size));
                    for (int i = 0; i < pending.Count; i++)
                    {
                        DrawPendingInventoryCard(
                            UiFlowGrid.Cell(view, 1 + i, columns, size), pending[i]);
                    }
                    for (int i = 0; i < entries.Count; i++)
                    {
                        InventoryEntry entry = entries[i];
                        Rect card = UiFlowGrid.Cell(view, 1 + pending.Count + i, columns, size);
                        string tooltip = (entry.Carried
                                ? T("OrderedWork.Equipment.Carried", "Carried") + ": "
                                : "") + entry.Thing.LabelCap + " x" + entry.Count
                            + "\n" + T("OrderedWork.Equipment.Quality", "Quality") + ": "
                            + QualityLabel(entry.Thing)
                            + "\n" + T("OrderedWork.Equipment.Metadata.Material", "Material") + ": "
                            + (entry.Thing.Stuff?.LabelCap.ToString() ?? "—")
                            + (entry.Thing.def.useHitPoints
                                ? "\n" + T("OrderedWork.Equipment.Durability", "Durability") + ": "
                                    + entry.Thing.HitPoints + "/" + entry.Thing.MaxHitPoints
                                : "");
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
                        {
                            OpenInventoryMenu(entry);
                            Event.current.Use();
                            return;
                        }
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
                        {
                            ToggleAddableMode(AddableMode.Inventory);
                            dragInventoryDef = entry.Key;
                        }
                        else if (dragInventoryDef != null && Event.current.type == EventType.MouseDrag
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition))
                            && !string.Equals(dragInventoryDef, entry.Key, StringComparison.Ordinal))
                        {
                            MoveInventoryOrder(dragInventoryDef, entry.Key);
                            dragInventoryDef = entry.Key;
                            Event.current.Use();
                        }
                        else if (Event.current.type == EventType.MouseUp)
                        {
                            dragInventoryDef = null;
                        }

                        bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
                        Widgets.DrawBoxSolid(card, UiColors.Card);
                        Widgets.DrawBox(card, 1);
                        if (hovered)
                        {
                            Color hoverColor = GUI.color;
                            GUI.color = UiColors.AvailableHighlight;
                            Widgets.DrawBox(card, 2);
                            GUI.color = hoverColor;
                        }
                        Widgets.ThingIcon(card.ContractedBy(4f), entry.Thing, 1f, null, false, 1f, false);
                        Text.Font = GameFont.Tiny;
                        Color previous = GUI.color;
                        GUI.color = UiColors.WarningText;
                        Widgets.Label(new Rect(card.x + 2f, card.yMax - 14f, 30f, 12f),
                            "x" + entry.Count);
                        GUI.color = previous;
                        Text.Font = GameFont.Small;
                    }
                });
        }

        private void DrawInventoryAddTile(Rect card)
        {
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Color previous = GUI.color;
            bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
            GUI.color = addableMode == AddableMode.Inventory
                ? UiColors.SelectionGreen
                : hovered ? UiColors.AvailableHighlight : Color.white;
            Widgets.DrawBox(card, addableMode == AddableMode.Inventory || hovered ? 2 : 1);
            GUI.color = previous;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(card, "+");
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(card,
                T("OrderedWork.Equipment.AddFromMap", "Add from map"));
            if (Widgets.ButtonInvisible(card))
            {
                ToggleAddableMode(AddableMode.Inventory);
            }
        }

        private void DrawPendingInventoryCard(Rect card,
            EquipmentDressTracker.PendingInventoryJob pending)
        {
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Widgets.DrawBox(card, 1);
            Widgets.ThingIcon(card.ContractedBy(5f), pending.Thing, 0.35f, null, false, 1f, false);
            Text.Font = GameFont.Tiny;
            Color textColor = GUI.color;
            GUI.color = UiColors.WarningText;
            Widgets.Label(new Rect(card.xMax - 28f, card.yMax - 14f, 26f, 12f),
                "+" + pending.Count);
            GUI.color = textColor;
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(card,
                T("OrderedWork.Equipment.Incoming", "Incoming") + ": "
                + pending.Thing.LabelCap + " x" + pending.Count);
        }

        private List<InventoryEntry> GetInventoryEntries()
        {
            Dictionary<string, InventoryEntry> result =
                new Dictionary<string, InventoryEntry>(StringComparer.Ordinal);
            IEnumerable<Thing> inventoryThings = pawn.inventory?.innerContainer ?? Enumerable.Empty<Thing>();
            foreach (Thing thing in inventoryThings)
            {
                AddInventoryEntry(result, thing, false);
            }
            Thing? carried = pawn.carryTracker?.CarriedThing;
            if (carried != null)
            {
                AddInventoryEntry(result, carried, true);
            }
            return result.Values
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .ToList();
        }

        private static void AddInventoryEntry(Dictionary<string, InventoryEntry> result,
            Thing? thing, bool carried)
        {
            if (thing == null || thing.Destroyed)
            {
                return;
            }
            string quality = thing.TryGetQuality(out QualityCategory value)
                ? QualityUtility.GetLabel(value)
                : "";
            string identity = thing.def.defName + "|" + (thing.Stuff?.defName ?? "") + "|"
                + quality + "|" + (thing.def.stackLimit > 1
                    ? "stack|" + thing.HitPoints
                    : "thing|" + thing.thingIDNumber)
                + "|" + (carried ? "carried" : "inventory");
            if (result.TryGetValue(identity, out InventoryEntry? entry))
            {
                entry.Count += thing.stackCount;
                return;
            }
            result[identity] = new InventoryEntry
            {
                Thing = thing,
                Count = thing.stackCount,
                Key = identity,
                Carried = carried
            };
        }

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
                                (ThingWithComps)entry.Thing))
                        {
                            Messages.Message(T("OrderedWork.Equipment.InventoryEquipFailed",
                                "Could not equip that inventory weapon."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    }));
            }
            if (entry.Thing is Apparel apparel)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.EquipInventoryApparel", "Wear apparel"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipApparelFromInventory(pawn, apparel))
                        {
                            Messages.Message(T("OrderedWork.Equipment.EquipDirectFailed",
                                "Could not queue the Wear job."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.WearAndCollect", "Wear and collect replaced"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipApparelFromInventory(pawn, apparel, true))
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
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.NoActions", "No actions."), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        private void DropAllInventory(List<InventoryEntry> entries)
        {
            foreach (InventoryEntry entry in entries.ToList())
            {
                DropEntry(entry, entry.Count);
            }
        }

        private void DropEntry(InventoryEntry entry, int count)
        {
            if (!EquipmentExecutionService.DropInventory(pawn, entry.Thing, count))
            {
                Messages.Message(T("OrderedWork.Equipment.DropFailed",
                    "Could not drop the item."), MessageTypeDefOf.RejectInput, false);
            }
        }

        private void MoveInventoryOrder(string from, string to)
        {
            int fromIndex = inventoryOrder.IndexOf(from);
            int toIndex = inventoryOrder.IndexOf(to);
            if (fromIndex < 0 || toIndex < 0 || fromIndex == toIndex)
            {
                return;
            }
            string value = inventoryOrder[fromIndex];
            inventoryOrder.RemoveAt(fromIndex);
            inventoryOrder.Insert(toIndex, value);
        }

        private void OpenPrimaryMenu(ThingWithComps? primary)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (primary != null)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.MovePrimaryToInventory", "Move to inventory"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropPrimary(pawn, true))
                        {
                            Messages.Message(T("OrderedWork.Equipment.PrimaryActionFailed",
                                "Could not move the primary weapon."), MessageTypeDefOf.RejectInput, false);
                        }
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.InfoCard", "Info card"),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_InfoCard(primary, null));
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.DropPrimary", "Drop on the ground"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropPrimary(pawn, false))
                        {
                            Messages.Message(T("OrderedWork.Equipment.PrimaryActionFailed",
                                "Could not drop the primary weapon."), MessageTypeDefOf.RejectInput, false);
                        }
                    }));
            }
            else
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.None", "None"), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void DrawPawnSummary(Rect area, EquipmentCatalogSnapshot catalog)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 22f),
                T("OrderedWork.Equipment.CurrentSummary", "Current summary"));
            Rect list = new Rect(area.x, area.y + 28f, area.width, Mathf.Max(0f, area.height - 28f));
            List<EquipmentSummaryRow> summary = EquipmentSummaryBuilder.BuildActual(pawn, catalog);
            if (summary.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.NoSummary", "No worn gear."));
                return;
            }

            float rowHeight = UiCard.RowHeight(true);
            int sections = summary.Select(row => row.Section).Distinct(StringComparer.Ordinal).Count();
            float contentHeight = sections * 20f + summary.Count * (rowHeight + 4f) + 6f;
            UiScrollPane.Draw(list, ref equipmentSummaryScroll,
                Mathf.Max(list.height, contentHeight), summaryScrollOwner, delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, rowHeight, 4f);
                    string section = "";
                    foreach (EquipmentSummaryRow row in summary)
                    {
                        if (!string.Equals(section, row.Section, StringComparison.Ordinal))
                        {
                            section = row.Section;
                            Widgets.Label(rows.Next(20f), SummarySectionLabel(section));
                        }
                        Rect rowRect = rows.Next();
                        Texture2D? icon = row.IconDefName != null
                            ? ApparelIconResolver.IconOf(row.IconDefName)
                            : null;
                        UiCard.Draw(rowRect, row.Label, row.SubLabel, false, icon, row.Tooltip,
                            null, null, false, row.TextColor);
                    }
                });
        }


        private void DrawPawnCells(Rect area, EquipmentCatalogSnapshot catalog)
        {
            Rect header = new Rect(area.x, area.y, area.width, 22f);
            Widgets.Label(new Rect(header.x, header.y, 48f, header.height),
                T("OrderedWork.Equipment.Cells", "Cells"));
            TooltipHandler.TipRegion(new Rect(header.x, header.y, 48f, header.height),
                T("OrderedWork.Equipment.CellsLegendWorn",
                    "Green: covered by worn equipment. Yellow: reserved/blocked by a worn footprint. Gray: empty. L: vanilla forced. Click selects; Shift/Ctrl toggles; right-click acts on the worn item."));
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(header, SelectedCellsLabel());
            Text.Anchor = TextAnchor.UpperLeft;

            EquipmentViewLayout layout = GetPawnCellLayout(catalog);
            if (layout.Tabs.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 28f, area.width, 24f),
                    T("OrderedWork.Equipment.NoCells", "No apparel cells."));
                return;
            }

            selectedPawnLayerTab = Mathf.Clamp(selectedPawnLayerTab, 0, layout.Tabs.Count - 1);
            EquipmentViewTab selectedTab = layout.Tabs[selectedPawnLayerTab];
            Rect combo = new Rect(area.x + 52f, area.y,
                Mathf.Min(190f, Mathf.Max(80f, area.width - 70f)), 22f);
            if (UiButtonBar.Button(combo, TabLabel(selectedTab.Id), true,
                T("OrderedWork.Equipment.ChooseLayer", "Choose the layer group.")))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                for (int i = 0; i < layout.Tabs.Count; i++)
                {
                    int index = i;
                    options.Add(new FloatMenuOption(TabLabel(layout.Tabs[i].Id), delegate
                    {
                        selectedPawnLayerTab = index;
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            Rect cellActions = new Rect(combo.xMax + 4f, combo.y, 24f, 22f);
            if (UiButtonBar.Button(cellActions, "…",
                pawn.apparel != null && pawn.apparel.WornApparel.Count > 0,
                T("OrderedWork.Equipment.EquipmentActions", "Equipped item actions.")))
            {
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption(
                        T("OrderedWork.Equipment.DropAllWorn", "Drop all equipped"),
                        delegate { ApplyToAllWorn(false, Event.current.shift); }),
                    new FloatMenuOption(
                        T("OrderedWork.Equipment.StoreAllWorn", "Remove and store all"),
                        delegate { ApplyToAllWorn(true, Event.current.shift); })
                }));
            }

            BuildWornCoverage(catalog, out Dictionary<ApparelSlotKey, List<Apparel>> direct,
                out HashSet<ApparelSlotKey> blocked);
            Dictionary<ApparelSlotKey, Apparel> forcedPieces = BuildVanillaForcedCellMap(catalog);
            Dictionary<ApparelSlotKey, List<Apparel>> pending = BuildPendingCoverage(catalog);
            int maxCells = selectedTab.Rows.Count == 0 ? 1 : selectedTab.Rows.Max(row => row.Cells.Count);
            Rect body = new Rect(area.x, area.y + 28f, area.width,
                Mathf.Max(0f, area.height - 28f));
            float cellSize = Mathf.Clamp((body.width - 116f) / Mathf.Max(1, maxCells) - 6f, 24f, 34f);
            float contentHeight = Mathf.Max(body.height,
                selectedTab.Rows.Count * (cellSize + 10f) + 6f);
            float contentWidth = 110f + maxCells * (cellSize + 6f);
            UiScrollPane.Draw(body, ref equipmentCellsScroll, contentHeight, cellsScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(new Rect(0f, 4f, view.width, view.height - 4f),
                        cellSize, 10f);
                    int rowIndex = 0;
                    foreach (EquipmentViewRow row in selectedTab.Rows)
                    {
                        Rect rowRect = rows.Next();
                        if ((rowIndex++ & 1) == 1)
                        {
                            Widgets.DrawBoxSolid(rowRect, UiColors.RowZebra);
                        }
                        DrawRowLabel(rowRect, cellSize, RowLabel(row.Id));
                        Rect cellsArea = new Rect(rowRect.x + 106f, rowRect.y,
                            Mathf.Max(0f, rowRect.width - 110f), cellSize);
                        for (int i = 0; i < row.Cells.Count; i++)
                        {
                            DrawPawnCell(UiGrid.Cell(cellsArea, i, cellSize, 6f), row.Cells[i],
                                direct, blocked, forcedPieces, pending);
                        }
                    }
                }, true, contentWidth);
        }

        private static void DrawRowLabel(Rect rowRect, float cellSize, string label)
        {
            float lineHeight = Text.LineHeight;
            float y = rowRect.y + Mathf.Max(0f, (cellSize - lineHeight) * 0.5f);
            Widgets.LabelEllipses(new Rect(rowRect.x + 6f, y, 96f, lineHeight), label);
        }


        private Dictionary<ApparelSlotKey, List<Apparel>> BuildPendingCoverage(
            EquipmentCatalogSnapshot catalog)
        {
            Dictionary<ApparelSlotKey, List<Apparel>> result =
                new Dictionary<ApparelSlotKey, List<Apparel>>();
            foreach (Apparel apparel in EquipmentDressTracker.PendingApparel(pawn))
            {
                if (apparel == null
                    || !catalog.Footprints.TryGetValue(apparel.def.defName, out ApparelFootprint? footprint)
                    || footprint == null)
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    if (!result.TryGetValue(cell, out List<Apparel>? list))
                    {
                        list = new List<Apparel>();
                        result[cell] = list;
                    }
                    list.Add(apparel);
                }
            }
            return result;
        }

        private void BuildWornCoverage(EquipmentCatalogSnapshot catalog,
            out Dictionary<ApparelSlotKey, List<Apparel>> direct,
            out HashSet<ApparelSlotKey> blocked)
        {
            direct = new Dictionary<ApparelSlotKey, List<Apparel>>();
            blocked = new HashSet<ApparelSlotKey>();
            foreach (Apparel apparel in pawn.apparel?.WornApparel ?? new List<Apparel>())
            {
                if (apparel == null
                    || !catalog.Footprints.TryGetValue(apparel.def.defName, out ApparelFootprint? footprint)
                    || footprint == null)
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    if (!direct.TryGetValue(cell, out List<Apparel>? list))
                    {
                        list = new List<Apparel>();
                        direct[cell] = list;
                    }
                    list.Add(apparel);
                }
                foreach (ApparelSlotKey cell in footprint.BlockedCells)
                {
                    blocked.Add(cell);
                }
            }
            blocked.ExceptWith(direct.Keys);
        }


        private void OpenCellMenu(ApparelSlotKey cell,
            IReadOnlyDictionary<ApparelSlotKey, List<Apparel>> direct,
            IReadOnlyDictionary<ApparelSlotKey, Apparel> forcedPieces)
        {
            direct.TryGetValue(cell, out List<Apparel>? pieces);
            Apparel? wornPiece = pieces?.FirstOrDefault();
            forcedPieces.TryGetValue(cell, out Apparel? forcedPiece);
            bool forced = forcedPiece != null || IsVanillaForced(wornPiece);
            string target = (wornPiece ?? forcedPiece)?.LabelCap.ToString()
                ?? T("OrderedWork.Equipment.Equipment", "equipment");
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (wornPiece != null || forcedPiece != null)
            {
                options.Add(new FloatMenuOption(
                    forced
                        ? string.Format(T("OrderedWork.Equipment.UnlockEquipment", "Unlock {0}"), target)
                        : string.Format(T("OrderedWork.Equipment.LockEquipment", "Lock {0}"), target),
                    delegate
                    {
                        if (forced)
                        {
                            UnlockWorn(wornPiece ?? forcedPiece);
                        }
                        else if (wornPiece != null)
                        {
                            pawn.outfits?.forcedHandler?.SetForced(wornPiece, true);
                            InventoriesChanged();
                        }
                    }));
            }
            options.Add(new FloatMenuOption(
                T("OrderedWork.Equipment.MoveWornToInventory", "Move to inventory"),
                wornPiece != null ? (Action)delegate { RemoveWorn(wornPiece, true); } : null));
            options.Add(new FloatMenuOption(
                T("OrderedWork.Equipment.DropWorn", "Drop on the ground"),
                wornPiece != null ? (Action)delegate { RemoveWorn(wornPiece, false); } : null));
            if (wornPiece != null || forcedPiece != null)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.InfoCard", "Info card"),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_InfoCard(wornPiece ?? forcedPiece, null));
                    }));
            }
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.NoCellActions", "No cell actions."), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void UnlockWorn(Apparel? apparel)
        {
            if (apparel == null)
            {
                return;
            }
            pawn.outfits?.forcedHandler?.SetForced(apparel, false);
            InventoriesChanged();
        }

        private void ApplyToAllWorn(bool toInventory, bool queueOnly = false)
        {
            List<Apparel> worn = pawn.apparel.WornApparel.ToList();
            for (int i = 0; i < worn.Count; i++)
            {
                bool prioritize = i == 0 && (!queueOnly || pawn.jobs.curJob == null);
                RemoveWorn(worn[i], toInventory, prioritize);
            }
        }

        private void RemoveWorn(Apparel apparel, bool toInventory, bool prioritize = true)
        {
            EquipmentDressTracker.CancelFor(pawn, apparel);
            if (IsVanillaForced(apparel))
            {
                pawn.outfits?.forcedHandler?.SetForced(apparel, false);
            }
            if (!EquipmentExecutionService.RemoveWornApparel(pawn, apparel, toInventory, prioritize))
            {
                Messages.Message(
                    T("OrderedWork.Equipment.RemoveWornFailed", "Could not remove the worn item."),
                    MessageTypeDefOf.RejectInput, false);
            }
            InventoriesChanged();
        }

        private void InventoriesChanged()
        {
            equipmentCatalogCache = null;
            equipmentPawnPlanCache = null;
        }

        private static bool IsVanillaForced(Apparel? apparel)
        {
            return apparel != null && apparel.Wearer?.outfits?.forcedHandler?.IsForced(apparel) == true;
        }

        private void DrawPawnCell(Rect rect, ApparelSlotKey cell,
            IReadOnlyDictionary<ApparelSlotKey, List<Apparel>> direct,
            IReadOnlyCollection<ApparelSlotKey> blocked,
            IReadOnlyDictionary<ApparelSlotKey, Apparel> forcedPieces,
            IReadOnlyDictionary<ApparelSlotKey, List<Apparel>> pending)
        {
            bool selected = selectedPawnCells.Contains(cell);
            direct.TryGetValue(cell, out List<Apparel>? pieces);
            bool covered = pieces != null && pieces.Count > 0;
            bool reserved = !covered && blocked.Contains(cell);
            forcedPieces.TryGetValue(cell, out Apparel? forcedPiece);
            Apparel? shown = pieces?.FirstOrDefault() ?? forcedPiece;
            bool forced = forcedPiece != null || IsVanillaForced(shown);
            pending.TryGetValue(cell, out List<Apparel>? pendingPieces);
            Apparel? pendingPiece = pendingPieces?.FirstOrDefault();
            bool hasPending = pendingPiece != null;

            Color fill = covered
                ? UiColors.PreviewFill
                : reserved ? UiColors.PreviewWarningFill : UiColors.Card;
            Widgets.DrawBoxSolid(rect, fill);
            Widgets.DrawBox(rect, 1);
            if (selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.SelectionGreen;
                Widgets.DrawBox(rect, 2);
                GUI.color = previous;
            }
            if ((Mouse.IsOver(rect) || rect.Contains(Event.current.mousePosition)) && !selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.AvailableHighlight;
                Widgets.DrawBox(UiInset.All(rect, 2f), 2);
                GUI.color = previous;
            }

            if (shown != null)
            {
                float iconSize = Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                Rect iconRect = new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                    rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize);
                Widgets.ThingIcon(iconRect, shown, 1f, null, false, 1f, false);
            }
            if (pendingPiece != null)
            {
                float ghostSize = covered
                    ? 14f
                    : Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                float ghostX = covered ? rect.xMax - ghostSize - 2f : rect.x + (rect.width - ghostSize) * 0.5f;
                float ghostY = covered ? rect.yMax - ghostSize - 2f : rect.y + (rect.height - ghostSize) * 0.5f;
                Widgets.ThingIcon(new Rect(ghostX, ghostY, ghostSize, ghostSize),
                    pendingPiece, covered ? 0.55f : 0.35f, null, false, 1f, false);
            }
            if (forced)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.WarningText;
                Widgets.DrawBox(rect, 2);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(rect.xMax - 13f, rect.y + 1f, 12f, 12f), "L");
                Text.Font = GameFont.Small;
                GUI.color = previous;
            }
            if (selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.SelectionGreen;
                Widgets.DrawBox(UiInset.All(rect, 2f), 2);
                GUI.color = previous;
            }

            string tooltip = CellName(cell);
            if (pieces != null && pieces.Count > 0)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Worn", "Worn") + ": "
                    + string.Join(", ", pieces.Select(value => value.LabelCap.ToString()));
            }
            else if (reserved)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.ReservedByWorn",
                    "Reserved by a worn footprint.");
            }
            if (forced)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Forced", "Forced / locked");
            }
            TooltipHandler.TipRegion(rect, tooltip);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && (Mouse.IsOver(rect) || rect.Contains(Event.current.mousePosition)))
            {
                OpenCellMenu(cell, direct, forcedPieces);
                Event.current.Use();
                return;
            }
            if (Widgets.ButtonInvisible(rect))
            {
                bool additive = Event.current.shift || Event.current.control;
                if (additive)
                {
                    if (!selectedPawnCells.Add(cell))
                    {
                        selectedPawnCells.Remove(cell);
                    }
                }
                else if (selectedPawnCells.Contains(cell))
                {
                    selectedPawnCells.Remove(cell);
                }
                else
                {
                    selectedPawnCells.Clear();
                    selectedPawnCells.Add(cell);
                }
                addableMode = selectedPawnCells.Count > 0
                    ? AddableMode.CellFilter
                    : AddableMode.Wear;
                equipmentAddCandidates = null;
                equipmentAddCacheTick = -1;
            }
        }


        private EquipmentViewLayout GetPawnCellLayout(EquipmentCatalogSnapshot catalog)
        {
            if (equipmentPawnCellLayout == null || equipmentPawnCellLayoutCatalog != catalog)
            {
                string? currentTab = equipmentPawnCellLayout != null
                    && selectedPawnLayerTab >= 0
                    && selectedPawnLayerTab < equipmentPawnCellLayout.Tabs.Count
                        ? equipmentPawnCellLayout.Tabs[selectedPawnLayerTab].Id
                        : null;
                List<ApparelSlotKey> orderedCells = catalog.Cells
                    .OrderBy(cell => LayerOrder(cell.ApparelLayerDefName))
                    .ThenBy(cell => cell.ApparelLayerDefName, StringComparer.Ordinal)
                    .ThenBy(cell => cell.BodyPartGroupDefName, StringComparer.Ordinal)
                    .ToList();
                equipmentPawnCellLayout = EquipmentViewLayout.Build(
                    orderedCells,
                    TabFor,
                    cell => cell.BodyPartGroupDefName);
                equipmentPawnCellLayoutCatalog = catalog;
                int preserved = -1;
                if (currentTab != null)
                {
                    for (int i = 0; i < equipmentPawnCellLayout.Tabs.Count; i++)
                    {
                        if (equipmentPawnCellLayout.Tabs[i].Id == currentTab)
                        {
                            preserved = i;
                            break;
                        }
                    }
                }
                selectedPawnLayerTab = preserved >= 0 ? preserved : 0;
            }
            return equipmentPawnCellLayout;
        }

        private Dictionary<ApparelSlotKey, Apparel> BuildVanillaForcedCellMap(
            EquipmentCatalogSnapshot catalog)
        {
            Dictionary<ApparelSlotKey, Apparel> result =
                new Dictionary<ApparelSlotKey, Apparel>();
            foreach (Apparel apparel in pawn.outfits?.forcedHandler?.ForcedApparel
                ?? new List<Apparel>())
            {
                if (apparel == null
                    || !catalog.Footprints.TryGetValue(apparel.def.defName, out ApparelFootprint? footprint)
                    || footprint == null)
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    if (!result.ContainsKey(cell))
                    {
                        result[cell] = apparel;
                    }
                }
            }
            return result;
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
                .Where(candidate => candidate.Copies.Any(IsAddableThingAvailable))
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
                        Thing? copy = candidate.Copies.FirstOrDefault(IsAddableThingAvailable);
                        if (copy == null)
                        {
                            continue;
                        }
                        int freeCount = candidate.Copies
                            .Where(IsAddableThingAvailable)
                            .Sum(value => value.stackCount);
                        if (freeCount <= 0)
                        {
                            continue;
                        }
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
            if (thing == null || thing.Destroyed || !thing.Spawned || thing.Map != pawn.Map
                || thing.ParentHolder is Pawn_InventoryTracker
                || thing.ParentHolder is Pawn_EquipmentTracker
                || thing.ParentHolder is Pawn_ApparelTracker
                || pawn.inventory.innerContainer.Contains(thing))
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
            return pawn.CanReserve(thing)
                && pawn.CanReach(thing, PathEndMode.ClosestTouch, Danger.Deadly);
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
                queued = EquipmentExecutionService.EquipPrimaryNow(pawn, equipment);
            }
            else if (addableMode == AddableMode.Inventory)
            {
                queued = EquipmentExecutionService.TakeInventoryNow(pawn, copy, copy.stackCount);
            }
            else if (copy is Apparel apparel)
            {
                queued = EquipmentExecutionService.EquipApparelNow(pawn, apparel);
            }
            else
            {
                queued = false;
            }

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
                && tick - equipmentAddCacheTick < 30)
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
            addableScanThings = new List<Thing>(source);
            addableScanIndex = 0;
            addableScanActive = true;
            addableScanKey = cacheKey;
            addableScanGroups = new Dictionary<string, AddableCandidate>(StringComparer.Ordinal);
            addableScanPlan = plan;
            addableScanCatalog = catalog;
            equipmentAddCandidates = new List<AddableCandidate>();
        }

        private void ProcessAddableScan()
        {
            if (!addableScanActive || addableScanThings == null || addableScanGroups == null)
            {
                return;
            }
            const int batch = 96;
            int end = Mathf.Min(addableScanThings.Count, addableScanIndex + batch);
            for (; addableScanIndex < end; addableScanIndex++)
            {
                ScanAddableThing(addableScanThings[addableScanIndex]);
            }
            if (addableScanIndex < addableScanThings.Count)
            {
                equipmentAddCandidates = addableScanGroups.Values.ToList();
                return;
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
            if (thing == null || thing.Destroyed || !thing.Spawned || thing.Map != pawn.Map
                || thing.ParentHolder is Pawn_InventoryTracker
                || thing.ParentHolder is Pawn_EquipmentTracker
                || thing.ParentHolder is Pawn_ApparelTracker
                || pawn.inventory.innerContainer.Contains(thing)
                || (thing is Apparel worn && worn.Wearer != null))
            {
                return;
            }
            if (!pawn.CanReserve(thing) || !pawn.CanReach(thing, PathEndMode.ClosestTouch,
                    Danger.Deadly))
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
                candidate = new AddableCandidate
                {
                    DefName = thing.def.defName,
                    Label = thing.LabelCap.ToString(),
                    Details = ThingDetails(thing),
                    Tooltip = thing.LabelCap + "\n" + ThingDetails(thing),
                    Thing = thing,
                    IsWeapon = isWeapon,
                    IsForbidden = thing.IsForbidden(pawn),
                    Color = addableScanPlan?.EvaluateCandidate(thing.def.defName).Color
                        ?? EquipmentCandidateColor.Gray,
                    Cells = cells
                };
                addableScanGroups[identity] = candidate;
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
            return thing.def.defName + "|" + (thing.Stuff?.defName ?? "") + "|"
                + (thing.StyleDef?.defName ?? "") + "|"
                + (thing.OverrideGraphicIndex?.ToString() ?? "") + "|" + quality + "|"
                + thing.HitPoints + "|" + thing.stackCount;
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


        private static string ApparelDetails(Apparel apparel)
        {
            return ThingDetails(apparel);
        }

        private static string ThingDetails(Thing thing)
        {
            List<string> parts = new List<string>();
            if (thing.TryGetQuality(out QualityCategory quality))
            {
                parts.Add(QualityUtility.GetLabel(quality).CapitalizeFirst());
            }
            if (thing.Stuff != null)
            {
                parts.Add(thing.Stuff.LabelCap.ToString());
            }
            if (thing.def.useHitPoints && thing.MaxHitPoints > 0)
            {
                parts.Add(thing.HitPoints + "/" + thing.MaxHitPoints);
            }
            return string.Join(" · ", parts);
        }

        private static string SummarySectionLabel(string section)
        {
            return section switch
            {
                "General" => T("OrderedWork.Equipment.Metadata.Section.General", "General benefits"),
                "Features" => T("OrderedWork.Equipment.Metadata.Section.Features", "Features"),
                "Body" => T("OrderedWork.Equipment.Metadata.Section.Body", "Body parts"),
                _ => section
            };
        }

        private string AddableContextLabel()
        {
            if (addableMode == AddableMode.Primary)
            {
                return T("OrderedWork.Equipment.Weapons", "Weapons");
            }
            if (addableMode == AddableMode.Inventory)
            {
                return T("OrderedWork.Equipment.Inventory", "Inventory");
            }
            if (addableMode == AddableMode.CellFilter)
            {
                return SelectedCellsLabel();
            }
            return T("OrderedWork.Equipment.Apparel", "Apparel");
        }

        private string SelectedCellsLabel()
        {
            if (selectedPawnCells.Count == 0)
            {
                return T("OrderedWork.Equipment.AllCells", "All cells");
            }
            if (selectedPawnCells.Count == 1)
            {
                return CellName(selectedPawnCells.First());
            }
            return string.Format(T("OrderedWork.Equipment.CellCount", "{0} cells"),
                selectedPawnCells.Count);
        }

        private static string TabFor(ApparelSlotKey cell)
        {
            return cell.ApparelLayerDefName switch
            {
                "OnSkin" => "OnSkin",
                "Middle" => "Middle",
                "Shell" => "Shell",
                "Belt" => "Belt",
                "Overhead" => "Overhead",
                "EyeCover" => "EyeCover",
                _ => "Other"
            };
        }

        private static int LayerOrder(string layerDefName)
        {
            return layerDefName switch
            {
                "OnSkin" => 0,
                "Middle" => 1,
                "Shell" => 2,
                "Belt" => 3,
                "Overhead" => 4,
                "EyeCover" => 5,
                _ => 100
            };
        }

        private static string TabLabel(string id)
        {
            return T("OrderedWork.Equipment.Tabs." + id, LayerLabel(id));
        }

        private static string CellName(ApparelSlotKey cell)
        {
            return RowLabel(cell.BodyPartGroupDefName) + " · " + LayerLabel(cell.ApparelLayerDefName);
        }

        private static string RowLabel(string defName)
        {
            BodyPartGroupDef? def = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string LayerLabel(string defName)
        {
            ApparelLayerDef? def = DefDatabase<ApparelLayerDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string DefLabel(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

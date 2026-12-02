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
            equipmentInventoryExpectedView = false;
            equipmentInventoryExpectedScroll = Vector2.zero;
            ClearExpectedDragState();
            assignedSetDrag.Cancel();
            assignedSetDragRole = null;
        }

        private void DrawGearSection(Rect area)
        {
            // Mods that expand carrying capacity through MassUtility (e.g. backpack
            // accessories) patch this helper instead of only the pawn stat.
            float capacity = MassUtility.Capacity(pawn);
            float equipmentMass = pawn.equipment?.Primary?.GetStatValue(StatDefOf.Mass) ?? 0f;
            float apparelMass = 0f;
            if (pawn.apparel?.WornApparel != null)
            {
                foreach (Apparel apparel in pawn.apparel.WornApparel)
                {
                    apparelMass += apparel.GetStatValue(StatDefOf.Mass);
                }
            }
            float inventoryMass = 0f;
            if (pawn.inventory?.innerContainer != null)
            {
                foreach (Thing thing in pawn.inventory.innerContainer)
                {
                    inventoryMass += thing.GetStatValue(StatDefOf.Mass) * thing.stackCount;
                }
            }
            Thing? carriedThing = pawn.carryTracker?.CarriedThing;
            float carriedMass = carriedThing != null
                ? carriedThing.GetStatValue(StatDefOf.Mass) * carriedThing.stackCount
                : 0f;
            float gearMass = equipmentMass + apparelMass + inventoryMass + carriedMass;
            string weight = gearMass.ToString("0.#") + " / " + capacity.ToString("0.#") + " kg";
            string carrying = carriedThing?.LabelCap.ToString() ?? "—";

            Rect portrait = new Rect(area.x, area.y, EquipmentUiMetrics.PawnPortraitWidth,
                EquipmentUiMetrics.PawnPortraitHeight);
            GUI.DrawTexture(portrait,
                PortraitsCache.Get(pawn, new Vector2(128f, 192f), Rot4.South),
                ScaleMode.ScaleToFit, true);

            float textX = portrait.xMax + EquipmentUiMetrics.PawnPortraitGap;
            float textWidth = Mathf.Max(0f, area.width - portrait.width - EquipmentUiMetrics.PawnPortraitGap);
            Rect weightRect = new Rect(textX, area.y, textWidth, 20f);
            Widgets.Label(weightRect,
                OrderedWorkText.T("OrderedWork.Equipment.Weight", "Weight") + ": " + weight);
            TooltipHandler.TipRegion(weightRect, string.Format(
                OrderedWorkText.T("OrderedWork.Equipment.WeightTip",
                    "Equipment: {0} kg\nApparel: {1} kg\nInventory: {2} kg\nCarried: {3} kg\nCapacity: {4} kg"),
                equipmentMass.ToString("0.#"), apparelMass.ToString("0.#"),
                inventoryMass.ToString("0.#"), carriedMass.ToString("0.#"),
                capacity.ToString("0.#")));
            Widgets.Label(new Rect(textX, area.y + 22f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Carrying", "Carrying") + ": " + carrying);
            float cold = pawn.GetStatValue(StatDefOf.ComfyTemperatureMin);
            float heat = pawn.GetStatValue(StatDefOf.ComfyTemperatureMax);
            Rect comfortRect = new Rect(textX, area.y + 44f, textWidth, 20f);
            Widgets.Label(comfortRect,
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.Comfort", "Comfort") + ": "
                + cold.ToStringTemperature() + " – " + heat.ToStringTemperature());
            TooltipHandler.TipRegion(comfortRect,
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.ComfortTip",
                    "The pawn's comfortable temperature range after worn apparel. This is the pawn stat ComfyTemperatureMin/Max, not the apparel insulation offset."));
        }

        private void DrawJobStrip(Rect area)
        {
            Job? current = pawn.jobs?.curJob;
            string currentText = current?.GetReport(pawn) ?? "—";
            Widgets.Label(new Rect(area.x, area.y, Mathf.Max(0f, area.width - 92f), 20f),
                OrderedWorkText.T("OrderedWork.Equipment.CurrentJob", "Job") + ": " + currentText);
            var queue = pawn.jobs?.jobQueue;
            int queued = queue?.Count ?? 0;
            List<string> reports = new List<string>();
            if (queue != null)
            {
                foreach (QueuedJob queuedJob in queue)
                {
                    if (queuedJob?.job != null)
                    {
                        reports.Add(queuedJob.job.GetReport(pawn));
                    }
                }
            }
            string next = reports.Count > 0 ? " · " + reports[0] : "";
            string queueText = queued == 0
                ? OrderedWorkText.T("OrderedWork.Equipment.NoQueuedJobs", "Queue: —")
                : OrderedWorkText.T("OrderedWork.Equipment.QueuedJobs", "Queue") + ": " + queued + next;
            Widgets.Label(new Rect(area.x, area.y + 22f, Mathf.Max(0f, area.width - 92f), 20f),
                queueText);
            if (reports.Count > 0)
            {
                TooltipHandler.TipRegion(area, string.Join("\n", reports));
            }

            bool canCancel = EquipmentDressTracker.HasCancelable(pawn);
            if (UiButtonBar.Button(new Rect(area.xMax - 86f, area.y + 22f, 86f, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.CancelShort", "Cancel"),
                canCancel,
                OrderedWorkText.T("OrderedWork.Equipment.CancelGizmoTip",
                    "Cancel equipment jobs and player-forced jobs.")))
            {
                EquipmentDressTracker.CancelManualAndForced(pawn);
            }
        }

        private void DrawSetSection(Rect area, PawnWorkOrder? entry, EquipmentEffectivePlan? plan,
            List<EquipmentSet> sets)
        {
            WorkTypeSetBinding? active = GetWorkTypeSetBindings(sets)
                .FirstOrDefault(binding => binding.Active);
            int forcedCount = pawn.outfits?.forcedHandler?.ForcedApparel?.Count ?? 0;
            int wornCount = pawn.apparel?.WornApparel.Count ?? 0;
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.ActiveWork", "Active Work") + ": "
                + (active != null
                    ? DefLabel(active.WorkTypeDefName)
                    : "—"));
            Widgets.Label(new Rect(area.x, area.y + 22f, area.width, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Worn", "Worn") + ": " + wornCount
                + "  ·  " + OrderedWorkText.T("OrderedWork.Equipment.ForcedShort", "Forced") + ": "
                + forcedCount);
            Widgets.Label(new Rect(area.x, area.y + 44f, area.width, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.PlanPieces", "Plan pieces") + ": "
                + (plan?.ByCell.Count ?? 0));
        }

        private void DrawPawnHeader(Rect area, PawnWorkOrder? entry, EquipmentEffectivePlan? plan,
            List<EquipmentSet> sets)
        {
            if (area.width < 620f)
            {
                DrawGearSection(area);
                return;
            }

            float leftWidth = Mathf.Clamp(area.width * 0.27f, 210f, 260f);
            float rightWidth = Mathf.Clamp(area.width * 0.30f, 250f, 310f);
            Rect left = new Rect(area.x, area.y, leftWidth, area.height);
            Rect right = new Rect(area.xMax - rightWidth, area.y, rightWidth, area.height);
            Rect center = new Rect(left.xMax + 10f, area.y,
                Mathf.Max(0f, right.x - left.xMax - 20f), area.height);

            DrawGearSection(left);
            DrawJobStrip(center);
            DrawSetSection(right, entry, plan, sets);

            Color old = GUI.color;
            GUI.color = UiColors.SectionSeparator;
            Widgets.DrawLineVertical(left.xMax + 4f, area.y + 4f, area.height - 8f);
            Widgets.DrawLineVertical(right.x - 4f, area.y + 4f, area.height - 8f);
            GUI.color = old;
        }    }
}

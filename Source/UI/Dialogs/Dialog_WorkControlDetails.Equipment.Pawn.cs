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

        private void DrawJobStrip(Rect area)
        {
            Job? current = pawn.jobs?.curJob;
            string currentText = current?.GetReport(pawn) ?? "—";
            Widgets.Label(new Rect(area.x, area.y, Mathf.Max(0f, area.width - 76f), 20f),
                OrderedWorkText.T("OrderedWork.Equipment.CurrentJob", "Job") + ": " + currentText);
            var queue = pawn.jobs?.jobQueue;
            int queued = queue?.Count ?? 0;
            string queueText = queued == 0
                ? OrderedWorkText.T("OrderedWork.Equipment.NoQueuedJobs", "Queue: —")
                : OrderedWorkText.T("OrderedWork.Equipment.QueuedJobs", "Queue") + ": " + queued;
            Widgets.Label(new Rect(area.x, area.y + 22f, area.width, 20f), queueText);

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
            if (reports.Count > 0)
            {
                TooltipHandler.TipRegion(area, string.Join("\n", reports));
            }

            bool canCancel = EquipmentDressTracker.HasManual(pawn);
            Rect button = new Rect(area.xMax - 70f, area.y, 70f, 20f);
            bool oldEnabled = GUI.enabled;
            GUI.enabled = canCancel;
            if (Widgets.ButtonText(button,
                OrderedWorkText.T("OrderedWork.Equipment.CancelShort", "Cancel")))
            {
                EquipmentDressTracker.CancelManual(pawn);
            }
            GUI.enabled = oldEnabled;
        }

        private void DrawPawnHeader(Rect area, PawnWorkOrder? entry, EquipmentEffectivePlan? plan,
            List<EquipmentSet> sets)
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
            Widgets.Label(new Rect(textX, area.y, textWidth, 22f),
                OrderedWorkText.T("OrderedWork.Equipment.CurrentGear", "Current gear"));
            Rect weightRect = new Rect(textX, area.y + 22f, textWidth, 20f);
            Widgets.Label(weightRect,
                OrderedWorkText.T("OrderedWork.Equipment.Weight", "Weight") + ": " + weight);
            TooltipHandler.TipRegion(weightRect, string.Format(
                OrderedWorkText.T("OrderedWork.Equipment.WeightTip",
                    "Equipment: {0} kg\nApparel: {1} kg\nInventory: {2} kg\nCarried: {3} kg\nCapacity: {4} kg"),
                equipmentMass.ToString("0.#"), apparelMass.ToString("0.#"),
                inventoryMass.ToString("0.#"), carriedMass.ToString("0.#"),
                capacity.ToString("0.#")));
            Widgets.Label(new Rect(textX, area.y + 42f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Carrying", "Carrying") + ": " + carrying);
            float cold = pawn.GetStatValue(StatDefOf.ComfyTemperatureMin);
            float heat = pawn.GetStatValue(StatDefOf.ComfyTemperatureMax);
            Widgets.Label(new Rect(textX, area.y + 62f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.Comfort", "Comfort") + ": "
                + cold.ToStringTemperature() + " – " + heat.ToStringTemperature());
            TooltipHandler.TipRegion(new Rect(textX, area.y + 62f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.ComfortTip",
                    "The pawn's comfortable temperature range after worn apparel. This is the pawn stat ComfyTemperatureMin/Max, not the apparel insulation offset."));

            if (area.width > 760f)
            {
                float rightX = area.xMax - 300f;
                DrawJobStrip(new Rect(area.x + 190f, area.y, Mathf.Max(0f, rightX - area.x - 198f), 44f));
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




    }
}

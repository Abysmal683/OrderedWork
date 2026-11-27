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
            float cold = pawn.GetStatValue(StatDefOf.Insulation_Cold);
            float heat = pawn.GetStatValue(StatDefOf.Insulation_Heat);
            Widgets.Label(new Rect(textX, area.y + 62f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.Insulation", "Insulation") + ": "
                + OrderedWorkText.T("OrderedWork.Equipment.Metadata.Cold", "Cold") + " "
                + cold.ToString("0.#") + " · "
                + OrderedWorkText.T("OrderedWork.Equipment.Metadata.Heat", "Heat") + " "
                + heat.ToString("0.#"));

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




    }
}

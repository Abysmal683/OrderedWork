using System.Collections.Generic;
using OrderedWork.Core;
using RimWorld;
using Verse;

namespace OrderedWork.Data
{
    /// <summary>
    /// One saved per-pawn policy record. <see cref="order"/> is the persisted
    /// per-pawn WorkType order; the sparse override tables are additive.
    /// </summary>
    public class PawnWorkOrder : IExposable
    {
        public const int CurrentPolicySchemaVersion = 4;

        public Pawn pawn = null!;
        public string pawnId = "";
        public int policySchemaVersion = CurrentPolicySchemaVersion;
        // Runtime-only revision used by UI view caches; intentionally not scribed.
        public int orderVersion;

        // Persisted per-pawn WorkType order.
        public List<string> workTypeOrder = new List<string>();
        public List<PawnWorkOverride> workOverrides = new List<PawnWorkOverride>();
        public List<PawnWorkGiverOrder> workGiverOrders = new List<PawnWorkGiverOrder>();

        public string schedulePresetId = "";
        public List<PawnScheduleOverride> scheduleOverrides = new List<PawnScheduleOverride>();
        public List<PawnHourFocusOverride> hourFocusOverrides = new List<PawnHourFocusOverride>();

        public List<PawnZoneBinding> zones = new List<PawnZoneBinding>();

        // Equipment assignments are pawn-scoped; WorkType assignment lives in WorkTypeConfig.
        public List<string> mandatoryEquipmentSetIds = new List<string>();
        public List<string> emergencyEquipmentSetIds = new List<string>();
        public List<string> principalEquipmentSetIds = new List<string>();
        public List<PawnEquipmentOverride> equipmentOverrides = new List<PawnEquipmentOverride>();
        // Persisted per-pawn order for the Required inventory view and search.
        public List<string> inventoryOrder = new List<string>();

        /// <summary>
        /// Runtime-only: while the current tick is below this value, vanilla SetPriority
        /// capture is ignored for this pawn (post-spawn / post-resurrection settling).
        /// Not scribed.
        /// </summary>
        public int captureSuppressedUntilTick;

        /// <summary>Runtime-only WorkType captured when a queued Equip now intent is created.</summary>
        public WorkTypeDef? equipmentActiveWorkType;

        /// <summary>Runtime flag for a queued Equip now intent limited to the primary.</summary>
        public bool equipmentPrimaryOnlyIntent;

        // Runtime-only B6 debug overlay; never scribed.
        public IntVec3 equipmentDebugWorkCenter;
        public IntVec3 equipmentDebugApparelCenter;
        public int equipmentDebugWorkRadius;
        public int equipmentDebugDressingRadius;
        public bool equipmentDebugValid;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref pawnId, "pawnId", "");
            Scribe_Values.Look(ref policySchemaVersion, "policySchemaVersion", 1);
            Scribe_Collections.Look(ref workTypeOrder, "workTypeOrder", LookMode.Value);
            Scribe_Collections.Look(ref workOverrides, "workOverrides", LookMode.Deep);
            Scribe_Collections.Look(ref workGiverOrders, "workGiverOrders", LookMode.Deep);
            Scribe_Values.Look(ref schedulePresetId, "schedulePresetId", "");
            Scribe_Collections.Look(ref scheduleOverrides, "scheduleOverrides", LookMode.Deep);
            Scribe_Collections.Look(ref hourFocusOverrides, "hourFocusOverrides", LookMode.Deep);
            Scribe_Collections.Look(ref zones, "zones", LookMode.Deep);
            Scribe_Collections.Look(ref mandatoryEquipmentSetIds, "mandatoryEquipmentSetIds", LookMode.Value);
            Scribe_Collections.Look(ref emergencyEquipmentSetIds, "emergencyEquipmentSetIds", LookMode.Value);
            Scribe_Collections.Look(ref principalEquipmentSetIds, "principalEquipmentSetIds", LookMode.Value);
            Scribe_Collections.Look(ref equipmentOverrides, "equipmentOverrides", LookMode.Deep);
            Scribe_Collections.Look(ref inventoryOrder, "inventoryOrder", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                if (workTypeOrder == null) workTypeOrder = new List<string>();
                if (workOverrides == null) workOverrides = new List<PawnWorkOverride>();
                if (workGiverOrders == null) workGiverOrders = new List<PawnWorkGiverOrder>();
                if (scheduleOverrides == null) scheduleOverrides = new List<PawnScheduleOverride>();
                if (hourFocusOverrides == null) hourFocusOverrides = new List<PawnHourFocusOverride>();
                if (mandatoryEquipmentSetIds == null) mandatoryEquipmentSetIds = new List<string>();
                if (emergencyEquipmentSetIds == null) emergencyEquipmentSetIds = new List<string>();
                if (principalEquipmentSetIds == null) principalEquipmentSetIds = new List<string>();
                if (equipmentOverrides == null) equipmentOverrides = new List<PawnEquipmentOverride>();
                if (inventoryOrder == null) inventoryOrder = new List<string>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                NormalizePolicy();
            }
        }

        public void NormalizePolicy()
        {
            if (pawn != null && string.IsNullOrEmpty(pawnId))
            {
                pawnId = pawn.GetUniqueLoadID();
            }
            if (policySchemaVersion <= 0)
            {
                policySchemaVersion = CurrentPolicySchemaVersion;
            }
            if (workTypeOrder == null) workTypeOrder = new List<string>();
            if (workOverrides == null) workOverrides = new List<PawnWorkOverride>();
            if (workGiverOrders == null) workGiverOrders = new List<PawnWorkGiverOrder>();
            if (scheduleOverrides == null) scheduleOverrides = new List<PawnScheduleOverride>();
            if (hourFocusOverrides == null) hourFocusOverrides = new List<PawnHourFocusOverride>();
            if (zones == null) zones = new List<PawnZoneBinding>();
            if (mandatoryEquipmentSetIds == null) mandatoryEquipmentSetIds = new List<string>();
            if (emergencyEquipmentSetIds == null) emergencyEquipmentSetIds = new List<string>();
            if (principalEquipmentSetIds == null) principalEquipmentSetIds = new List<string>();
            if (equipmentOverrides == null) equipmentOverrides = new List<PawnEquipmentOverride>();
            if (inventoryOrder == null) inventoryOrder = new List<string>();

            PolicyValidation.Normalize(workOverrides);
            PolicyValidation.NormalizeWorkGivers(workGiverOrders);
            PolicyValidation.Normalize(scheduleOverrides);
            PolicyValidation.NormalizeHourFocus(hourFocusOverrides);
            PolicyValidation.Normalize(zones);
            PolicyValidation.NormalizeEquipmentSetIds(mandatoryEquipmentSetIds);
            PolicyValidation.NormalizeEquipmentSetIds(emergencyEquipmentSetIds);
            PolicyValidation.NormalizeEquipmentSetIds(principalEquipmentSetIds);
            PolicyValidation.NormalizeEquipmentOverrides(equipmentOverrides);
            inventoryOrder = EquipmentInventoryOrder.Normalize(inventoryOrder);
        }
    }
}
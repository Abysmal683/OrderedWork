using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    public enum EquipmentSelectionSource
    {
        Forced = 0,
        Mandatory = 1,
        Emergency = 2,
        WorkType = 3,
        Principal = 4
    }

    public enum EquipmentConflictReason
    {
        MissingFootprint,
        PolicyDenied,
        CellOccupied,
        MandatoryUncovered,
        Unavailable
    }

    public sealed class EquipmentSelection
    {
        public string DefName { get; set; } = "";
        public EquipmentSelectionSource Source { get; set; }
        public string? SetId { get; set; }
        public int Priority { get; set; }
        public List<ApparelSlotKey> Cells { get; set; } = new List<ApparelSlotKey>();
    }

    public sealed class EquipmentConflict
    {
        public EquipmentConflictReason Reason { get; set; }
        public EquipmentSelectionSource Source { get; set; }
        public string? SetId { get; set; }
        public ApparelSlotKey? Cell { get; set; }
        public string? DefName { get; set; }
    }

    public sealed class EquipmentPlan
    {
        public List<EquipmentSelection> Selections { get; } = new List<EquipmentSelection>();
        public Dictionary<ApparelSlotKey, EquipmentSelection> ByCell { get; } =
            new Dictionary<ApparelSlotKey, EquipmentSelection>();
        public List<EquipmentConflict> Conflicts { get; } = new List<EquipmentConflict>();
        public List<ApparelSlotKey> MandatoryUncovered { get; } = new List<ApparelSlotKey>();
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
        public string? PrimaryEquipmentDefName { get; set; }
        public string? PrimaryOwnerSetId { get; set; }
        public List<string> PrimaryContributorSetIds { get; } = new List<string>();
        public Dictionary<string, List<string>> InventorySourceSets { get; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        public List<string> PrimaryEquipmentAlternatives { get; set; } = new List<string>();
        public List<EquipmentEntry> ExecutionOrder { get; set; } = new List<EquipmentEntry>();
        public Dictionary<ApparelSlotKey, EquipmentCellState> CellStates { get; } =
            new Dictionary<ApparelSlotKey, EquipmentCellState>();

        /// <summary>
        /// Reservations held by blue fallbacks. They are not painted yellow, but they
        /// still block later pieces and are reported when a hole names its cause.
        /// </summary>
        public Dictionary<ApparelSlotKey, string> HiddenReservations { get; } =
            new Dictionary<ApparelSlotKey, string>();
    }

    public sealed class EquipmentResolutionContext
    {
        public IReadOnlyDictionary<string, ApparelFootprint> Footprints { get; }
        public HashSet<string> AllowedApparel { get; }
        public IReadOnlyCollection<EquipmentSet> Sets { get; }
        public string? ActiveWorkTypeDefName { get; }
        public bool EmergencyActive { get; }
        public EquipmentOverrides Overrides { get; }
        public Func<string, bool>? IsApparelAvailable { get; }
        public Func<string, string, bool>? CanWearTogether { get; }

        public EquipmentResolutionContext(
            IReadOnlyDictionary<string, ApparelFootprint>? footprints = null,
            IEnumerable<string>? allowedApparel = null,
            IEnumerable<EquipmentSet>? sets = null,
            string? activeWorkTypeDefName = null,
            bool emergencyActive = false,
            EquipmentOverrides? overrides = null,
            Func<string, bool>? isApparelAvailable = null,
            Func<string, string, bool>? canWearTogether = null)
        {
            Footprints = footprints ?? new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal);
            AllowedApparel = new HashSet<string>(
                (allowedApparel ?? Enumerable.Empty<string>())
                    .Where(value => !string.IsNullOrWhiteSpace(value)),
                StringComparer.Ordinal);
            Sets = (sets ?? Enumerable.Empty<EquipmentSet>())
                .Where(set => set != null)
                .ToList();
            ActiveWorkTypeDefName = activeWorkTypeDefName;
            EmergencyActive = emergencyActive;
            Overrides = overrides ?? new EquipmentOverrides();
            IsApparelAvailable = isApparelAvailable;
            CanWearTogether = canWearTogether;
        }
    }

    /// <summary>
    /// Pure set resolver. It selects apparel targets and inventory targets; it never equips,
    /// pathfinds, reserves or mutates a pawn.
    /// </summary>
    public static partial class EquipmentResolver
    {
        public static EquipmentPlan Resolve(EquipmentResolutionContext? context)
        {
            EquipmentPlan plan = new EquipmentPlan();
            if (context == null)
            {
                return plan;
            }

            HashSet<ApparelSlotKey> occupied = new HashSet<ApparelSlotKey>();
            Dictionary<ApparelSlotKey, EquipmentSelection> reservations =
                new Dictionary<ApparelSlotKey, EquipmentSelection>();
            ApplyForcedOverrides(context, plan, occupied, reservations);

            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.Mandatory);
            CheckMandatoryCoverage(context, plan);
            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.Emergency);
            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.WorkType);
            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.Principal);
            AddInventory(context, plan);
            ResolvePrimaryEquipment(context, plan);
            ApplyInventoryOverrides(context, plan);
            BuildInventoryEntries(context, plan);
            return plan;
        }

        private static IEnumerable<EquipmentSet> OrderedSets(EquipmentResolutionContext context)
        {
            return context.Sets
                .Where(set => IsActive(set, context))
                .OrderBy(set => set.Role)
                .ThenBy(set => set.Order)
                .ThenBy(set => set.Id, StringComparer.Ordinal);
        }

        private static bool IsActive(EquipmentSet set, EquipmentResolutionContext context)
        {
            switch (set.Role)
            {
                case EquipmentSetRole.Emergency:
                    return context.EmergencyActive;
                case EquipmentSetRole.WorkType:
                    return !string.IsNullOrWhiteSpace(context.ActiveWorkTypeDefName) &&
                        string.Equals(set.WorkTypeDefName, context.ActiveWorkTypeDefName, StringComparison.Ordinal);
                default:
                    return true;
            }
        }

        private static EquipmentSelectionSource ToSource(EquipmentSetRole role)
        {
            switch (role)
            {
                case EquipmentSetRole.Mandatory:
                    return EquipmentSelectionSource.Mandatory;
                case EquipmentSetRole.Emergency:
                    return EquipmentSelectionSource.Emergency;
                case EquipmentSetRole.WorkType:
                    return EquipmentSelectionSource.WorkType;
                default:
                    return EquipmentSelectionSource.Principal;
            }
        }

    }
}
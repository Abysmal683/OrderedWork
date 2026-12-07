using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    /// <summary>
    /// Legacy serialized values are accepted, but the runtime only uses Fixed.
    /// Dynamic is kept for old-save deserialization and is normalized on load.
    /// </summary>
    public enum InventoryRetentionMode
    {
        Dynamic = 0,
        Fixed = 1
    }

    /// <summary>
    /// Stable identity of one apparel cell: body, body-part group and layer.
    /// UI order, tab names and row grouping must never change this value.
    /// </summary>
    public readonly record struct ApparelSlotKey(
        string BodyDefName,
        string BodyPartGroupDefName,
        string ApparelLayerDefName)
    {
        public bool IsValid =>
            !string.IsNullOrWhiteSpace(BodyDefName) &&
            !string.IsNullOrWhiteSpace(BodyPartGroupDefName) &&
            !string.IsNullOrWhiteSpace(ApparelLayerDefName);
    }

    /// <summary>
    /// All cells a single apparel def can occupy.
    /// </summary>
    public sealed class ApparelFootprint
    {
        public string DefName { get; set; } = "";
        public List<ApparelSlotKey> Cells { get; set; } = new List<ApparelSlotKey>();
        public List<ApparelSlotKey> BlockedCells { get; set; } = new List<ApparelSlotKey>();

        public IEnumerable<ApparelSlotKey> AllCells => Cells.Concat(BlockedCells);

        public void Normalize()
        {
            DefName = (DefName ?? "").Trim();
            Cells = (Cells ?? new List<ApparelSlotKey>())
                .Where(cell => cell.IsValid)
                .Distinct()
                .ToList();
            BlockedCells = (BlockedCells ?? new List<ApparelSlotKey>())
                .Where(cell => cell.IsValid)
                .Where(cell => !Cells.Contains(cell))
                .Distinct()
                .ToList();
        }
    }

    /// <summary>
    /// One candidate inside a cell's local priority list.
    /// </summary>
    public sealed class CellAlternative
    {
        public string DefName { get; set; } = "";
        public int Priority { get; set; }
    }

    /// <summary>
    /// Alternatives for one exact cell. Local priorities are independent per cell.
    /// </summary>
    public sealed class CellRule
    {
        public ApparelSlotKey Cell { get; set; }
        public List<CellAlternative> Alternatives { get; set; } = new List<CellAlternative>();

        public void Normalize()
        {
            Alternatives = (Alternatives ?? new List<CellAlternative>())
                .Where(alternative => alternative != null && !string.IsNullOrWhiteSpace(alternative.DefName))
                .GroupBy(alternative => alternative.DefName.Trim(), StringComparer.Ordinal)
                .Select(group => group.OrderBy(alternative => alternative.Priority).First())
                .OrderBy(alternative => alternative.Priority)
                .ToList();

            foreach (CellAlternative alternative in Alternatives)
            {
                alternative.DefName = alternative.DefName.Trim();
            }
        }
    }

    public enum EquipmentSetRole
    {
        Mandatory = 0,
        Emergency = 1,
        WorkType = 2,
        Principal = 3
    }

    public sealed class InventoryTarget
    {
        public string DefName { get; set; } = "";
        public int Expected { get; set; }
    }

    /// <summary>
    /// One resolved required-inventory row. UI and execution consume this shape
    /// instead of recomputing set/override arithmetic independently.
    /// </summary>
    public sealed class InventoryPlanEntry
    {
        public string DefName { get; set; } = "";
        public int FromSets { get; set; }
        public int Delta { get; set; }
        public int Target { get; set; }
        public int Carried { get; set; }
        public int Equipped { get; set; }
        public List<string> SourceSetIds { get; set; } = new List<string>();
        public InventoryRetentionMode Mode { get; set; }
        public bool Forbidden { get; set; }

        public int Tags => FromSets;
        public int Override => Delta;
        public bool HasDemand => FromSets > 0 || Delta > 0 || Forbidden;
        public int Available => Carried + Equipped;
        public int Missing => Math.Max(0, Target - Available);
    }

    /// <summary>
    /// One saved set. Mandatory/Emergency/Principal may be combined;
    /// WorkType sets are keyed by WorkTypeDefName.
    /// </summary>
    public sealed class EquipmentSet
    {
        public const int CurrentSchemaVersion = 2;
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "new set";
        public string ModifiedUtc { get; set; } = "";
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public EquipmentSetRole Role { get; set; }
        public int Order { get; set; }
        public string? WorkTypeDefName { get; set; }
        public List<string> PrimaryEquipmentAlternatives { get; set; } = new List<string>();
        public List<CellRule> Cells { get; set; } = new List<CellRule>();
        public List<InventoryTarget> Inventory { get; set; } = new List<InventoryTarget>();
        public List<EquipmentEntry> ExecutionOrder { get; set; } = new List<EquipmentEntry>();

        public void Normalize()
        {
            if (SchemaVersion <= 0)
            {
                SchemaVersion = CurrentSchemaVersion;
            }
            if (string.IsNullOrWhiteSpace(Id))
            {
                Id = Guid.NewGuid().ToString("N");
            }
            Name = string.IsNullOrWhiteSpace(Name) ? "new set" : Name.Trim();
            WorkTypeDefName = string.IsNullOrWhiteSpace(WorkTypeDefName) ? null : WorkTypeDefName.Trim();
            PrimaryEquipmentAlternatives = (PrimaryEquipmentAlternatives ?? new List<string>())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToList();

            Cells = (Cells ?? new List<CellRule>())
                .Where(rule => rule != null && rule.Cell.IsValid)
                .GroupBy(rule => rule.Cell)
                .Select(group =>
                {
                    CellRule merged = new CellRule { Cell = group.Key };
                    merged.Alternatives = group
                        .SelectMany(rule => rule.Alternatives ?? new List<CellAlternative>())
                        .Where(alternative => alternative != null)
                        .ToList();
                    merged.Normalize();
                    return merged;
                })
                .ToList();
            foreach (CellRule rule in Cells)
            {
                rule.Normalize();
            }

            Inventory = (Inventory ?? new List<InventoryTarget>())
                .Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.DefName))
                .GroupBy(entry => entry.DefName.Trim(), StringComparer.Ordinal)
                .Select(group => group.Last())
                .ToList();
            foreach (InventoryTarget entry in Inventory)
            {
                entry.DefName = entry.DefName.Trim();
            }

            ExecutionOrder = (ExecutionOrder ?? new List<EquipmentEntry>())
                .Where(entry => entry != null)
                .Select(entry => { entry.Normalize(); return entry; })
                .Where(entry => entry.Kind == EquipmentEntryKind.ApparelCell
                    || entry.Kind == EquipmentEntryKind.Weapon
                    || (entry.Kind == EquipmentEntryKind.InventoryItem && !string.IsNullOrWhiteSpace(entry.DefName)))
                .GroupBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToList();
            HashSet<string> ordered = new HashSet<string>(ExecutionOrder.Select(entry => entry.Key), StringComparer.Ordinal);
            foreach (CellRule rule in Cells)
            {
                if (rule.Alternatives.Count == 0)
                {
                    continue;
                }
                EquipmentEntry entry = new EquipmentEntry
                {
                    Kind = EquipmentEntryKind.ApparelCell,
                    Cell = rule.Cell
                };
                if (ordered.Add(entry.Key))
                {
                    ExecutionOrder.Add(entry);
                }
            }
            if (PrimaryEquipmentAlternatives.Count > 0)
            {
                EquipmentEntry weapon = new EquipmentEntry { Kind = EquipmentEntryKind.Weapon };
                if (ordered.Add(weapon.Key))
                {
                    ExecutionOrder.Add(weapon);
                }
            }
            foreach (InventoryTarget target in Inventory)
            {
                EquipmentEntry entry = new EquipmentEntry
                {
                    Kind = EquipmentEntryKind.InventoryItem,
                    DefName = target.DefName
                };
                if (ordered.Add(entry.Key))
                {
                    ExecutionOrder.Add(entry);
                }
            }
        }
    }

    /// <summary>
    /// Absolute per-pawn overrides. They never mutate the saved set.
    /// </summary>
    public sealed class EquipmentOverrides
    {
        public Dictionary<ApparelSlotKey, string> ForcedApparel { get; set; } =
            new Dictionary<ApparelSlotKey, string>();
        public string? PrimaryEquipmentDefName { get; set; }
        public Dictionary<string, int> Inventory { get; set; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, InventoryRetentionMode> InventoryModes { get; set; } =
            new Dictionary<string, InventoryRetentionMode>(StringComparer.Ordinal);
        public HashSet<string> ForbiddenInventory { get; set; } =
            new HashSet<string>(StringComparer.Ordinal);

        public bool IsEmpty =>
            ForcedApparel.Count == 0 &&
            string.IsNullOrWhiteSpace(PrimaryEquipmentDefName) &&
            Inventory.Count == 0 &&
            ForbiddenInventory.Count == 0;
    }
}

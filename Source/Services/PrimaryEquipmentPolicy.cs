using System;
using System.Linq;
using OrderedWork.Data;
using OrderedWork.Localization;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Single interpretation of the persisted primary lock. The planner, the
    /// weapon UI and manual equip actions must all use this policy so a lock
    /// cannot mean different things in different code paths.
    /// </summary>
    internal static class PrimaryEquipmentPolicy
    {
        internal const string OverrideKind = "primary_equipment";

        internal static string? LockedDefName(PawnWorkOrder? entry)
        {
            return entry?.equipmentOverrides?.FirstOrDefault(value => value != null
                && string.Equals(value.kind, OverrideKind, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(value.defName))?.defName;
        }

        internal static bool IsLocked(PawnWorkOrder? entry, string? defName)
        {
            if (string.IsNullOrWhiteSpace(defName))
            {
                return false;
            }
            return string.Equals(LockedDefName(entry), defName.Trim(),
                StringComparison.Ordinal);
        }

        internal static bool SetLocked(PawnWorkOrder? entry, string? defName)
        {
            if (entry?.equipmentOverrides == null)
            {
                return false;
            }
            string normalized = (defName ?? "").Trim();
            bool wasLocked = IsLocked(entry, normalized);
            entry.equipmentOverrides.RemoveAll(value => value != null
                && string.Equals(value.kind, OverrideKind, StringComparison.Ordinal));
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                entry.equipmentOverrides.Add(new PawnEquipmentOverride
                {
                    kind = OverrideKind,
                    defName = normalized
                });
            }
            entry.NormalizePolicy();
            entry.orderVersion++;
            return !string.IsNullOrWhiteSpace(normalized) && !wasLocked;
        }

        internal static bool TryLockManualEquip(Pawn? pawn,
            ThingWithComps? equipment)
        {
            if (OrderedWorkMod.Settings?.lockManualPrimary != true
                || equipment?.def == null
                || equipment.def.equipmentType != EquipmentType.Primary)
            {
                return false;
            }
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            bool changed = SetLocked(entry, equipment.def.defName);
            Log.Message("[OrderedWork][PrimaryLock] manual pawn=" + (pawn?.LabelShort ?? "-")
                + " def=" + equipment.def.defName + " changed=" + changed
                + " locked=" + (LockedDefName(entry) ?? "-"));
            return changed;
        }

        internal static void ShowManualLockMessage(Pawn? pawn, ThingWithComps? equipment)
        {
            if (OrderedWorkMod.Settings?.lockManualPrimary != true
                || equipment?.def == null)
            {
                return;
            }
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (!IsLocked(entry, equipment.def.defName))
            {
                return;
            }
            Messages.Message(string.Format(
                OrderedWorkText.T("OrderedWork.Equipment.PrimaryLocked",
                    "Primary locked: {0}. This pawn will not change primary automatically. Right-click the primary to unlock."),
                equipment.LabelCap), MessageTypeDefOf.TaskCompletion, false);
        }
    }
}

using System;

namespace OrderedWork.Core
{
    /// <summary>Single source of truth for equipment function/source precedence.</summary>
    public static class EquipmentPriority
    {
        public static int Rank(EquipmentSelectionSource source)
        {
            return source switch
            {
                EquipmentSelectionSource.Forced => 0,
                EquipmentSelectionSource.Mandatory => 1,
                EquipmentSelectionSource.Emergency => 2,
                EquipmentSelectionSource.WorkType => 3,
                EquipmentSelectionSource.Principal => 4,
                _ => 99
            };
        }

        public static int Rank(EquipmentSetRole role)
        {
            return role switch
            {
                EquipmentSetRole.Mandatory => 1,
                EquipmentSetRole.Emergency => 2,
                EquipmentSetRole.WorkType => 3,
                EquipmentSetRole.Principal => 4,
                _ => 99
            };
        }

        public static bool IsHigher(int sourceRank, int sourceOrder,
            int otherRank, int otherOrder)
        {
            return sourceRank < otherRank
                || (sourceRank == otherRank && sourceOrder < otherOrder);
        }
    }
}
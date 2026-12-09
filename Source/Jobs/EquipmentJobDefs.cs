using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    public static class EquipmentJobDefs
    {
        public const string WearFromInventoryDrop = "OrderedWork_WearFromInventory_Drop";
        public const string WearFromInventoryStore = "OrderedWork_WearFromInventory_Store";
        public const string WearFromGroundDrop = "OrderedWork_WearFromGround_Drop";
        public const string WearFromGroundStore = "OrderedWork_WearFromGround_Store";
        public const string WearFromOutfitStandDrop = "OrderedWork_WearFromOutfitStand_Drop";
        public const string WearFromOutfitStandStore = "OrderedWork_WearFromOutfitStand_Store";
        public const string EquipmentIntent = "OrderedWork_EquipmentIntent";
        public const string EquipFromInventoryDef = "OrderedWork_EquipFromInventory";
        public const string RemoveAllWornDropDef = "OrderedWork_RemoveAllWorn_Drop";
        public const string RemoveAllWornStoreDef = "OrderedWork_RemoveAllWorn_Store";
        public const string TakeFromContainerDef = "OrderedWork_TakeFromContainer";
        public const string CleanInventoryDef = "OrderedWork_CleanInventory";

        public static JobDef InventoryDrop => DefDatabase<JobDef>.GetNamed(WearFromInventoryDrop);
        public static JobDef InventoryStore => DefDatabase<JobDef>.GetNamed(WearFromInventoryStore);
        public static JobDef GroundDrop => DefDatabase<JobDef>.GetNamed(WearFromGroundDrop);
        public static JobDef GroundStore => DefDatabase<JobDef>.GetNamed(WearFromGroundStore);
        public static JobDef OutfitStandDrop => DefDatabase<JobDef>.GetNamed(WearFromOutfitStandDrop);
        public static JobDef OutfitStandStore => DefDatabase<JobDef>.GetNamed(WearFromOutfitStandStore);
        public static JobDef Intent => DefDatabase<JobDef>.GetNamed(EquipmentIntent);
        public static JobDef EquipFromInventory => DefDatabase<JobDef>.GetNamed(EquipFromInventoryDef);
        public static JobDef RemoveAllWornDrop => DefDatabase<JobDef>.GetNamed(RemoveAllWornDropDef);
        public static JobDef RemoveAllWornStore => DefDatabase<JobDef>.GetNamed(RemoveAllWornStoreDef);
        public static JobDef TakeFromContainer => DefDatabase<JobDef>.GetNamed(TakeFromContainerDef);
        public static JobDef CleanInventory => DefDatabase<JobDef>.GetNamed(CleanInventoryDef);

        public static bool IsTakeFromContainer(Job? job)
        {
            return job != null && job.def == TakeFromContainer;
        }

        public static bool IsEquipJob(Job? job)
        {
            return job != null && (job.def == JobDefOf.Equip || job.def == EquipFromInventory);
        }

        public static bool IsWearJob(Job? job)
        {
            return job != null && (job.def == JobDefOf.Wear || IsInventoryWear(job)
                || IsGroundWear(job) || IsOutfitStandWear(job));
        }

        public static bool IsInventoryWear(Job? job)
        {
            return job != null && (job.def == InventoryDrop || job.def == InventoryStore);
        }

        public static bool IsGroundWear(Job? job)
        {
            return job != null && (job.def == GroundDrop || job.def == GroundStore);
        }

        public static bool IsOutfitStandWear(Job? job)
        {
            return job != null && (job.def == OutfitStandDrop
                || job.def == OutfitStandStore);
        }

        public static bool StoresReplaced(Job job)
        {
            return job.def == InventoryStore || job.def == GroundStore;
        }

        public static JobDef ForOutfitStand(bool store)
        {
            return store ? OutfitStandStore : OutfitStandDrop;
        }

        public static JobDef ForSource(bool inventory, bool store)
        {
            return inventory
                ? (store ? InventoryStore : InventoryDrop)
                : (store ? GroundStore : GroundDrop);
        }
    }
}

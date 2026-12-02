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
        public const string EquipmentIntent = "OrderedWork_EquipmentIntent";

        public static JobDef InventoryDrop => DefDatabase<JobDef>.GetNamed(WearFromInventoryDrop);
        public static JobDef InventoryStore => DefDatabase<JobDef>.GetNamed(WearFromInventoryStore);
        public static JobDef GroundDrop => DefDatabase<JobDef>.GetNamed(WearFromGroundDrop);
        public static JobDef GroundStore => DefDatabase<JobDef>.GetNamed(WearFromGroundStore);
        public static JobDef Intent => DefDatabase<JobDef>.GetNamed(EquipmentIntent);

        public static bool IsWearJob(Job? job)
        {
            return job != null && (job.def == JobDefOf.Wear || IsInventoryWear(job)
                || IsGroundWear(job));
        }

        public static bool IsInventoryWear(Job? job)
        {
            return job != null && (job.def == InventoryDrop || job.def == InventoryStore);
        }

        public static bool IsGroundWear(Job? job)
        {
            return job != null && (job.def == GroundDrop || job.def == GroundStore);
        }

        public static bool StoresReplaced(Job job)
        {
            return job.def == InventoryStore || job.def == GroundStore;
        }

        public static JobDef ForSource(bool inventory, bool store)
        {
            return inventory
                ? (store ? InventoryStore : InventoryDrop)
                : (store ? GroundStore : GroundDrop);
        }
    }
}

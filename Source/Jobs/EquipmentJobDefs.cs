using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    public static class EquipmentJobDefs
    {
        public const string WearFromInventoryDrop = "OrderedWork_WearFromInventory_Drop";
        public const string WearFromInventoryStore = "OrderedWork_WearFromInventory_Store";

        public static JobDef WearDrop => DefDatabase<JobDef>.GetNamed(WearFromInventoryDrop);
        public static JobDef WearStore => DefDatabase<JobDef>.GetNamed(WearFromInventoryStore);

        public static bool IsWearJob(Job? job)
        {
            return job != null && (job.def == JobDefOf.Wear
                || job.def == WearDrop
                || job.def == WearStore);
        }

        public static bool IsInventoryWear(Job? job)
        {
            return job != null && (job.def == WearDrop || job.def == WearStore);
        }

        public static bool StoresReplaced(Job job)
        {
            return job.def == WearStore;
        }
    }
}
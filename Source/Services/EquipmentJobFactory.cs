using System.Collections.Generic;
using OrderedWork.Jobs;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// Creates concrete RimWorld jobs from a single place. Planning and scheduling
    /// stay outside so the same intent cannot acquire a different JobDef in two
    /// code paths.
    /// </summary>
    internal static class EquipmentJobFactory
    {
        internal const int AutonomousEquipCount = -9999;
        internal static Job Intent()
        {
            return JobMaker.MakeJob(EquipmentJobDefs.Intent);
        }

        internal static Job Wear(Apparel apparel, bool fromInventory, bool store)
        {
            return JobMaker.MakeJob(
                EquipmentJobDefs.ForSource(fromInventory, store), apparel);
        }

        internal static Job WearFromOutfitStand(Apparel apparel, Thing stand,
            bool store)
        {
            return JobMaker.MakeJob(EquipmentJobDefs.ForOutfitStand(store),
                apparel, stand);
        }

        internal static Job Equip(ThingWithComps weapon, bool fromInventory,
            bool autonomous = false)
        {
            Job job = JobMaker.MakeJob(
                fromInventory ? EquipmentJobDefs.EquipFromInventory : JobDefOf.Equip,
                weapon);
            if (autonomous)
            {
                job.count = AutonomousEquipCount;
            }
            return job;
        }

        internal static Job TakeInventory(Thing thing, int count)
        {
            Job job = JobMaker.MakeJob(JobDefOf.TakeCountToInventory, thing);
            job.count = count;
            return job;
        }

        internal static Job TakeFromContainer(Thing thing, Thing container, int count)
        {
            Job job = JobMaker.MakeJob(EquipmentJobDefs.TakeFromContainer,
                thing, container);
            job.count = count;
            return job;
        }

        internal static Job TakeStack(Thing thing, int count)
        {
            Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, thing);
            job.count = count;
            return job;
        }

        internal static Job RemoveWorn(Apparel apparel)
        {
            return JobMaker.MakeJob(JobDefOf.RemoveApparel, apparel);
        }

        internal static Job DropPrimary(ThingWithComps primary)
        {
            return JobMaker.MakeJob(JobDefOf.DropEquipment, primary);
        }

        internal static Job CleanInventory(CleanupDestination destination,
            IReadOnlyList<Thing> items)
        {
            Job job = JobMaker.MakeJob(EquipmentJobDefs.CleanInventory,
                destination.Cell);
            if (destination.Container != null)
            {
                job.targetB = new LocalTargetInfo(destination.Container);
            }
            job.targetQueueA = new List<LocalTargetInfo>();
            foreach (Thing item in items)
            {
                job.targetQueueA.Add(new LocalTargetInfo(item));
            }
            return job;
        }

    }
}

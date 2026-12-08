using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Data;
using OrderedWork.Localization;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    internal static class DressingAnchorService
    {
        internal static DressingAnchorSettings? Get(Thing? thing)
        {
            if (thing == null)
            {
                return null;
            }
            OrderedWorkGameComponent? component = OrderedWorkGameComponent.GetOrCreate();
            return component?.dressingAnchors?.FirstOrDefault(value =>
                value != null && value.thingId == thing.thingIDNumber);
        }

        internal static bool IsAnchor(Thing? thing)
        {
            return Get(thing) != null;
        }

        internal static void Toggle(Thing thing)
        {
            if (thing == null)
            {
                return;
            }
            OrderedWorkGameComponent? component = OrderedWorkGameComponent.GetOrCreate();
            if (component == null)
            {
                return;
            }
            component.dressingAnchors ??= new List<DressingAnchorSettings>();
            DressingAnchorSettings? existing = Get(thing);
            if (existing != null)
            {
                component.dressingAnchors.Remove(existing);
                Messages.Message(OrderedWorkText.T(
                    "OrderedWork.Equipment.AnchorRemoved", "Dressing anchor removed."),
                    MessageTypeDefOf.TaskCompletion, false);
                return;
            }
            component.dressingAnchors.Add(new DressingAnchorSettings
            {
                thingId = thing.thingIDNumber
            });
            Messages.Message(OrderedWorkText.T(
                "OrderedWork.Equipment.AnchorAdded", "Dressing anchor added."),
                MessageTypeDefOf.TaskCompletion, false);
        }

        internal static bool IsEligible(Thing thing)
        {
            return thing is Building_Storage || thing is Building_OutfitStand
                || thing is Building_Bookcase;
        }

        internal static Thing? FindNearest(Pawn pawn, WorkTypeDef? workType)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            OrderedWorkGameComponent? component = OrderedWorkGameComponent.GetOrCreate();
            if (component?.dressingAnchors == null)
            {
                return null;
            }
            HashSet<int> ids = new HashSet<int>(component.dressingAnchors
                .Where(value => value != null)
                .Where(value => workType == null || value.workTypes == null
                    || value.workTypes.Count == 0
                    || value.workTypes.Contains(workType.defName))
                .Select(value => value.thingId));
            if (ids.Count == 0)
            {
                return null;
            }
            PathCostCache costs = new PathCostCache();
            return pawn.Map.listerBuildings.allBuildingsColonist
                .Where(building => building != null && building.Spawned
                    && ids.Contains(building.thingIDNumber)
                    && IsEligible(building)
                    && pawn.CanReach(building, PathEndMode.ClosestTouch,
                        Danger.Deadly))
                .OrderBy(building => costs.Cost(pawn, building))
                .FirstOrDefault();
        }
    }
}
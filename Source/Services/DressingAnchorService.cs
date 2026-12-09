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
            if (thing?.Map == null)
            {
                return null;
            }
            OrderedWorkGameComponent? component = OrderedWorkGameComponent.GetOrCreate();
            return component?.dressingAnchors?.FirstOrDefault(value =>
                value != null
                && value.thingId == thing.thingIDNumber
                && value.mapUniqueId == thing.Map.uniqueID);
        }

        internal static bool IsAnchor(Thing? thing)
        {
            return Get(thing) != null;
        }

        internal static int RadiusFor(Thing anchor)
        {
            DressingAnchorSettings? settings = Get(anchor);
            if (settings?.radius > 0)
            {
                return settings.radius;
            }
            return Math.Max(1, OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius);
        }

        internal static void SetRadius(Thing anchor, int radius)
        {
            DressingAnchorSettings? settings = Get(anchor);
            if (settings == null)
            {
                return;
            }
            settings.radius = Math.Max(0, Math.Min(80, radius));
        }

        internal static void Toggle(Thing thing)
        {
            if (thing?.Map == null)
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
                mapUniqueId = thing.Map.uniqueID,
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

        internal static Thing? FindNearestReleaseAnchor(Pawn pawn)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            PathCostCache costs = new PathCostCache();
            return FindAnchors(pawn.Map)
                .Where(anchor => Get(anchor)?.allowCleanupDrop == true)
                .Where(anchor => pawn.CanReach(anchor, PathEndMode.ClosestTouch,
                    Danger.Deadly))
                .OrderBy(anchor => costs.Cost(pawn, anchor))
                .FirstOrDefault();
        }

        internal static Thing? FindNearestAnchor(Pawn pawn,
            WorkTypeDef? workType)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            PathCostCache costs = new PathCostCache();
            return FindAnchors(pawn.Map)
                .Where(anchor => MatchesWorkType(Get(anchor), workType))
                .Where(anchor => pawn.CanReach(anchor, PathEndMode.ClosestTouch,
                    Danger.Deadly))
                .OrderBy(anchor => costs.Cost(pawn, anchor))
                .FirstOrDefault();
        }

        internal static List<Thing> FindBest(Pawn pawn, WorkTypeDef? workType,
            int max, PathCostCache costs, IntVec3 workCenter, bool wholeMap)
        {
            List<Thing> result = new List<Thing>();
            if (pawn?.Map == null || max <= 0)
            {
                return result;
            }
            if (!workCenter.IsValid)
            {
                workCenter = pawn.Position;
            }
            bool hasRoute = workCenter.IsValid && workCenter != pawn.Position;
            List<IntVec3>? route = hasRoute ? RouteNodes(pawn, workCenter) : null;
            int baseVisionRange = Math.Max(1,
                OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius);
            int marginPercent = Math.Max(0, Math.Min(100,
                OrderedWorkMod.Settings?.equipmentAnchorSearchMarginPercent ?? 0));
            float visionRange = baseVisionRange * (100 + marginPercent) / 100f;
            bool verboseCandidates = EquipmentDiagnostics.Enabled
                && OrderedWorkMod.Settings?.equipmentDebugSearchAreas == true;
            List<Thing> anchors = FindAnchors(pawn.Map);
            if (EquipmentDiagnostics.Enabled)
            {
                EquipmentDiagnostics.Log("[AnchorSearch] pawn=" + pawn.LabelShort
                    + " workType=" + (workType?.defName ?? "-")
                    + " max=" + max
                    + " pawnPos=" + pawn.Position
                    + " workCenter=" + workCenter
                    + " baseVision=" + baseVisionRange
                    + " margin=" + marginPercent + "%"
                    + " visionRange=" + visionRange.ToString("0.##")
                    + " localOnly=" + !wholeMap
                    + " routeNodes=" + (route?.Count ?? 0)
                    + " hasRoute=" + hasRoute);
            }
            List<Thing> candidates = new List<Thing>();
            foreach (Thing anchor in anchors)
            {
                DressingAnchorSettings? settings = Get(anchor);
                bool matches = MatchesWorkType(settings, workType);
                bool reachable = pawn.CanReach(anchor, PathEndMode.ClosestTouch,
                    Danger.Deadly);
                int anchorRadius = RadiusFor(anchor);
                float pawnDistance = costs.Distance(pawn, anchor);
                bool withinVision = wholeMap || pawnDistance <= visionRange;
                float routeDistance = hasRoute && route != null
                    ? RouteDistance(route, pawn.Position, workCenter,
                        anchor.Position)
                    : -1f;
                float score = ScoreAnchor(pawn, anchor, costs, workCenter,
                    hasRoute, route);
                if (verboseCandidates)
                {
                    EquipmentDiagnostics.Log("[AnchorCandidate] pawn="
                        + pawn.LabelShort
                        + " anchor=" + anchor.LabelShort
                        + " pos=" + anchor.Position
                        + " radius=" + anchorRadius
                        + " pawnPathDistance=" + pawnDistance.ToString("0.##")
                        + " withinVision=" + withinVision
                        + " allowCleanup=" + (settings?.allowCleanupDrop == true)
                        + " workTypes=" + (settings?.workTypes == null
                            || settings.workTypes.Count == 0
                                ? (settings?.allowCleanupDrop == true
                                    ? "none"
                                    : "all")
                                : string.Join("|", settings.workTypes))
                        + " matches=" + matches
                        + " reachable=" + reachable
                        + " routeDistance=" + routeDistance.ToString("0.##")
                        + " score=" + score.ToString("0.###")
                        + " accepted=" + (matches && reachable && withinVision));
                }
                if (matches && reachable && withinVision)
                {
                    candidates.Add(anchor);
                }
            }
            List<Thing> selected = candidates
                .Select(anchor => new
                {
                    Anchor = anchor,
                    Cost = costs.Cost(pawn, anchor),
                    Score = ScoreAnchor(pawn, anchor, costs, workCenter, hasRoute,
                        route)
                })
                .OrderByDescending(value => value.Score)
                .ThenBy(value => value.Cost)
                .Take(max)
                .Select(value => value.Anchor)
                .ToList();
            if (EquipmentDiagnostics.Enabled)
            {
                EquipmentDiagnostics.Log("[AnchorSelected] pawn=" + pawn.LabelShort
                    + " count=" + selected.Count + "/" + candidates.Count
                    + " anchors=" + string.Join("|", selected.Select(value =>
                        value.LabelShort + "@" + value.Position)));
            }
            return selected;
        }

        private static bool MatchesWorkType(DressingAnchorSettings? settings,
            WorkTypeDef? workType)
        {
            if (workType == null)
            {
                return true;
            }
            if (settings == null)
            {
                return true;
            }
            if (settings.workTypes == null || settings.workTypes.Count == 0)
            {
                // Empty work-type list means "all" only for a normal anchor.
                // A cleanup-only anchor with no WorkTypes is a basket, not a
                // dressing anchor.
                return !settings.allowCleanupDrop;
            }
            return settings.workTypes.Contains(workType.defName);
        }

        private static float ScoreAnchor(Pawn pawn, Thing anchor,
            PathCostCache costs, IntVec3 workCenter, bool hasRoute,
            IReadOnlyList<IntVec3>? route)
        {
            float cost = costs.Cost(pawn, anchor);
            if (cost >= float.MaxValue)
            {
                return float.MinValue;
            }
            float pathScore = 1f / (1f + cost / 20f);
            float routeScore = hasRoute
                ? 1f / (1f + RouteDistance(route, pawn.Position, workCenter,
                    anchor.Position) / 12f)
                : 1f;
            float targetScore = 1f / (1f
                + anchor.Position.DistanceTo(workCenter) / 20f);
            int storedDefs = CountDistinctApparelDefs(anchor);
            float stockScore = Math.Min(storedDefs, 6) / 6f;
            return pathScore * 2.5f + routeScore * 2.5f + targetScore * 1.5f
                + stockScore * 1.5f;
        }

        private static float RouteDistance(IReadOnlyList<IntVec3>? route,
            IntVec3 start, IntVec3 end, IntVec3 point)
        {
            if (route != null && route.Count > 0)
            {
                float best = float.MaxValue;
                foreach (IntVec3 cell in route)
                {
                    float distance = point.DistanceTo(cell);
                    if (distance < best)
                    {
                        best = distance;
                    }
                }
                return best;
            }
            return SegmentDistance(start, end, point);
        }

        private static List<IntVec3>? RouteNodes(Pawn pawn, IntVec3 target)
        {
            if (pawn?.Map == null || !target.IsValid)
            {
                return null;
            }
            PawnPath path = pawn.Map.pathFinder.FindPathNow(
                pawn.Position, new LocalTargetInfo(target), pawn, null,
                PathEndMode.ClosestTouch);
            try
            {
                return path.Found
                    ? new List<IntVec3>(path.NodesReversed)
                    : null;
            }
            finally
            {
                path.ReleaseToPool();
            }
        }

        private static float SegmentDistance(IntVec3 start, IntVec3 end,
            IntVec3 point)
        {
            float sx = start.x;
            float sz = start.z;
            float ex = end.x;
            float ez = end.z;
            float px = point.x;
            float pz = point.z;
            float dx = ex - sx;
            float dz = ez - sz;
            float lengthSquared = dx * dx + dz * dz;
            if (lengthSquared <= 0.0001f)
            {
                float ox = px - sx;
                float oz = pz - sz;
                return (float)Math.Sqrt(ox * ox + oz * oz);
            }
            float t = ((px - sx) * dx + (pz - sz) * dz) / lengthSquared;
            t = Math.Max(0f, Math.Min(1f, t));
            float closestX = sx + dx * t;
            float closestZ = sz + dz * t;
            float vx = px - closestX;
            float vz = pz - closestZ;
            return (float)Math.Sqrt(vx * vx + vz * vz);
        }

        private static int CountDistinctApparelDefs(Thing anchor)
        {
            HashSet<string> defs = new HashSet<string>(StringComparer.Ordinal);
            if (anchor is Building_OutfitStand stand)
            {
                foreach (Thing thing in stand.HeldItems)
                {
                    AddApparelDef(defs, thing);
                }
            }
            foreach (IntVec3 cell in anchor.OccupiedRect().Cells)
            {
                foreach (Thing thing in anchor.Map.thingGrid.ThingsListAt(cell))
                {
                    if (thing != anchor)
                    {
                        AddApparelDef(defs, thing);
                    }
                }
            }
            return defs.Count;
        }

        private static void AddApparelDef(HashSet<string> defs, Thing thing)
        {
            if (thing is Apparel apparel)
            {
                defs.Add(apparel.def.defName);
            }
        }

        internal static List<Thing> FindOverlappingAnchors()
        {
            List<Thing> anchors = FindAnchors();
            HashSet<Thing> overlapping = new HashSet<Thing>();
            for (int i = 0; i < anchors.Count; i++)
            {
                for (int j = i + 1; j < anchors.Count; j++)
                {
                    Thing left = anchors[i];
                    Thing right = anchors[j];
                    if (left.Map != right.Map
                        || !SharesWorkType(left, right)
                        || !IsCloseEnough(left, right))
                    {
                        continue;
                    }
                    overlapping.Add(left);
                    overlapping.Add(right);
                }
            }
            return overlapping
                .OrderBy(thing => thing.Map?.uniqueID ?? 0)
                .ThenBy(thing => thing.thingIDNumber)
                .ToList();
        }

        internal static List<Thing> FindAnchors(Map? onlyMap = null)
        {
            List<Thing> result = new List<Thing>();
            OrderedWorkGameComponent? component = OrderedWorkGameComponent.GetOrCreate();
            if (component?.dressingAnchors == null || Find.Maps == null)
            {
                return result;
            }
            foreach (DressingAnchorSettings settings in component.dressingAnchors)
            {
                if (settings == null || settings.thingId <= 0)
                {
                    continue;
                }
                if (onlyMap != null && settings.mapUniqueId != onlyMap.uniqueID)
                {
                    continue;
                }
                Map? map = onlyMap ?? Find.Maps.FirstOrDefault(value =>
                    value != null && value.uniqueID == settings.mapUniqueId);
                if (map?.listerBuildings == null)
                {
                    continue;
                }
                Building? anchor = map.listerBuildings.allBuildingsColonist
                    .FirstOrDefault(value =>
                        value != null
                        && value.thingIDNumber == settings.thingId
                        && IsEligible(value));
                if (anchor != null)
                {
                    result.Add(anchor);
                }
            }
            return result;
        }

        internal static string AnchorGroupLabel(Thing anchor)
        {
            if (anchor is IStorageGroupMember member
                && member.Group != null)
            {
                string? label = member.Group.RenamableLabel;
                if (string.IsNullOrWhiteSpace(label))
                {
                    label = member.Group.BaseLabel;
                }
                if (string.IsNullOrWhiteSpace(label))
                {
                    label = member.Group.GroupingLabel;
                }
                if (!string.IsNullOrWhiteSpace(label))
                {
                    return label;
                }
            }
            return anchor.LabelCap;
        }

        internal static string WorkTypeSummary(Thing anchor)
        {
            DressingAnchorSettings? settings = Get(anchor);
            List<string>? workTypes = settings?.workTypes;
            if (workTypes == null || workTypes.Count == 0)
            {
                return settings?.allowCleanupDrop == true
                    ? OrderedWorkText.T(
                        "OrderedWork.Alert.DressingAnchorOverlap.CleanupOnly",
                        "cleanup only")
                    : OrderedWorkText.T(
                        "OrderedWork.Alert.DressingAnchorOverlap.AllWorkTypes",
                        "all WorkTypes");
            }
            if (workTypes.Count >= DefDatabase<WorkTypeDef>
                .AllDefsListForReading.Count)
            {
                return OrderedWorkText.T(
                    "OrderedWork.Alert.DressingAnchorOverlap.AllWorkTypes",
                    "all WorkTypes");
            }
            return string.Join(", ", workTypes.Select(WorkTypeLabel));
        }

        private static string WorkTypeLabel(string defName)
        {
            WorkTypeDef? workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(defName);
            return workType != null ? workType.labelShort : defName;
        }

        private static bool SharesWorkType(Thing left, Thing right)
        {
            DressingAnchorSettings? leftSettings = Get(left);
            DressingAnchorSettings? rightSettings = Get(right);
            bool leftCleanup = leftSettings?.allowCleanupDrop == true;
            bool rightCleanup = rightSettings?.allowCleanupDrop == true;
            if (leftCleanup && rightCleanup)
            {
                return true;
            }

            List<string>? leftTypes = leftSettings?.workTypes;
            List<string>? rightTypes = rightSettings?.workTypes;
            bool leftAll = (leftTypes == null || leftTypes.Count == 0)
                && !leftCleanup;
            bool rightAll = (rightTypes == null || rightTypes.Count == 0)
                && !rightCleanup;
            bool leftHasWork = leftAll
                || (leftTypes != null && leftTypes.Count > 0);
            bool rightHasWork = rightAll
                || (rightTypes != null && rightTypes.Count > 0);
            if (!leftHasWork || !rightHasWork)
            {
                return false;
            }
            if (leftAll || rightAll)
            {
                return true;
            }
            return leftTypes != null && rightTypes != null
                && leftTypes.Any(rightTypes.Contains);
        }

        private static bool IsCloseEnough(Thing left, Thing right)
        {
            Region? leftRegion = AnchorRegion(left);
            Region? rightRegion = AnchorRegion(right);
            if (leftRegion == null || leftRegion != rightRegion)
            {
                return false;
            }
            float overlapDistance = RadiusFor(left) + RadiusFor(right);
            return left.Position.DistanceTo(right.Position) <= overlapDistance;
        }

        private static Region? AnchorRegion(Thing anchor)
        {
            if (anchor?.Map == null)
            {
                return null;
            }
            Region? region = anchor.Position.GetRegion(
                anchor.Map, RegionType.Set_Passable);
            if (region != null)
            {
                return region;
            }
            IntVec3 cell = anchor.InteractionCell.IsValid
                ? anchor.InteractionCell
                : anchor.Position;
            return cell.GetRegion(anchor.Map, RegionType.Set_Passable);
        }

        internal static void Reconcile(OrderedWorkGameComponent? component = null)
        {
            component ??= OrderedWorkGameComponent.GetOrCreate();
            if (component?.dressingAnchors == null
                || Find.Maps == null
                || Find.Maps.Count == 0)
            {
                return;
            }

            component.dressingAnchors.RemoveAll(value => value == null || value.thingId <= 0);
            HashSet<int> liveMaps = new HashSet<int>(Find.Maps
                .Where(map => map != null)
                .Select(map => map.uniqueID));
            component.dressingAnchors.RemoveAll(value =>
                value.mapUniqueId != DressingAnchorSettings.UnknownMapId
                && !liveMaps.Contains(value.mapUniqueId));

            List<DressingAnchorSettings> legacy = component.dressingAnchors
                .Where(value => value.mapUniqueId == DressingAnchorSettings.UnknownMapId)
                .ToList();
            foreach (DressingAnchorSettings anchor in legacy)
            {
                Map? matchedMap = null;
                bool ambiguous = false;
                foreach (Map map in Find.Maps)
                {
                    if (map?.listerBuildings == null)
                    {
                        continue;
                    }
                    if (!map.listerBuildings.allBuildingsColonist.Any(building =>
                        building != null
                        && building.thingIDNumber == anchor.thingId
                        && IsEligible(building)))
                    {
                        continue;
                    }
                    if (matchedMap != null)
                    {
                        ambiguous = true;
                        break;
                    }
                    matchedMap = map;
                }

                if (!ambiguous && matchedMap != null)
                {
                    anchor.mapUniqueId = matchedMap.uniqueID;
                }
                else
                {
                    component.dressingAnchors.Remove(anchor);
                }
            }

            HashSet<long> seen = new HashSet<long>();
            component.dressingAnchors.RemoveAll(value =>
                !seen.Add(AnchorKey(value.mapUniqueId, value.thingId)));
        }

        internal static void PruneMissingMaps()
        {
            OrderedWorkGameComponent? component = OrderedWorkGameComponent.GetOrCreate();
            if (component?.dressingAnchors == null
                || Find.Maps == null
                || Find.Maps.Count == 0)
            {
                return;
            }

            HashSet<int> liveMaps = new HashSet<int>(Find.Maps
                .Where(map => map != null)
                .Select(map => map.uniqueID));
            component.dressingAnchors.RemoveAll(value =>
                value == null
                || value.thingId <= 0
                || (value.mapUniqueId != DressingAnchorSettings.UnknownMapId
                    && !liveMaps.Contains(value.mapUniqueId)));
        }

        private static long AnchorKey(int mapUniqueId, int thingId)
        {
            return ((long)mapUniqueId << 32) ^ (uint)thingId;
        }
    }
}
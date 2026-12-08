using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Services;
using RimWorld;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class WorkClipboardData
    {
        public string SourceLabel = "";
        public List<string> WorkTypes = new List<string>();
        public Dictionary<string, List<string>> Givers =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
    }

    /// <summary>Session-only clipboard for WorkType order and per-WorkType giver order.</summary>
    internal static class WorkClipboard
    {
        private static WorkClipboardData? data;

        internal static bool HasWorkTypes => data != null && data.WorkTypes.Count > 0;
        internal static bool HasGivers => data != null && data.Givers.Count > 0;
        internal static string SourceLabel => data?.SourceLabel ?? "";

        internal static void CopyGivers(Pawn pawn)
        {
            Copy(pawn, false, true);
        }

        internal static void CopyBoth(Pawn pawn)
        {
            Copy(pawn, true, true);
        }

        private static void Copy(Pawn pawn, bool workTypes, bool givers)
        {
            List<string> types = workTypes
                ? (WorkOrderService.GetOrder(pawn) ?? new List<string>())
                : new List<string>();
            Dictionary<string, List<string>> giverOrders =
                new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (givers)
            {
                foreach (string id in WorkOrderService.GetOrder(pawn) ?? new List<string>())
                {
                    WorkTypeDef? type = DefDatabase<WorkTypeDef>.GetNamedSilentFail(id);
                    if (type != null)
                    {
                        giverOrders[id] = WorkGiverOrderService.GetEffectiveOrder(pawn, type);
                    }
                }
            }
            Store(pawn, types, giverOrders);
        }

        internal static void CopyWorkTypes(Pawn pawn)
        {
            Store(pawn, WorkOrderService.GetOrder(pawn) ?? new List<string>(),
                new Dictionary<string, List<string>>(StringComparer.Ordinal));
        }

        internal static void Store(Pawn pawn, IEnumerable<string> workTypes,
            IDictionary<string, List<string>> givers)
        {
            data = new WorkClipboardData
            {
                SourceLabel = pawn?.LabelShort ?? "",
                WorkTypes = (workTypes ?? Enumerable.Empty<string>())
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Distinct(StringComparer.Ordinal)
                    .ToList(),
                Givers = (givers ?? new Dictionary<string, List<string>>())
                    .Where(pair => !string.IsNullOrWhiteSpace(pair.Key))
                    .ToDictionary(pair => pair.Key,
                        pair => (pair.Value ?? new List<string>())
                            .Where(id => !string.IsNullOrWhiteSpace(id))
                            .Distinct(StringComparer.Ordinal)
                            .ToList(),
                        StringComparer.Ordinal)
            };
        }

        internal static List<string>? BuildPasteWorkTypes(Pawn target)
        {
            if (!HasWorkTypes || target == null)
            {
                return null;
            }
            return data!.WorkTypes
                .Where(id =>
                {
                    WorkTypeDef? type = DefDatabase<WorkTypeDef>.GetNamedSilentFail(id);
                    return type != null && !WorkOrderService.IsIncapable(target, type);
                })
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        internal static int PasteGivers(Pawn target, IReadOnlyCollection<string>? targetWorkTypes)
        {
            if (!HasGivers || target == null)
            {
                return 0;
            }
            int applied = 0;
            foreach (KeyValuePair<string, List<string>> pair in data!.Givers)
            {
                WorkTypeDef? type = DefDatabase<WorkTypeDef>.GetNamedSilentFail(pair.Key);
                if (type == null || WorkOrderService.IsIncapable(target, type))
                {
                    continue;
                }
                if (targetWorkTypes != null
                    && !targetWorkTypes.Contains(type.defName, StringComparer.Ordinal))
                {
                    continue;
                }
                HashSet<string> targetGivers = new HashSet<string>(
                    WorkGiverOrderService.GetEffectiveOrder(target, type),
                    StringComparer.Ordinal);
                // Keep mod/runtime givers too: the target effective order is
                // authoritative, not only the def workType link.
                List<string> valid = pair.Value
                    .Where(id => targetGivers.Contains(id))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                if (valid.Count == 0)
                {
                    continue;
                }
                List<string> global = WorkGiverOrderService.GetGlobalOrder(target, type);
                if (valid.SequenceEqual(global, StringComparer.Ordinal))
                {
                    WorkGiverOrderService.ResetOrder(target, type);
                }
                else
                {
                    WorkGiverOrderService.SaveOrder(target, type, valid);
                }
                applied++;
            }
            return applied;
        }
    }
}
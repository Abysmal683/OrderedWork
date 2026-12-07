using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Services;
using RimWorld;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>Session-only WorkType order clipboard. Never persisted.</summary>
    internal static class WorkControlClipboard
    {
        private static List<string>? copiedOrder;
        private static string sourceLabel = "";

        internal static bool HasData => copiedOrder != null && copiedOrder.Count > 0;

        internal static void Copy(Pawn pawn)
        {
            copiedOrder = new List<string>(WorkOrderService.GetOrder(pawn) ?? new List<string>());
            sourceLabel = pawn?.LabelShort ?? "";
        }

        internal static List<string>? BuildPaste(Pawn target)
        {
            if (copiedOrder == null || copiedOrder.Count == 0 || target == null)
            {
                return null;
            }
            return copiedOrder
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .Where(id =>
                {
                    WorkTypeDef? type = DefDatabase<WorkTypeDef>.GetNamedSilentFail(id);
                    return type != null && !WorkOrderService.IsIncapable(target, type);
                })
                .ToList();
        }

        internal static string SourceLabel => sourceLabel;
    }
}
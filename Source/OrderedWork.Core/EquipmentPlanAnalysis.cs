using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    public enum EquipmentPieceColor
    {
        Gray = 0,
        Green = 1,
        Blue = 2
    }

    public sealed class EquipmentPieceState
    {
        public string DefName { get; set; } = "";
        public EquipmentPieceColor Color { get; set; }
        public string Blocker { get; set; } = "";
    }

    public sealed class EquipmentHole
    {
        public ApparelSlotKey Cell { get; set; }
        public string DefName { get; set; } = "";
        public string Blocker { get; set; } = "";
    }

    public sealed class EquipmentPlanAnalysisResult
    {
        public List<EquipmentHole> Holes { get; } = new List<EquipmentHole>();

        public Dictionary<string, EquipmentPieceState> PieceStates { get; } =
            new Dictionary<string, EquipmentPieceState>(StringComparer.Ordinal);

        public bool CanAssemble => Holes.Count == 0;
    }

    public enum EquipmentCandidateColor
    {
        Gray = 0,
        Green = 1,
        Blue = 2,
        Yellow = 3
    }

    public sealed class EquipmentCandidateEvaluation
    {
        public EquipmentCandidateColor Color { get; set; }
        public string Blocker { get; set; } = "";
    }

    /// <summary>
    /// Pure summary of a resolved plan: which requested cells are still holes and
    /// what each apparel piece means in the set (green primary, blue fallback or
    /// fully covered, red with a hole).
    /// </summary>
    public static class EquipmentPlanAnalysis
    {
        public static EquipmentPlanAnalysisResult Analyze(
            EquipmentSet? set,
            EquipmentPlan? plan,
            IReadOnlyDictionary<string, ApparelFootprint>? footprints)
        {
            if (set == null)
            {
                return new EquipmentPlanAnalysisResult();
            }

            return AnalyzeRules(set.Cells, plan, footprints);
        }

        public static EquipmentPlanAnalysisResult Analyze(
            IEnumerable<EquipmentSet>? sets,
            EquipmentPlan? plan,
            IReadOnlyDictionary<string, ApparelFootprint>? footprints)
        {
            List<CellRule> rules = new List<CellRule>();
            if (sets != null)
            {
                foreach (EquipmentSet set in sets)
                {
                    if (set != null)
                    {
                        rules.AddRange(set.Cells);
                    }
                }
            }

            return AnalyzeRules(rules, plan, footprints);
        }

        private static EquipmentPlanAnalysisResult AnalyzeRules(
            IEnumerable<CellRule>? rules,
            EquipmentPlan? plan,
            IReadOnlyDictionary<string, ApparelFootprint>? footprints)
        {
            EquipmentPlanAnalysisResult result = new EquipmentPlanAnalysisResult();
            if (plan == null)
            {
                return result;
            }

            List<CellRule> ruleList = (rules ?? Enumerable.Empty<CellRule>())
                .Where(rule => rule != null && rule.Alternatives.Count > 0)
                .ToList();
            HashSet<ApparelSlotKey> holeCells = new HashSet<ApparelSlotKey>();
            foreach (CellRule rule in ruleList)
            {
                if (IsFilled(plan, rule.Cell, out EquipmentCellState? state) || !holeCells.Add(rule.Cell))
                {
                    continue;
                }

                CellAlternative? first = rule.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
                result.Holes.Add(new EquipmentHole
                {
                    Cell = rule.Cell,
                    DefName = first?.DefName ?? "",
                    Blocker = BlockerOf(plan, rule.Cell, state)
                });
            }

            HashSet<string> defs = new HashSet<string>(StringComparer.Ordinal);
            foreach (CellRule rule in ruleList)
            {
                foreach (CellAlternative alternative in rule.Alternatives)
                {
                    if (!string.IsNullOrWhiteSpace(alternative.DefName))
                    {
                        defs.Add(alternative.DefName);
                    }
                }
            }
            foreach (EquipmentSelection selection in plan.Selections)
            {
                if (!string.IsNullOrWhiteSpace(selection.DefName))
                {
                    defs.Add(selection.DefName);
                }
            }

            foreach (string defName in defs)
            {
                EquipmentSelection? selection = plan.Selections.FirstOrDefault(value =>
                    string.Equals(value.DefName, defName, StringComparison.Ordinal));
                if (selection != null)
                {
                    result.PieceStates[defName] = new EquipmentPieceState
                    {
                        DefName = defName,
                        Color = selection.Priority > 0 ? EquipmentPieceColor.Blue : EquipmentPieceColor.Green
                    };
                    continue;
                }

                if (footprints == null ||
                    !footprints.TryGetValue(defName, out ApparelFootprint? footprint) ||
                    footprint == null ||
                    footprint.Cells.Count == 0)
                {
                    result.PieceStates[defName] = new EquipmentPieceState
                    {
                        DefName = defName,
                        Color = EquipmentPieceColor.Gray
                    };
                    continue;
                }

                result.PieceStates[defName] = new EquipmentPieceState
                {
                    DefName = defName,
                    Color = EquipmentPieceColor.Blue
                };
            }

            return result;
        }

        /// <summary>
        /// Evaluates an apparel candidate against the current plan before adding it.
        /// Green = can be equipped now as primary; blue = valid fallback or fully
        /// covered; red = a required cell/reservation/incompatibility blocks it.
        /// </summary>
        public static EquipmentCandidateEvaluation EvaluateCandidate(
            EquipmentSet? set,
            EquipmentPlan? plan,
            ApparelFootprint? footprint,
            Func<string, string, bool>? canWearTogether)
        {
            if (plan == null || footprint == null)
            {
                return Candidate(EquipmentCandidateColor.Gray);
            }

            footprint.Normalize();
            if (footprint.Cells.Count == 0)
            {
                return Candidate(EquipmentCandidateColor.Gray);
            }

            string defName = footprint.DefName;
            foreach (EquipmentSelection selection in plan.Selections)
            {
                if (string.IsNullOrWhiteSpace(selection.DefName) ||
                    string.Equals(selection.DefName, defName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (canWearTogether != null && !canWearTogether(defName, selection.DefName))
                {
                    return Candidate(EquipmentCandidateColor.Yellow, selection.DefName);
                }
            }

            foreach (ApparelSlotKey cell in footprint.BlockedCells)
            {
                if (IsFilled(plan, cell, out _))
                {
                    plan.ByCell.TryGetValue(cell, out EquipmentSelection? owner);
                    return Candidate(EquipmentCandidateColor.Yellow, owner?.DefName ?? "");
                }
            }

            int occupied = 0;
            bool anyRule = false;
            string occupiedBlocker = "";
            string dominant = "";
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                if (plan.HiddenReservations.TryGetValue(cell, out string? hidden) &&
                    !string.IsNullOrWhiteSpace(hidden))
                {
                    return Candidate(EquipmentCandidateColor.Yellow, hidden);
                }

                if (plan.CellStates.TryGetValue(cell, out EquipmentCellState? state) && state != null)
                {
                    if (state.Kind == EquipmentCellStateKind.Interference)
                    {
                        return Candidate(EquipmentCandidateColor.Yellow, state.DefName);
                    }

                    if (state.Kind == EquipmentCellStateKind.Direct ||
                        state.Kind == EquipmentCellStateKind.Alternative)
                    {
                        occupied++;
                        if (string.IsNullOrEmpty(occupiedBlocker))
                        {
                            plan.ByCell.TryGetValue(cell, out EquipmentSelection? owner);
                            occupiedBlocker = owner?.DefName ?? state.DefName;
                        }
                    }
                }

                if (!anyRule && set != null)
                {
                    CellRule? rule = set.Cells.FirstOrDefault(value =>
                        value.Cell == cell && value.Alternatives.Count > 0);
                    if (rule != null)
                    {
                        anyRule = true;
                        if (plan.ByCell.TryGetValue(cell, out EquipmentSelection? selected) &&
                            selected != null &&
                            !string.IsNullOrWhiteSpace(selected.DefName))
                        {
                            dominant = selected.DefName;
                        }
                        else
                        {
                            dominant = rule.Alternatives.OrderBy(value => value.Priority)
                                .FirstOrDefault()?.DefName ?? "";
                        }
                    }
                }
            }

            if (occupied == 0)
            {
                return anyRule
                    ? Candidate(EquipmentCandidateColor.Blue, dominant)
                    : Candidate(EquipmentCandidateColor.Green);
            }

            return occupied == footprint.Cells.Count
                ? Candidate(EquipmentCandidateColor.Blue, occupiedBlocker)
                : Candidate(EquipmentCandidateColor.Yellow, occupiedBlocker);
        }

        private static EquipmentCandidateEvaluation Candidate(EquipmentCandidateColor color, string blocker = "")
        {
            return new EquipmentCandidateEvaluation { Color = color, Blocker = blocker ?? "" };
        }

        private static bool IsFilled(EquipmentPlan plan, ApparelSlotKey cell, out EquipmentCellState? state)
        {
            state = null;
            if (!plan.CellStates.TryGetValue(cell, out EquipmentCellState? found) || found == null)
            {
                return false;
            }

            state = found;
            return found.Kind == EquipmentCellStateKind.Direct ||
                found.Kind == EquipmentCellStateKind.Alternative;
        }

        private static string BlockerOf(EquipmentPlan plan, ApparelSlotKey cell, EquipmentCellState? state)
        {
            if (state != null)
            {
                if (state.Kind == EquipmentCellStateKind.Hole)
                {
                    return state.Blocker;
                }

                if (state.Kind == EquipmentCellStateKind.Interference)
                {
                    return state.DefName;
                }
            }

            if (plan.HiddenReservations.TryGetValue(cell, out string? hidden) &&
                !string.IsNullOrWhiteSpace(hidden))
            {
                return hidden;
            }

            return "";
        }
    }
}

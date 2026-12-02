using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private string? selectedEquipmentSetId;
        private Vector2 equipmentLeftScroll;
        private Vector2 equipmentRightScroll;
        private Vector2 equipmentOverrideScroll;
        private readonly object setsScrollOwner = new object();
        private readonly object overridesScrollOwner = new object();
        private readonly UiDragState assignedSetDrag = new UiDragState("assigned-set");
        private EquipmentSetRole? assignedSetDragRole;
        private EquipmentCatalogSnapshot? equipmentCatalogCache;
        private int equipmentCatalogTick = -1;
        private List<EquipmentSet>? equipmentSetsCache;
        private int equipmentSetsLoadedTick = -1;
        private int equipmentSetsVersion = -1;
        private bool equipmentOverridesView;
        private EquipmentEffectivePlan? equipmentPawnPlanCache;
        private int equipmentPawnPlanTick = -1;
        private int equipmentPawnPlanOrderVersion = -1;
        private Pawn? equipmentPawnPlanPawn;

        private void ResetEquipmentViewState()
        {
            selectedEquipmentSetId = null;
            equipmentLeftScroll = Vector2.zero;
            equipmentRightScroll = Vector2.zero;
            equipmentOverrideScroll = Vector2.zero;
            assignedSetDrag.Cancel();
            assignedSetDragRole = null;
            equipmentCatalogCache = null; equipmentCatalogTick = -1;
            equipmentSetsCache = null;
            equipmentSetsLoadedTick = -1;
            equipmentSetsVersion = -1;
            equipmentOverridesView = false;
            equipmentPawnPlanCache = null;
            equipmentPawnPlanTick = -1;
            equipmentPawnPlanOrderVersion = -1;
            equipmentPawnPlanPawn = null;
            ResetPawnWorkspaceState();
        }

        private void DrawEquipmentTab(Rect content)
        {
            try
            {
                PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
                EquipmentCatalogSnapshot catalog = GetEquipmentCatalog();
                List<EquipmentSet> sets = GetEquipmentSets();
                EquipmentEffectivePlan? plan = GetPawnPlan(entry, catalog, sets);

                const float gap = 8f;
                const float headerHeight = 88f;
                Rect headerPanel = new Rect(content.x, content.y, content.width, headerHeight);
                UiPanel.Draw(headerPanel, UiColors.PanelBody, body => DrawPawnHeader(body, entry, plan, sets));

                Rect main = new Rect(content.x, headerPanel.yMax + gap, content.width,
                    Mathf.Max(220f, content.yMax - headerPanel.yMax - gap));
                Rect[] cols = UiFlex.Columns(main, gap, 1.25f, 0.95f, 0.9f);
                float topHeight = Mathf.Clamp(main.height * 0.58f, 150f,
                    Mathf.Max(150f, main.height - gap - 120f));
                float bottomHeight = Mathf.Max(100f, main.height - topHeight - gap);

                Rect leftTop = new Rect(cols[0].x, main.y, cols[0].width, topHeight);
                Rect leftBottom = new Rect(cols[0].x, leftTop.yMax + gap, cols[0].width, bottomHeight);
                UiPanel.Draw(leftTop, UiColors.PanelBody, body => DrawPawnCells(body, catalog));
                Rect[] bottomCols = UiFlex.Columns(leftBottom, 4f, 0.8f, 1.2f);
                UiPanel.Draw(bottomCols[0], UiColors.PanelBody, body => DrawPawnWeapons(body));
                UiPanel.Draw(bottomCols[1], UiColors.PanelBody, body => DrawPawnInventory(body, entry, plan));

                Rect middleTop = new Rect(cols[1].x, main.y, cols[1].width, topHeight);
                Rect middleBottom = new Rect(cols[1].x, middleTop.yMax + gap, cols[1].width, bottomHeight);
                UiPanel.Draw(middleTop, UiColors.PanelBody, body => DrawAddable(body, plan, catalog));
                UiPanel.Draw(middleBottom, UiColors.PanelBody, body => DrawPawnSummary(body));

                UiPanel.Draw(cols[2], UiColors.PanelBody, body => DrawEquipmentSets(body, entry, sets, catalog));
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equipment tab failed: " + exception, 817235);
                Widgets.Label(content, OrderedWorkText.T("OrderedWork.Equipment.TabFailed", "Equipment tab unavailable."));
            }
        }

        private EquipmentCatalogSnapshot GetEquipmentCatalog()
        {
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (equipmentCatalogCache == null || tick - equipmentCatalogTick > 60)
            {
                equipmentCatalogCache = EquipmentCatalogBuilder.Build(pawn);
                equipmentCatalogTick = tick;
            }
            return equipmentCatalogCache;
        }

        private List<EquipmentSet> GetEquipmentSets()
        {
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            int version = EquipmentSetStore.Version;
            if (equipmentSetsCache == null || equipmentSetsVersion != version
                || tick - equipmentSetsLoadedTick > 250)
            {
                equipmentSetsCache = EquipmentSetStore.LoadCached();
                equipmentSetsLoadedTick = tick;
                equipmentSetsVersion = version;
                equipmentPawnPlanCache = null;
                equipmentPawnPlanTick = -1;
                equipmentPawnPlanOrderVersion = -1;
            }
            return equipmentSetsCache;
        }

        private void DrawEquipmentSets(Rect area, PawnWorkOrder? entry, List<EquipmentSet> sets,
            EquipmentCatalogSnapshot catalog)
        {
            UiRows headerRows = new UiRows(area, 22f, 4f);
            Rect setsTitle = headerRows.Next(22f);
            Widgets.Label(setsTitle,
                OrderedWorkText.T("OrderedWork.Equipment.Sets", "Sets"));
            TooltipHandler.TipRegion(setsTitle,
                OrderedWorkText.T("OrderedWork.Equipment.SetsReadHint",
                    "Sets are applied top to bottom within each role. Mandatory wins over Emergency, then Default; Job is the active WorkType set. Drag rows to reorder; right-click removes an assignment."));
            Rect[] actions = UiFlex.Columns(headerRows.Next(24f), 4f, 1f, 1f, 1f);
            if (UiButtonBar.Button(actions[0],
                OrderedWorkText.T("OrderedWork.Equipment.EquipNow", "Equip now"), entry != null,
                OrderedWorkText.T("OrderedWork.Equipment.EquipNowTip",
                    "Builds the plan from every assigned role, not only the selected set.")))
            {
                int result = EquipmentExecutionService.EquipNow(pawn, entry, catalog, sets);
                if (result > 0)
                {
                    Messages.Message(
                        string.Format(OrderedWorkText.T("OrderedWork.Equipment.EquipQueued",
                            "Queued {0} equipment job(s)."), result),
                        MessageTypeDefOf.TaskCompletion, false);
                }
                else if (result < 0)
                {
                    Messages.Message(
                        OrderedWorkText.T("OrderedWork.Equipment.EquipNothing", "No active equipment plan."),
                        MessageTypeDefOf.RejectInput, false);
                }
            }
            if (UiButtonBar.Button(actions[1],
                OrderedWorkText.T("OrderedWork.Equipment.Overrides", "Overrides")))
            {
                equipmentOverridesView = !equipmentOverridesView;
            }
            if (UiButtonBar.Button(actions[2],
                OrderedWorkText.T("OrderedWork.Equipment.OpenEditor", "Open editor"),
                selectedEquipmentSetId != null))
            {
                Find.WindowStack.Add(new Dialog_EquipmentEditor(
                    LoadedModManager.GetMod<OrderedWorkMod>(), selectedEquipmentSetId));
            }

            Rect list = headerRows.Remaining;
            if (equipmentOverridesView)
            {
                DrawEquipmentOverrides(list, entry);
                return;
            }

            if (Event.current.type == EventType.MouseUp)
            {
                EquipmentSetRole? completedRole = assignedSetDragRole;
                bool completed = assignedSetDrag.TryComplete(out UiDragResult assignedDrop);
                if (completed && completedRole != null)
                {
                    MoveAssignedSet(entry, completedRole.Value,
                        assignedDrop.SourceKey, assignedDrop.TargetKey, assignedDrop.Before);
                }
                assignedSetDragRole = null;
            }
            EquipmentEffectivePlan? pawnPlan = GetPawnPlan(entry, catalog, sets);
            Dictionary<string, EquipmentTagState> tagStates = pawnPlan == null
                ? new Dictionary<string, EquipmentTagState>(StringComparer.Ordinal)
                : pawnPlan.TagStates.ToDictionary(value => value.SetId, StringComparer.Ordinal);
            List<WorkTypeSetBinding> workSets = GetWorkTypeSetBindings(sets);
            int assignedRows = workSets.Count;
            int emptyRoleRows = 0;
            foreach (EquipmentSetRole role in new[]
            {
                EquipmentSetRole.Mandatory,
                EquipmentSetRole.Emergency,
                EquipmentSetRole.Principal
            })
            {
                List<string>? ids = GetAssignedIds(entry, role);
                int count = ids == null ? 0 : ids.Count(id => sets.Any(set => set.Id == id));
                assignedRows += count;
                if (count == 0)
                {
                    emptyRoleRows++;
                }
            }

            float setRowHeight = UiCard.RowHeight(false);
            float setListHeight = 8f + 3f * (22f + 4f)
                + (assignedRows + emptyRoleRows) * (setRowHeight + 4f)
                + (workSets.Count > 0 ? 22f + 4f : 0f);
            UiScrollPane.Draw(list, ref equipmentRightScroll,
                Mathf.Max(list.height, setListHeight), setsScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, setRowHeight, 4f);
                    foreach (EquipmentSetRole role in new[]
                    {
                        EquipmentSetRole.Mandatory,
                        EquipmentSetRole.Emergency,
                        EquipmentSetRole.Principal
                    })
                    {
                        DrawRoleHeader(rows, entry, role, sets, tagStates);
                    }

                    if (workSets.Count > 0)
                    {
                        Rect header = rows.Next(22f);
                        Widgets.Label(header, RoleLabel(EquipmentSetRole.WorkType));
                        TooltipHandler.TipRegion(header,
                            OrderedWorkText.T("OrderedWork.Equipment.JobSetHint",
                                "WorkType sets are global. The active WorkType row is marked Active; edit assignments from the WorkType palette."));
                        for (int i = 0; i < workSets.Count; i++)
                        {
                            WorkTypeSetBinding binding = workSets[i];
                            string workLabel = DefLabel(binding.WorkTypeDefName);
                            string suffix = " · " + workLabel
                                + (binding.Active
                                    ? " · " + OrderedWorkText.T("OrderedWork.Equipment.Active", "Active")
                                    : "");
                            EquipmentTagState? workState = tagStates.TryGetValue(
                                binding.Set.Id, out EquipmentTagState? foundWorkState)
                                ? foundWorkState : null;
                            if (workState == null && !binding.Active)
                            {
                                workState = PausedTagState(binding.Set, pawnPlan);
                            }
                            DrawAssignedSetRow(rows, entry, EquipmentSetRole.WorkType, binding.Set, i,
                                suffix, binding.Active ? UiColors.SelectionGreen : null,
                                workState);
                        }
                    }
                }, blockDrag: assignedSetDrag.IsAny);
            if (assignedSetDrag.Active && assignedSetDrag.SourceKey != null)
            {
                EquipmentSet? source = sets.FirstOrDefault(value => value.Id == assignedSetDrag.SourceKey);
                if (source != null)
                {
                    UiDragGhost.DrawFloating(AssignedSetIcon(source), source.Name,
                        Event.current.mousePosition);
                }
            }
        }

        private void DrawRoleHeader(UiRows rows, PawnWorkOrder? entry, EquipmentSetRole role,
            List<EquipmentSet> sets, IReadOnlyDictionary<string, EquipmentTagState> tagStates)
        {
            Rect header = rows.Next(22f);
            Widgets.Label(new Rect(header.x, header.y, Mathf.Max(0f, header.width - 24f), header.height),
                RoleLabel(role));
            TooltipHandler.TipRegion(header,
                OrderedWorkText.T("OrderedWork.Equipment.RoleReadHint",
                    "Sets in this role are read top to bottom. Drag to reorder; right-click removes; + assigns another."));
            List<string>? assignedIds = GetAssignedIds(entry, role);
            List<EquipmentSet> unassigned = sets
                .Where(value => assignedIds == null || !assignedIds.Contains(value.Id))
                .OrderBy(value => value.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (unassigned.Count > 0)
            {
                Rect add = new Rect(header.xMax - 22f, header.y, 22f, 20f);
                if (UiButtonBar.Button(add, "+", true,
                    OrderedWorkText.T("OrderedWork.Equipment.AddSetHint", "Assign a set to this role.")))
                {
                    Find.WindowStack.Add(new Dialog_EquipmentSetPicker(
                        OrderedWorkText.T("OrderedWork.Equipment.AssignSetTitle", "Assign a set"),
                        unassigned,
                        delegate(EquipmentSet item)
                        {
                            ToggleAssignment(entry, role, item.Id);
                            selectedEquipmentSetId = item.Id;
                        }));
                }
            }

            List<EquipmentSet> assigned = new List<EquipmentSet>();
            if (assignedIds != null)
            {
                foreach (string id in assignedIds)
                {
                    EquipmentSet? set = sets.FirstOrDefault(value => value.Id == id);
                    if (set != null)
                    {
                        assigned.Add(set);
                    }
                }
            }
            if (assigned.Count == 0)
            {
                Widgets.Label(rows.Next(), "—");
                return;
            }
            for (int i = 0; i < assigned.Count; i++)
            {
                DrawAssignedSetRow(rows, entry, role, assigned[i], i, null, null,
                    tagStates.TryGetValue(assigned[i].Id, out EquipmentTagState? state)
                        ? state : null);
            }
        }

        private void DrawAssignedSetRow(UiRows rows, PawnWorkOrder? entry, EquipmentSetRole role,
            EquipmentSet item, int rowIndex, string? suffix = null, Color? labelColor = null,
            EquipmentTagState? tagState = null)
        {
            Rect row = rows.Next();
            bool hovered = Mouse.IsOver(row);
            bool selected = string.Equals(selectedEquipmentSetId, item.Id, StringComparison.Ordinal);

            bool dragTarget = role != EquipmentSetRole.WorkType
                && assignedSetDragRole == role
                && assignedSetDrag.IsTarget(rowIndex);
            if (role != EquipmentSetRole.WorkType)
            {
                if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                    && hovered)
                {
                    ToggleAssignment(entry, role, item.Id);
                    Event.current.Use();
                    return;
                }
                if (hovered && !assignedSetDrag.IsAny
                    && Event.current.type == EventType.MouseDown
                    && Event.current.button == 0)
                {
                    assignedSetDragRole = role;
                    assignedSetDrag.Begin(rowIndex, item.Id, Event.current.mousePosition);
                }
                else if (hovered && assignedSetDrag.IsAny
                    && assignedSetDragRole == role
                    && rowIndex != assignedSetDrag.SourceIndex)
                {
                    assignedSetDrag.Hover(new UiDragTarget(rowIndex, item.Id,
                        Mouse.IsOver(new Rect(row.x, row.y, row.width, row.height / 2f))),
                        Event.current.mousePosition);
                }
            }

            string tooltip = role == EquipmentSetRole.WorkType
                ? OrderedWorkText.T("OrderedWork.Equipment.WorkTypeHint",
                    "Global WorkType set. Active marks the set for the pawn's current WorkType.")
                : OrderedWorkText.T("OrderedWork.Equipment.AssignedHint",
                    "Drag to reorder. Right-click to remove this assignment.");
            if (!string.IsNullOrWhiteSpace(suffix))
            {
                tooltip += "\n" + suffix.Trim(' ', '·');
            }
            Color? zebra = !selected && (rowIndex & 1) == 1 ? UiColors.RowZebra : (Color?)null;
            string status = TagStatusLabel(tagState);
            string label = item.Name + (suffix ?? "") + status;
            Color? rowColor = labelColor;
            if (rowColor == null && tagState != null)
            {
                rowColor = tagState.Status == EquipmentTagStatus.Complete
                    ? UiColors.SelectionGreen
                    : tagState.Status == EquipmentTagStatus.Contributing
                        ? UiColors.WarningText
                        : tagState.Status == EquipmentTagStatus.Pending
                            || tagState.Status == EquipmentTagStatus.Paused
                            ? UiColors.CompareBlue
                            : (Color?)null;
            }
            string? drawTooltip = hovered && !assignedSetDrag.Active ? tooltip : null;
            if (UiCard.Draw(row, label, null, selected || dragTarget, null, drawTooltip, null, zebra, true, rowColor))
            {
                selectedEquipmentSetId = item.Id;
            }
            if (dragTarget)
            {
                UiDragGhost.DrawInsertion(row, UiDragAxis.Horizontal,
                    assignedSetDrag.TargetBefore);
            }
        }

        private sealed class WorkTypeSetBinding
        {
            public EquipmentSet Set = null!;
            public string WorkTypeDefName = "";
            public bool Active;
        }

        private List<WorkTypeSetBinding> GetWorkTypeSetBindings(List<EquipmentSet> sets)
        {
            WorkConfigProfile? profile = WorkConfigStore.LoadCachedActive().Profile;
            if (profile == null)
            {
                return new List<WorkTypeSetBinding>();
            }

            WorkTypeDef? active = ActiveWorkService.GetActiveWorkType(pawn);
            List<WorkTypeSetBinding> result = new List<WorkTypeSetBinding>();
            foreach (KeyValuePair<string, WorkTypeConfig> pair in profile.WorkTypes)
            {
                WorkTypeConfig? config = pair.Value;
                if (config == null || string.IsNullOrWhiteSpace(config.EquipmentSetId))
                {
                    continue;
                }
                EquipmentSet? set = sets.FirstOrDefault(value =>
                    string.Equals(value.Id, config.EquipmentSetId, StringComparison.Ordinal));
                if (set == null)
                {
                    continue;
                }
                result.Add(new WorkTypeSetBinding
                {
                    Set = set,
                    WorkTypeDefName = pair.Key,
                    Active = active != null && string.Equals(active.defName, pair.Key, StringComparison.Ordinal)
                });
            }
            return result
                .OrderByDescending(binding => binding.Active)
                .ThenBy(binding => DefLabel(binding.WorkTypeDefName), StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private EquipmentEffectivePlan? GetPawnPlan(PawnWorkOrder? entry, EquipmentCatalogSnapshot catalog, List<EquipmentSet> sets)
        {
            if (entry == null)
            {
                return null;
            }

            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (equipmentPawnPlanCache != null &&
                equipmentPawnPlanPawn == pawn &&
                equipmentPawnPlanOrderVersion == entry.orderVersion &&
                tick - equipmentPawnPlanTick < 60)
            {
                return equipmentPawnPlanCache;
            }

            try
            {
                Func<string, bool> available = defName =>
                    EquipmentStockService.FindAvailableApparel(pawn, defName, null, false) != null;
                EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                    pawn, entry, catalog, sets, available);
                equipmentPawnPlanCache = EquipmentEffectivePlan.FromResolvedPlan(
                    build.Plan, build.ActiveSets, catalog, build.TagStates);
                equipmentPawnPlanPawn = pawn;
                equipmentPawnPlanOrderVersion = entry.orderVersion;
                equipmentPawnPlanTick = tick;
                return equipmentPawnPlanCache;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Pawn equipment plan failed: " + exception, 817238);
                return null;
            }
        }


        private void DrawEquipmentOverrides(Rect area, PawnWorkOrder? entry)
        {
            if (entry == null || entry.equipmentOverrides.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y, area.width, 24f),
                    OrderedWorkText.T("OrderedWork.Equipment.NoOverrides", "No equipment overrides."));
                return;
            }

            if (UiButtonBar.Button(new Rect(area.x, area.y, 150f, 24f),
                OrderedWorkText.T("OrderedWork.Equipment.ClearOverrides", "Clear all overrides")))
            {
                entry.equipmentOverrides.Clear();
                entry.NormalizePolicy();
                OrderedWorkMod.DebugLog("Cleared all equipment overrides for " + pawn.LabelShort, OrderedWorkLogCategory.Equipment);
            }

            float overrideRowHeight = UiCard.RowHeight(true);
            Rect list = new Rect(area.x, area.y + 30f, area.width, area.height - 30f);
            UiScrollPane.Draw(list, ref equipmentOverrideScroll,
                Mathf.Max(list.height, entry.equipmentOverrides.Count * (overrideRowHeight + 4f) + 4f), overridesScrollOwner,
                delegate(Rect view)
            {
                UiRows rows = new UiRows(view, overrideRowHeight, 4f);
                foreach (PawnEquipmentOverride value in entry.equipmentOverrides.ToList())
                {
                    string label = string.Format(
                        OrderedWorkText.T("OrderedWork.Equipment.OverrideLine", "{0} · {1}"),
                        value.kind, value.defName);
                    string sub = value.forbidden
                        ? OrderedWorkText.T("OrderedWork.Equipment.Forbidden", "forbidden")
                        : value.count.ToString();
                    Rect row = rows.Next();
                    string tip = string.Format(
                        OrderedWorkText.T("OrderedWork.Equipment.OverrideCell", "{0} · {1}"),
                        value.bodyPartGroupDefName, value.apparelLayerDefName);
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
                    {
                        entry.equipmentOverrides.Remove(value);
                        entry.NormalizePolicy();
                        Event.current.Use();
                        break;
                    }
                    UiCard.Draw(row, label, sub, false, null, tip + "\n" + OrderedWorkText.T("OrderedWork.Equipment.OverrideRemoveHint", "Right-click to remove this override."));
                }
            });
        }
        private static Texture2D? AssignedSetIcon(EquipmentSet set)
        {
            CellRule? rule = set.Cells?.FirstOrDefault(value => value != null
                && value.Alternatives != null
                && value.Alternatives.Any(alternative => alternative != null
                    && !string.IsNullOrWhiteSpace(alternative.DefName)));
            string? defName = rule?.Alternatives
                .Where(value => value != null && !string.IsNullOrWhiteSpace(value.DefName))
                .OrderBy(value => value.Priority)
                .Select(value => value.DefName)
                .FirstOrDefault();
            return string.IsNullOrWhiteSpace(defName)
                ? null : ApparelIconResolver.IconOf(defName);
        }

        private static List<string>? GetAssignedIds(PawnWorkOrder? entry, EquipmentSetRole role)
        {
            if (entry == null)
            {
                return null;
            }
            return role switch
            {
                EquipmentSetRole.Mandatory => entry.mandatoryEquipmentSetIds,
                EquipmentSetRole.Emergency => entry.emergencyEquipmentSetIds,
                EquipmentSetRole.Principal => entry.principalEquipmentSetIds,
                _ => null
            };
        }

        private static void MoveAssignedSet(PawnWorkOrder? entry, EquipmentSetRole role,
            string? fromId, string? toId, bool before)
        {
            if (entry == null || string.IsNullOrWhiteSpace(fromId)
                || string.IsNullOrWhiteSpace(toId))
            {
                return;
            }
            List<string>? list = GetAssignedIds(entry, role);
            if (list == null)
            {
                return;
            }
            int from = list.IndexOf(fromId);
            int to = list.IndexOf(toId);
            if (from < 0 || to < 0 || from == to)
            {
                return;
            }
            string moved = list[from];
            list.RemoveAt(from);
            int insert = to + (before ? 0 : 1);
            if (from < insert) insert--;
            list.Insert(insert, moved);
            entry.NormalizePolicy();
            entry.orderVersion++;
        }
        private static void ToggleAssignment(PawnWorkOrder? entry, EquipmentSetRole role, string setId)
        {
            if (entry == null || string.IsNullOrWhiteSpace(setId) || role == EquipmentSetRole.WorkType)
            {
                return;
            }

            List<string>? list = role switch
            {
                EquipmentSetRole.Mandatory => entry.mandatoryEquipmentSetIds,
                EquipmentSetRole.Emergency => entry.emergencyEquipmentSetIds,
                EquipmentSetRole.Principal => entry.principalEquipmentSetIds,
                _ => null
            };
            if (list == null)
            {
                return;
            }
            if (list.Contains(setId))
            {
                list.RemoveAll(value => string.Equals(value, setId, StringComparison.Ordinal));
            }
            else
            {
                list.Add(setId);
            }
            entry.NormalizePolicy();
        }
        private static bool IsAssigned(PawnWorkOrder? entry, EquipmentSetRole role, string setId)
        {
            if (entry == null) return false;
            List<string>? list = role switch
            {
                EquipmentSetRole.Mandatory => entry.mandatoryEquipmentSetIds,
                EquipmentSetRole.Emergency => entry.emergencyEquipmentSetIds,
                EquipmentSetRole.Principal => entry.principalEquipmentSetIds,
                _ => null
            };
            return list != null && list.Contains(setId);
        }

        private static EquipmentTagState PausedTagState(EquipmentSet set,
            EquipmentEffectivePlan? plan)
        {
            bool hasPieces = set.Cells != null && set.Cells.Any(rule => rule != null
                && rule.Alternatives != null
                && rule.Alternatives.Any(value => value != null
                    && !string.IsNullOrWhiteSpace(value.DefName)));
            bool hasOpenCell = hasPieces && EquipmentTagAnalysis.HasFreeDesiredCell(
                set, plan?.ResolvedPlan, plan?.ActiveSets);
            return new EquipmentTagState
            {
                SetId = set.Id,
                Name = set.Name,
                Role = EquipmentSetRole.WorkType,
                FunctionActive = false,
                Coverage = hasOpenCell ? EquipmentTagCoverage.Pending : EquipmentTagCoverage.Inactive,
                Status = hasOpenCell ? EquipmentTagStatus.Paused : EquipmentTagStatus.Inactive
            };
        }

        private static string TagStatusLabel(EquipmentTagState? state)
        {
            if (state == null)
            {
                return "";
            }
            switch (state.Status)
            {
                case EquipmentTagStatus.Complete:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Complete", "Complete");
                case EquipmentTagStatus.Contributing:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Contributing", "Contributing");
                case EquipmentTagStatus.Pending:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Pending", "Pending");
                case EquipmentTagStatus.Paused:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Paused", "Paused");
                default:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Inactive", "Inactive");
            }
        }

        private static string RoleLabel(EquipmentSetRole role)
        {
            switch (role)
            {
                case EquipmentSetRole.Mandatory:
                    return OrderedWorkText.T("OrderedWork.Equipment.Role.Mandatory", "Mandatory");
                case EquipmentSetRole.Emergency:
                    return OrderedWorkText.T("OrderedWork.Equipment.Role.Emergency", "Emergency");
                case EquipmentSetRole.WorkType:
                    return OrderedWorkText.T("OrderedWork.Equipment.Role.Job", "Job");
                default:
                    return OrderedWorkText.T("OrderedWork.Equipment.Role.Principal", "Default");
            }
        }
    }
}

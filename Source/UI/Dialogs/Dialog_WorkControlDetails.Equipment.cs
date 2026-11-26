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
        private string? dragEquipmentSetId;
        private EquipmentSetRole? dragEquipmentRole;
        private EquipmentCatalogSnapshot? equipmentCatalogCache;
        private List<EquipmentSet>? equipmentSetsCache;
        private int equipmentSetsLoadedTick = -1;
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
            dragEquipmentSetId = null;
            dragEquipmentRole = null;
            equipmentCatalogCache = null;
            equipmentSetsCache = null;
            equipmentSetsLoadedTick = -1;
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

                float headerHeight = 108f;
                float addHeight = Mathf.Clamp(content.height * 0.30f, 170f, 220f);
                Rect header = new Rect(content.x, content.y, content.width, headerHeight);
                DrawPawnHeader(header);

                float topY = header.yMax + 8f;
                float topHeight = Mathf.Max(160f, content.yMax - topY - addHeight - 8f);
                Rect top = new Rect(content.x, topY, content.width, topHeight);
                Rect[] cols = UiFlex.Columns(top, 8f, 1.35f, 1f);
                DrawPawnCells(cols[0], plan, catalog);
                DrawEquipmentSets(cols[1], entry, sets, catalog);

                Rect addable = new Rect(content.x, top.yMax + 8f, content.width,
                    Mathf.Max(120f, content.yMax - top.yMax - 8f));
                DrawAddable(addable, plan, catalog);
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equipment tab failed: " + exception, 817235);
                Widgets.Label(content, OrderedWorkText.T("OrderedWork.Equipment.TabFailed", "Equipment tab unavailable."));
            }
        }

        private EquipmentCatalogSnapshot GetEquipmentCatalog()
        {
            if (equipmentCatalogCache == null)
            {
                equipmentCatalogCache = EquipmentCatalogBuilder.Build(pawn);
            }
            return equipmentCatalogCache;
        }

        private List<EquipmentSet> GetEquipmentSets()
        {
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (equipmentSetsCache == null || tick - equipmentSetsLoadedTick > 250)
            {
                equipmentSetsCache = EquipmentSetStore.LoadCached();
                equipmentSetsLoadedTick = tick;
            }
            return equipmentSetsCache;
        }

        private void DrawEquipmentSets(Rect area, PawnWorkOrder? entry, List<EquipmentSet> sets,
            EquipmentCatalogSnapshot catalog)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 22f),
                OrderedWorkText.T("OrderedWork.Equipment.Sets", "Sets"));
            Rect[] actions = UiFlex.Columns(new Rect(area.x + area.width - 350f, area.y - 2f, 350f, 24f),
                4f, 1f, 1f, 1f);
            if (UiButtonBar.Button(actions[0],
                OrderedWorkText.T("OrderedWork.Equipment.EquipNow", "Equip now"), entry != null))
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

            Rect list = new Rect(area.x, area.y + 28f, area.width, area.height - 28f);
            if (equipmentOverridesView)
            {
                DrawEquipmentOverrides(list, entry);
                return;
            }

            UiScrollPane.Draw(list, ref equipmentRightScroll, Mathf.Max(list.height, 300f), this,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, 28f, 4f);
                    foreach (EquipmentSetRole role in new[]
                    {
                        EquipmentSetRole.Mandatory,
                        EquipmentSetRole.Emergency,
                        EquipmentSetRole.Principal
                    })
                    {
                        DrawRoleHeader(rows, entry, role, sets);
                    }

                    EquipmentSet? jobSet = ActiveWorkTypeSet(sets);
                    if (jobSet != null)
                    {
                        Rect header = rows.Next(22f);
                        Widgets.Label(header, RoleLabel(EquipmentSetRole.WorkType));
                        DrawAssignedSetRow(rows, entry, EquipmentSetRole.WorkType, jobSet);
                    }
                });
        }

        private void DrawRoleHeader(UiRows rows, PawnWorkOrder? entry, EquipmentSetRole role,
            List<EquipmentSet> sets)
        {
            Rect header = rows.Next(22f);
            Widgets.Label(new Rect(header.x, header.y, Mathf.Max(0f, header.width - 24f), header.height),
                RoleLabel(role));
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
                    List<FloatMenuOption> options = unassigned
                        .Select(item => new FloatMenuOption(item.Name,
                            delegate
                            {
                                ToggleAssignment(entry, role, item.Id);
                                selectedEquipmentSetId = item.Id;
                            }))
                        .ToList();
                    if (options.Count > 0)
                    {
                        Find.WindowStack.Add(new FloatMenu(options));
                    }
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
            foreach (EquipmentSet set in assigned)
            {
                DrawAssignedSetRow(rows, entry, role, set);
            }
        }

        private void DrawAssignedSetRow(UiRows rows, PawnWorkOrder? entry, EquipmentSetRole role,
            EquipmentSet item)
        {
            Rect row = rows.Next();
            bool selected = string.Equals(selectedEquipmentSetId, item.Id, StringComparison.Ordinal);
            string tooltip = role == EquipmentSetRole.WorkType
                ? OrderedWorkText.T("OrderedWork.Equipment.WorkTypeHint", "Global WorkType set.")
                : OrderedWorkText.T("OrderedWork.Equipment.AssignedHint",
                    "Drag to reorder. Right-click to remove this assignment.");
            if (UiCard.Draw(row, item.Name, null, selected, null, tooltip))
            {
                selectedEquipmentSetId = item.Id;
            }

            if (role != EquipmentSetRole.WorkType
                && Event.current.type == EventType.MouseDown && Event.current.button == 1
                && row.Contains(Event.current.mousePosition))
            {
                ToggleAssignment(entry, role, item.Id);
                Event.current.Use();
                return;
            }

            if (role == EquipmentSetRole.WorkType)
            {
                return;
            }
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(row))
            {
                dragEquipmentSetId = item.Id;
                dragEquipmentRole = role;
            }
            if (dragEquipmentSetId != null && dragEquipmentRole == role
                && Event.current.type == EventType.MouseDrag
                && Mouse.IsOver(row)
                && !string.Equals(dragEquipmentSetId, item.Id, StringComparison.Ordinal))
            {
                MoveAssignedSet(entry, role, dragEquipmentSetId, item.Id);
                dragEquipmentSetId = item.Id;
                Event.current.Use();
            }
        }

        private EquipmentSet? ActiveWorkTypeSet(List<EquipmentSet> sets)
        {
            WorkTypeDef? active = ActiveWorkService.GetActiveWorkType(pawn);
            WorkConfigProfile? profile = WorkConfigStore.LoadCachedActive().Profile;
            if (active == null || profile == null
                || !profile.WorkTypes.TryGetValue(active.defName, out WorkTypeConfig? config)
                || config == null || string.IsNullOrWhiteSpace(config.EquipmentSetId))
            {
                return null;
            }
            return sets.FirstOrDefault(set =>
                string.Equals(set.Id, config.EquipmentSetId, StringComparison.Ordinal));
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
                    build.Plan, build.ActiveSets, catalog);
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
                Mathf.Max(list.height, entry.equipmentOverrides.Count * (overrideRowHeight + 4f) + 4f), this,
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

        private static void MoveAssignedSet(PawnWorkOrder? entry, EquipmentSetRole role, string? fromId, string toId)
        {
            if (entry == null)
            {
                return;
            }
            List<string>? list = GetAssignedIds(entry, role);
            if (list == null || string.IsNullOrWhiteSpace(fromId))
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
            list.Insert(to, moved);
            entry.NormalizePolicy();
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
                    return OrderedWorkText.T("OrderedWork.Equipment.Role.Principal", "Principal");
            }
        }
    }
}

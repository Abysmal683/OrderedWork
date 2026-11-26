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
        private EquipmentMetadataState equipmentMetadata = new EquipmentMetadataState();
        private EquipmentCatalogSnapshot? equipmentCatalogCache;
        private List<EquipmentSet>? equipmentSetsCache;
        private int equipmentSetsLoadedTick = -1;
        private int equipmentBadgeTick = -1;
        private int equipmentBadgeOrderVersion = -1;
        private Pawn? equipmentBadgePawn;
        private Dictionary<string, EquipmentSelectionSource>? equipmentBadgeCache;
        private bool equipmentOverridesView;
        private bool equipmentPawnPlanView = true;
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
            equipmentMetadata = new EquipmentMetadataState();
            equipmentCatalogCache = null;
            equipmentSetsCache = null;
            equipmentSetsLoadedTick = -1;
            equipmentOverridesView = false;
            equipmentPawnPlanView = true;
            equipmentPawnPlanCache = null;
            equipmentPawnPlanTick = -1;
            equipmentPawnPlanOrderVersion = -1;
            equipmentPawnPlanPawn = null;
            InvalidateEquipmentBadges();
        }

        private void DrawEquipmentTab(Rect content)
        {
            try
            {
                PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
                EquipmentCatalogSnapshot catalog = GetEquipmentCatalog();
                List<EquipmentSet> sets = GetEquipmentSets();
                EquipmentSet? selectedSet = selectedEquipmentSetId == null
                    ? null
                    : sets.FirstOrDefault(value => value.Id == selectedEquipmentSetId);

                UiRows root = new UiRows(content, 20f, 8f);
                Rect top = root.Next(Mathf.Max(280f, content.height - 300f));
                Rect[] cols = UiFlex.Columns(top, 8f, 1.25f, 1f);
                DrawCurrentGear(cols[0], entry, catalog, sets);
                DrawEquipmentSets(cols[1], entry, sets, catalog);
                DrawEquipmentMetadata(root.Remaining, selectedSet, entry, catalog, sets);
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
        private void DrawCurrentGear(Rect area, PawnWorkOrder? entry, EquipmentCatalogSnapshot catalog, List<EquipmentSet> sets)
        {
            float capacity = pawn.GetStatValue(StatDefOf.CarryingCapacity);
            float gearMass = MassUtility.GearAndInventoryMass(pawn);
            string weight = gearMass.ToString("0.#") + " / " + capacity.ToString("0.#") + " kg";
            string carrying = pawn.carryTracker?.CarriedThing?.LabelCap.ToString() ?? "—";

            Rect portrait = new Rect(
                area.x, area.y, EquipmentUiMetrics.PawnPortraitWidth, EquipmentUiMetrics.PawnPortraitHeight);
            GUI.DrawTexture(portrait,
                PortraitsCache.Get(pawn, new Vector2(128f, 192f), Rot4.South),
                ScaleMode.ScaleToFit, true);

            float textX = portrait.xMax + EquipmentUiMetrics.PawnPortraitGap;
            float textWidth = Mathf.Max(0f, area.width - portrait.width - EquipmentUiMetrics.PawnPortraitGap);
            Widgets.Label(new Rect(textX, area.y, textWidth, 22f),
                OrderedWorkText.T("OrderedWork.Equipment.CurrentGear", "Current gear"));
            Widgets.Label(new Rect(textX, area.y + 22f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Weight", "Weight") + ": " + weight);
            Widgets.Label(new Rect(textX, area.y + 42f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Carrying", "Carrying") + ": " + carrying);

            Dictionary<string, EquipmentSelectionSource> badges = BuildBadgeMap(entry, catalog, sets);
            float listTop = portrait.yMax + EquipmentUiMetrics.PawnGearHeaderGap;
            Rect list = new Rect(area.x, listTop, area.width,
                Mathf.Max(0f, area.height - portrait.height - EquipmentUiMetrics.PawnGearHeaderGap));
            UiScrollPane.Draw(list, ref equipmentLeftScroll, Mathf.Max(list.height, 260f), this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                Widgets.Label(rows.Next(22f), OrderedWorkText.T("OrderedWork.Equipment.Apparel", "Apparel"));
                foreach (Apparel apparel in pawn.apparel?.WornApparel ?? new List<Apparel>())
                {
                    if (apparel == null) continue;
                    Rect row = rows.Next();
                    UiCard.Draw(row, apparel.LabelCap, BadgeForDef(badges, apparel.def.defName), false, null, apparel.def.defName);
                }

                Widgets.Label(rows.Next(22f), OrderedWorkText.T("OrderedWork.Equipment.Primary", "Primary"));
                if (pawn.equipment?.Primary == null)
                {
                    Widgets.Label(rows.Next(), "—");
                }
                else
                {
                    Rect row = rows.Next();
                    UiCard.Draw(row, pawn.equipment.Primary.LabelCap, null, false, null, pawn.equipment.Primary.def.defName);
                }

                Widgets.Label(rows.Next(22f), OrderedWorkText.T("OrderedWork.Equipment.Inventory", "Inventory"));
                if (pawn.inventory?.innerContainer == null || pawn.inventory.innerContainer.Count == 0)
                {
                    Widgets.Label(rows.Next(), "—");
                }
                else
                {
                    foreach (Thing thing in pawn.inventory.innerContainer)
                    {
                        if (thing == null) continue;
                        Rect row = rows.Next();
                        UiCard.Draw(row, thing.LabelCap, "x" + thing.stackCount, false, null, thing.def.defName);
                    }
                }

            });
        }

        private static string BadgeForDef(IReadOnlyDictionary<string, EquipmentSelectionSource> badges, string defName)
        {
            if (!badges.TryGetValue(defName, out EquipmentSelectionSource source))
            {
                return "U";
            }
            return source switch
            {
                EquipmentSelectionSource.Forced => "F",
                EquipmentSelectionSource.Mandatory => "M",
                EquipmentSelectionSource.Emergency => "E",
                EquipmentSelectionSource.WorkType => "W",
                EquipmentSelectionSource.Principal => "P",
                _ => "U"
            };
        }
        private Dictionary<string, EquipmentSelectionSource> BuildBadgeMap(
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets)
        {
            Dictionary<string, EquipmentSelectionSource> result =
                new Dictionary<string, EquipmentSelectionSource>(StringComparer.Ordinal);
            if (entry == null)
            {
                return result;
            }

            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (equipmentBadgeCache != null && equipmentBadgePawn == pawn
                && equipmentBadgeOrderVersion == entry.orderVersion
                && tick - equipmentBadgeTick < 60)
            {
                return equipmentBadgeCache;
            }

            try
            {
                EquipmentPlan plan = EquipmentPlanBuilder.BuildPlan(pawn, entry, catalog, sets);
                foreach (EquipmentSelection selection in plan.Selections)
                {
                    if (!result.ContainsKey(selection.DefName))
                    {
                        result[selection.DefName] = selection.Source;
                    }
                }
                equipmentBadgePawn = pawn;
                equipmentBadgeOrderVersion = entry.orderVersion;
                equipmentBadgeTick = tick;
                equipmentBadgeCache = result;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equipment badge plan failed: " + exception, 817236);
            }
            return result;
        }

        private void InvalidateEquipmentBadges()
        {
            equipmentBadgePawn = null;
            equipmentBadgeOrderVersion = -1;
            equipmentBadgeTick = -1;
            equipmentBadgeCache = null;
        }
        private void DrawEquipmentSets(Rect area, PawnWorkOrder? entry, List<EquipmentSet> sets, EquipmentCatalogSnapshot catalog)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 22f), OrderedWorkText.T("OrderedWork.Equipment.Sets", "Sets"));
            Rect[] actions = UiFlex.Columns(new Rect(area.x + area.width - 350f, area.y - 2f, 350f, 24f), 4f, 1f, 1f, 1f);
            if (UiButtonBar.Button(actions[0], OrderedWorkText.T("OrderedWork.Equipment.EquipNow", "Equip now"), entry != null))
            {
                int result = EquipmentExecutionService.EquipNow(pawn, entry, catalog, sets);
                InvalidateEquipmentBadges();
                if (result > 0)
                {
                    Messages.Message(
                        string.Format(OrderedWorkText.T("OrderedWork.Equipment.EquipQueued", "Queued {0} equipment job(s)."), result),
                        MessageTypeDefOf.TaskCompletion,
                        false);
                }
                else if (result < 0)
                {
                    Messages.Message(
                        OrderedWorkText.T("OrderedWork.Equipment.EquipNothing", "No active equipment plan."),
                        MessageTypeDefOf.RejectInput,
                        false);
                }
            }
            if (UiButtonBar.Button(actions[1], OrderedWorkText.T("OrderedWork.Equipment.Overrides", "Overrides")))
            {
                equipmentOverridesView = !equipmentOverridesView;
            }
            if (UiButtonBar.Button(actions[2], OrderedWorkText.T("OrderedWork.Equipment.OpenEditor", "Open editor"), selectedEquipmentSetId != null))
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
            UiScrollPane.Draw(list, ref equipmentRightScroll, Mathf.Max(list.height, 300f), this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                foreach (EquipmentSetRole role in new[]
                {
                    EquipmentSetRole.Mandatory,
                    EquipmentSetRole.Emergency,
                    EquipmentSetRole.WorkType,
                    EquipmentSetRole.Principal
                })
                {
                    Widgets.Label(rows.Next(22f), RoleLabel(role));
                    List<EquipmentSet> roleSets = sets.Where(value => value.Role == role).ToList();
                    List<string>? assignedIds = GetAssignedIds(entry, role);
                    List<EquipmentSet> ordered = new List<EquipmentSet>();
                    if (assignedIds != null)
                    {
                        foreach (string assignedId in assignedIds)
                        {
                            EquipmentSet? assignedSet = roleSets.FirstOrDefault(value => value.Id == assignedId);
                            if (assignedSet != null)
                            {
                                ordered.Add(assignedSet);
                            }
                        }
                    }
                    ordered.AddRange(roleSets.Where(value => assignedIds == null || !assignedIds.Contains(value.Id)));
                    if (ordered.Count == 0)
                    {
                        Widgets.Label(rows.Next(), "—");
                        continue;
                    }
                    foreach (EquipmentSet item in ordered)
                    {
                        Rect row = rows.Next();
                        bool assigned = IsAssigned(entry, role, item.Id);
                        bool selected = string.Equals(selectedEquipmentSetId, item.Id, StringComparison.Ordinal);
                        string sub = assigned
                            ? OrderedWorkText.T("OrderedWork.Equipment.Assigned", "assigned")
                            : OrderedWorkText.T("OrderedWork.Equipment.Available", "available");
                        if (UiCard.Draw(row, item.Name, sub, selected, null,
                            role == EquipmentSetRole.WorkType
                                ? OrderedWorkText.T("OrderedWork.Equipment.WorkTypeHint", "Global WorkType set.")
                                : OrderedWorkText.T("OrderedWork.Equipment.AssignHint", "Right-click to assign or remove.")))
                        {
                            selectedEquipmentSetId = item.Id;
                        }
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
                        {
                            ToggleAssignment(entry, role, item.Id);
                            InvalidateEquipmentBadges();
                            Event.current.Use();
                        }
                        if (assigned && role != EquipmentSetRole.WorkType)
                        {
                            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(row))
                            {
                                dragEquipmentSetId = item.Id;
                                dragEquipmentRole = role;
                            }
                            if (dragEquipmentSetId != null && dragEquipmentRole == role
                                && Event.current.type == EventType.MouseDrag
                                && Mouse.IsOver(row) && !string.Equals(dragEquipmentSetId, item.Id, StringComparison.Ordinal))
                            {
                                MoveAssignedSet(entry, role, dragEquipmentSetId, item.Id);
                                InvalidateEquipmentBadges();
                                dragEquipmentSetId = item.Id;
                                Event.current.Use();
                            }
                        }
                    }
                }
            });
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

        private void DrawEquipmentMetadata(Rect area, EquipmentSet? selectedSet, PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog, List<EquipmentSet> sets)
        {
            UiRows rows = new UiRows(area, 20f, 6f);
            Rect header = rows.Next(24f);
            Rect[] tabs = UiFlex.Columns(header, 6f, 1f, 1f);
            if (UiButtonBar.Button(tabs[0],
                OrderedWorkText.T("OrderedWork.Equipment.PawnPlan", "Pawn plan"), true, null,
                equipmentPawnPlanView ? UiColors.CompareBlue : null))
            {
                equipmentPawnPlanView = true;
            }
            if (UiButtonBar.Button(tabs[1],
                OrderedWorkText.T("OrderedWork.Equipment.SetPreview", "Set preview"), selectedSet != null,
                selectedSet != null ? null : OrderedWorkText.T("OrderedWork.Equipment.SelectSet", "Select a set."),
                equipmentPawnPlanView ? null : UiColors.CompareBlue))
            {
                equipmentPawnPlanView = false;
            }

            EquipmentEffectivePlan? view;
            if (equipmentPawnPlanView)
            {
                view = GetPawnPlan(entry, catalog, sets);
                if (view == null)
                {
                    Widgets.Label(rows.Remaining,
                        OrderedWorkText.T("OrderedWork.Equipment.NoPlan", "No active equipment plan."));
                    return;
                }
            }
            else
            {
                if (selectedSet == null)
                {
                    Widgets.Label(rows.Remaining,
                        OrderedWorkText.T("OrderedWork.Equipment.SelectSet", "Select a set."));
                    return;
                }
                view = EquipmentEffectivePlan.Build(selectedSet, catalog);
            }

            EquipmentMetadataPanel.Draw(rows.Remaining, selectedSet, catalog, equipmentMetadata, pawn, view);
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
                InvalidateEquipmentBadges();
                OrderedWorkMod.DebugLog("Cleared all equipment overrides for " + pawn.LabelShort, OrderedWorkLogCategory.Equipment);
            }

            Rect list = new Rect(area.x, area.y + 30f, area.width, area.height - 30f);
            UiScrollPane.Draw(list, ref equipmentOverrideScroll, Mathf.Max(list.height, entry.equipmentOverrides.Count * 32f + 4f), this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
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
                        InvalidateEquipmentBadges();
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
                    return OrderedWorkText.T("OrderedWork.Equipment.Role.WorkType", "WorkType");
                default:
                    return OrderedWorkText.T("OrderedWork.Equipment.Role.Principal", "Principal");
            }
        }
    }
}

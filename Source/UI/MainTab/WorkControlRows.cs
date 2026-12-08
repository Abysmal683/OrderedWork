using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using OrderedWork.Data;
using OrderedWork.Services;
using RimWorld;
using UnityEngine;
using Verse;
using OrderedWork.UI.Layout;

namespace OrderedWork.UI
{
    /// <summary>
    /// Pawn-column and lane rendering. Interaction state is passed explicitly so the
    /// renderer never owns drop semantics.
    /// </summary>
    internal static class WorkControlRows
    {
        internal static Action<Pawn, WorkTypeDef, StringBuilder>? PawnSpecificOverrideHook { get; set; }

        internal sealed class LaneData
        {
            public readonly List<WorkTypeDef> types = new List<WorkTypeDef>();
            public readonly List<string> ids = new List<string>();
        }

        private sealed class LaneCache
        {
            public int Version;
            public int Tick;
            public LaneData? Data;
        }

        private static ConditionalWeakTable<Pawn, LaneCache> laneCache = new ConditionalWeakTable<Pawn, LaneCache>();
        private static Game? cachedGame;

        internal static LaneData BuildLane(Pawn pawn)
        {
            if (cachedGame != Current.Game)
            {
                laneCache = new ConditionalWeakTable<Pawn, LaneCache>();
                cachedGame = Current.Game;
            }

            OrderedWorkGameComponent component = OrderedWorkGameComponent.GetOrCreate();
            PawnWorkOrder? entry = component != null ? component.GetEntry(pawn) : null;
            int version = entry != null ? entry.orderVersion : -1;
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            LaneCache? cached;
            if (entry != null && laneCache.TryGetValue(pawn, out cached)
                && cached.Version == version && cached.Data != null
                && tick - cached.Tick < 60)
            {
                return cached.Data;
            }

            LaneData lane = new LaneData();
            foreach (string id in WorkOrderService.GetOrder(pawn))
            {
                WorkTypeDef? workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(id);
                if (workType != null)
                {
                    lane.types.Add(workType);
                    lane.ids.Add(id);
                }
            }
            if (entry != null)
            {
                laneCache.Remove(pawn);
                laneCache.Add(pawn, new LaneCache { Version = version, Tick = tick, Data = lane });
            }
            return lane;
        }

        internal static void DrawRowState(Rect rowRect, Pawn pawn)
        {
            if (Find.Selector != null && Find.Selector.IsSelected(pawn))
            {
                Widgets.DrawHighlightSelected(rowRect);
                Widgets.DrawBox(rowRect, 2);
            }
        }

        internal static void DrawPawnColumn(List<Pawn> colonists, Rect viewport,
            float leftWidth, float scrollY, WorkControlInteraction interaction)
        {
            GUI.BeginGroup(viewport);
            try
            {
                for (int i = 0; i < colonists.Count; i++)
                {
                    float y = i * WorkControlMetrics.RowHeight - scrollY;
                    if (y + WorkControlMetrics.RowHeight < 0f || y > viewport.height)
                    {
                        continue;
                    }

                    Pawn pawn = colonists[i];
                    Rect rowRect = new Rect(0f, y, leftWidth, WorkControlMetrics.RowHeight);

                    Color rowColor = (i % 2 == 0)
                        ? new Color(0.14f, 0.15f, 0.17f, 0.55f)
                        : new Color(0.16f, 0.17f, 0.19f, 0.55f);
                    Widgets.DrawBoxSolid(rowRect, rowColor);
                    DrawRowState(rowRect, pawn);

                    float portraitSize = Mathf.Min(32f, WorkControlMetrics.RowHeight - 6f);
                    Rect portraitRect = new Rect(3f, y + (WorkControlMetrics.RowHeight - portraitSize) / 2f, portraitSize, portraitSize);
                    RenderTexture portrait = PortraitsCache.Get(pawn, new Vector2(portraitSize, portraitSize), Rot4.South);
                    if (portrait != null)
                    {
                        GUI.DrawTexture(portraitRect, portrait);
                    }

                    float infoWidth = leftWidth >= 170f ? 46f : 0f;
                    float textX = portraitRect.xMax + 3f;
                    float textWidth = Mathf.Max(16f, leftWidth - textX - infoWidth - WorkControlMetrics.ColumnGutter - 2f);
                    string? title = pawn.story != null ? pawn.story.Title : null;

                    TextAnchor previous = Text.Anchor;
                    Text.Anchor = TextAnchor.MiddleLeft;
                    bool previousWrap = Text.WordWrap;
                    Text.WordWrap = false;

                    if (!string.IsNullOrEmpty(title))
                    {
                        Widgets.LabelEllipses(new Rect(textX, y, textWidth, WorkControlMetrics.RowHeight / 2f), PawnLabel(pawn));

                        GameFont previousFont = Text.Font;
                        Color previousColor = GUI.color;
                        Text.Font = GameFont.Tiny;
                        GUI.color = new Color(0.75f, 0.75f, 0.75f);
                        Widgets.LabelEllipses(new Rect(textX, y + WorkControlMetrics.RowHeight / 2f, textWidth, WorkControlMetrics.RowHeight / 2f), title);
                        GUI.color = previousColor;
                        Text.Font = previousFont;
                    }
                    else
                    {
                        Widgets.LabelEllipses(new Rect(textX, y, textWidth, WorkControlMetrics.RowHeight), PawnLabel(pawn));
                    }
                    Text.WordWrap = previousWrap;
                    Text.Anchor = previous;

                    if (infoWidth > 0f)
                    {
                        GameFont previousInfoFont = Text.Font;
                        Color previousInfoColor = GUI.color;
                        TextAnchor previousInfoAnchor = Text.Anchor;
                        Text.Font = GameFont.Tiny;
                        Text.Anchor = TextAnchor.MiddleRight;
                        GUI.color = new Color(0.72f, 0.72f, 0.72f);
                        Rect infoRect = new Rect(leftWidth - infoWidth - WorkControlMetrics.ColumnGutter - 2f, y, infoWidth, WorkControlMetrics.RowHeight);
                        Widgets.Label(new Rect(infoRect.x, y, infoRect.width, WorkControlMetrics.RowHeight / 2f),
                            pawn.ageTracker != null ? pawn.ageTracker.AgeBiologicalYears + OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.YearsShort", "y") : "");
                        Widgets.Label(new Rect(infoRect.x, y + WorkControlMetrics.RowHeight / 2f, infoRect.width, WorkControlMetrics.RowHeight / 2f), HealthShort(pawn));
                        GUI.color = previousInfoColor;
                        Text.Anchor = previousInfoAnchor;
                        Text.Font = previousInfoFont;
                    }

                    if (!interaction.IsAnyDragging && Mouse.IsOver(rowRect))
                    {
                        TooltipHandler.TipRegion(rowRect, PawnTooltip(pawn));
                    }

                    Rect nameRect = new Rect(0f, y, leftWidth, WorkControlMetrics.RowHeight);
                    if (Event.current.type == EventType.MouseDown
                        && Event.current.button == 1
                        && nameRect.Contains(Event.current.mousePosition))
                    {
                        OpenWorkCopyPasteMenu(pawn);
                        Event.current.Use();
                    }
                    else if (Event.current.type == EventType.MouseDown
                        && Event.current.button == 0
                        && nameRect.Contains(Event.current.mousePosition))
                    {
                        bool shift = UiKeyBindings.SelectMultiple;
                        if (Event.current.clickCount == 2)
                        {
                            Find.Selector.ClearSelection();
                            Find.Selector.Select(pawn, true, false);
                            if (pawn.Spawned && pawn.Map != null)
                            {
                                CameraJumper.TryJump(pawn.Position, pawn.Map);
                            }
                            Find.MainTabsRoot.EscapeCurrentTab(true);
                        }
                        else if (shift)
                        {
                            if (Find.Selector.IsSelected(pawn))
                            {
                                Find.Selector.Deselect(pawn);
                            }
                            else
                            {
                                Find.Selector.Select(pawn, true, false);
                            }
                        }
                        else if (Find.Selector.IsSelected(pawn))
                        {
                            Find.Selector.Deselect(pawn);
                        }
                        else
                        {
                            Find.Selector.ClearSelection();
                            Find.Selector.Select(pawn, true, false);
                        }
                        Event.current.Use();
                    }
                }
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        private static void OpenWorkCopyPasteMenu(Pawn pawn)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.CopyWorkTypes", "Copy WorkTypes"),
                    delegate { CopyForMenu(pawn, true, false); }),
                new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.CopyGivers", "Copy givers"),
                    delegate { CopyForMenu(pawn, false, true); }),
                new FloatMenuOption(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.CopyBoth", "Copy WorkTypes + givers"),
                    delegate { CopyForMenu(pawn, true, true); })
            };
            List<Pawn> targets = PasteTargets(pawn);
            string destination = targets.Count == 1
                ? targets[0].LabelShort
                : string.Format(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.PastePawnCount",
                    "{0} pawns"), targets.Count);
            if (WorkClipboard.HasWorkTypes)
            {
                options.Add(new FloatMenuOption(
                    string.Format(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.PasteClipboard",
                        "Paste clipboard from {0} to {1}"), WorkClipboard.SourceLabel, destination),
                    delegate { PasteForMenu(pawn, targets, true, false); }));
            }
            if (WorkClipboard.HasGivers)
            {
                options.Add(new FloatMenuOption(
                    string.Format(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.PasteGivers",
                        "Paste givers from {0} to {1}"), WorkClipboard.SourceLabel, destination),
                    delegate { PasteForMenu(pawn, targets, false, true); }));
            }
            if (WorkClipboard.HasWorkTypes && WorkClipboard.HasGivers)
            {
                options.Add(new FloatMenuOption(
                    string.Format(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.PasteBoth",
                        "Paste WorkTypes + givers from {0} to {1}"),
                        WorkClipboard.SourceLabel, destination),
                    delegate { PasteForMenu(pawn, targets, true, true); }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static List<Pawn> PasteTargets(Pawn clicked)
        {
            List<Pawn> selected = WorkControlInteraction.GetSelectedColonists();
            if (selected.Count >= 2 && selected.Contains(clicked))
            {
                return selected.Distinct().ToList();
            }
            return new List<Pawn> { clicked };
        }

        private static void CopyForMenu(Pawn source, bool workTypes, bool givers)
        {
            if (workTypes && givers)
            {
                WorkClipboard.CopyBoth(source);
            }
            else if (givers)
            {
                WorkClipboard.CopyGivers(source);
            }
            else
            {
                WorkClipboard.CopyWorkTypes(source);
            }
            Messages.Message(string.Format(
                OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.WorkCopied", "Work clipboard copied from {0}."),
                source.LabelShort), MessageTypeDefOf.TaskCompletion, false);
        }

        private static void PasteForMenu(Pawn clicked, List<Pawn> targets,
            bool workTypes, bool givers)
        {
            int applied = 0;
            Pawn? lastApplied = null;
            foreach (Pawn target in targets)
            {
                bool changed = false;
                if (workTypes)
                {
                    List<string>? paste = WorkClipboard.BuildPasteWorkTypes(target);
                    if (paste != null && paste.Count > 0)
                    {
                        WorkOrderService.SaveAndApply(target, paste);
                        changed = true;
                    }
                }
                if (givers)
                {
                    int count = WorkClipboard.PasteGivers(target,
                        WorkOrderService.GetOrder(target));
                    changed |= count > 0;
                }
                if (changed)
                {
                    applied++;
                    lastApplied = target;
                }
            }
            if (applied == 0)
            {
                Messages.Message(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.PasteCompatibleNone",
                    "No compatible WorkTypes to paste."), MessageTypeDefOf.RejectInput, false);
                return;
            }
            string destination = applied == 1 && lastApplied != null
                ? lastApplied.LabelShort
                : string.Format(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.PastePawnCount",
                    "{0} pawns"), applied);
            Messages.Message(string.Format(
                OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.WorkPasted",
                    "Pasted work clipboard from {0} to {1}."),
                WorkClipboard.SourceLabel, destination),
                MessageTypeDefOf.TaskCompletion, false);
        }

        internal static void DrawRowLane(Pawn pawn, float rowY, List<WorkTypeDef> available,
            WorkControlInteraction interaction)
        {
            LaneData lane = BuildLane(pawn);
            float cardY = rowY + (WorkControlMetrics.RowHeight - WorkControlMetrics.CardHeight) / 2f;
            int removeIndex = -1;
            int ghostIndex = -1;
            int draggedIndex = -1;
            bool hideDragged = false;

            if (interaction.DraggingPalette && interaction.PaletteHoverPawn == pawn && interaction.PaletteWorkType != null)
            {
                draggedIndex = lane.ids.IndexOf(interaction.PaletteWorkType.defName);
                ghostIndex = interaction.PaletteDropIndex;
                if (draggedIndex >= 0 && ghostIndex > draggedIndex)
                {
                    ghostIndex--;
                }
                hideDragged = draggedIndex >= 0;
            }
            else if (interaction.Dragging && interaction.DragPawn == pawn
                && interaction.DragSourceIndex >= 0 && interaction.DragTargetIndex >= 0)
            {
                draggedIndex = interaction.DragSourceIndex;
                ghostIndex = interaction.DragTargetIndex;
                if (ghostIndex > draggedIndex)
                {
                    ghostIndex--;
                }
                hideDragged = true;
            }

            int visual = 0;
            for (int i = 0; i < lane.types.Count; i++)
            {
                if (hideDragged && i == draggedIndex)
                {
                    continue;
                }

                if (ghostIndex >= 0 && visual == ghostIndex)
                {
                    WorkTypePaletteView.DrawGhostSlot(new Rect(WorkControlMetrics.CardGap + visual * (WorkControlMetrics.CardWidth + WorkControlMetrics.CardGap), cardY, WorkControlMetrics.CardWidth, WorkControlMetrics.CardHeight));
                    visual++;
                }

                Rect cardRect = new Rect(WorkControlMetrics.CardGap + visual * (WorkControlMetrics.CardWidth + WorkControlMetrics.CardGap), cardY, WorkControlMetrics.CardWidth, WorkControlMetrics.CardHeight);
                DrawCard(pawn, cardRect, lane.types[i], lane.ids, i, ref removeIndex, interaction);
                visual++;
            }

            if (ghostIndex >= 0 && visual == ghostIndex)
            {
                WorkTypePaletteView.DrawGhostSlot(new Rect(WorkControlMetrics.CardGap + visual * (WorkControlMetrics.CardWidth + WorkControlMetrics.CardGap), cardY, WorkControlMetrics.CardWidth, WorkControlMetrics.CardHeight));
                visual++;
            }

            Rect addRect = new Rect(WorkControlMetrics.CardGap + visual * (WorkControlMetrics.CardWidth + WorkControlMetrics.CardGap), cardY, WorkControlMetrics.CardWidth, WorkControlMetrics.CardHeight);
            if (Widgets.ButtonText(addRect, "+"))
            {
                WorkControlInteraction.OpenAddMenu(pawn, lane.ids, available);
            }

            if (removeIndex >= 0 && removeIndex < lane.ids.Count)
            {
                List<string> reduced = new List<string>(lane.ids);
                reduced.RemoveAt(removeIndex);
                WorkOrderService.SaveAndApply(pawn, reduced);
            }
        }

        private static void DrawCard(Pawn pawn, Rect cardRect, WorkTypeDef workType, List<string> laneIds,
            int index, ref int removeIndex, WorkControlInteraction interaction)
        {
            Color typeColor = WorkTypeColorRegistry.GetColor(workType);
            Widgets.DrawBoxSolid(cardRect, new Color(typeColor.r, typeColor.g, typeColor.b, 0.28f));
            Widgets.DrawBoxSolid(
                new Rect(cardRect.x, cardRect.y, 2f, cardRect.height),
                new Color(typeColor.r, typeColor.g, typeColor.b, 0.95f));

            if (!interaction.IsAnyDragging && Mouse.IsOver(cardRect))
            {
                Widgets.DrawHighlight(cardRect);
            }
            if (ActiveWorkService.IsActive(pawn, workType))
            {
                Widgets.DrawBox(cardRect, 1);
                Widgets.DrawBoxSolid(new Rect(cardRect.x + 4f, cardRect.y + 4f, 4f, 4f),
                    new Color(0.55f, 0.88f, 0.42f, 1f));
            }

            Rect removeRect = new Rect(cardRect.xMax - 20f, cardRect.y + (cardRect.height - 18f) / 2f, 18f, 18f);
            Rect bodyRect = new Rect(cardRect.x, cardRect.y, cardRect.width - 20f, cardRect.height);

            Passion passion;
            SkillRecord? bestSkill = WorkTypePaletteView.SafeBestSkill(pawn, workType, out passion);
            int level = bestSkill != null ? bestSkill.Level : -1;

            float x = cardRect.x + 4f;
            if (level >= 0)
            {
                WorkTypePaletteView.PassionVisual visual = WorkTypePaletteView.ResolvePassionVisual(passion);
                if (visual.Texture != null)
                {
                    WorkTypePaletteView.DrawPassionIcon(
                        new Rect(x, cardRect.y + (cardRect.height - WorkTypePaletteView.PassionIconSize) / 2f, WorkTypePaletteView.PassionIconSize, WorkTypePaletteView.PassionIconSize),
                        visual);
                    x += WorkTypePaletteView.PassionIconSize + 2f;
                }

                GameFont previousFont = Text.Font;
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(x, cardRect.y + (cardRect.height - 16f) / 2f, 22f, 16f), level.ToString());
                Text.Font = previousFont;
                x += 22f;
            }

            bool previousWrap = Text.WordWrap;
            Text.WordWrap = false;
            Widgets.LabelEllipses(
                new Rect(x, cardRect.y + (cardRect.height - 20f) / 2f, Mathf.Max(10f, removeRect.x - x - 4f), 20f),
                WorkTypePaletteView.DisplayName(workType));
            Text.WordWrap = previousWrap;

            if (!interaction.IsAnyDragging && Mouse.IsOver(cardRect))
            {
                TooltipHandler.TipRegion(cardRect, LaneTooltip(pawn, workType));
            }

            if (Widgets.ButtonText(removeRect, "×"))
            {
                removeIndex = index;
            }

            bool overRemove = removeRect.Contains(Event.current.mousePosition);
            if (!overRemove
                && Event.current.type == EventType.MouseDown
                && Event.current.button == 0
                && bodyRect.Contains(Event.current.mousePosition))
            {
                interaction.BeginCardDrag(pawn, index, laneIds.Count);
                Event.current.Use();
            }

            if (Widgets.ButtonInvisible(bodyRect))
            {
                // Click only; reordering is driven by drag events.
            }
        }

        internal static void DrawHeldCard(WorkControlInteraction interaction)
        {
            Vector2 mouse = Event.current.mousePosition;
            if (interaction.DraggingPalette && interaction.PaletteWorkType != null)
            {
                bool incapable = interaction.PaletteHoverPawn != null
                    && WorkOrderService.IsIncapable(interaction.PaletteHoverPawn, interaction.PaletteWorkType);
                WorkTypePaletteView.DrawDragCard(mouse, interaction.PaletteWorkType, interaction.PaletteHoverPawn, incapable);
                return;
            }

            if (interaction.Dragging && interaction.DragPawn != null && interaction.DragSourceIndex >= 0)
            {
                LaneData lane = BuildLane(interaction.DragPawn);
                if (interaction.DragSourceIndex < lane.types.Count)
                {
                    WorkTypePaletteView.DrawDragCard(mouse, lane.types[interaction.DragSourceIndex], interaction.DragPawn, false);
                }
            }
        }

        private static string LaneTooltip(Pawn pawn, WorkTypeDef workType)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(WorkTypePaletteView.DisplayName(workType));
            if (!string.IsNullOrEmpty(workType.description))
            {
                builder.AppendLine().AppendLine(workType.description);
            }

            List<WorkGiverDef> givers = DefDatabase<WorkGiverDef>.AllDefsListForReading
                .Where(g => g.workType == workType)
                .OrderByDescending(g => g.priorityInType)
                .ToList();
            builder.AppendLine();
            builder.AppendLine(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Palette.WorkGivers", "Work givers:"));
            if (givers.Count == 0)
            {
                builder.AppendLine(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Palette.NoneShort", "- none"));
            }
            else
            {
                foreach (WorkGiverDef giver in givers)
                {
                    builder.AppendLine("- " + giver.defName);
                }
            }

            Passion passion;
            SkillRecord? bestSkill = WorkTypePaletteView.SafeBestSkill(pawn, workType, out passion);
            builder.AppendLine();
            builder.AppendLine(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.Skill", "Skill: ") + (bestSkill != null ? bestSkill.def.label : "—"));
            builder.AppendLine(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.Passion", "Passion: ") + WorkTypePaletteView.PassionText(bestSkill != null ? passion : Passion.None));
            builder.AppendLine(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.Level", "Level: ") + (bestSkill != null ? bestSkill.Level.ToString() : "—"));

            int rank = WorkOrderService.GetOrder(pawn).IndexOf(workType.defName) + 1;
            builder.AppendLine(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.Priority", "Priority: ") + (rank > 0 ? rank.ToString() : OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.Off", "Off")));
            if (ActiveWorkService.IsActive(pawn, workType))
            {
                builder.AppendLine(OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.ActiveNow", "Active now"));
            }

            PawnSpecificOverrideHook?.Invoke(pawn, workType, builder);
            return builder.ToString();
        }

        private static string HealthShort(Pawn pawn)
        {
            if (pawn == null || pawn.health == null)
            {
                return "";
            }
            if (pawn.health.State == PawnHealthState.Dead)
            {
                return OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Status.Dead", "Dead");
            }
            if (pawn.health.State == PawnHealthState.Down)
            {
                return OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Status.Down", "Down");
            }
            float percent = pawn.health.summaryHealth != null
                ? pawn.health.summaryHealth.SummaryHealthPercent
                : 1f;
            return percent < 0.999f ? Mathf.RoundToInt(percent * 100f) + "%" : OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Status.Ok", "OK");
        }

        private static string PawnTooltip(Pawn pawn)
        {
            string text = pawn.Name != null ? pawn.Name.ToStringFull : pawn.LabelShort;
            if (pawn.ageTracker != null)
            {
                text += "\n" + OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.Age", "Age: ") + pawn.ageTracker.AgeBiologicalYears + OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Common.YearsShort", "y");
            }
            if (pawn.story != null && !string.IsNullOrEmpty(pawn.story.Title))
            {
                text += "\n" + OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.TitleLabel", "Title: ") + pawn.story.Title;
            }
            string health = HealthShort(pawn);
            if (!string.IsNullOrEmpty(health))
            {
                text += "\n" + OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.Health", "Health: ") + health;
            }
            text += "\n" + OrderedWork.Localization.OrderedWorkText.T("OrderedWork.WorkControl.WorkTypes", "Work types: ") + WorkOrderService.GetOrder(pawn).Count;
            return text;
        }

        private static string PawnLabel(Pawn pawn)
        {
            string label = pawn.NameFullColored;
            return string.IsNullOrEmpty(label) ? pawn.LabelShort : label;
        }
    }
}

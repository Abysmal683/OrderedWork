using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Advanced per-pawn panel. Sections share the pawn header and expose schedule,
    /// zone and equipment/override editing without replacing vanilla tabs.
    /// </summary>
    public partial class Dialog_WorkControlDetails : Window
    {
        private enum DetailTab
        {
            Work,
            Schedule,
            Zone,
            Overrides,
            Equipment
        }

        private Pawn pawn;
        private List<Pawn> detailPawns = new List<Pawn>();
        private int detailPawnIndex;
        private DetailTab detailTab;
        private Vector2 detailTabScroll;
        private bool windowDragBlocked;
        private WorkPanel? workPanel;

        public Dialog_WorkControlDetails(Pawn pawn)
        {
            this.pawn = pawn;
            detailPawns = BuildDetailPawnList(pawn);
            detailPawnIndex = Mathf.Max(0, detailPawns.IndexOf(pawn));
            doCloseX = true;
            doCloseButton = false;
            resizeable = true;
            draggable = false;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
            forcePause = false;
        }

        /// <summary>Opens this pawn's detail window directly on the Equipment tab.</summary>
        public static void OpenEquipment(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }
            Dialog_WorkControlDetails dialog = new Dialog_WorkControlDetails(pawn);
            dialog.detailTab = DetailTab.Equipment;
            Find.WindowStack.Add(dialog);
        }


        public override Vector2 InitialSize => new Vector2(1100f, 720f);

        private bool resizerConfigured;

        private void ConfigureResizer()
        {
            if (resizerConfigured)
            {
                return;
            }
            FieldInfo? field = typeof(Window).GetField("resizer", BindingFlags.Instance | BindingFlags.NonPublic);
            WindowResizer? resizer = field != null ? field.GetValue(this) as WindowResizer : null;
            if (resizer != null)
            {
                resizer.minWindowSize = new Vector2(500f, 700f);
                resizerConfigured = true;
            }
        }

        private Vector2 lastWindowSize;

        private void EnforceMinimumWindowSize()
        {
            ConfigureResizer();
            if (!resizerConfigured)
            {
                if (windowRect.width < 500f) windowRect.width = 500f;
                if (windowRect.height < 700f) windowRect.height = 700f;
            }
            if (lastWindowSize != windowRect.size)
            {
                Widgets.mouseOverScrollViewStack.Clear();
                lastWindowSize = windowRect.size;
            }
        }

        public override void PreOpen()
        {
            base.PreOpen();
            GUI.FocusControl(null);
            ConfigureResizer();
        }

        public override void DoWindowContents(Rect inRect)
        {
            HandleTimeHotkeys();
            HandleCameraHotkeys();
            EnforceMinimumWindowSize();
            windowDragBlocked = false;
            draggable = false;
            if (workPanel == null && pawn != null)
            {
                workPanel = new WorkPanel(pawn);
            }
            if (pawn == null || pawn.Destroyed)
            {
                Widgets.Label(inRect, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Main.PawnUnavailable", "Pawn unavailable."));
                return;
            }

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width - 160f, 30f), PawnLabel(pawn));
            DrawPawnNavigation(inRect);
            DrawPanelLock(inRect);
            if (workPanel == null && pawn != null)
            {
                workPanel = new WorkPanel(pawn);
            }
            Text.Font = GameFont.Small;

            Rect tabRow = new Rect(0f, 64f, inRect.width, 28f);
            List<DetailTab> tabs = new List<DetailTab>
            {
                DetailTab.Work,
                DetailTab.Schedule,
                DetailTab.Zone,
                DetailTab.Overrides
            };
            if (OrderedWorkMod.Settings == null || OrderedWorkMod.Settings.equipmentEnabled)
            {
                tabs.Add(DetailTab.Equipment);
            }
            if (!tabs.Contains(detailTab))
            {
                detailTab = DetailTab.Work;
            }
            string[] tabLabels = tabs.Select(tab => tab switch
            {
                DetailTab.Work => OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Tab.Work", "Work"),
                DetailTab.Schedule => OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Schedule.Title", "Schedule"),
                DetailTab.Zone => OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Zone.Title", "Zone"),
                DetailTab.Overrides => OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Tab.Overrides", "Overrides"),
                _ => OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Tab.Equipment", "Equipment")
            }).ToArray();
            int selectedTabIndex = Mathf.Max(0, tabs.IndexOf(detailTab));
            OrderedTabStrip.Draw(tabRow, tabLabels, selectedTabIndex,
                delegate(int index)
                {
                    detailTab = tabs[index];
                    detailTabScroll = Vector2.zero;
                });

            Rect content = new Rect(12f, tabRow.y + 8f, inRect.width - 24f, inRect.height - tabRow.y - 48f);

            switch (detailTab)
            {
                case DetailTab.Work:
                    workPanel?.Draw(content);
                    break;
                case DetailTab.Schedule:
                    DrawScrollableTab(content, DrawScheduleTab, 860f, 540f);
                    break;
                case DetailTab.Zone:
                    DrawScrollableTab(content, DrawZoneTab, 500f, 300f);
                    break;
                case DetailTab.Overrides:
                    DrawOverridesTab(content);
                    break;
                case DetailTab.Equipment:
                    DrawEquipmentTab(content);
                    break;
                default:
                    workPanel?.Draw(content);
                    break;
            }
            draggable = detailTab != DetailTab.Schedule && detailTab != DetailTab.Work
                && !windowDragBlocked && !assignedSetDrag.IsAny;
        }

        private static List<Pawn> BuildDetailPawnList(Pawn? current)
        {
            List<Pawn> result = new List<Pawn>();
            try
            {
                if (Find.ColonistBar != null)
                {
                    foreach (Pawn pawn in Find.ColonistBar.GetColonistsInOrder())
                    {
                        if (pawn != null && !pawn.Dead && pawn.IsFreeColonist && pawn.Spawned)
                        {
                            result.Add(pawn);
                        }
                    }
                }
            }
            catch (Exception)
            {
                result.Clear();
            }
            if (result.Count == 0 && Find.CurrentMap != null)
            {
                result.AddRange(Find.CurrentMap.mapPawns.FreeColonists.Where(p => p != null && !p.Dead));
            }
            if (current != null && !result.Contains(current))
            {
                result.Add(current);
            }
            return result;
        }

        private void DrawPanelLock(Rect inRect)
        {
            if (detailTab != DetailTab.Work && detailTab != DetailTab.Schedule)
            {
                return;
            }
            Rect lockRect = new Rect(inRect.xMax - 22f, 2f, 18f, 18f);
            Color gold = new Color(0.82f, 0.64f, 0.24f);
            Widgets.DrawBoxSolid(new Rect(lockRect.x + 3f, lockRect.y + 8f, 12f, 8f), gold);
            Widgets.DrawBoxSolid(new Rect(lockRect.x + 5f, lockRect.y + 3f, 2f, 7f), gold);
            Widgets.DrawBoxSolid(new Rect(lockRect.x + 11f, lockRect.y + 3f, 2f, 7f), gold);
            Widgets.DrawBoxSolid(new Rect(lockRect.x + 5f, lockRect.y + 3f, 8f, 2f), gold);
            Widgets.DrawBoxSolid(new Rect(lockRect.x + 8f, lockRect.y + 11f, 2f, 3f), new Color(0.16f, 0.14f, 0.10f));
            TooltipHandler.TipRegion(lockRect, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Main.PanelLocked", "Panel movement is locked in this tab."));
        }

        private void DrawPawnNavigation(Rect inRect)
        {
            Rect search = new Rect(inRect.xMax - 152f, 0f, 68f, 24f);
            Rect left = new Rect(inRect.xMax - 82f, 0f, 26f, 24f);
            Rect right = new Rect(inRect.xMax - 52f, 0f, 26f, 24f);
            if (Widgets.ButtonText(search, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Main.Find", "Find")))
            {
                Find.WindowStack.Add(new Dialog_PawnPicker(detailPawns, SetPawn));
            }
            if (Widgets.ButtonText(left, "<"))
            {
                StepPawn(-1);
            }
            if (Widgets.ButtonText(right, ">"))
            {
                StepPawn(1);
            }
            TooltipHandler.TipRegion(left, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Main.Previous", "Previous colonist"));
            TooltipHandler.TipRegion(right, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Main.Next", "Next colonist"));
            TooltipHandler.TipRegion(search, OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Main.SearchTip", "Search another colonist without closing details"));
        }

        private void StepPawn(int delta)
        {
            if (detailPawns == null || detailPawns.Count == 0)
            {
                return;
            }
            int next = (detailPawnIndex + delta + detailPawns.Count) % detailPawns.Count;
            SetPawn(detailPawns[next]);
        }

        private void SetPawn(Pawn selected)
        {
            if (selected == null || selected == pawn || selected.Dead)
            {
                return;
            }
            pawn = selected!;
            detailPawns = BuildDetailPawnList(pawn);
            detailPawnIndex = Mathf.Max(0, detailPawns.IndexOf(pawn));
            workPanel = null;
            ResetScheduleEditor();
            ResetFocusEditor();
            ResetEquipmentViewState();
            detailZoneMap = null;
            detailZoneArea = null;
            detailZoneInitialized = false;
            detailZoneMissing = false;
            detailTabScroll = Vector2.zero;
            Find.Selector.ClearSelection();
            Find.Selector.Select(pawn, true, false);
        }
        private static readonly FieldInfo? CameraRootPosField =
            typeof(CameraDriver).GetField("rootPos", BindingFlags.Instance | BindingFlags.NonPublic);

        private static void HandleCameraHotkeys()
        {
            if (Find.CameraDriver == null || !string.IsNullOrEmpty(GUI.GetNameOfFocusedControl())
                || CameraRootPosField == null)
            {
                return;
            }
            object? cameraPosition = CameraRootPosField.GetValue(Find.CameraDriver);
            if (cameraPosition is not Vector3 position)
            {
                return;
            }
            float speed = Find.CameraDriver.RootSize * 0.9f * Time.unscaledDeltaTime;
            bool moved = false;
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Up))
            { position += Vector3.forward * speed; moved = true; }
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Down))
            { position += Vector3.back * speed; moved = true; }
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Left))
            { position += Vector3.left * speed; moved = true; }
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Right))
            { position += Vector3.right * speed; moved = true; }
            if (moved)
            {
                Find.CameraDriver.SetRootPosAndSize(position, Find.CameraDriver.RootSize);
            }
        }
        private static void HandleTimeHotkeys()
        {
            Event current = Event.current;
            if (current == null || current.type != EventType.KeyDown
                || current.control || current.alt || current.shift
                || Find.TickManager == null)
            {
                return;
            }

            if (UiKeyBindings.IsEvent(current, KeyBindingDefOf.TimeSpeed_Normal))
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                PlayTimeSound(TimeSpeed.Normal);
                current.Use();
                return;
            }
            if (UiKeyBindings.IsEvent(current, KeyBindingDefOf.TimeSpeed_Fast))
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                PlayTimeSound(TimeSpeed.Fast);
                current.Use();
                return;
            }
            if (UiKeyBindings.IsEvent(current, KeyBindingDefOf.TimeSpeed_Superfast))
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
                PlayTimeSound(TimeSpeed.Superfast);
                current.Use();
                return;
            }
            if (UiKeyBindings.IsEvent(current, KeyBindingDefOf.TimeSpeed_Ultrafast))
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
                PlayTimeSound(TimeSpeed.Ultrafast);
                current.Use();
                return;
            }
            if (UiKeyBindings.IsEvent(current, KeyBindingDefOf.TogglePause))
            {
                Find.TickManager.TogglePaused();
                PlayTimeSound(Find.TickManager.Paused
                    ? TimeSpeed.Paused : TimeSpeed.Normal);
                current.Use();
            }
        }
        private static void PlayTimeSound(TimeSpeed speed)
        {
            try
            {
                MethodInfo? method = typeof(TimeControls).GetMethod("PlaySoundOf",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (method != null)
                {
                    method.Invoke(null, new object[] { speed });
                }
            }
            catch (Exception)
            {
            }
        }

        private void DrawScrollableTab(Rect content, System.Action<Rect> draw, float minWidth, float minHeight)
        {
            const float gap = 4f;
            float trackWidth = WorkGridScrollView.Thickness;
            float trackHeight = WorkGridScrollView.Thickness;
            Rect viewport = new Rect(content.x, content.y,
                Mathf.Max(0f, content.width - trackWidth - gap),
                Mathf.Max(0f, content.height - trackHeight - gap));
            Rect vTrack = new Rect(content.xMax - trackWidth, content.y, trackWidth,
                Mathf.Max(0f, content.height - trackHeight - gap));
            Rect hTrack = new Rect(content.x, content.yMax - trackHeight, viewport.width, trackHeight);
            Rect view = new Rect(0f, 0f,
                Mathf.Max(viewport.width, minWidth),
                Mathf.Max(viewport.height, minHeight));
            WorkGridScrollView.HandleVertical(vTrack, viewport, view, ref detailTabScroll, this);
            WorkGridScrollView.HandleHorizontal(hTrack, viewport, view, ref detailTabScroll, this);
            Widgets.BeginScrollView(viewport, ref detailTabScroll, view, false);
            draw(view);
            Widgets.EndScrollView();
            WorkGridScrollView.DrawVertical(vTrack, viewport, view, ref detailTabScroll);
            WorkGridScrollView.DrawHorizontal(hTrack, viewport, view, ref detailTabScroll);
        }


        private static string PawnLabel(Pawn pawn)
        {
            string label = pawn.NameFullColored;
            return string.IsNullOrEmpty(label) ? pawn.LabelShort : label;
        }
    }
}

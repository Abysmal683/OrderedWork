using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Data;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class Dialog_AnchorConfig : Window
    {
        private readonly Thing anchor;
        private readonly bool wasActivated;
        private readonly int originalRadius;
        private readonly bool originalAllowCleanupDrop;
        private readonly List<string> originalWorkTypes;
        private int draftRadius;
        private List<string> draftWorkTypes;
        private string search = "";
        private Vector2 scroll;
        private bool applied;
        private bool dragging;
        private bool dragValue;
        private string? lastDragDef;
        private bool warnedEmpty;

        public Dialog_AnchorConfig(Thing anchor, bool wasActivated)
        {
            this.anchor = anchor;
            this.wasActivated = wasActivated;
            DressingAnchorSettings? settings = DressingAnchorService.Get(anchor);
            originalRadius = settings?.radius ?? 0;
            originalAllowCleanupDrop = settings?.allowCleanupDrop ?? false;
            originalWorkTypes = settings?.workTypes != null
                ? new List<string>(settings.workTypes)
                : new List<string>();
            draftRadius = originalRadius;
            draftWorkTypes = new List<string>(originalWorkTypes);
            doCloseX = true;
            absorbInputAroundWindow = true;
            forcePause = false;
            closeOnAccept = true;
            closeOnCancel = true;
            optionalTitle = T("OrderedWork.Equipment.DressingAnchorConfigTitle",
                "Dressing anchor configuration");
        }

        public override Vector2 InitialSize => new Vector2(520f, 640f);

        public override void DoWindowContents(Rect inRect)
        {
            DressingAnchorSettings? settings = DressingAnchorService.Get(anchor);
            if (settings == null)
            {
                Close();
                return;
            }

            if (Event.current.type == EventType.MouseUp)
            {
                dragging = false;
                lastDragDef = null;
            }

            int defaultRadius = OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius;
            int shownRadius = draftRadius > 0 ? draftRadius : defaultRadius;
            Rect sliderRect = new Rect(inRect.x, inRect.y + 2f, inRect.width, 24f);
            int nextRadius = Mathf.RoundToInt(Widgets.HorizontalSlider(
                sliderRect,
                shownRadius,
                5f,
                80f,
                true,
                string.Format(
                    T("OrderedWork.Equipment.DressingAnchorRadiusSlider",
                        "Search radius: {0}"),
                    shownRadius)));
            if (nextRadius != shownRadius)
            {
                draftRadius = nextRadius;
            }
            // Live preview while the draft is open; PostClose restores on cancel.
            settings.radius = draftRadius;

            bool allowCleanupDrop = settings.allowCleanupDrop;
            Widgets.CheckboxLabeled(
                new Rect(inRect.x, sliderRect.yMax + 2f, inRect.width, 24f),
                T("OrderedWork.Equipment.DressingAnchorCleanupDrop",
                    "Allow cleanup drops at this anchor"),
                ref allowCleanupDrop);
            settings.allowCleanupDrop = allowCleanupDrop;

            Rect searchRect = new Rect(inRect.x, sliderRect.yMax + 30f,
                inRect.width, 26f);
            search = UiSearchField.Draw(searchRect, search,
                T("OrderedWork.Equipment.DressingAnchorWorkTypesSearch",
                    "Search WorkTypes."));
            Rect listRect = new Rect(inRect.x, searchRect.yMax + 6f,
                inRect.width,
                Mathf.Max(0f, inRect.height - searchRect.yMax - 74f));
            DrawWorkTypes(listRect, settings);

            Rect buttons = new Rect(inRect.x, inRect.yMax - 40f,
                inRect.width, 30f);
            float buttonWidth = (buttons.width - 6f) / 2f;
            if (Widgets.ButtonText(
                new Rect(buttons.x, buttons.y, buttonWidth, 30f),
                T("OrderedWork.Equipment.DressingAnchorAccept", "Accept")))
            {
                Apply(settings);
            }
            if (Widgets.ButtonText(
                new Rect(buttons.x + buttonWidth + 6f, buttons.y,
                    buttonWidth, 30f),
                T("OrderedWork.Equipment.DressingAnchorDefault", "Default")))
            {
                draftRadius = 0;
                draftWorkTypes.Clear();
                settings.radius = 0;
                settings.allowCleanupDrop = false;
                settings.workTypes = new List<string>();
                applied = true;
                Close();
            }
        }

        public override void PostClose()
        {
            if (applied)
            {
                return;
            }
            DressingAnchorSettings? settings = DressingAnchorService.Get(anchor);
            if (settings != null)
            {
                settings.radius = originalRadius;
                settings.allowCleanupDrop = originalAllowCleanupDrop;
                settings.workTypes = new List<string>(originalWorkTypes);
            }
            if (wasActivated && DressingAnchorService.IsAnchor(anchor))
            {
                DressingAnchorService.Toggle(anchor);
            }
        }

        private void DrawWorkTypes(Rect listRect, DressingAnchorSettings settings)
        {
            List<WorkTypeDef> all = DefDatabase<WorkTypeDef>.AllDefsListForReading
                .OrderBy(def => def.labelShort, StringComparer.OrdinalIgnoreCase)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .ToList();
            string term = (search ?? "").Trim();
            List<WorkTypeDef> matches = all
                .Where(def => Matches(def, term))
                .ToList();
            if (matches.Count == 0)
            {
                Widgets.Label(listRect, T("OrderedWork.Equipment.DressingAnchorWorkTypesNoMatches",
                    "No WorkTypes match."));
                return;
            }

            float contentHeight = matches.Count * 26f + 8f;
            UiScrollPane.Draw(listRect, ref scroll, contentHeight, this,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, 26f, 0f);
                    bool zebra = false;
                    foreach (WorkTypeDef def in matches)
                    {
                        Rect row = rows.Next();
                        bool selected = draftWorkTypes.Count == 0
                            || draftWorkTypes.Contains(def.defName);
                        if (zebra)
                        {
                            Widgets.DrawBoxSolid(row, UiColors.RowZebra);
                        }
                        zebra = !zebra;
                        Widgets.DrawBox(row, 1);
                        if (Mouse.IsOver(row))
                        {
                            Widgets.DrawHighlight(row);
                        }

                        bool next = selected;
                        if (Event.current.type == EventType.MouseDown
                            && Event.current.button == 0
                            && Mouse.IsOver(row))
                        {
                            dragging = true;
                            dragValue = !selected;
                            lastDragDef = def.defName;
                            SetDraftSelected(all, def.defName, dragValue);
                            Event.current.Use();
                        }
                        else if (dragging
                            && lastDragDef != def.defName
                            && Mouse.IsOver(row))
                        {
                            lastDragDef = def.defName;
                            SetDraftSelected(all, def.defName, dragValue);
                        }

                        Widgets.Checkbox(new Vector2(row.x + 4f, row.y + 4f),
                            ref next, 18f);
                        Widgets.Label(new Rect(row.x + 28f, row.y + 3f,
                            Mathf.Max(0f, row.width - 32f), 22f),
                            def.labelShort);
                    }
                }, true, 0f, false);
        }

        private void SetDraftSelected(List<WorkTypeDef> all, string defName,
            bool selected)
        {
            bool allSelected = draftWorkTypes.Count == 0;
            HashSet<string> selectedNames = allSelected
                ? new HashSet<string>(all.Select(def => def.defName),
                    StringComparer.Ordinal)
                : new HashSet<string>(draftWorkTypes, StringComparer.Ordinal);
            if (selected)
            {
                selectedNames.Add(defName);
            }
            else
            {
                selectedNames.Remove(defName);
            }
            if (selectedNames.Count == 0)
            {
                selectedNames.Add(defName);
                if (!warnedEmpty)
                {
                    warnedEmpty = true;
                    Messages.Message(
                        T("OrderedWork.Equipment.DressingAnchorAtLeastOne",
                            "At least one WorkType must remain selected."),
                        MessageTypeDefOf.RejectInput,
                        false);
                }
            }
            else
            {
                warnedEmpty = false;
            }
            draftWorkTypes = selectedNames.Count >= all.Count
                ? new List<string>()
                : all.Where(def => selectedNames.Contains(def.defName))
                    .Select(def => def.defName)
                    .ToList();
        }

        private void Apply(DressingAnchorSettings settings)
        {
            settings.radius = draftRadius;
            settings.workTypes = draftWorkTypes.Count
                >= DefDatabase<WorkTypeDef>.AllDefsListForReading.Count
                ? new List<string>()
                : new List<string>(draftWorkTypes);
            applied = true;
            Close();
        }

        private static bool Matches(WorkTypeDef def, string term)
        {
            if (string.IsNullOrEmpty(term))
            {
                return true;
            }
            string haystack = def.labelShort + " " + def.label + " " + def.defName;
            return haystack.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

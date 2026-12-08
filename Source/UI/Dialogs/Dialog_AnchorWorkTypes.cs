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
    internal sealed class Dialog_AnchorWorkTypes : Window
    {
        private readonly Thing anchor;
        private string search = "";
        private Vector2 scroll;

        public Dialog_AnchorWorkTypes(Thing anchor)
        {
            this.anchor = anchor;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnAccept = true;
            closeOnCancel = true;
            optionalTitle = T("OrderedWork.Equipment.DressingAnchorWorkTypesTitle",
                "Dressing anchor WorkTypes");
        }

        public override Vector2 InitialSize => new Vector2(420f, 540f);

        public override void DoWindowContents(Rect inRect)
        {
            DressingAnchorSettings? settings = DressingAnchorService.Get(anchor);
            if (settings == null)
            {
                Close();
                return;
            }

            const float gap = 6f;
            Rect searchRect = new Rect(inRect.x, inRect.y, inRect.width, 26f);
            search = UiSearchField.Draw(searchRect, search,
                T("OrderedWork.Equipment.DressingAnchorWorkTypesSearch",
                    "Search WorkTypes."));
            Rect list = new Rect(inRect.x, searchRect.yMax + gap, inRect.width,
                Mathf.Max(0f, inRect.height - searchRect.height - gap - 10f));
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
                Widgets.Label(list, T("OrderedWork.Equipment.DressingAnchorWorkTypesNoMatches",
                    "No WorkTypes match."));
                return;
            }

            bool allSelected = settings.workTypes == null
                || settings.workTypes.Count == 0;
            float contentHeight = matches.Count * 24f + 8f;
            UiScrollPane.Draw(list, ref scroll, contentHeight, this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 24f, 0f);
                bool zebra = false;
                foreach (WorkTypeDef def in matches)
                {
                    Rect row = rows.Next();
                    if (zebra)
                    {
                        Widgets.DrawBoxSolid(row, UiColors.RowZebra);
                    }
                    zebra = !zebra;
                    bool selected = allSelected
                        || (settings.workTypes != null
                            && settings.workTypes.Contains(def.defName));
                    bool next = selected;
                    Widgets.CheckboxLabeled(row, def.labelShort, ref next);
                    if (next != selected)
                    {
                        SetSelected(settings, all, def.defName, next);
                    }
                }
            }, true, 0f, false);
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

        private static void SetSelected(DressingAnchorSettings settings,
            List<WorkTypeDef> all, string defName, bool selected)
        {
            bool allSelected = settings.workTypes == null
                || settings.workTypes.Count == 0;
            HashSet<string> selectedNames = allSelected
                ? new HashSet<string>(all.Select(def => def.defName),
                    StringComparer.Ordinal)
                : new HashSet<string>(settings.workTypes ?? new List<string>(),
                    StringComparer.Ordinal);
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
            }
            settings.workTypes = selectedNames.Count >= all.Count
                ? new List<string>()
                : all.Where(def => selectedNames.Contains(def.defName))
                    .Select(def => def.defName)
                    .ToList();
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

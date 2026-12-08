using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class Dialog_AnchorSearch : Window
    {
        private readonly List<Thing> anchors;
        private readonly Action<Thing> onSelect;
        private string search = "";
        private Vector2 scroll;

        public Dialog_AnchorSearch(List<Thing> anchors, Action<Thing> onSelect)
        {
            this.anchors = anchors ?? new List<Thing>();
            this.onSelect = onSelect;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnAccept = true;
            closeOnCancel = true;
            optionalTitle = T("OrderedWork.Equipment.DressingAnchorSearchTitle",
                "Dressing anchors");
        }

        public override Vector2 InitialSize => new Vector2(480f, 520f);

        public override void DoWindowContents(Rect inRect)
        {
            const float gap = 6f;
            Rect searchRect = new Rect(inRect.x, inRect.y, inRect.width, 26f);
            search = UiSearchField.Draw(searchRect, search,
                T("OrderedWork.Equipment.DressingAnchorSearch", "Search anchors."));
            Rect list = new Rect(inRect.x, searchRect.yMax + gap, inRect.width,
                Mathf.Max(0f, inRect.height - searchRect.height - gap - 10f));
            string term = (search ?? "").Trim();
            List<Thing> matches = anchors
                .Where(anchor => Matches(anchor, term))
                .OrderBy(anchor => DressingAnchorService.AnchorGroupLabel(anchor),
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(anchor => anchor.LabelCap, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (matches.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.DressingAnchorNoMatches",
                    "No active anchors match."));
                return;
            }

            float contentHeight = matches.Count * 56f + 8f;
            UiScrollPane.Draw(list, ref scroll, contentHeight, this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 56f, 0f);
                bool zebra = false;
                foreach (Thing anchor in matches)
                {
                    Rect row = rows.Next();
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

                    string group = DressingAnchorService.AnchorGroupLabel(anchor);
                    Widgets.ThingIcon(new Rect(row.x + 4f, row.y + 8f, 40f, 40f),
                        anchor);
                    Widgets.Label(new Rect(row.x + 50f, row.y + 4f,
                        Mathf.Max(0f, row.width - 54f), 22f),
                        anchor.LabelCap + "  ·  " + group);
                    Widgets.Label(new Rect(row.x + 50f, row.y + 28f,
                        Mathf.Max(0f, row.width - 54f), 20f),
                        string.Format(
                            T("OrderedWork.Equipment.DressingAnchorSearchDetail",
                                "{0} cells  ·  {1}"),
                            DressingAnchorService.RadiusFor(anchor),
                            DressingAnchorService.WorkTypeSummary(anchor)));
                    TooltipHandler.TipRegion(row, BuildTooltip(anchor, group));
                    if (Widgets.ButtonInvisible(row))
                    {
                        onSelect?.Invoke(anchor);
                        Close();
                        return;
                    }
                }
            }, true, 0f, false);
        }

        private static string BuildTooltip(Thing anchor, string group)
        {
            return anchor.LabelCap
                + "\n" + string.Format(
                    T("OrderedWork.Equipment.DressingAnchorGroup", "Group: {0}"),
                    group)
                + "\n" + string.Format(
                    T("OrderedWork.Equipment.DressingAnchorRadius",
                        "Search radius: {0}"),
                    DressingAnchorService.RadiusFor(anchor))
                + "\n" + string.Format(
                    T("OrderedWork.Equipment.DressingAnchorWorkTypes",
                        "WorkTypes: {0}"),
                    DressingAnchorService.WorkTypeSummary(anchor));
        }

        private static bool Matches(Thing anchor, string term)
        {
            if (string.IsNullOrEmpty(term))
            {
                return true;
            }
            string haystack = anchor.LabelCap + " "
                + DressingAnchorService.AnchorGroupLabel(anchor) + " "
                + DressingAnchorService.WorkTypeSummary(anchor);
            return haystack.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

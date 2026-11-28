using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {        private void DrawPawnSummary(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 22f),
                T("OrderedWork.Equipment.CurrentSummary", "Current summary"));
            Rect list = new Rect(area.x, area.y + 28f, area.width, Mathf.Max(0f, area.height - 28f));
            List<EquipmentSummaryRow> summary = EquipmentSummaryBuilder.BuildActual(pawn);
            if (summary.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.NoSummary", "No passive benefits from current gear."));
                return;
            }

            float rowHeight = UiCard.RowHeight(true);
            int sections = summary.Select(row => row.Section).Distinct(StringComparer.Ordinal).Count();
            float contentHeight = sections * 20f + summary.Count * (rowHeight + 4f) + 6f;
            UiScrollPane.Draw(list, ref equipmentSummaryScroll,
                Mathf.Max(list.height, contentHeight), summaryScrollOwner, delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, rowHeight, 4f);
                    string section = "";
                    foreach (EquipmentSummaryRow row in summary)
                    {
                        if (!string.Equals(section, row.Section, StringComparison.Ordinal))
                        {
                            section = row.Section;
                            Widgets.Label(rows.Next(20f), SummarySectionLabel(section));
                        }
                        Rect rowRect = rows.Next();
                        Texture2D? icon = row.IconDefName != null
                            ? ApparelIconResolver.IconOf(row.IconDefName)
                            : null;
                        UiCard.Draw(rowRect, row.Label, row.SubLabel, false, icon, row.Tooltip,
                            null, null, false, row.TextColor);
                        if (row.Sources.Count > 0)
                        {
                            UiSourceIcons.Draw(new Rect(rowRect.xMax - 58f, rowRect.y,
                                54f, rowRect.height), row.Sources);
                        }
                    }
                });
        }


    }
}

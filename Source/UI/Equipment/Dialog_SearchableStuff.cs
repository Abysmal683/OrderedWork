using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Localization;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Searchable material picker. Used by the equipment detail preview when a def is stuffable.
    /// </summary>
    internal sealed class Dialog_SearchableStuff : Window
    {
        private readonly List<ThingDef> stuffs;
        private readonly Action<string?> onSelect;
        private string search = "";
        private Vector2 scroll;

        public Dialog_SearchableStuff(List<ThingDef> stuffs, Action<string?> onSelect)
        {
            this.stuffs = stuffs ?? new List<ThingDef>();
            this.onSelect = onSelect;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnAccept = true;
            closeOnCancel = true;
            optionalTitle = T("OrderedWork.Equipment.Metadata.ChooseMaterial", "Choose material");
        }

        public override Vector2 InitialSize => new Vector2(380f, 520f);

        public override void DoWindowContents(Rect inRect)
        {
            const float gap = 6f;
            Rect searchRect = new Rect(inRect.x, inRect.y, inRect.width, 26f);
            search = UiSearchField.Draw(searchRect, search,
                T("OrderedWork.Equipment.Metadata.MaterialSearch", "Search materials."));
            Rect list = new Rect(inRect.x, searchRect.yMax + gap, inRect.width,
                Mathf.Max(0f, inRect.height - searchRect.height - gap - 10f));
            string term = (search ?? "").Trim();
            List<ThingDef> matches = stuffs
                .Where(stuff => string.IsNullOrEmpty(term)
                    || stuff.LabelCap.ToString().IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || stuff.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(stuff => stuff.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .ThenBy(stuff => stuff.defName, StringComparer.Ordinal)
                .ToList();
            if (matches.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Metadata.NoMaterials", "No materials."));
                return;
            }

            float contentHeight = matches.Count * 24f + 8f;
            UiScrollPane.Draw(list, ref scroll, contentHeight, this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 24f, 0f);
                bool zebra = false;
                foreach (ThingDef stuff in matches)
                {
                    Rect row = rows.Next();
                    if (zebra)
                    {
                        Widgets.DrawBoxSolid(row, UiColors.RowZebra);
                    }
                    zebra = !zebra;
                    if (Mouse.IsOver(row))
                    {
                        Widgets.DrawHighlight(row);
                    }
                    Widgets.Label(new Rect(row.x + 4f, row.y + 2f, Mathf.Max(0f, row.width - 8f), row.height - 2f),
                        stuff.LabelCap.ToString());
                    TooltipHandler.TipRegion(row, string.IsNullOrWhiteSpace(stuff.description)
                        ? stuff.defName
                        : stuff.description);
                    if (Widgets.ButtonInvisible(row))
                    {
                        onSelect?.Invoke(stuff.defName);
                        Close();
                        return;
                    }
                }
            }, true, 0f, false);
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

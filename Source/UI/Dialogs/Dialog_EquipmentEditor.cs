using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// First functional Equipment editor slice: dynamic cells, tabs, rows and
    /// local alternatives. Metadata and the pawn Equipment tab follow later.
    /// </summary>
    public sealed class Dialog_EquipmentEditor : Window
    {
        private EquipmentSet? set;
        private EquipmentCatalogSnapshot catalog = new EquipmentCatalogSnapshot();
        private EquipmentViewLayout? layout;
        private int selectedTab;
        private int tabStart;
        private readonly HashSet<ApparelSlotKey> selectedCells = new HashSet<ApparelSlotKey>();
        private bool addedGlobal = true;
        private string addedSearch = "";
        private bool weaponPicker;
        private string weaponSearch = "";
        private ApparelSlotKey? dragCellKey;
        private ApparelSlotKey? globalClickCell;
        private bool globalDragStarted;
        private bool globalDoubleClick;
        private int dragCellTargetIndex = -1;
        private string? dragAddedDefName;
        private int dragAddedTargetIndex = -1;
        private readonly object bodyScrollOwner = new object();
        private readonly object gridScrollOwner = new object();
        private readonly object addedScrollOwner = new object();
        private readonly object availableScrollOwner = new object();
        private string search = "";
        private Vector2 bodyScroll;
        private Vector2 gridScroll;
        private Vector2 addedScroll;
        private Vector2 availableScroll;
        private bool dirty;
        private const float TabBaseY = 116f;
        private readonly EquipmentMetadataState metadataState = new EquipmentMetadataState();
        private string? previewDefName;
        private HashSet<ApparelSlotKey>? previewCells;

        public Dialog_EquipmentEditor(OrderedWorkMod host, string? initialSetId = null)
        {
            doCloseX = true;
            doCloseButton = false;
            resizeable = true;
            draggable = true;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
            LoadCatalog();
            LoadSet(initialSetId);
        }

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(1040f, Mathf.Max(760f, Screen.width - 80f)),
            Mathf.Clamp(Screen.height - 120f, 620f, 836f));

        public override bool OnCloseRequest()
        {
            if (!dirty)
            {
                return true;
            }
            PromptUnsaved(delegate { Close(); });
            return false;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 28f), T("OrderedWork.Equipment.Editor.Title", "Equipment editor"));
            Text.Font = GameFont.Small;

            if (set == null)
            {
                Widgets.Label(new Rect(0f, 38f, inRect.width, 24f), T("OrderedWork.Equipment.Editor.NoSet", "No equipment set."));
                return;
            }

            HashSet<ApparelSlotKey>? previousPreview = previewCells;
            previewDefName = null;
            previewCells = null;
            metadataState.HoverDefName = null;
            DrawHeader(inRect);
            DrawTabs(inRect, previousPreview);

            const float bodyTop = 124f;
            const float gap = 8f;
            float bodyHeight = Mathf.Max(0f, inRect.height - bodyTop);
            float rowHeight = Mathf.Clamp(bodyHeight * 0.54f, 240f, 420f);
            float metadataHeight = Mathf.Max(120f, bodyHeight - rowHeight - gap);
            float contentHeight = rowHeight + gap + metadataHeight;
            Action<Rect> drawBody = view =>
            {
                Rect row = new Rect(view.x, view.y, view.width, rowHeight);
                Rect[] columns = UiFlex.Columns(row, 8f, 4f, 3f, 3f);
                UiPanel.Draw(columns[1], UiColors.EmptyColumn, DrawAdded);
                UiPanel.Draw(columns[2], UiColors.EmptyColumn, DrawAvailable);
                Rect left = columns[0];
                float weaponHeight = Mathf.Clamp(left.height * 0.32f, 92f, 150f);
                Rect cellsArea = new Rect(left.x, left.y, left.width, Mathf.Max(80f, left.height - weaponHeight - gap));
                Rect weaponArea = new Rect(left.x, left.yMax - weaponHeight, left.width, weaponHeight);
                UiPanel.Draw(cellsArea, UiColors.EmptyColumn, DrawGrid);
                UiPanel.Draw(weaponArea, UiColors.EmptyColumn, DrawWeapon);
                Rect metadataArea = new Rect(view.x, row.yMax + gap, view.width, metadataHeight);
                UiPanel.Draw(metadataArea, UiColors.EmptyColumn, DrawMetadata);
            };
            Rect body = new Rect(0f, bodyTop, inRect.width, bodyHeight);
            if (bodyHeight > 1f && contentHeight > bodyHeight + 0.1f)
            {
                UiScrollPane.Draw(body, ref bodyScroll, contentHeight, bodyScrollOwner, drawBody,
                    handleWheel: true, contentWidth: 0f, ctrlWheel: true);
            }
            else
            {
                bodyScroll = Vector2.zero;
                drawBody(new Rect(0f, bodyTop, inRect.width, bodyHeight));
            }

        }

        private void DrawHeader(Rect inRect)
        {
            if (set == null)
            {
                return;
            }

            Rect row = new Rect(0f, 34f, inRect.width, 26f);
            Rect[] cells = UiFlex.Columns(row, 6f, 2.4f, 1f, 1f, 1f);
            if (UiButtonBar.Button(cells[0], set.Name ?? ""))
            {
                OpenLoad();
            }
            if (UiButtonBar.Button(cells[1], T("OrderedWork.Equipment.Editor.NewSet", "New set...")))
            {
                OpenNewSet();
            }
            if (UiButtonBar.Button(cells[2], T("OrderedWork.Equipment.Editor.Save", "Save")))
            {
                SaveSet();
            }
            if (UiButtonBar.Button(cells[3], T("OrderedWork.Equipment.Editor.SaveAs", "Save As...")))
            {
                OpenSaveAs();
            }
        }

        private void DrawTabs(Rect inRect, HashSet<ApparelSlotKey>? preview)
        {
            if (layout == null || layout.Tabs.Count == 0)
            {
                return;
            }

            string[] labels = layout.Tabs.Select(tab => TabLabel(tab.Id)).ToArray();
            bool[] highlights = layout.Tabs
                .Select(tab => preview != null && preview.Any(cell => string.Equals(TabFor(cell), tab.Id, StringComparison.Ordinal)))
                .ToArray();
            UiTabBar.DrawScrollable(new Rect(0f, TabBaseY, inRect.width, 30f), labels, selectedTab, delegate(int index)
            {
                selectedTab = index;
                selectedCells.Clear();
                weaponPicker = false;
                metadataState.SelectedDefName = null;
            }, ref tabStart, 7, highlights);
        }

        private void DrawGrid(Rect area)
        {
            if (layout == null || layout.Tabs.Count == 0)
            {
                return;
            }

            EquipmentViewTab tab = layout.Tabs[Mathf.Clamp(selectedTab, 0, layout.Tabs.Count - 1)];
            int maxCells = tab.Rows.Count == 0 ? 1 : tab.Rows.Max(row => row.Cells.Count);
            float cellSize = Mathf.Clamp((area.width - 116f) / Mathf.Max(1, maxCells) - 6f, 30f, 54f);
            float contentHeight = Mathf.Max(area.height, tab.Rows.Count * (cellSize + 12f) + 6f);
            float contentWidth = 110f + maxCells * (cellSize + 6f);
            UiScrollPane.Draw(area, ref gridScroll, contentHeight, gridScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(new Rect(0f, 4f, view.width, view.height - 4f), cellSize, 12f);
                int rowIndex = 0;
                foreach (EquipmentViewRow row in tab.Rows)
                {
                    Rect rowRect = rows.Next();
                    if ((rowIndex++ & 1) == 1)
                    {
                        Widgets.DrawBoxSolid(rowRect, UiColors.RowZebra);
                    }
                    Rect labelRect = new Rect(rowRect.x + 6f, rowRect.y + 14f, 96f, 24f);
                    Widgets.Label(labelRect, RowLabel(row.Id));
                    Rect cellsArea = new Rect(rowRect.x + 106f, rowRect.y, Mathf.Max(0f, rowRect.width - 110f), cellSize);
                    for (int i = 0; i < row.Cells.Count; i++)
                    {
                        ApparelSlotKey cell = row.Cells[i];
                        Rect cellRect = UiGrid.Cell(cellsArea, i, cellSize, 6f);
                        DrawCell(cellRect, cell);
                    }
                }
            }, true, contentWidth);
        }

        private void SelectTabForCell(ApparelSlotKey cell)
        {
            if (layout == null || !layout.TryGetCell(cell, out EquipmentViewCell? view) || view == null)
            {
                return;
            }

            for (int i = 0; i < layout.Tabs.Count; i++)
            {
                if (string.Equals(layout.Tabs[i].Id, view.TabId, StringComparison.Ordinal))
                {
                    selectedTab = i;
                    return;
                }
            }
        }

        private void DrawCell(Rect rect, ApparelSlotKey cell)
        {
            bool selected = selectedCells.Contains(cell);
            CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == cell);
            int count = rule?.Alternatives.Count ?? 0;
            CellAlternative? first = rule?.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
            int ruleOrder = rule == null || set == null ? 0 : set.Cells.IndexOf(rule) + 1;
            bool preview = previewCells != null && previewCells.Contains(cell);
            bool previewContains = preview && !string.IsNullOrWhiteSpace(previewDefName)
                && rule != null
                && rule.Alternatives.Any(value =>
                    string.Equals(value.DefName, previewDefName, StringComparison.Ordinal));
            bool previewIsFirst = preview && first != null
                && string.Equals(first.DefName, previewDefName, StringComparison.Ordinal);
            Color? outline = preview
                ? (previewIsFirst || (!previewContains && count == 0)
                    ? UiColors.AvailableHighlight
                    : UiColors.WarningText)
                : (selected ? UiColors.SelectionGreen : null);
            bool hovered = Mouse.IsOver(rect);
            Color fill = selected ? UiColors.PinnedGreen : (hovered ? UiColors.CellHover : UiColors.Card);
            string cellName = RowLabel(cell.BodyPartGroupDefName) + " · " + LayerLabel(cell.ApparelLayerDefName);
            string? tooltip = hovered ? BuildApparelTooltip(first?.DefName, cellName, count, ruleOrder) : null;

            Widgets.DrawBoxSolid(rect, fill);
            Widgets.DrawBox(rect, selected ? 2 : 1);
            if (outline.HasValue)
            {
                Color previous = GUI.color;
                GUI.color = outline.Value;
                Widgets.DrawBox(rect, 2);
                GUI.color = previous;
            }
            if (!string.IsNullOrEmpty(tooltip))
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }

            Texture2D? icon = first == null ? null : ApparelIconResolver.IconOf(first.DefName);
            if (icon != null)
            {
                float iconSize = Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                GUI.DrawTexture(new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                    rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize), icon,
                    ScaleMode.ScaleToFit, true);
            }
            else if (first == null && count == 0)
            {
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                Color old = GUI.color;
                GUI.color = UiColors.DisabledText;
                Rect partRect = new Rect(rect.x + 2f, rect.y + 3f, Mathf.Max(0f, rect.width - 4f), 14f);
                Rect layerRect = new Rect(rect.x + 2f, rect.y + 17f, Mathf.Max(0f, rect.width - 4f), 14f);
                Widgets.LabelEllipses(partRect, RowLabel(cell.BodyPartGroupDefName));
                Widgets.LabelEllipses(layerRect, LayerLabel(cell.ApparelLayerDefName));
                GUI.color = old;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }

            if (ruleOrder > 0)
            {
                Text.Font = GameFont.Tiny;
                Color old = GUI.color;
                GUI.color = UiColors.DisabledText;
                Widgets.Label(new Rect(rect.x + 3f, rect.y + 1f, 32f, 14f), "#" + ruleOrder);
                GUI.color = old;
                Text.Font = GameFont.Small;
            }
            if (count > 0)
            {
                Text.Font = GameFont.Tiny;
                Color old = GUI.color;
                GUI.color = UiColors.WarningText;
                Widgets.Label(new Rect(rect.xMax - 26f, rect.yMax - 16f, 23f, 14f), count.ToString());
                GUI.color = old;
                Text.Font = GameFont.Small;
            }

            if (preview && count == 0 && !string.IsNullOrWhiteSpace(previewDefName))
            {
                Texture2D? ghost = ApparelIconResolver.IconOf(previewDefName);
                if (ghost != null)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 0.5f);
                    GUI.DrawTexture(UiInset.All(rect, 14f), ghost, ScaleMode.ScaleToFit);
                    GUI.color = old;
                }
            }

            if (Widgets.ButtonInvisible(rect))
            {
                if (Event.current.shift || selectedCells.Contains(cell))
                {
                    if (!selectedCells.Remove(cell))
                    {
                        selectedCells.Add(cell);
                    }
                }
                else
                {
                    selectedCells.Clear();
                    selectedCells.Add(cell);
                }

                weaponPicker = false;
                metadataState.SelectedDefName = first?.DefName;
                addedGlobal = selectedCells.Count == 0;
                search = "";
            }
        }
        private string BuildApparelTooltip(string? defName, string? cellName, int count, int order, bool added = false)
        {
            if (string.IsNullOrWhiteSpace(defName))
            {
                return (cellName ?? "") + "\n"
                    + T("OrderedWork.Equipment.Editor.CellEmpty", "No apparel in this cell.") + "\n"
                    + T("OrderedWork.Equipment.Editor.EmptyActions", "Click to select; right-click or double-click to add from Available.");
            }

            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            StringBuilder text = new StringBuilder();
            text.AppendLine(def?.LabelCap.ToString() ?? defName);
            if (def != null && !string.IsNullOrWhiteSpace(def.description))
            {
                text.AppendLine();
                text.AppendLine(def.description);
            }

            if (catalog.Footprints.TryGetValue(defName, out ApparelFootprint? footprint))
            {
                text.AppendLine();
                text.Append(T("OrderedWork.Equipment.Editor.Footprint", "Covers: "));
                text.AppendLine(string.Join(", ", footprint.Cells.Select(value =>
                    RowLabel(value.BodyPartGroupDefName) + " · " + LayerLabel(value.ApparelLayerDefName))));
            }

            if (def != null && def.apparel != null)
            {
                Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
                text.AppendLine();
                text.AppendLine("S " + thing.GetStatValue(StatDefOf.ArmorRating_Sharp).ToStringPercent()
                    + " · B " + thing.GetStatValue(StatDefOf.ArmorRating_Blunt).ToStringPercent()
                    + " · H " + thing.GetStatValue(StatDefOf.ArmorRating_Heat).ToStringPercent());
                text.AppendLine(T("OrderedWork.Equipment.Editor.Insulation", "Cold ") + thing.GetStatValue(StatDefOf.Insulation_Cold).ToStringTemperature()
                    + " · " + T("OrderedWork.Equipment.Editor.Heat", "Heat ") + thing.GetStatValue(StatDefOf.Insulation_Heat).ToStringTemperature());
            }

            if (!string.IsNullOrWhiteSpace(cellName))
            {
                text.AppendLine();
                text.AppendLine(cellName);
            }
            if (order > 0)
            {
                text.AppendLine(T("OrderedWork.Equipment.Editor.CellOrder", "Order: ") + "#" + order);
            }
            if (count > 0)
            {
                text.AppendLine(T("OrderedWork.Equipment.Editor.LocalCount", "Alternatives: ") + count);
            }

            text.AppendLine();
            text.Append(added
                ? T("OrderedWork.Equipment.Editor.AddedActions", "Left-click pin; drag ≡ to reorder; right-click or double-click remove.")
                : T("OrderedWork.Equipment.Editor.AvailableActions", "Left-click pin; right-click or double-click add to every covered cell."));
            return text.ToString();
        }
        private void DrawAdded(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, Mathf.Max(0f, area.width - 164f), 20f),
                T("OrderedWork.Equipment.Editor.Added", "Added"));
            Rect toggle = new Rect(area.xMax - 78f, area.y, 78f, 20f);
            if (UiButtonBar.Button(toggle, addedGlobal
                    ? T("OrderedWork.Equipment.Editor.Global", "Global")
                    : T("OrderedWork.Equipment.Editor.Local", "Local")))
            {
                addedGlobal = !addedGlobal;
            }
            if (addedGlobal && set != null)
            {
                Rect groupButton = new Rect(area.xMax - 156f, area.y, 74f, 20f);
                if (UiButtonBar.Button(groupButton, T("OrderedWork.Equipment.Editor.Group", "Group")))
                {
                    if (EquipmentSetEditing.GroupByPrimary(set))
                    {
                        dirty = true;
                        addedSearch = "";
                    }
                }
            }

            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            addedSearch = UiSearchField.Draw(searchRect, addedSearch,
                T("OrderedWork.Equipment.Editor.SearchAdded", "Search added apparel."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, Mathf.Max(0f, area.height - 50f));
            if (addedGlobal)
            {
                DrawAddedGlobal(list);
            }
            else
            {
                DrawAddedLocal(list);
            }
        }

        private void DrawAddedGlobal(Rect list)
        {
            if (set == null || set.Cells.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            string term = (addedSearch ?? "").Trim();
            List<CellRule> rules = set.Cells
                .Where(rule => rule != null && rule.Alternatives.Count > 0)
                .Where(rule =>
                {
                    string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                    string primary = rule.Alternatives.OrderBy(value => value.Priority).First().DefName;
                    return string.IsNullOrEmpty(term)
                        || cellName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || primary.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || DefLabel(primary).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                })
                .ToList();
            if (rules.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            float globalRowHeight = UiCard.RowHeight(true);
            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, rules.Count * (globalRowHeight + 4f) + 4f), addedScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, globalRowHeight, 4f);
                    for (int i = 0; i < rules.Count; i++)
                    {
                        CellRule rule = rules[i];
                        CellAlternative primary = rule.Alternatives.OrderBy(value => value.Priority).First();
                        int order = set.Cells.IndexOf(rule) + 1;
                        string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                        string sub = "#" + order + " · " + rule.Alternatives.Count + " · " + cellName;
                        Rect row = rows.Next();
                        bool selected = selectedCells.Contains(rule.Cell);
                        bool hovered = Mouse.IsOver(row);
                        bool target = dragCellKey.HasValue && dragCellTargetIndex == set.Cells.IndexOf(rule)
                            && dragCellKey.Value != rule.Cell;
                        Color? outline = target || selected ? UiColors.SelectionGreen
                            : (hovered ? UiColors.AvailableHighlight : null);
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && row.Contains(Event.current.mousePosition))
                        {
                            ConfirmRemovePrimary(rule, primary);
                            Event.current.Use();
                            break;
                        }

                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
                        {
                            dragCellKey = rule.Cell;
                            globalClickCell = rule.Cell;
                            globalDragStarted = false;
                            globalDoubleClick = Event.current.clickCount >= 2;
                            dragCellTargetIndex = set.Cells.IndexOf(rule);
                        }
                        else if (dragCellKey.HasValue && Event.current.type == EventType.MouseDrag
                            && row.Contains(Event.current.mousePosition)
                            && dragCellKey.Value != rule.Cell)
                        {
                            globalDragStarted = true;
                            EquipmentSetEditing.MoveCell(set, dragCellKey.Value, set.Cells.IndexOf(rule));
                            dragCellTargetIndex = set.Cells.IndexOf(rule);
                            dirty = true;
                            Event.current.Use();
                        }
                        else if (Event.current.type == EventType.MouseUp)
                        {
                            if (globalClickCell.HasValue && !globalDragStarted)
                            {
                                if (Event.current.shift)
                                {
                                    if (!selectedCells.Add(globalClickCell.Value))
                                    {
                                        selectedCells.Remove(globalClickCell.Value);
                                    }
                                }
                                else
                                {
                                    selectedCells.Clear();
                                    selectedCells.Add(globalClickCell.Value);
                                    SelectTabForCell(globalClickCell.Value);
                                }
                                metadataState.SelectedDefName = primary.DefName;
                                if (globalDoubleClick)
                                {
                                    addedGlobal = false;
                                }
                            }
                            dragCellKey = null;
                            globalClickCell = null;
                            globalDragStarted = false;
                            globalDoubleClick = false;
                            dragCellTargetIndex = -1;
                        }

                        UiCard.Draw(row, DefLabel(primary.DefName), sub, selected,
                            ApparelIconResolver.IconOf(primary.DefName),
                            Mouse.IsOver(row) ? BuildApparelTooltip(primary.DefName, cellName, rule.Alternatives.Count, order, true) : null,
                            outline, selected ? UiColors.PinnedGreen : (hovered ? UiColors.CellHover : null));

                        if (dragCellKey.HasValue && dragCellTargetIndex == set.Cells.IndexOf(rule))
                        {
                            Color old = GUI.color;
                            GUI.color = UiColors.DisabledText;
                            Widgets.Label(new Rect(row.xMax - 18f, row.y + 4f, 14f, 20f), "≡");
                            GUI.color = old;
                        }
                    }
                }, true, Mathf.Max(list.width, 240f));
        }

        private void ConfirmRemovePrimary(CellRule rule, CellAlternative primary)
        {
            if (set == null || rule == null || primary == null)
            {
                return;
            }

            string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                T("OrderedWork.Equipment.Editor.RemoveItemConfirm", "Remove this cell and the matching apparel from other cells?") + "\n"
                    + cellName,
                delegate
                {
                    int removed = EquipmentSetEditing.RemoveTargetAndSharedItems(set, rule.Cell);
                    selectedCells.RemoveWhere(cell => !set.Cells.Any(value => value.Cell == cell));
                    if (selectedCells.Count == 0)
                    {
                        addedGlobal = true;
                    }
                    dirty = true;
                    if (removed > 0)
                    {
                        OrderedWorkMod.DebugLog("Removed " + removed + " equipment cell(s) for target "
                            + primary.DefName + ".", OrderedWorkLogCategory.Equipment);
                    }
                },
                true,
                T("OrderedWork.Equipment.Editor.RemoveItemTitle", "Remove sharing cells")));
        }
        private void DrawAddedLocalWeapon(Rect list)
        {
            if (set == null)
            {
                return;
            }

            string term = (addedSearch ?? "").Trim();
            List<string> alternatives = (set.PrimaryEquipmentAlternatives ?? new List<string>())
                .Where(value => string.IsNullOrEmpty(term)
                    || value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || DefLabel(value).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
            if (alternatives.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.WeaponNoAlternatives", "No weapon alternatives."));
                return;
            }

            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, alternatives.Count * 32f + 4f), addedScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, 28f, 4f);
                    for (int i = 0; i < alternatives.Count; i++)
                    {
                        string defName = alternatives[i];
                        Rect row = rows.Next();
                        if ((Event.current.type == EventType.MouseDown && Event.current.button == 1
                                || Event.current.type == EventType.MouseDown && Event.current.button == 0
                                && Event.current.clickCount >= 2)
                            && row.Contains(Event.current.mousePosition))
                        {
                            if (set.PrimaryEquipmentAlternatives != null)
                            {
                                set.PrimaryEquipmentAlternatives.RemoveAll(value =>
                                    string.Equals(value, defName, StringComparison.Ordinal));
                                set.PrimaryEquipmentDefName = set.PrimaryEquipmentAlternatives.FirstOrDefault();
                            }
                            dirty = true;
                            metadataState.SelectedDefName = null;
                            Event.current.Use();
                            break;
                        }
                        if (UiCard.Draw(row, DefLabel(defName), null, false,
                            ApparelIconResolver.IconOf(defName),
                            Mouse.IsOver(row) ? BuildWeaponTooltip(defName) : null,
                            ItemOutline(defName), ItemFill(defName)))
                        {
                            metadataState.SelectedDefName = defName;
                        }
                    }
                }, true, Mathf.Max(list.width, 240f));
        }
        private void DrawAddedLocal(Rect list)
        {
            if (weaponPicker)
            {
                DrawAddedLocalWeapon(list);
                return;
            }
            if (selectedCells.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.SelectCell", "Select a cell."));
                return;
            }

            List<CellRule> rules = SelectedRules();
            if (rules.Count > 1)
            {
                DrawAddedLocalGrouped(list, rules);
                return;
            }
            string term = (addedSearch ?? "").Trim();
            List<CellAlternative> alternatives = rules
                .SelectMany(rule => rule.Alternatives)
                .GroupBy(value => value.DefName, StringComparer.Ordinal)
                .Select(group => group.OrderBy(value => value.Priority).First())
                .Where(value => string.IsNullOrEmpty(term)
                    || value.DefName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || DefLabel(value.DefName).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(value => value.Priority)
                .ThenBy(value => value.DefName, StringComparer.Ordinal)
                .ToList();
            if (alternatives.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives for this cell."));
                return;
            }

            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, alternatives.Count * 32f + 4f), addedScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                for (int i = 0; i < alternatives.Count; i++)
                {
                    CellAlternative alternative = alternatives[i];
                    Rect row = rows.Next();
                    string sub = DefLabel(alternative.DefName);
                    if (Mouse.IsOver(row))
                    {
                        previewDefName = alternative.DefName;
                        metadataState.HoverDefName = alternative.DefName;
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? footprint))
                        {
                            previewCells = new HashSet<ApparelSlotKey>(footprint.Cells);
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
                    {
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? footprint))
                        {
                            EquipmentSetEditing.RemoveByFootprint(set, alternative.DefName, footprint);
                        }
                        else
                        {
                            foreach (CellRule rule in rules)
                            {
                                rule.Alternatives.RemoveAll(value =>
                                    string.Equals(value.DefName, alternative.DefName, StringComparison.Ordinal));
                                EquipmentSetEditing.NormalizePriorities(rule);
                            }
                        }
                        dirty = true;
                        dragAddedDefName = null;
                        dragAddedTargetIndex = -1;
                        Event.current.Use();
                        break;
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                        && Event.current.clickCount >= 2 && row.Contains(Event.current.mousePosition))
                    {
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? doubleFootprint))
                        {
                            EquipmentSetEditing.RemoveByFootprint(set, alternative.DefName, doubleFootprint);
                            dirty = true;
                            Event.current.Use();
                            break;
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
                    {
                        dragAddedDefName = alternative.DefName;
                        dragAddedTargetIndex = i;
                        metadataState.SelectedDefName = alternative.DefName;
                    }
                    else if (dragAddedDefName != null && Event.current.type == EventType.MouseDrag
                        && row.Contains(Event.current.mousePosition)
                        && !string.Equals(dragAddedDefName, alternative.DefName, StringComparison.Ordinal))
                    {
                        MoveAlternativeInSelection(dragAddedDefName, i);
                        dragAddedTargetIndex = i;
                        Event.current.Use();
                    }
                    else if (Event.current.type == EventType.MouseUp)
                    {
                        dragAddedDefName = null;
                        dragAddedTargetIndex = -1;
                    }

                    Color? outline = dragAddedTargetIndex == i && dragAddedDefName != null
                        ? UiColors.SelectionGreen
                        : ItemOutline(alternative.DefName);
                    if (UiCard.Draw(row, sub, null, false, ApparelIconResolver.IconOf(alternative.DefName),
                        Mouse.IsOver(row) ? BuildApparelTooltip(alternative.DefName, null, alternatives.Count, 0, true) : null, outline, ItemFill(alternative.DefName)))
                    {
                        metadataState.SelectedDefName = alternative.DefName;
                    }
                    Color oldColor = GUI.color;
                    GUI.color = UiColors.DisabledText;
                    Widgets.Label(new Rect(row.xMax - 18f, row.y + 4f, 14f, 20f), "≡");
                    GUI.color = oldColor;
                }
            }, true, Mathf.Max(list.width, 240f));
        }
        private void DrawAddedLocalGrouped(Rect list, List<CellRule> rules)
        {
            if (set == null)
            {
                return;
            }
            string term = (addedSearch ?? "").Trim();
            List<CellRule> visible = new List<CellRule>();
            List<List<CellAlternative>> items = new List<List<CellAlternative>>();
            float contentHeight = 4f;
            foreach (CellRule rule in rules)
            {
                string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                List<CellAlternative> alternatives = rule.Alternatives
                    .OrderBy(value => value.Priority)
                    .Where(value => string.IsNullOrEmpty(term)
                        || cellName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || value.DefName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || DefLabel(value.DefName).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
                if (alternatives.Count == 0)
                {
                    continue;
                }
                visible.Add(rule);
                items.Add(alternatives);
                contentHeight += 22f + alternatives.Count * 32f;
            }

            if (visible.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            UiScrollPane.Draw(list, ref addedScroll, contentHeight, addedScrollOwner, delegate(Rect view)
            {
                float y = 2f;
                for (int r = 0; r < visible.Count; r++)
                {
                    CellRule rule = visible[r];
                    string cellName = "#" + (set.Cells.IndexOf(rule) + 1) + "  "
                        + RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                    Rect header = new Rect(0f, y, view.width, 20f);
                    Widgets.Label(header, cellName);
                    if (Widgets.ButtonInvisible(header))
                    {
                        selectedCells.Clear();
                        selectedCells.Add(rule.Cell);
                        SelectTabForCell(rule.Cell);
                        metadataState.SelectedDefName = rule.Alternatives.FirstOrDefault()?.DefName;
                    }
                    y += 22f;

                    foreach (CellAlternative alternative in items[r])
                    {
                        Rect row = new Rect(0f, y, view.width, 30f);
                        if (UiCard.Draw(row, DefLabel(alternative.DefName), null, false,
                            ApparelIconResolver.IconOf(alternative.DefName),
                            Mouse.IsOver(row) ? BuildApparelTooltip(alternative.DefName, null, 0, 0, true) : null,
                            Mouse.IsOver(row) ? UiColors.AvailableHighlight : null))
                        {
                            selectedCells.Clear();
                            selectedCells.Add(rule.Cell);
                            SelectTabForCell(rule.Cell);
                            metadataState.SelectedDefName = alternative.DefName;
                        }
                        y += 32f;
                    }
                }
            }, true, Mathf.Max(list.width, 260f));
        }
        private void MoveAlternativeInSelection(string defName, int targetIndex)
        {
            bool changed = false;
            foreach (CellRule rule in SelectedRules())
            {
                changed |= EquipmentSetEditing.MoveAlternative(rule, defName, targetIndex);
            }
            if (changed)
            {
                dirty = true;
            }
        }
        private List<CellRule> SelectedRules()
        {
            if (set == null)
            {
                return new List<CellRule>();
            }
            return set.Cells.Where(rule => selectedCells.Contains(rule.Cell)).ToList();
        }

        private void DrawWeapon(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Editor.WeaponTitle", "Weapon / Tool"));
            if (set == null)
            {
                Widgets.Label(new Rect(area.x, area.y + 24f, area.width, 20f),
                    T("OrderedWork.Equipment.Editor.NoSet", "No equipment set."));
                return;
            }

            List<string> alternatives = set.PrimaryEquipmentAlternatives ?? new List<string>();
            string? primary = alternatives.FirstOrDefault() ?? set.PrimaryEquipmentDefName;
            Rect card = new Rect(area.x, area.y + 24f, area.width, Mathf.Max(48f, area.height - 28f));
            bool hovered = Mouse.IsOver(card);
            string label = string.IsNullOrWhiteSpace(primary)
                ? T("OrderedWork.Equipment.Editor.WeaponEmpty", "No primary weapon or tool")
                : DefLabel(primary);
            string? tooltip = hovered
                ? (string.IsNullOrWhiteSpace(primary)
                    ? T("OrderedWork.Equipment.Editor.WeaponHint", "Click to choose a primary equipment item.")
                    : BuildWeaponTooltip(primary))
                : null;

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && card.Contains(Event.current.mousePosition))
            {
                if (set.PrimaryEquipmentAlternatives != null)
                {
                    set.PrimaryEquipmentAlternatives.Clear();
                }
                set.PrimaryEquipmentDefName = null;
                weaponPicker = false;
                addedGlobal = true;
                metadataState.SelectedDefName = null;
                dirty = true;
                Event.current.Use();
                return;
            }

            if (UiCard.Draw(card, label,
                string.IsNullOrWhiteSpace(primary)
                    ? T("OrderedWork.Equipment.Editor.WeaponHint", "Click to choose a primary equipment item.")
                    : T("OrderedWork.Equipment.Editor.WeaponPrimary", "Primary equipment"),
                weaponPicker,
                string.IsNullOrWhiteSpace(primary) ? null : ApparelIconResolver.IconOf(primary),
                tooltip,
                weaponPicker ? UiColors.SelectionGreen : null,
                weaponPicker ? UiColors.PinnedGreen : null))
            {
                weaponPicker = !weaponPicker;
                if (weaponPicker)
                {
                    selectedCells.Clear();
                    addedGlobal = false;
                    weaponSearch = "";
                    metadataState.SelectedDefName = primary;
                }
                else
                {
                    addedGlobal = true;
                }
                Event.current.Use();
            }
        }
        private void DrawWeaponCandidates(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Editor.WeaponCandidates", "Choose weapon / tool"));
            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            weaponSearch = UiSearchField.Draw(searchRect, weaponSearch,
                T("OrderedWork.Equipment.Editor.WeaponSearchTip", "Search weapons and tools."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, area.height - 50f);
            string term = (weaponSearch ?? "").Trim();
            List<ThingDef> candidates = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def.equipmentType == EquipmentType.Primary && def.category == ThingCategory.Item)
                .Where(def => string.IsNullOrEmpty(term)
                    || def.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(def => set == null || set.PrimaryEquipmentAlternatives == null
                    || !set.PrimaryEquipmentAlternatives.Contains(def.defName))
                .OrderBy(def => def.label)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .Take(300)
                .ToList();

            UiScrollPane.Draw(list, ref availableScroll, Mathf.Max(list.height, candidates.Count * 32f + 4f), availableScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, 28f, 4f);
                    foreach (ThingDef def in candidates)
                    {
                        Rect row = rows.Next();
                        if (Mouse.IsOver(row))
                        {
                            metadataState.HoverDefName = def.defName;
                        }

                        if ((Event.current.type == EventType.MouseDown && Event.current.button == 1
                                || Event.current.type == EventType.MouseDown && Event.current.button == 0
                                && Event.current.clickCount >= 2)
                            && row.Contains(Event.current.mousePosition))
                        {
                            AssignWeapon(def.defName);
                            Event.current.Use();
                            break;
                        }

                        if (UiCard.Draw(row, def.LabelCap, null, false, ApparelIconResolver.IconOf(def.defName),
                            Mouse.IsOver(row) ? BuildWeaponTooltip(def.defName) : null,
                            ItemOutline(def.defName), ItemFill(def.defName)))
                        {
                            metadataState.SelectedDefName = def.defName;
                        }
                    }
                }, true, Mathf.Max(list.width, 280f));
        }

        private void AssignWeapon(string defName)
        {
            if (set == null)
            {
                return;
            }
            if (set.PrimaryEquipmentAlternatives == null)
            {
                set.PrimaryEquipmentAlternatives = new List<string>();
            }
            if (!set.PrimaryEquipmentAlternatives.Contains(defName))
            {
                set.PrimaryEquipmentAlternatives.Add(defName);
            }
            set.PrimaryEquipmentDefName = set.PrimaryEquipmentAlternatives.FirstOrDefault() ?? defName;
            weaponPicker = true;
            addedGlobal = false;
            weaponSearch = "";
            metadataState.SelectedDefName = defName;
            dirty = true;
        }

        private string BuildWeaponTooltip(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                return defName;
            }

            StringBuilder text = new StringBuilder();
            text.AppendLine(def.LabelCap);
            if (!string.IsNullOrWhiteSpace(def.description))
            {
                text.AppendLine();
                text.AppendLine(def.description);
            }

            VerbProperties? ranged = def.Verbs?
                .FirstOrDefault(verb => verb != null && verb.Ranged);
            if (ranged != null)
            {
                text.AppendLine();
                text.AppendLine(T("OrderedWork.Equipment.Editor.WeaponRanged", "Ranged"));
                text.AppendLine(T("OrderedWork.Equipment.Editor.WeaponRange", "Range ") + ranged.range.ToString("0.#")
                    + " · " + T("OrderedWork.Equipment.Editor.WeaponWarmup", "Warmup ") + ranged.warmupTime.ToString("0.00") + "s"
                    + " · " + T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ") + ranged.defaultCooldownTime.ToString("0.00") + "s");
                text.AppendLine(T("OrderedWork.Equipment.Editor.WeaponBurst", "Burst ") + ranged.burstShotCount
                    + " / " + (ranged.ticksBetweenBurstShots / 60f).ToString("0.00") + "s");
                ProjectileProperties? projectile = ranged.defaultProjectile?.projectile;
                if (projectile != null)
                {
                    Thing? weapon = null;
                    text.AppendLine(T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ") + projectile.GetDamageAmount(weapon!, null)
                        + " · " + T("OrderedWork.Equipment.Editor.WeaponPenetration", "Penetration ") + projectile.GetArmorPenetration(null).ToStringPercent()
                        + " · " + (projectile.damageDef?.LabelCap.ToString() ?? ""));
                }
                text.AppendLine(T("OrderedWork.Equipment.Editor.WeaponAccuracy", "Accuracy T ") + ranged.accuracyTouch.ToStringPercent()
                    + " · S " + ranged.accuracyShort.ToStringPercent()
                    + " · M " + ranged.accuracyMedium.ToStringPercent()
                    + " · L " + ranged.accuracyLong.ToStringPercent());
            }

            if (def.tools != null)
            {
                foreach (Tool tool in def.tools)
                {
                    text.AppendLine();
                    text.AppendLine(T("OrderedWork.Equipment.Editor.WeaponMelee", "Melee ") + tool.LabelCap);
                    text.AppendLine(T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ") + tool.power.ToString("0.#")
                        + " · " + T("OrderedWork.Equipment.Editor.WeaponPenetration", "Penetration ") + tool.armorPenetration.ToStringPercent()
                        + " · " + T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ") + tool.cooldownTime.ToString("0.00") + "s");
                }
            }

            text.AppendLine();
            text.Append(string.IsNullOrWhiteSpace(set?.PrimaryEquipmentDefName)
                ? T("OrderedWork.Equipment.Editor.WeaponTooltipChoose", "Click to choose this primary equipment.")
                : T("OrderedWork.Equipment.Editor.WeaponTooltipClear", "Left-click choose; right-click clear."));
            return text.ToString();
        }
        private void DrawAvailable(Rect area)
        {
            if (weaponPicker)
            {
                DrawWeaponCandidates(area);
                return;
            }

            Widgets.Label(new Rect(area.x, area.y, area.width, 20f), T("OrderedWork.Equipment.Editor.Available", "Available"));
            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            search = UiSearchField.Draw(searchRect, search, T("OrderedWork.Equipment.Editor.SearchTip", "Search apparel."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, area.height - 50f);

            bool hasCell = selectedCells.Count > 0;
            List<CellRule> rules = SelectedRules();
            HashSet<string> added = new HashSet<string>(
                rules.SelectMany(rule => rule.Alternatives).Select(value => value.DefName),
                StringComparer.Ordinal);
            string term = (search ?? "").Trim();
            List<ThingDef> candidates = catalog.Footprints.Values
                .Where(footprint => !hasCell || footprint.Cells.Any(selectedCells.Contains))
                .Where(footprint => catalog.AllowedApparel.Contains(footprint.DefName))
                .Where(footprint => !added.Contains(footprint.DefName))
                .Select(footprint => DefDatabase<ThingDef>.GetNamedSilentFail(footprint.DefName))
                .Where(def => def != null)
                .Where(def => string.IsNullOrEmpty(term)
                    || def.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(def => set == null || set.PrimaryEquipmentAlternatives == null
                    || !set.PrimaryEquipmentAlternatives.Contains(def.defName))
                .OrderBy(def => def.label)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .Take(200)
                .ToList();

            UiScrollPane.Draw(list, ref availableScroll, Mathf.Max(list.height, candidates.Count * 32f + 4f), availableScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                foreach (ThingDef def in candidates)
                {
                    Rect row = rows.Next();
                    if (Mouse.IsOver(row))
                    {
                        previewDefName = def.defName;
                        metadataState.HoverDefName = def.defName;
                        if (catalog.Footprints.TryGetValue(def.defName, out ApparelFootprint? footprint))
                        {
                            previewCells = new HashSet<ApparelSlotKey>(footprint.Cells);
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
                    {
                        AddAlternative(def.defName);
                        Event.current.Use();
                        break;
                    }
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                        && Event.current.clickCount >= 2 && row.Contains(Event.current.mousePosition))
                    {
                        AddAlternative(def.defName);
                        Event.current.Use();
                        break;
                    }

                    if (UiCard.Draw(row, def.LabelCap, null, false, ApparelIconResolver.IconOf(def.defName),
                        Mouse.IsOver(row) ? BuildApparelTooltip(def.defName, null, 0, 0) : null, ItemOutline(def.defName), ItemFill(def.defName)))
                    {
                        metadataState.SelectedDefName = def.defName;
                    }
                }
            }, true, Mathf.Max(list.width, 280f));
        }
        private Color? ItemFill(string defName)
        {
            return string.Equals(metadataState.SelectedDefName, defName, StringComparison.Ordinal)
                ? UiColors.PinnedGreen
                : null;
        }

        private Color? ItemOutline(string defName)
        {
            if (metadataState.Compare && string.Equals(metadataState.CompareDefName, defName, StringComparison.Ordinal))
            {
                return UiColors.CompareBlue;
            }
            if (string.Equals(metadataState.SelectedDefName, defName, StringComparison.Ordinal))
            {
                return UiColors.SelectionGreen;
            }
            if (string.Equals(metadataState.HoverDefName, defName, StringComparison.Ordinal))
            {
                return UiColors.AvailableHighlight;
            }
            return null;
        }

        private void DrawMetadata(Rect area)
        {
            EquipmentMetadataPanel.Draw(area, set, catalog, metadataState);
        }
        private void AddAlternative(string defName)
        {
            if (set == null || !catalog.Footprints.TryGetValue(defName, out ApparelFootprint? footprint))
            {
                return;
            }

            if (EquipmentSetEditing.AddByFootprint(set, footprint))
            {
                if (selectedCells.Count == 0)
                {
                    ApparelSlotKey? first = footprint.Cells.FirstOrDefault();
                    if (first.HasValue)
                    {
                        selectedCells.Add(first.Value);
                    }
                }
                dirty = true;
                search = "";
            }
        }

        private static void NormalizePriorities(CellRule rule)
        {
            EquipmentSetEditing.NormalizePriorities(rule);
        }

        private void LoadCatalog()
        {
            catalog = EquipmentCatalogBuilder.Build(null);
            List<ApparelSlotKey> orderedCells = catalog.Cells
                .OrderBy(cell => LayerOrder(cell.ApparelLayerDefName))
                .ThenBy(cell => cell.ApparelLayerDefName, StringComparer.Ordinal)
                .ThenBy(cell => cell.BodyPartGroupDefName, StringComparer.Ordinal)
                .ToList();
            layout = EquipmentViewLayout.Build(
                orderedCells,
                TabFor,
                cell => cell.BodyPartGroupDefName);
        }

        private void LoadSet(string? id)
        {
            List<EquipmentSet> all = EquipmentSetStore.LoadAll();
            set = !string.IsNullOrWhiteSpace(id)
                ? all.FirstOrDefault(value => value.Id == id)
                : all.FirstOrDefault();
            if (set == null)
            {
                set = new EquipmentSet { Name = "New equipment", Role = EquipmentSetRole.Principal };
                EquipmentSetStore.Save(set);
            }
            selectedCells.Clear();
            selectedTab = 0;
            weaponPicker = false;
            weaponSearch = "";
            addedGlobal = true;
            addedSearch = "";
            dragCellKey = null;
            globalClickCell = null;
            dragCellTargetIndex = -1;
            dirty = false;
        }

        private void OpenLoad()
        {
            if (dirty)
            {
                PromptUnsaved(delegate { OpenLoad(); });
                return;
            }
            Find.WindowStack.Add(new Dialog_EquipmentSetLoad(delegate(EquipmentSet loaded)
            {
                LoadSet(loaded.Id);
            }, delegate(string deletedId)
            {
                if (set != null && string.Equals(set.Id, deletedId, StringComparison.Ordinal))
                {
                    set = new EquipmentSet
                    {
                        Name = T("OrderedWork.Equipment.Editor.NewDefaultName", "New equipment"),
                        Role = EquipmentSetRole.Principal
                    };
                    dirty = false;
                    selectedCells.Clear();
                    weaponPicker = false;
                    selectedTab = 0;
                    tabStart = 0;
                    addedGlobal = true;
                    addedSearch = "";
                    search = "";
                    metadataState.SelectedDefName = null;
                    metadataState.HoverDefName = null;
                }
            }));
        }

        private void OpenNewSet()
        {
            Find.WindowStack.Add(new Dialog_EquipmentSetName(
                T("OrderedWork.Equipment.Editor.NewTitle", "New equipment set"),
                T("OrderedWork.Equipment.Editor.NewDefaultName", "New equipment"),
                delegate(string name)
                {
                    EquipmentSet created = new EquipmentSet
                    {
                        Name = name,
                        Role = EquipmentSetRole.Principal
                    };
                    if (!EquipmentSetStore.Save(created))
                    {
                        Messages.Message(T("OrderedWork.Equipment.Editor.SaveFailed", "The equipment set could not be saved."),
                            MessageTypeDefOf.RejectInput, false);
                        return;
                    }

                    set = created;
                    selectedCells.Clear();
                    selectedTab = 0;
                    tabStart = 0;
                    weaponPicker = false;
                    weaponSearch = "";
                    addedGlobal = true;
                    addedSearch = "";
                    dragCellKey = null;
                    globalClickCell = null;
                    dragCellTargetIndex = -1;
                    search = "";
                    dirty = false;
                    metadataState.SelectedDefName = null;
                    metadataState.HoverDefName = null;
                    gridScroll = Vector2.zero;
                    addedScroll = Vector2.zero;
                    availableScroll = Vector2.zero;
                },
                name => !EquipmentSetStore.LoadAll().Any(item =>
                    string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))));
        }
        private void OpenSaveAs()
        {
            if (set == null)
            {
                return;
            }
            Find.WindowStack.Add(new Dialog_EquipmentSetName(
                T("OrderedWork.Equipment.Editor.SaveAsTitle", "Save equipment set as"),
                set.Name + " copy",
                delegate(string name)
                {
                    EquipmentSet copy = CopySet(set, name);
                    if (EquipmentSetStore.Save(copy))
                    {
                        set = copy;
                        dirty = false;
                    }
                },
                name => !EquipmentSetStore.LoadAll().Any(item =>
                    string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))));
        }

        private void SaveSet()
        {
            if (set == null)
            {
                return;
            }
            set.Normalize();
            if (EquipmentSetStore.Save(set))
            {
                dirty = false;
                Messages.Message(T("OrderedWork.Equipment.Editor.Saved", "Equipment set saved."), MessageTypeDefOf.TaskCompletion, false);
            }
        }

        private void PromptUnsaved(Action completed)
        {
            Find.WindowStack.Add(new Dialog_EquipmentUnsaved(
                delegate
                {
                    SaveSet();
                    return !dirty;
                },
                delegate
                {
                    dirty = false;
                },
                delegate { },
                completed));
        }
        private static EquipmentSet CopySet(EquipmentSet source, string name)
        {
            EquipmentSet copy = new EquipmentSet
            {
                Name = name,
                Role = source.Role,
                Order = source.Order,
                WorkTypeDefName = source.WorkTypeDefName,
                PrimaryEquipmentDefName = source.PrimaryEquipmentDefName,
                PrimaryEquipmentAlternatives = new List<string>(source.PrimaryEquipmentAlternatives ?? new List<string>()),
                Cells = source.Cells.Select(rule => new CellRule
                {
                    Cell = rule.Cell,
                    Alternatives = rule.Alternatives.Select(alternative => new CellAlternative
                    {
                        DefName = alternative.DefName,
                        Priority = alternative.Priority
                    }).ToList()
                }).ToList(),
                Inventory = source.Inventory.Select(entry => new InventoryTarget
                {
                    DefName = entry.DefName,
                    Expected = entry.Expected
                }).ToList()
            };
            copy.Normalize();
            return copy;
        }

        private static string TabFor(ApparelSlotKey cell)
        {
            return cell.ApparelLayerDefName switch
            {
                "OnSkin" => "OnSkin",
                "Middle" => "Middle",
                "Shell" => "Shell",
                "Belt" => "Belt",
                "Overhead" => "Overhead",
                "EyeCover" => "EyeCover",
                _ => "Other"
            };
        }

        private static int LayerOrder(string layerDefName)
        {
            return layerDefName switch
            {
                "OnSkin" => 0,
                "Middle" => 1,
                "Shell" => 2,
                "Belt" => 3,
                "Overhead" => 4,
                "EyeCover" => 5,
                _ => 100
            };
        }

        private static string TabLabel(string id)
        {
            return T("OrderedWork.Equipment.Tabs." + id, LayerLabel(id));
        }

        private static string RowLabel(string defName)
        {
            BodyPartGroupDef? def = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail(defName);
            return def == null ? defName : def.LabelCap.ToString();
        }

        private static string LayerLabel(string defName)
        {
            ApparelLayerDef? def = DefDatabase<ApparelLayerDef>.GetNamedSilentFail(defName);
            return def == null ? defName : def.LabelCap.ToString();
        }

        private static string DefLabel(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return def == null ? defName : def.LabelCap.ToString();
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

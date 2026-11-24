using System;
using System.Collections.Generic;
using System.Linq;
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
        private ApparelSlotKey? selectedCell;
        private string search = "";
        private Vector2 bodyScroll;
        private Vector2 gridScroll;
        private Vector2 addedScroll;
        private Vector2 availableScroll;
        private bool dirty;
        private Action? pendingAction;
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
            absorbInputAroundWindow = true;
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
            if (pendingAction == null)
            {
                pendingAction = delegate { dirty = false; Close(); };
            }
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

            if (pendingAction != null)
            {
                DrawDirtyPrompt(inRect);
                return;
            }

            previewDefName = null;
            previewCells = null;
            DrawHeader(inRect);
            DrawTabs(inRect);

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
                UiPanel.Draw(columns[0], UiColors.EmptyColumn, DrawGrid);
                UiPanel.Draw(columns[1], UiColors.EmptyColumn, DrawAdded);
                UiPanel.Draw(columns[2], UiColors.EmptyColumn, DrawAvailable);
                Rect metadataArea = new Rect(view.x, row.yMax + gap, view.width, metadataHeight);
                UiPanel.Draw(metadataArea, UiColors.EmptyColumn, DrawMetadata);
            };
            Rect body = new Rect(0f, bodyTop, inRect.width, bodyHeight);
            if (bodyHeight > 1f && contentHeight > bodyHeight + 0.1f)
            {
                UiScrollPane.Draw(body, ref bodyScroll, contentHeight, this, drawBody,
                    handleWheel: true, contentWidth: 0f, ctrlWheel: true);
            }
            else
            {
                bodyScroll = Vector2.zero;
                drawBody(new Rect(0f, 0f, inRect.width, bodyHeight));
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

        private void DrawTabs(Rect inRect)
        {
            if (layout == null || layout.Tabs.Count == 0)
            {
                return;
            }

            string[] labels = layout.Tabs.Select(tab => TabLabel(tab.Id)).ToArray();
            UiTabBar.DrawScrollable(new Rect(0f, TabBaseY, inRect.width, 30f), labels, selectedTab, delegate(int index)
            {
                selectedTab = index;
                selectedCell = null;
                metadataState.SelectedDefName = null;
            }, ref tabStart);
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
            UiScrollPane.Draw(area, ref gridScroll, contentHeight, this, delegate(Rect view)
            {
                UiRows rows = new UiRows(new Rect(0f, 4f, view.width, view.height - 4f), cellSize, 12f);
                foreach (EquipmentViewRow row in tab.Rows)
                {
                    Rect rowRect = rows.Next();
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

        private void DrawCell(Rect rect, ApparelSlotKey cell)
        {
            bool selected = selectedCell.HasValue && selectedCell.Value == cell;
            CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == cell);
            int count = rule?.Alternatives.Count ?? 0;
            string label = LayerLabel(cell.ApparelLayerDefName);
            string subLabel = count == 0 ? "—" : count.ToString();
            bool preview = previewCells != null && previewCells.Contains(cell);
            if (UiCard.Draw(rect, label, subLabel, selected, null,
                T("OrderedWork.Equipment.Editor.CellTooltip", "Select this cell.")))
            {
                selectedCell = cell;
                metadataState.SelectedDefName = null;
                search = "";
            }

            if (!preview)
            {
                return;
            }

            Widgets.DrawBox(rect, 2);
            if (count > 0 || string.IsNullOrWhiteSpace(previewDefName))
            {
                return;
            }

            string previewDef = previewDefName ?? "";
            if (string.IsNullOrWhiteSpace(previewDef))
            {
                return;
            }
            Texture2D? icon = ApparelIconResolver.IconOf(previewDef);
            if (icon == null)
            {
                return;
            }

            Rect iconRect = UiInset.All(rect, 14f);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.5f);
            GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
            GUI.color = previous;
        }

        private void DrawMetadata(Rect area)
        {
            EquipmentMetadataPanel.Draw(area, set, catalog, metadataState);
        }
        private void DrawAdded(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f), T("OrderedWork.Equipment.Editor.Added", "Added"));
            Rect list = new Rect(area.x, area.y + 24f, area.width, area.height - 24f);
            if (!selectedCell.HasValue)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.SelectCell", "Select a cell."));
                return;
            }

            CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == selectedCell.Value);
            if (rule == null || rule.Alternatives.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives for this cell."));
                return;
            }

            List<CellAlternative> alternatives = rule.Alternatives.OrderBy(value => value.Priority).ToList();
            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, alternatives.Count * 32f + 4f), this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                for (int i = 0; i < alternatives.Count; i++)
                {
                    CellAlternative alternative = alternatives[i];
                    Rect row = rows.Next();
                    string sub = T("OrderedWork.Equipment.Editor.Equip", "equip") + " · " + alternative.Priority + " · " + DefLabel(alternative.DefName);
                    if (Mouse.IsOver(row))
                    {
                        previewDefName = alternative.DefName;
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? footprint))
                        {
                            previewCells = new HashSet<ApparelSlotKey>(footprint.Cells);
                        }
                    }
                    if (UiCard.Draw(row, sub, null, false, null,
                        T("OrderedWork.Equipment.Editor.RemoveHint", "Right-click to remove.")))
                    {
                        metadataState.SelectedDefName = alternative.DefName;
                    }
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
                    {
                        rule.Alternatives.Remove(alternative);
                        NormalizePriorities(rule);
                        dirty = true;
                        Event.current.Use();
                        break;
                    }
                }
            }, true, Mathf.Max(list.width, 240f));
        }

        private void DrawAvailable(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f), T("OrderedWork.Equipment.Editor.Available", "Available"));
            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            search = UiSearchField.Draw(searchRect, search, T("OrderedWork.Equipment.Editor.SearchTip", "Search apparel."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, area.height - 50f);

            ApparelSlotKey? selected = selectedCell;
            bool hasCell = selected.HasValue;
            CellRule? rule = null;
            if (set != null && selected.HasValue)
            {
                ApparelSlotKey cell = selected.Value;
                rule = set.Cells.FirstOrDefault(value => value.Cell == cell);
            }
            HashSet<string> added = new HashSet<string>(
                (rule?.Alternatives ?? new List<CellAlternative>()).Select(value => value.DefName),
                StringComparer.Ordinal);
            string term = (search ?? "").Trim();
            List<ThingDef> candidates = catalog.Footprints.Values
                .Where(footprint => !hasCell || (selected.HasValue && footprint.Cells.Contains(selected.Value)))
                .Where(footprint => catalog.AllowedApparel.Contains(footprint.DefName))
                .Where(footprint => !added.Contains(footprint.DefName))
                .Select(footprint => DefDatabase<ThingDef>.GetNamedSilentFail(footprint.DefName))
                .Where(def => def != null)
                .Where(def => string.IsNullOrEmpty(term)
                    || def.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(def => def.label)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .Take(200)
                .ToList();

            UiScrollPane.Draw(list, ref availableScroll, Mathf.Max(list.height, candidates.Count * 32f + 4f), this, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                foreach (ThingDef def in candidates)
                {
                    Rect row = rows.Next();
                    if (Mouse.IsOver(row))
                    {
                        previewDefName = def.defName;
                        if (catalog.Footprints.TryGetValue(def.defName, out ApparelFootprint? footprint))
                        {
                            previewCells = new HashSet<ApparelSlotKey>(footprint.Cells);
                        }
                    }
                    if (UiCard.Draw(row, def.LabelCap, null, false, ApparelIconResolver.IconOf(def.defName),
                        hasCell
                            ? T("OrderedWork.Equipment.Editor.AddHint", "Click to add.")
                            : T("OrderedWork.Equipment.Editor.SelectCell", "Select a cell.")))
                    {
                        if (hasCell)
                        {
                            AddAlternative(def.defName);
                            break;
                        }
                    }
                }
            }, true, Mathf.Max(list.width, 280f));
        }

        private void AddAlternative(string defName)
        {
            if (set == null || !selectedCell.HasValue)
            {
                return;
            }
            CellRule? rule = set.Cells.FirstOrDefault(value => value.Cell == selectedCell.Value);
            if (rule == null)
            {
                rule = new CellRule { Cell = selectedCell.Value };
                set.Cells.Add(rule);
            }
            if (rule.Alternatives.Any(value => string.Equals(value.DefName, defName, StringComparison.Ordinal)))
            {
                return;
            }
            rule.Alternatives.Add(new CellAlternative { DefName = defName, Priority = rule.Alternatives.Count });
            dirty = true;
        }

        private static void NormalizePriorities(CellRule rule)
        {
            List<CellAlternative> ordered = rule.Alternatives.OrderBy(value => value.Priority).ToList();
            for (int i = 0; i < ordered.Count; i++)
            {
                ordered[i].Priority = i;
            }
            rule.Alternatives = ordered;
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
            selectedCell = null;
            selectedTab = 0;
            dirty = false;
        }

        private void OpenLoad()
        {
            if (dirty)
            {
                pendingAction = delegate { dirty = false; OpenLoad(); };
                return;
            }
            Find.WindowStack.Add(new Dialog_EquipmentSetLoad(delegate(EquipmentSet loaded)
            {
                LoadSet(loaded.Id);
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
                    selectedCell = null;
                    selectedTab = 0;
                    tabStart = 0;
                    search = "";
                    dirty = false;
                    metadataState.SelectedDefName = null;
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

        private void DrawDirtyPrompt(Rect inRect)
        {
            Widgets.DrawBoxSolid(inRect, new Color(0f, 0f, 0f, 0.45f));
            Rect panel = new Rect(
                Mathf.Max(0f, (inRect.width - 460f) * 0.5f),
                Mathf.Max(0f, (inRect.height - 190f) * 0.5f),
                Mathf.Min(460f, inRect.width),
                Mathf.Min(190f, inRect.height));
            UiPanel.Draw(panel, UiColors.EmptyColumn, delegate(Rect content)
            {
                UiRows rows = new UiRows(content, 28f, 8f);
                Text.Font = GameFont.Medium;
                Widgets.Label(rows.Next(), T("OrderedWork.Equipment.Editor.UnsavedTitle", "Unsaved changes"));
                Text.Font = GameFont.Small;
                Widgets.Label(rows.Next(36f), T("OrderedWork.Equipment.Editor.UnsavedHint",
                    "Save this set, discard the changes, or cancel."));
                Rect buttons = rows.Next(30f);
                Rect[] cells = UiFlex.Columns(buttons, 8f, 1f, 1f, 1f);
                if (UiButtonBar.Button(cells[0], T("OrderedWork.Common.Save", "Save")))
                {
                    SaveSet();
                    if (!dirty)
                    {
                        Action? action = pendingAction;
                        pendingAction = null;
                        action?.Invoke();
                    }
                }
                if (UiButtonBar.Button(cells[1], T("OrderedWork.Equipment.Editor.Discard", "Discard")))
                {
                    dirty = false;
                    Action? action = pendingAction;
                    pendingAction = null;
                    action?.Invoke();
                }
                if (UiButtonBar.Button(cells[2], T("OrderedWork.Common.Cancel", "Cancel")))
                {
                    pendingAction = null;
                }
            });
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

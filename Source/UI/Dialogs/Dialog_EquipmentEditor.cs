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
    public sealed partial class Dialog_EquipmentEditor : Window
    {
        private EquipmentSet? setField;
        private EquipmentCatalogSnapshot catalog = new EquipmentCatalogSnapshot();
        private bool effectivePlanDirty = true;

        private EquipmentSet? set
        {
            get => setField;
            set
            {
                setField = value;
                effectivePlanDirty = true;
            }
        }
        private EquipmentViewLayout? layout;
        private int selectedTab;
        private int tabStart;
        private readonly HashSet<ApparelSlotKey> selectedCells = new HashSet<ApparelSlotKey>();
        private string addedSearch = "";
        private string weaponSearch = "";
        private readonly object bodyScrollOwner = new object();
        private readonly object gridScrollOwner = new object();
        private readonly object addedScrollOwner = new object();
        private readonly object availableScrollOwner = new object();
        private readonly UiDragSession equipmentDrag = new UiDragSession();
        private string search = "";
        private Vector2 bodyScroll;
        private Vector2 gridScroll;
        private Vector2 addedScroll;
        private Vector2 availableScroll;
        private bool dirtyField;

        private bool dirty
        {
            get => dirtyField;
            set
            {
                dirtyField = value;
                if (value)
                {
                    effectivePlanDirty = true;
                }
            }
        }
        private const float TabBaseY = 116f;
        private readonly EquipmentMetadataState metadataState = new EquipmentMetadataState();
        private string? previewDefName;
        private HashSet<ApparelSlotKey>? previewCells;
        private EquipmentEffectivePlan? effectivePlan;

        public Dialog_EquipmentEditor(OrderedWorkMod host, string? initialSetId = null)
        {
            doCloseX = true;
            doCloseButton = false;
            resizeable = true;
            draggable = true;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
            equipmentDrag.OnDrop = HandleEquipmentDrop;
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
            if (Event.current.type == EventType.MouseDown)
            {
                equipmentDrag.Cancel();
                ClearInventoryDragState();
            }
            else if (Event.current.type == EventType.MouseUp)
            {
                equipmentDrag.Complete();
                // Row drags complete from their own list so they can apply indices.
            }
            // Parent dragging is enabled only when the pointer is over empty
            // background; module rectangles temporarily suppress it.
            draggable = false;
            windowDragBlocked = false;
            equipmentDrag.Update(Event.current.mousePosition);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 28f), T("OrderedWork.Equipment.Editor.Title", "Equipment editor"));
            Text.Font = GameFont.Small;

            if (set == null)
            {
                Widgets.Label(new Rect(0f, 38f, inRect.width, 24f), T("OrderedWork.Equipment.Editor.NoSet", "No equipment set."));
                return;
            }

            BuildEffectivePlanIfNeeded();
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
                float bottomHeight = Mathf.Clamp(left.height * 0.30f, 100f, 148f);
                Rect cellsArea = new Rect(left.x, left.y, left.width, Mathf.Max(80f, left.height - bottomHeight - gap));
                Rect bottom = new Rect(left.x, left.yMax - bottomHeight, left.width, bottomHeight);
                Rect[] bottomCols = UiFlex.Columns(bottom, gap, 0.8f, 1.2f);
                UiPanel.Draw(cellsArea, UiColors.EmptyColumn, DrawGrid);
                UiPanel.Draw(bottomCols[0], UiColors.EmptyColumn, DrawWeapon);
                UiPanel.Draw(bottomCols[1], UiColors.EmptyColumn, DrawInventory);
                Rect metadataArea = new Rect(view.x, row.yMax + gap, view.width, metadataHeight);
                DrawMetadata(metadataArea);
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
            equipmentDrag.DrawFloatingGhost(Event.current.mousePosition);
            draggable = !windowDragBlocked && !equipmentDrag.IsAny && !inventoryLocalDrag.IsAny
                && !inventoryCardDrag.IsAny
                && !addedGlobalDrag.IsAny
                && !addedLocalCellDrag.IsAny
                && !addedLocalWeaponDrag.IsAny && !addedLocalGroupDrag.IsAny
                && !addedLocalGroupHeaderDrag.IsAny;
        }

        private void HandleEquipmentDrop(UiDragSource source, UiDragTarget target)
        {
            if (set == null)
            {
                return;
            }
            if (source.Surface == "added-global" && target.Surface == "added-global")
            {
                int index = target.Index;
                if (index < 0)
                {
                    index = set.ExecutionOrder.FindIndex(value => value != null
                        && string.Equals(value.Key, target.Key, StringComparison.Ordinal));
                }
                if (index >= 0 && !target.Before)
                {
                    index++;
                }
                if (index >= 0 && source.Index >= 0 && source.Index < index)
                {
                    index--;
                }
                bool moved = index >= 0
                    && EquipmentSetEditing.MoveExecutionGroup(set, source.Key, index);
                if (!moved && index >= 0)
                {
                    moved = EquipmentSetEditing.MoveExecutionEntry(set, source.Key, index);
                }
                Log.Message("[OrderedWork][Drag] added-global move=" + moved
                    + " index=" + index + " before=" + target.Before
                    + " source=" + source.Key + " srcVisual=" + source.VisualIndex
                    + " srcExec=" + source.Index + " target=" + target.Key
                    + " tgtVisual=" + target.VisualIndex + " tgtExec=" + target.Index);
                if (moved)
                {
                    dirty = true;
                }
            }
            else if (source.Surface == "inventory-card"
                && target.Surface == "inventory-card")
            {
                MoveInventoryCardTo(source.Key, target.Key);
            }
            else if (source.Surface == "added-local-group-header"
                && target.Surface == "added-local-group-header")
            {
                int index = target.Index;
                if (index >= 0 && !target.Before)
                {
                    index++;
                }
                if (index >= 0 && source.Index >= 0 && source.Index < index)
                {
                    index--;
                }
                if (index >= 0 && EquipmentSetEditing.MoveExecutionEntry(
                    set, source.Key, index))
                {
                    dirty = true;
                }
            }
            else if (source.Surface == "added-local-group"
                && target.Surface == "added-local-group")
            {
                int index = target.Index;
                if (index >= 0 && !target.Before)
                {
                    index++;
                }
                if (index >= 0 && source.Index >= 0 && source.Index < index)
                {
                    index--;
                }
                if (index >= 0)
                {
                    MoveGroupedAlternative(source.Key, index);
                }
            }
            else if (source.Surface == "added-local-cell"
                && target.Surface == "added-local-cell")
            {
                int index = target.Index;
                if (index >= 0 && !target.Before)
                {
                    index++;
                }
                if (index >= 0 && source.Index >= 0 && source.Index < index)
                {
                    index--;
                }
                if (index >= 0)
                {
                    MoveAlternativeInSelection(source.Key, index);
                }
            }
            else if (source.Surface == "added-local-weapon"
                && target.Surface == "added-local-weapon")
            {
                int index = target.Index;
                if (index >= 0 && !target.Before)
                {
                    index++;
                }
                if (index >= 0 && source.Index >= 0 && source.Index < index)
                {
                    index--;
                }
                if (index >= 0 && EquipmentSetEditing.MovePrimaryAlternative(
                    set, source.Key, index))
                {
                    dirty = true;
                }
            }
            else if (source.Surface == "inventory-local"
                && target.Surface == "inventory-local")
            {
                int index = target.Index;
                if (index >= 0 && !target.Before)
                {
                    index++;
                }
                if (index >= 0 && source.Index >= 0 && source.Index < index)
                {
                    index--;
                }
                if (index >= 0 && EquipmentSetEditing.MoveExecutionEntry(
                    set, source.Key, index))
                {
                    dirty = true;
                }
            }
        }

        private void BuildEffectivePlanIfNeeded()
        {
            if (!effectivePlanDirty && effectivePlan != null)
            {
                return;
            }

            effectivePlan = EquipmentEffectivePlan.Build(set, catalog);
            effectivePlanDirty = false;
        }

        private void DrawSetStatus(Rect inRect)
        {
            if (effectivePlan == null)
            {
                return;
            }

            bool ready = effectivePlan.Analysis.CanAssemble;
            string text = ready
                ? T("OrderedWork.Equipment.Editor.SetReady", "Set ready")
                : T("OrderedWork.Equipment.Editor.SetHoles", "Holes") + ": " + effectivePlan.Analysis.Holes.Count;
            Rect rect = new Rect(Mathf.Max(0f, inRect.width - 300f), 2f, 290f, 24f);
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;
            Text.Anchor = TextAnchor.MiddleRight;
            GUI.color = ready ? UiColors.SelectionGreen : UiColors.WarningText;
            Widgets.Label(rect, text);
            GUI.color = oldColor;
            Text.Anchor = oldAnchor;
            TooltipHandler.TipRegion(rect, BuildSetStatusTooltip());
        }

        private string BuildSetStatusTooltip()
        {
            if (effectivePlan == null)
            {
                return "";
            }

            if (effectivePlan.Analysis.CanAssemble)
            {
                return T("OrderedWork.Equipment.Editor.SetReadyTip", "Every cell has a valid piece.");
            }

            StringBuilder text = new StringBuilder();
            text.AppendLine(T("OrderedWork.Equipment.Editor.SetHolesTip",
                "Some cells have no valid piece. Hover the status for details."));
            foreach (EquipmentHole hole in effectivePlan.Analysis.Holes)
            {
                text.AppendLine();
                text.Append(RowLabel(hole.Cell.BodyPartGroupDefName) + " · " + LayerLabel(hole.Cell.ApparelLayerDefName));
                if (!string.IsNullOrWhiteSpace(hole.DefName))
                {
                    text.Append(" — " + DefLabel(hole.DefName));
                }
                if (!string.IsNullOrWhiteSpace(hole.Blocker))
                {
                    text.AppendLine();
                    text.Append("  " + T("OrderedWork.Equipment.Editor.BlockedBy", "Blocked by") + " " + DefLabel(hole.Blocker));
                }
            }
            return text.ToString();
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
            DrawSetStatus(inRect);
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
                ResetContextForTabChange();
                metadataState.SelectedDefName = null;
            }, ref tabStart, 7, highlights);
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
            weaponSearch = "";
            inventorySearch = "";
            inventoryScroll = Vector2.zero;
            addedSearch = "";
            ResetContextForSetLoad();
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
                    selectedTab = 0;
                    tabStart = 0;
                    addedSearch = "";
                    search = "";
                    metadataState.SelectedDefName = null;
                    metadataState.HoverDefName = null;
                    ResetContextForSetLoad();
                }
            }));
        }

        private static string UniqueSetName(string baseName)
        {
            return EquipmentSetNaming.UniqueName(
                baseName,
                EquipmentSetStore.LoadAll().Select(item => item.Name));
        }

        private void OpenNewSet()
        {
            string baseName = T("OrderedWork.Equipment.Editor.NewDefaultName", "New equipment");
            Find.WindowStack.Add(new Dialog_EquipmentSetName(
                T("OrderedWork.Equipment.Editor.NewTitle", "New equipment set"),
                UniqueSetName(baseName),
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
                    weaponSearch = "";
                    inventorySearch = "";
                    inventoryScroll = Vector2.zero;
                    addedSearch = "";
                    search = "";
                    dirty = false;
                    metadataState.SelectedDefName = null;
                    metadataState.HoverDefName = null;
                    gridScroll = Vector2.zero;
                    addedScroll = Vector2.zero;
                    availableScroll = Vector2.zero;
                    ResetContextForSetLoad();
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
                UniqueSetName(set.Name + " copy"),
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

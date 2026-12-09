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
    {        private void DrawPawnWeapons(Rect area, EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets)
        {
            UiRows rows = new UiRows(area, 22f, 4f);
            Rect header = rows.Next(22f);
            float equipWidth = Mathf.Min(header.width,
                Mathf.Clamp(header.width * 0.42f, 56f, 112f));
            Widgets.LabelEllipses(new Rect(header.x, header.y,
                Mathf.Max(20f, header.width - equipWidth - 4f), header.height),
                T("OrderedWork.Equipment.WeaponsEquipables", "Primary hand"));
            PawnWorkOrder? weaponOrder = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);

            ThingWithComps? primary = pawn.equipment?.Primary;
            ThingWithComps? pending = EquipmentDressTracker.PendingEquip(pawn).FirstOrDefault();
            ThingWithComps? display = primary ?? pending;
            string? forcedDef = PrimaryEquipmentPolicy.LockedDefName(weaponOrder);
            bool primaryForced = forcedDef != null
                && display != null
                && string.Equals(forcedDef, display.def.defName, StringComparison.Ordinal);
            bool primaryMismatch = forcedDef != null && !primaryForced;
            Rect primaryEquip = new Rect(header.xMax - equipWidth, header.y,
                equipWidth, 20f);
            if (UiButtonBar.ButtonEllipsis(primaryEquip,
                T("OrderedWork.Equipment.EquipPrimary", "Equip"),
                weaponOrder != null,
                T("OrderedWork.Equipment.EquipPrimaryTip",
                    "Builds only primary weapon jobs. Apparel and inventory are untouched.")))
            {
                int result = EquipmentExecutionService.EquipNow(pawn, weaponOrder,
                    catalog, sets, queue: UiKeyBindings.QueueOrder, primaryOnly: true);
                if (result > 0)
                {
                    Messages.Message(string.Format(
                        T("OrderedWork.Equipment.EquipQueued", "Queued {0} equipment job(s)."),
                        result), MessageTypeDefOf.TaskCompletion, false);
                }
                else if (result == 0)
                {
                    Messages.Message(T("OrderedWork.Equipment.PrimaryEquipNothing",
                        "No primary equipment change."), MessageTypeDefOf.RejectInput, false);
                }
                else
                {
                    Messages.Message(T("OrderedWork.Equipment.EquipNothing",
                        "No active equipment plan."), MessageTypeDefOf.RejectInput, false);
                }
            }
            Rect card = rows.Next(Mathf.Min(UiCard.RowHeight(true), Mathf.Max(44f, rows.Remaining.height)));
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Widgets.DrawBox(card, 1);
            bool primarySelected = addableMode == AddableMode.Primary;
            bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
            if (hovered)
            {
                Color previousHover = GUI.color;
                GUI.color = UiColors.AvailableHighlight;
                Widgets.DrawBox(UiInset.All(card, 3f), 1);
                GUI.color = previousHover;
            }
            if (primarySelected)
            {
                Color previousHover = GUI.color;
                GUI.color = UiColors.SelectionGreen;
                Widgets.DrawBox(card, 2);
                GUI.color = previousHover;
            }
            if (primaryForced)
            {
                Color previousHover = GUI.color;
                GUI.color = UiColors.Forced;
                Widgets.DrawBox(card.ExpandedBy(2f), 2);
                GUI.color = previousHover;
            }
            else if (primaryMismatch)
            {
                Color previousHover = GUI.color;
                GUI.color = UiColors.WarningText;
                Widgets.DrawBox(card.ExpandedBy(2f), 2);
                GUI.color = previousHover;
            }

            Rect iconRect = new Rect(card.x + 6f, card.y + 5f, 38f,
                Mathf.Max(34f, card.height - 10f));
            if (primary != null)
            {
                Widgets.ThingIcon(iconRect, primary, 1f, null, false, 1f, false);
            }
            else if (pending != null)
            {
                Widgets.ThingIcon(iconRect, pending, 0.35f, null, false, 1f, false);
            }

            Rect ghostRect = new Rect(card.xMax - 38f, card.y + 6f, 32f,
                Mathf.Max(28f, card.height - 12f));
            if (primary != null && pending != null)
            {
                Widgets.ThingIcon(ghostRect, pending, 0.35f, null, false, 1f, false);
            }

            float textX = iconRect.xMax + 8f;
            float textRight = primary != null ? ghostRect.x : card.xMax - 6f;
            float textWidth = Mathf.Max(0f, textRight - textX - 4f);
            string quality = QualityLabel(display);
            string durability = display != null
                ? display.HitPoints + "/" + display.MaxHitPoints
                : "—";
            Widgets.Label(new Rect(textX, card.y + 4f, textWidth, 22f), quality);
            Widgets.Label(new Rect(textX, card.y + 24f, textWidth, 20f), durability);

            string tooltip = T("OrderedWork.Equipment.PrimaryWeapon", "Primary weapon")
                + ": " + (primary?.LabelCap.ToString() ?? T("OrderedWork.Equipment.None", "None"));
            if (primary != null)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Quality", "Quality") + ": "
                    + QualityLabel(primary)
                    + "\n" + T("OrderedWork.Equipment.Metadata.Material", "Material") + ": "
                    + (primary.Stuff?.LabelCap.ToString() ?? "—")
                    + "\n" + T("OrderedWork.Equipment.Durability", "Durability") + ": "
                    + primary.HitPoints + "/" + primary.MaxHitPoints
                    + (string.IsNullOrEmpty(BiocodedLine(primary))
                        ? ""
                        : "\n" + BiocodedLine(primary));
            }
            if (pending != null)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Equipping", "Equipping") + ": "
                    + pending.LabelCap;
            }
            if (forcedDef != null)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.PrimaryForced", "Forced primary")
                    + ": " + DefLabel(forcedDef);
            }
            TooltipHandler.TipRegion(card, tooltip);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
            {
                OpenPrimaryMenu(display, weaponOrder, forcedDef);
                Event.current.Use();
                return;
            }
            if (Widgets.ButtonInvisible(card))
            {
                ToggleAddableMode(AddableMode.Primary);
            }
        }

        private void OpenPrimaryMenu(ThingWithComps? primary,
            PawnWorkOrder? entry, string? forcedDef)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            bool forced = forcedDef != null
                && (primary == null
                    || string.Equals(forcedDef, primary.def.defName, StringComparison.Ordinal));
            if (entry != null && (primary != null || forcedDef != null))
            {
                string forceTarget = primary?.def.defName ?? forcedDef!;
                options.Add(new FloatMenuOption(
                    forced
                        ? T("OrderedWork.Equipment.UnforcePrimary", "Unforce primary")
                        : T("OrderedWork.Equipment.ForcePrimary", "Force primary"),
                    delegate
                    {
                        SetPrimaryForced(entry, forceTarget, !forced);
                    }));
            }
            if (primary != null)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.MovePrimaryToInventory", "Move to inventory"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropPrimary(pawn, true))
                        {
                            Messages.Message(T("OrderedWork.Equipment.PrimaryActionFailed",
                                "Could not move the primary weapon."), MessageTypeDefOf.RejectInput, false);
                        }
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.InfoCard", "Info card"),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_InfoCard(primary, null));
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.DropPrimary", "Drop on the ground"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropPrimary(pawn, false))
                        {
                            Messages.Message(T("OrderedWork.Equipment.PrimaryActionFailed",
                                "Could not drop the primary weapon."), MessageTypeDefOf.RejectInput, false);
                        }
                    }));
            }
            else
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.None", "None"), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SetPrimaryForced(PawnWorkOrder entry, string defName, bool forced)
        {
            PrimaryEquipmentPolicy.SetLocked(entry, forced ? defName : null);
            InventoriesChanged();
        }

    }
}

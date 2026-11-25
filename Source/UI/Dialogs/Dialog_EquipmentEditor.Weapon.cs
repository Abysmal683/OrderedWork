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
    public sealed partial class Dialog_EquipmentEditor
    {        private void DrawWeapon(Rect area)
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
    }
}

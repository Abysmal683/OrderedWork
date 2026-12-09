using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Services;
using OrderedWork.UI;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork
{
    public partial class OrderedWorkMod : Mod
    {
        private static void DrawLogCategory(Listing_Standard list, string key, string fallback,
            OrderedWorkLogCategory category)
        {
            bool enabled = (Settings.logCategories & (int)category) != 0;
            bool previous = enabled;
            list.CheckboxLabeled(ConfigText(key, fallback), ref enabled);
            if (enabled != previous)
            {
                Settings.logCategories = enabled
                    ? Settings.logCategories | (int)category
                    : Settings.logCategories & ~(int)category;
            }
        }
        private void DrawGeneralTab(Listing_Standard list)
        {
            if (DrawCollapsibleSection(list, "general-core",
                ConfigText("OrderedWork.Config.General.CoreSection", "Core settings")))
            {
                list.Label(ConfigText("OrderedWork.Config.General.RestartNotice",
                    "Ordered Work (Core) - changes apply on restart."));
                string version = Content != null && Content.ModMetaData != null
                    ? Content.ModMetaData.ModVersion
                    : ConfigText("OrderedWork.Config.General.Unknown", "unknown");
                list.Label(string.Format(ConfigText("OrderedWork.Config.General.Version", "Mod version: {0}"), version));
                list.Gap(6f);
                list.CheckboxLabeled(
                    ConfigText("OrderedWork.Config.General.AutoRecommend", "Auto recommend new colony"),
                    ref Settings.autoRecommendNewColony,
                    ConfigText("OrderedWork.Config.General.AutoRecommendTip", "On: new/default colonies and new pawns get a skill recommendation applied. Off: copy the current vanilla order instead; the top Recommend button still works."));
                list.CheckboxLabeled(
                    ConfigText("OrderedWork.Config.General.AutoHideScrollbars", "Auto-hide scrollbars"),
                    ref Settings.autoHideScrollbars,
                    ConfigText("OrderedWork.Config.General.AutoHideScrollbarsTip", "Show Work Control scrollbars only while hovering or scrolling, so the matrix keeps its space."));
                list.CheckboxLabeled(
                    ConfigText("OrderedWork.Config.General.KeepDestroyed", "Keep orders for destroyed pawns"),
                    ref Settings.keepDestroyedPawnOrders,
                    ConfigText("OrderedWork.Config.General.KeepDestroyedTip", "Off: remove the pawn entry when the game no longer remembers it. On: keep it for mods that can return fully deleted pawns."));
            }
            list.Gap(12f);

            if (DrawCollapsibleSection(list, "general-equipment",
                ConfigText("OrderedWork.Config.General.EquipmentSection", "Equipment system")))
            {
                list.CheckboxLabeled(
                    ConfigText("OrderedWork.Config.General.EquipmentEnabled", "Enable equipment system"),
                    ref Settings.equipmentEnabled,
                    ConfigText("OrderedWork.Config.General.EquipmentEnabledTip", "Off: hides the equipment UI and skips equipment jobs. Use this to avoid conflicts with other apparel/loadout mods."));
                if (Settings.equipmentEnabled)
                {
                    list.CheckboxLabeled(
                        ConfigText("OrderedWork.Config.General.EquipmentIdleWholeMap",
                            "Search whole map outside work"),
                        ref Settings.equipmentIdleWholeMap,
                        ConfigText("OrderedWork.Config.General.EquipmentIdleWholeMapTip",
                            "On: idle/autonomous equipment search may use the whole map. Off: it stays in the configured local area. Work and anchors always use their local search areas."));
                    Rect radiusRect = list.GetRect(24f);
                    Settings.equipmentSearchRadius = Mathf.RoundToInt(Widgets.HorizontalSlider(
                        radiusRect,
                        Settings.equipmentSearchRadius,
                        5f,
                        80f,
                        true,
                        string.Format(ConfigText("OrderedWork.Config.General.EquipmentRadius", "Search radius: {0}"), Settings.equipmentSearchRadius)));
                    Rect anchorMarginRect = list.GetRect(24f);
                    Settings.equipmentAnchorSearchMarginPercent =
                        Mathf.RoundToInt(Widgets.HorizontalSlider(
                            anchorMarginRect,
                            Settings.equipmentAnchorSearchMarginPercent,
                            0f,
                            100f,
                            true,
                            string.Format(ConfigText(
                                "OrderedWork.Config.General.EquipmentAnchorSearchMargin",
                                "Anchor search margin: +{0}% (range {1})"),
                                Settings.equipmentAnchorSearchMarginPercent,
                                Mathf.RoundToInt(
                                    Settings.equipmentSearchRadius
                                    * (100 + Settings.equipmentAnchorSearchMarginPercent)
                                    / 100f))));
                    Rect anchorCountRect = list.GetRect(24f);
                    Settings.equipmentAnchorSearchCount = Mathf.RoundToInt(
                        Widgets.HorizontalSlider(
                            anchorCountRect,
                            Settings.equipmentAnchorSearchCount,
                            1f,
                            10f,
                            true,
                            string.Format(ConfigText(
                                "OrderedWork.Config.General.EquipmentAnchorSearchCount",
                                "Anchors explored: {0}"),
                                Settings.equipmentAnchorSearchCount)));
                    list.CheckboxLabeled(
                        ConfigText("OrderedWork.Config.General.AllowMeleeUnarmedHunting",
                            "Allow melee/unarmed hunting"),
                        ref Settings.allowMeleeUnarmedHunting,
                        ConfigText("OrderedWork.Config.General.AllowMeleeUnarmedHuntingTip",
                            "Lets hunters without a valid ranged weapon accept hunt jobs so pre-work can equip the WorkType hunting weapon, or hunt empty-handed if none exists."));
                    list.CheckboxLabeled(
                        ConfigText("OrderedWork.Config.General.EquipmentDeferWeaponsToSidearms",
                            "Let Simple Sidearms choose primary weapon/tool"),
                        ref Settings.equipmentDeferWeaponsToSidearms,
                        ConfigText("OrderedWork.Config.General.EquipmentDeferWeaponsToSidearmsTip",
                            "When Simple Sidearms is loaded, Ordered Work keeps the requirement and lets Simple Sidearms choose the weapon or tool in hand. Without Simple Sidearms, the normal Ordered Work primary rules apply."));
                    list.CheckboxLabeled(
                        ConfigText("OrderedWork.Config.General.EquipmentAnchorOverlapWarning",
                            "Warn about overlapping dressing anchors"),
                        ref Settings.equipmentAnchorOverlapWarning,
                        ConfigText("OrderedWork.Config.General.EquipmentAnchorOverlapWarningTip",
                            "Shows a persistent alert when two anchors share a WorkType and are close enough to compete. Turn off to hide the alert."));
                    list.CheckboxLabeled(
                        ConfigText("OrderedWork.Config.General.EquipmentDebugSearchAreas",
                            "Show dressing search areas"),
                        ref Settings.equipmentDebugSearchAreas,
                        ConfigText("OrderedWork.Config.General.EquipmentDebugSearchAreasTip",
                            "Draw the work and dressing search radii for debugging."));
                    list.CheckboxLabeled(
                        ConfigText("OrderedWork.Config.General.EquipmentDragGap",
                            "Show apparel drag gap"),
                        ref Settings.equipmentApparelDragGap,
                        ConfigText("OrderedWork.Config.General.EquipmentDragGapTip",
                            "On: reserve an empty slot while dragging. Off: show an insertion line only."));
                    list.CheckboxLabeled(
                        ConfigText("OrderedWork.Config.General.LockManualPrimary",
                            "Lock manually equipped primary"),
                        ref Settings.lockManualPrimary,
                        ConfigText("OrderedWork.Config.General.LockManualPrimaryTip",
                            "On: manually equipping a primary from Addable or direct equip locks that weapon against automatic primary changes. Off: manual equip leaves the current primary plan unchanged."));
                }
                else
                {
                    list.Label(ConfigText("OrderedWork.Config.General.EquipmentSearchDisabled",
                        "Search area is inactive while the equipment system is disabled."));
                }
            }

            if (DrawCollapsibleSection(list, "general-profiles",
                ConfigText("OrderedWork.Config.General.ProfilesSection", "Profiles")))
            {
                profilesPanel.Draw(list, Settings, activeProfileName,
                    delegate(string profile) { activeProfileName = profile; },
                    profileStatus,
                    delegate(string message) { profileStatus = message; },
                    PersistLivePending);
            }
            list.Gap(12f);

            if (DrawCollapsibleSection(list, "general-diagnostics",
                ConfigText("OrderedWork.Config.General.DiagnosticsSection", "Diagnostics")))
            {
                list.Label(ConfigText("OrderedWork.Config.General.LogCategories", "Log categories (Player.log):"));
                DrawLogCategory(list, "OrderedWork.Config.General.LogWorkControl", "Work Control", OrderedWorkLogCategory.WorkControl);
                DrawLogCategory(list, "OrderedWork.Config.General.LogSchedule", "Schedule / focus", OrderedWorkLogCategory.Schedule);
                DrawLogCategory(list, "OrderedWork.Config.General.LogStores", "Stores", OrderedWorkLogCategory.Stores);
                DrawLogCategory(list, "OrderedWork.Config.General.LogPassion", "Passion / VSE", OrderedWorkLogCategory.Passion);
                DrawLogCategory(list, "OrderedWork.Config.General.LogEquipment", "Equipment / anchors", OrderedWorkLogCategory.Equipment);
                DrawLogCategory(list, "OrderedWork.Config.General.LogConfig", "Config mod", OrderedWorkLogCategory.Config);
                DrawLogCategory(list, "OrderedWork.Config.General.LogHarmony", "Harmony", OrderedWorkLogCategory.Harmony);
                list.Gap(4f);
                list.Label(ConfigText("OrderedWork.Config.General.DenseInfo", "Technical spike: writes dense rank 1..N to free colonists and logs the result."));
                if (Find.CurrentMap == null)
                {
                    list.Label(ConfigText("OrderedWork.Config.General.LoadColony", "Load a colony to run the dense-rank test."));
                }
                else if (UiButtonBar.Button(list.GetRect(28f),
                    ConfigText("OrderedWork.Config.General.DenseButton", "Test dense rank on colonists (log)"), true,
                    ConfigText("OrderedWork.Config.General.DenseButtonTip", "Run the dense-rank technical spike.")))
                {
                    ApplyTestDenseRank();
                }
            }
            list.Gap(12f);

            if (DrawCollapsibleSection(list, "general-danger",
                ConfigText("OrderedWork.Config.General.DangerSection", "Danger zone")))
            {
                list.Label(ConfigText("OrderedWork.Config.General.ResetInfo", "Reset the mod configuration without touching pawn 1..N priorities."));
                if (!confirmResetAll)
                {
                    if (UiButtonBar.Button(list.GetRect(28f),
                        ConfigText("OrderedWork.Config.General.ResetButton", "Reset config mod all"), true,
                        ConfigText("OrderedWork.Config.General.ResetTip", "Reset all Ordered Work configuration.")))
                    {
                        confirmResetAll = true;
                    }
                }
                else
                {
                    list.Label(ConfigText("OrderedWork.Config.General.ResetConfirmInfo", "This clears UI settings, colors, toggles, passion weights and drafts, and rebuilds the active profile from reference.json. Other profile, pending and reference files are not deleted. Pawn work priorities are not touched."));
                    if (UiButtonBar.Button(list.GetRect(28f),
                        ConfigText("OrderedWork.Config.General.ResetConfirm", "Confirm reset config mod all"), true,
                        ConfigText("OrderedWork.Config.General.ResetConfirmTip", "Confirm the full configuration reset."), UiColors.ConfirmDanger))
                    {
                        ResetAllSettings();
                        confirmResetAll = false;
                    }
                    if (UiButtonBar.Button(list.GetRect(28f),
                        ConfigText("OrderedWork.Config.General.CancelReset", "Cancel reset"), true,
                        ConfigText("OrderedWork.Config.General.CancelResetTip", "Cancel the pending configuration reset.")))
                    {
                        confirmResetAll = false;
                    }
                }
            }

            list.Gap(64f);
            list.Label(ConfigText("OrderedWork.Config.General.BackupWarning", "No work type or giver is ever deleted. Back up your save before applying."));
        }
    }
}

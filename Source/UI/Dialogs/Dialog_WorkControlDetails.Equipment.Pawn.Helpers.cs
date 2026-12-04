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
    {
        private static string QualityLabel(Thing? thing)
        {
            return thing != null && thing.TryGetQuality(out QualityCategory quality)
                ? QualityUtility.GetLabel(quality).CapitalizeFirst()
                : "—";
        }

        private static string ApparelDetails(Apparel apparel)
        {
            return ThingDetails(apparel);
        }

        private static string ThingDetails(Thing thing)
        {
            List<string> parts = new List<string>();
            if (thing.TryGetQuality(out QualityCategory quality))
            {
                parts.Add(QualityUtility.GetLabel(quality).CapitalizeFirst());
            }
            if (thing is Book book && !string.IsNullOrWhiteSpace(book.Title))
            {
                parts.Add(book.Title);
            }
            if (thing.Stuff != null)
            {
                parts.Add(thing.Stuff.LabelCap.ToString());
            }
            if (thing is Apparel apparel)
            {
                parts.Add("Armor S " + apparel.GetStatValue(StatDefOf.ArmorRating_Sharp)
                    .ToString("0.###"));
                parts.Add("B " + apparel.GetStatValue(StatDefOf.ArmorRating_Blunt)
                    .ToString("0.###"));
                parts.Add("H " + apparel.GetStatValue(StatDefOf.ArmorRating_Heat)
                    .ToString("0.###"));
                parts.Add("Comfort " + ApparelComparer.Comfort(apparel).ToString("0.0"));
            }
            if (thing is ThingWithComps weapon && weapon.def.IsRangedWeapon)
            {
                parts.Add("DPS " + WeaponComparer.Dps(weapon).ToString("0.0"));
                parts.Add("Acc " + WeaponComparer.Accuracy(weapon).ToString("0.00"));
                parts.Add("AP " + WeaponComparer.Penetration(weapon).ToString("0.00"));
                parts.Add("Range " + WeaponComparer.Range(weapon).ToString("0.00"));
            }
            else if (thing is ThingWithComps melee && melee.def.IsMeleeWeapon)
            {
                parts.Add("DPS " + WeaponComparer.Dps(melee).ToString("0.0"));
            }
            if (thing.def.useHitPoints && thing.MaxHitPoints > 0)
            {
                parts.Add(thing.HitPoints + "/" + thing.MaxHitPoints);
            }
            return string.Join(" · ", parts);
        }

        private static string AddableTooltip(Thing thing)
        {
            string text = thing.LabelCap.ToString();
            if (thing is Book book)
            {
                if (!string.IsNullOrWhiteSpace(book.Title))
                {
                    text += "\n" + book.Title;
                }
                if (!string.IsNullOrWhiteSpace(book.DescriptionDetailed))
                {
                    text += "\n" + book.DescriptionDetailed;
                }
                string inspect = book.GetInspectString();
                if (!string.IsNullOrWhiteSpace(inspect))
                {
                    text += "\n" + inspect;
                }
            }
            return text + "\n" + ThingDetails(thing);
        }

        private static string SummarySectionLabel(string section)
        {
            return section switch
            {
                "General" => T("OrderedWork.Equipment.Metadata.Section.General", "General benefits"),
                "Features" => T("OrderedWork.Equipment.Metadata.Section.Features", "Features"),
                "Body" => T("OrderedWork.Equipment.Metadata.Section.Body", "Body parts"),
                _ => section
            };
        }

        private string AddableContextLabel()
        {
            if (addableMode == AddableMode.Primary)
            {
                return T("OrderedWork.Equipment.Weapons", "Weapons");
            }
            if (addableMode == AddableMode.Inventory)
            {
                return T("OrderedWork.Equipment.Inventory", "Inventory");
            }
            if (addableMode == AddableMode.CellFilter)
            {
                return SelectedCellsLabel();
            }
            return T("OrderedWork.Equipment.Apparel", "Apparel");
        }

        private string SelectedCellsLabel()
        {
            if (selectedPawnCells.Count == 0)
            {
                return T("OrderedWork.Equipment.AllCells", "All cells");
            }
            if (selectedPawnCells.Count == 1)
            {
                return CellName(selectedPawnCells.First());
            }
            return string.Format(T("OrderedWork.Equipment.CellCount", "{0} cells"),
                selectedPawnCells.Count);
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

        private static string CellName(ApparelSlotKey cell)
        {
            return RowLabel(cell.BodyPartGroupDefName) + " · " + LayerLabel(cell.ApparelLayerDefName);
        }

        private static string RowLabel(string defName)
        {
            BodyPartGroupDef? def = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string LayerLabel(string defName)
        {
            ApparelLayerDef? def = DefDatabase<ApparelLayerDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string DefLabel(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

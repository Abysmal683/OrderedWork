using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.UI;
using RimWorld;
using Verse;

namespace OrderedWork
{
    public partial class OrderedWorkMod : Mod
    {
        internal void AssignWorkTypeEquipmentSet(WorkTypeDef type, string setId)
        {
            if (type == null)
            {
                return;
            }

            WorkConfigProfile? profile = WorkConfigStore.LoadEditingProfile(activeProfileName);
            if (profile == null)
            {
                return;
            }

            if (!profile.WorkTypes.TryGetValue(type.defName, out WorkTypeConfig? config) || config == null)
            {
                config = new WorkTypeConfig { Label = type.labelShort };
                profile.WorkTypes[type.defName] = config;
            }

            config.EquipmentSetId = setId ?? "";
            CommitProfile(profile);
        }

        internal void CreateWorkTypeEquipmentSet(WorkTypeDef type)
        {
            if (type == null)
            {
                return;
            }

            string baseName = type.labelShort + " equipment";
            string name = baseName;
            int suffix = 2;
            List<EquipmentSet> existing = EquipmentSetStore.LoadAll();
            while (existing.Any(set => string.Equals(set.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                name = baseName + " " + suffix;
                suffix++;
            }

            EquipmentSet created = new EquipmentSet
            {
                Name = name,
                Role = EquipmentSetRole.WorkType,
                WorkTypeDefName = type.defName
            };
            if (!EquipmentSetStore.Save(created))
            {
                Messages.Message(ConfigText("OrderedWork.Equipment.Editor.SaveFailed",
                    "The equipment set could not be saved."), MessageTypeDefOf.RejectInput, false);
                return;
            }

            AssignWorkTypeEquipmentSet(type, created.Id);
            Find.WindowStack.Add(new Dialog_EquipmentEditor(this, created.Id));
        }

        internal bool DeleteEquipmentSet(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || !EquipmentSetStore.Delete(id))
            {
                return false;
            }

            WorkConfigProfile? profile = WorkConfigStore.LoadEditingProfile(activeProfileName);
            if (profile != null)
            {
                bool changed = false;
                foreach (WorkTypeConfig config in profile.WorkTypes.Values)
                {
                    if (config != null && string.Equals(config.EquipmentSetId, id, StringComparison.Ordinal))
                    {
                        config.EquipmentSetId = "";
                        changed = true;
                    }
                }
                if (changed)
                {
                    CommitProfile(profile);
                }
            }
            return true;
        }
    }
}

using System.Collections.Generic;
using Verse;

namespace OrderedWork.Data
{
    public sealed class DressingAnchorSettings : IExposable
    {
        public const int UnknownMapId = -1;

        public int mapUniqueId = UnknownMapId;
        public int thingId;
        public int radius;
        public bool allowCleanupDrop;
        public List<string> workTypes = new List<string>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref mapUniqueId, "mapUniqueId", UnknownMapId);
            Scribe_Values.Look(ref thingId, "thingId", 0);
            Scribe_Values.Look(ref radius, "radius", 0);
            Scribe_Values.Look(ref allowCleanupDrop, "allowCleanupDrop", false);
            Scribe_Collections.Look(ref workTypes, "workTypes", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars && workTypes == null)
            {
                workTypes = new List<string>();
            }
        }
    }
}
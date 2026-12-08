using System.Collections.Generic;
using Verse;

namespace OrderedWork.Data
{
    public sealed class DressingAnchorSettings : IExposable
    {
        public int thingId;
        public List<string> workTypes = new List<string>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref thingId, "thingId", 0);
            Scribe_Collections.Look(ref workTypes, "workTypes", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars && workTypes == null)
            {
                workTypes = new List<string>();
            }
        }
    }
}
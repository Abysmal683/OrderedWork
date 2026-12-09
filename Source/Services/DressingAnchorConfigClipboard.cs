using System.Collections.Generic;
using OrderedWork.Data;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>Session-only copy/paste buffer for one anchor page.</summary>
    internal static class DressingAnchorConfigClipboard
    {
        private sealed class Snapshot
        {
            public int Radius;
            public bool AllowCleanupDrop;
            public List<string> WorkTypes = new List<string>();
        }

        private static Snapshot? copied;

        internal static bool HasValue => copied != null;

        internal static void Copy(Thing anchor)
        {
            DressingAnchorSettings? settings = DressingAnchorService.Get(anchor);
            if (settings == null)
            {
                return;
            }
            copied = new Snapshot
            {
                Radius = settings.radius,
                AllowCleanupDrop = settings.allowCleanupDrop,
                WorkTypes = settings.workTypes != null
                    ? new List<string>(settings.workTypes)
                    : new List<string>()
            };
        }

        internal static bool TryPaste(Thing anchor)
        {
            if (copied == null)
            {
                return false;
            }
            DressingAnchorSettings? settings = DressingAnchorService.Get(anchor);
            if (settings == null)
            {
                return false;
            }
            settings.radius = copied.Radius;
            settings.allowCleanupDrop = copied.AllowCleanupDrop;
            settings.workTypes = new List<string>(copied.WorkTypes);
            return true;
        }
    }
}

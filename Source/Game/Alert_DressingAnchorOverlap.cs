using System.Collections.Generic;
using System.Linq;
using System.Text;
using OrderedWork.Data;
using OrderedWork.Localization;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    public class Alert_DressingAnchorOverlap : Alert
    {
        private const string LabelKey = "OrderedWork.Alert.DressingAnchorOverlap.Label";
        private const string ExplanationKey = "OrderedWork.Alert.DressingAnchorOverlap.Explanation";
        private const string LineKey = "OrderedWork.Alert.DressingAnchorOverlap.Line";
        private const string AllWorkTypesKey = "OrderedWork.Alert.DressingAnchorOverlap.AllWorkTypes";

        public override string GetLabel()
        {
            return OrderedWorkText.T(LabelKey, "Overlapping dressing anchors");
        }

        public override AlertReport GetReport()
        {
            if (OrderedWorkMod.Settings?.equipmentEnabled != true
                || !OrderedWorkMod.Settings.equipmentAnchorOverlapWarning)
            {
                return AlertReport.Inactive;
            }

            List<Thing> anchors = DressingAnchorService.FindOverlappingAnchors();
            if (anchors.Count == 0)
            {
                return AlertReport.Inactive;
            }
            return new AlertReport
            {
                active = true,
                culpritsThings = anchors
            };
        }

        public override TaggedString GetExplanation()
        {
            List<Thing> anchors = DressingAnchorService.FindOverlappingAnchors();
            if (anchors.Count == 0)
            {
                return new TaggedString("");
            }

            StringBuilder lines = new StringBuilder();
            foreach (Thing anchor in anchors)
            {
                if (lines.Length > 0)
                {
                    lines.AppendLine();
                }
                lines.Append(string.Format(
                    OrderedWorkText.T(LineKey, "{0} at {1} — {2}"),
                    anchor.LabelCap,
                    anchor.Position.x + ", " + anchor.Position.z,
                    WorkTypeSummary(anchor)));
            }

            return new TaggedString(string.Format(
                OrderedWorkText.T(ExplanationKey,
                    "These anchors share a WorkType and are close enough to compete:\n{0}\n\nOnly one anchor is used for a search. Move one, remove it, or change its WorkTypes."),
                lines));
        }

        private static string WorkTypeSummary(Thing anchor)
        {
            DressingAnchorSettings? settings = DressingAnchorService.Get(anchor);
            List<string>? workTypes = settings?.workTypes;
            if (workTypes == null || workTypes.Count == 0)
            {
                return OrderedWorkText.T(AllWorkTypesKey, "all WorkTypes");
            }
            return string.Join(", ", workTypes.Select(WorkTypeLabel));
        }

        private static string WorkTypeLabel(string defName)
        {
            WorkTypeDef? workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(defName);
            return workType != null ? workType.labelShort : defName;
        }
    }
}

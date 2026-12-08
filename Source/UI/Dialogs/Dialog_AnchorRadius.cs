using OrderedWork.Localization;
using OrderedWork.Services;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class Dialog_AnchorRadius : Window
    {
        private readonly Thing anchor;

        public Dialog_AnchorRadius(Thing anchor)
        {
            this.anchor = anchor;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnAccept = false;
            closeOnCancel = true;
            optionalTitle = T("OrderedWork.Equipment.DressingAnchorRadiusTitle",
                "Dressing anchor radius");
        }

        public override Vector2 InitialSize => new Vector2(360f, 160f);

        public override void DoWindowContents(Rect inRect)
        {
            int current = DressingAnchorService.RadiusFor(anchor);
            int next = Mathf.RoundToInt(Widgets.HorizontalSlider(
                new Rect(inRect.x, inRect.y + 6f, inRect.width, 24f),
                current,
                5f,
                80f,
                true,
                string.Format(
                    T("OrderedWork.Equipment.DressingAnchorRadiusSlider",
                        "Search radius: {0}"),
                    current)));
            if (next != current)
            {
                DressingAnchorService.SetRadius(anchor, next);
            }

            int defaultRadius = OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius;
            if (Widgets.ButtonText(
                new Rect(inRect.x, inRect.y + 48f, inRect.width, 30f),
                string.Format(
                    T("OrderedWork.Equipment.DressingAnchorUseDefaultRadius",
                        "Use default radius ({0})"),
                    defaultRadius)))
            {
                DressingAnchorService.SetRadius(anchor, 0);
                Close();
            }

            Widgets.Label(
                new Rect(inRect.x, inRect.y + 88f, inRect.width, 30f),
                T("OrderedWork.Equipment.DressingAnchorLivePreview",
                    "Changes apply immediately and are saved with the anchor."));
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}

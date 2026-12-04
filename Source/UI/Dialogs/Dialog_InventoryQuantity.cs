using System;
using OrderedWork.Localization;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class Dialog_InventoryQuantity : Window
    {
        private readonly int maximum;
        private readonly Action<int> confirm;
        private int value;

        internal Dialog_InventoryQuantity(int maximum, Action<int> confirm)
        {
            this.maximum = Mathf.Max(1, maximum);
            value = this.maximum;
            this.confirm = confirm;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = true;
            doCloseX = true;
        }

        public override Vector2 InitialSize => new Vector2(320f, 150f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 30f),
                OrderedWorkText.T("OrderedWork.Equipment.QuantityTitle", "Quantity"));
            Text.Font = GameFont.Small;

            float slider = value;
            slider = Widgets.HorizontalSlider(new Rect(0f, 42f, inRect.width, 24f),
                slider, 1f, maximum, true, "x" + value, "1", maximum.ToString(), 1f);
            value = Mathf.Clamp(Mathf.RoundToInt(slider), 1, maximum);

            Widgets.Label(new Rect(0f, 72f, inRect.width, 24f),
                OrderedWorkText.T("OrderedWork.Equipment.QuantityHint",
                    "Choose the amount to take."));

            if (Widgets.ButtonText(new Rect(0f, inRect.height - 34f, 140f, 28f),
                OrderedWorkText.T("OrderedWork.Equipment.QuantityAccept", "Take")))
            {
                int result = value;
                Close();
                confirm(result);
            }
            if (Widgets.ButtonText(new Rect(inRect.width - 140f, inRect.height - 34f,
                140f, 28f), OrderedWorkText.T("OrderedWork.Equipment.QuantityCancel", "Cancel")))
            {
                Close();
            }
        }
    }
}
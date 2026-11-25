using System;
using OrderedWork.Localization;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class Dialog_EquipmentUnsaved : Window
    {
        private readonly Func<bool> save;
        private readonly Action discard;
        private readonly Action cancel;
        private readonly Action completed;

        public Dialog_EquipmentUnsaved(Func<bool> save, Action discard, Action cancel, Action completed)
        {
            this.save = save;
            this.discard = discard;
            this.cancel = cancel;
            this.completed = completed;
            doCloseX = false;
            doCloseButton = false;
            resizeable = false;
            draggable = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize => new Vector2(460f, 190f);

        public override bool OnCloseRequest()
        {
            cancel?.Invoke();
            return true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            UiPanel.Draw(UiInset.All(inRect, 6f), UiColors.EmptyColumn, delegate(Rect content)
            {
                UiRows rows = new UiRows(content, 28f, 8f);
                Text.Font = GameFont.Medium;
                Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Editor.UnsavedTitle", "Unsaved changes"));
                Text.Font = GameFont.Small;
                Widgets.Label(rows.Next(36f), OrderedWorkText.T("OrderedWork.Equipment.Editor.UnsavedHint",
                    "Save this set, discard the changes, or cancel."));
                Rect buttons = rows.Next(30f);
                Rect[] cells = UiFlex.Columns(buttons, 8f, 1f, 1f, 1f);
                if (UiButtonBar.Button(cells[0], OrderedWorkText.T("OrderedWork.Common.Save", "Save")))
                {
                    if (save != null && save())
                    {
                        completed?.Invoke();
                        Close();
                    }
                }
                if (UiButtonBar.Button(cells[1], OrderedWorkText.T("OrderedWork.Equipment.Editor.Discard", "Discard")))
                {
                    discard?.Invoke();
                    completed?.Invoke();
                    Close();
                }
                if (UiButtonBar.Button(cells[2], OrderedWorkText.T("OrderedWork.Common.Cancel", "Cancel")))
                {
                    cancel?.Invoke();
                    Close();
                }
            });
        }
    }
}

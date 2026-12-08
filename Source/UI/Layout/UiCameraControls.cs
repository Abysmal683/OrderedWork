using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    internal static class UiCameraControls
    {
        private static readonly FieldInfo? RootPosField =
            typeof(CameraDriver).GetField("rootPos",
                BindingFlags.Instance | BindingFlags.NonPublic);
        private static int handledFrame = -1;

        internal static void HandlePanZoom()
        {
            CameraDriver? driver = Find.CameraDriver;
            if (driver == null || RootPosField == null
                || !string.IsNullOrEmpty(GUI.GetNameOfFocusedControl())
                || handledFrame == Time.frameCount)
            {
                return;
            }
            handledFrame = Time.frameCount;
            if (RootPosField.GetValue(driver) is not Vector3 position)
            {
                return;
            }
            float speed = driver.RootSize * Time.unscaledDeltaTime;
            bool changed = false;
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Up))
            {
                position += Vector3.forward * speed;
                changed = true;
            }
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Down))
            {
                position += Vector3.back * speed;
                changed = true;
            }
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Left))
            {
                position += Vector3.left * speed;
                changed = true;
            }
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapDolly_Right))
            {
                position += Vector3.right * speed;
                changed = true;
            }
            float rootSize = driver.RootSize;
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapZoom_In))
            {
                rootSize *= Mathf.Pow(0.92f, Time.unscaledDeltaTime * 12f);
                changed = true;
            }
            if (UiKeyBindings.IsDown(KeyBindingDefOf.MapZoom_Out))
            {
                rootSize *= Mathf.Pow(1.08f, Time.unscaledDeltaTime * 12f);
                changed = true;
            }
            if (changed)
            {
                driver.SetRootPosAndSize(position,
                    Mathf.Clamp(rootSize, 1f, 100f));
            }
        }
    }
}
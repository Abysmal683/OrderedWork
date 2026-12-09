namespace OrderedWork.Services
{
    /// <summary>Equipment probes are opt-in through the existing log category.</summary>
    internal static class EquipmentDiagnostics
    {
        internal static bool Enabled =>
            OrderedWorkMod.Settings != null
            && (OrderedWorkMod.Settings.logCategories
                & (int)OrderedWorkLogCategory.Equipment) != 0;

        internal static void Log(string message)
        {
            OrderedWorkMod.DebugLog(message, OrderedWorkLogCategory.Equipment);
        }
    }
}
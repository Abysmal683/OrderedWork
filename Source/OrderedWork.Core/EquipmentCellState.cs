namespace OrderedWork.Core
{
    /// <summary>Effective state of one apparel cell in the resolved plan.</summary>
    public enum EquipmentCellStateKind
    {
        None = 0,
        Direct = 1,
        Interference = 2,
        Conflict = 3,
        Alternative = 4
    }

    /// <summary>
    /// Direct coverage, interference space or a blocked conflict for one cell.
    /// Conflict carries the def that could not be placed and the blocker def.
    /// </summary>
    public sealed class EquipmentCellState
    {
        public EquipmentCellStateKind Kind { get; set; }
        public string DefName { get; set; } = "";
        public string Blocker { get; set; } = "";
    }
}

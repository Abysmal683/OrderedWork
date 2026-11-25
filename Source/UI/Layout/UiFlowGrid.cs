using UnityEngine;

namespace OrderedWork.UI.Layout
{
    /// <summary>Responsive square-card flow grid.</summary>
    public static class UiFlowGrid
    {
        public const float Gap = 6f;
        public const float MinCellSize = 54f;
        public const float MaxCellSize = 78f;

        public static int Columns(Rect area)
        {
            return Mathf.Max(1, Mathf.FloorToInt((area.width + Gap) / (MinCellSize + Gap)));
        }

        public static float CellSize(Rect area, int columns)
        {
            float available = area.width - Gap * Mathf.Max(0, columns - 1);
            return Mathf.Min(MaxCellSize, available / Mathf.Max(1, columns));
        }

        public static Rect Cell(Rect area, int index, int columns, float cellSize)
        {
            int column = index % columns;
            int row = index / columns;
            return new Rect(area.x + column * (cellSize + Gap), area.y + row * (cellSize + Gap), cellSize, cellSize);
        }

        public static float ContentHeight(int count, int columns, float cellSize)
        {
            int rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)Mathf.Max(1, columns)));
            return rows * (cellSize + Gap);
        }
    }
}

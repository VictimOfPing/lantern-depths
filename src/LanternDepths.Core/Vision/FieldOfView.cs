using System;
using LanternDepths.Core.Common;

namespace LanternDepths.Core.Vision
{
    /// <summary>
    /// Symmetric shadowcasting. Each quadrant is scanned row by row; a row covers the columns between
    /// two slopes and walls split it into narrower rows. Slopes are exact fractions, so there is no
    /// floating point error, and floor cells are only revealed when their centre lies inside the
    /// slopes. That gives the property the AI relies on: if A sees B, then B sees A.
    /// </summary>
    public static class FieldOfView
    {
        private readonly struct Slope
        {
            public readonly int Num;
            public readonly int Den; // always positive

            public Slope(int num, int den)
            {
                Num = num;
                Den = den;
            }
        }

        public static void Compute(GridPos origin, int radius, Func<GridPos, bool> blocksSight, Action<GridPos> reveal)
        {
            reveal(origin);
            for (int quadrant = 0; quadrant < 4; quadrant++)
            {
                Scan(origin, quadrant, 1, new Slope(-1, 1), new Slope(1, 1), radius, blocksSight, reveal);
            }
        }

        private static void Scan(
            GridPos origin, int quadrant, int depth, Slope start, Slope end, int radius,
            Func<GridPos, bool> blocksSight, Action<GridPos> reveal)
        {
            if (depth > radius)
            {
                return;
            }

            // Columns touched by the slopes, rounding exact halves inwards.
            int minColumn = FloorDiv(2 * depth * start.Num + start.Den, 2 * start.Den);
            int maxColumn = -FloorDiv(-(2 * depth * end.Num - end.Den), 2 * end.Den);
            bool? previousBlocked = null;

            for (int column = minColumn; column <= maxColumn; column++)
            {
                GridPos pos = ToMap(origin, quadrant, depth, column);
                bool blocked = blocksSight(pos);
                bool centreInside = column * start.Den >= depth * start.Num
                    && column * end.Den <= depth * end.Num;

                if ((blocked || centreInside) && origin.IsWithinRadius(pos, radius))
                {
                    reveal(pos);
                }

                var leftEdge = new Slope(2 * column - 1, 2 * depth);
                if (previousBlocked == true && !blocked)
                {
                    start = leftEdge;
                }

                if (previousBlocked == false && blocked)
                {
                    Scan(origin, quadrant, depth + 1, start, leftEdge, radius, blocksSight, reveal);
                }

                previousBlocked = blocked;
            }

            if (previousBlocked == false)
            {
                Scan(origin, quadrant, depth + 1, start, end, radius, blocksSight, reveal);
            }
        }

        private static GridPos ToMap(GridPos origin, int quadrant, int depth, int column) => quadrant switch
        {
            0 => new GridPos(origin.X + column, origin.Y - depth),
            1 => new GridPos(origin.X + column, origin.Y + depth),
            2 => new GridPos(origin.X + depth, origin.Y + column),
            _ => new GridPos(origin.X - depth, origin.Y + column),
        };

        /// <summary>Integer division rounding towards minus infinity (C# rounds towards zero).</summary>
        private static int FloorDiv(int a, int b)
        {
            int quotient = a / b;
            return a % b != 0 && a < 0 ? quotient - 1 : quotient;
        }
    }
}

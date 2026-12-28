using System;

namespace LanternDepths.Core.Common
{
    /// <summary>Integer cell coordinate. Y grows downwards.</summary>
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>The eight neighbours; the four orthogonal ones come first so ties favour straight lines.</summary>
        public static readonly GridPos[] Directions =
        {
            new GridPos(0, -1), new GridPos(1, 0), new GridPos(0, 1), new GridPos(-1, 0),
            new GridPos(1, -1), new GridPos(1, 1), new GridPos(-1, 1), new GridPos(-1, -1),
        };

        /// <summary>Distance in moves, where a diagonal step counts as one.</summary>
        public int DistanceTo(GridPos other) => Math.Max(Math.Abs(X - other.X), Math.Abs(Y - other.Y));

        /// <summary>
        /// Round light/vision radius. The extra "+ radius" gives nicer circles than a strict r² test.
        /// </summary>
        public bool IsWithinRadius(GridPos other, int radius)
        {
            int dx = X - other.X;
            int dy = Y - other.Y;
            return dx * dx + dy * dy <= radius * radius + radius;
        }

        public static GridPos operator +(GridPos a, GridPos b) => new GridPos(a.X + b.X, a.Y + b.Y);
        public static GridPos operator -(GridPos a, GridPos b) => new GridPos(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(GridPos a, GridPos b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(GridPos a, GridPos b) => !(a == b);

        public bool Equals(GridPos other) => this == other;
        public override bool Equals(object? obj) => obj is GridPos other && this == other;
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X}, {Y})";
    }
}

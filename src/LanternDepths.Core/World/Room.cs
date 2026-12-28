using LanternDepths.Core.Common;

namespace LanternDepths.Core.World
{
    /// <summary>Rectangle of floor cells (walls not included).</summary>
    public readonly struct Room
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;

        public Room(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public GridPos Center => new GridPos(X + Width / 2, Y + Height / 2);

        public bool Contains(GridPos pos) =>
            pos.X >= X && pos.Y >= Y && pos.X < X + Width && pos.Y < Y + Height;
    }
}

using LanternDepths.Core.Common;

namespace LanternDepths.Core.World
{
    public enum Tile : byte
    {
        Wall,
        Floor,
        DoorClosed,
        DoorOpen,
        StairsDown,
        BrazierUnlit,
        BrazierLit,
    }

    /// <summary>Terrain of one floor plus the player's memory of it (fog of war).</summary>
    public sealed class DungeonMap
    {
        private readonly Tile[] _tiles;
        private readonly bool[] _explored;

        public DungeonMap(int width, int height)
        {
            Width = width;
            Height = height;
            _tiles = new Tile[width * height];
            _explored = new bool[width * height];
        }

        public int Width { get; }
        public int Height { get; }
        public int CellCount => _tiles.Length;

        /// <summary>Reading outside the map returns a wall, so callers do not need bounds checks.</summary>
        public Tile this[GridPos pos]
        {
            get => Contains(pos) ? _tiles[IndexOf(pos)] : Tile.Wall;
            set => _tiles[IndexOf(pos)] = value;
        }

        public int IndexOf(GridPos pos) => pos.Y * Width + pos.X;
        public GridPos PositionOf(int index) => new GridPos(index % Width, index / Width);
        public bool Contains(GridPos pos) => pos.X >= 0 && pos.Y >= 0 && pos.X < Width && pos.Y < Height;

        public bool IsExplored(GridPos pos) => Contains(pos) && _explored[IndexOf(pos)];
        public void MarkExplored(GridPos pos) => _explored[IndexOf(pos)] = true;

        public bool IsWalkable(GridPos pos)
        {
            Tile tile = this[pos];
            return tile == Tile.Floor || tile == Tile.DoorClosed || tile == Tile.DoorOpen || tile == Tile.StairsDown;
        }

        public bool BlocksSight(GridPos pos)
        {
            Tile tile = this[pos];
            return tile == Tile.Wall || tile == Tile.DoorClosed;
        }

        /// <summary>
        /// True when a creature can go (or strike) from one cell to an adjacent one.
        /// Cutting corners is not allowed, and the rule is the same in both directions.
        /// </summary>
        public bool CanStep(GridPos from, GridPos to)
        {
            if (from == to || from.DistanceTo(to) != 1 || !IsWalkable(to))
            {
                return false;
            }

            bool diagonal = from.X != to.X && from.Y != to.Y;
            return !diagonal
                || (IsWalkable(new GridPos(from.X, to.Y)) && IsWalkable(new GridPos(to.X, from.Y)));
        }
    }
}

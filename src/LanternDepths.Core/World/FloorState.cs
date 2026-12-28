using System;
using System.Collections.Generic;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Vision;

namespace LanternDepths.Core.World
{
    /// <summary>An item lying on the ground.</summary>
    public sealed class FloorItem
    {
        public FloorItem(ItemId id, int count, GridPos position)
        {
            Id = id;
            Count = count;
            Position = position;
        }

        public ItemId Id { get; }
        public int Count { get; set; }
        public GridPos Position { get; }

        /// <summary>Set once the player has laid eyes on it, so it stays drawn in the fog of war.</summary>
        public bool Seen { get; set; }

        /// <summary>Dropped on purpose: auto-explore will not walk back to fetch it.</summary>
        public bool Discarded { get; set; }
    }

    /// <summary>Everything that exists on the current floor, plus what the player can see right now.</summary>
    public sealed class FloorState
    {
        /// <summary>How far an unobstructed line of sight can reach, regardless of light.</summary>
        public const int SightLimit = 12;
        public const int BrazierRadius = 5;

        private readonly bool[] _lineOfSight;
        private readonly bool[] _brazierLight;
        private readonly bool[] _visible;

        public FloorState(DungeonMap map, List<Room> rooms)
        {
            Map = map;
            Rooms = rooms;
            _lineOfSight = new bool[map.CellCount];
            _brazierLight = new bool[map.CellCount];
            _visible = new bool[map.CellCount];
        }

        public DungeonMap Map { get; }
        public List<Room> Rooms { get; }
        public List<Monster> Monsters { get; } = new List<Monster>();
        public List<FloorItem> Items { get; } = new List<FloorItem>();

        public Monster? MonsterAt(GridPos pos) => Monsters.Find(m => m.Position == pos);
        public FloorItem? ItemAt(GridPos pos) => Items.Find(i => i.Position == pos);

        /// <summary>Lit and in line of sight: the player really sees this cell.</summary>
        public bool IsVisible(GridPos pos) => Map.Contains(pos) && _visible[Map.IndexOf(pos)];

        /// <summary>Unobstructed view, even if the cell is too dark to make out.</summary>
        public bool HasLineOfSight(GridPos pos) => Map.Contains(pos) && _lineOfSight[Map.IndexOf(pos)];

        public bool IsLitByBrazier(GridPos pos) => Map.Contains(pos) && _brazierLight[Map.IndexOf(pos)];

        public int CountTiles(Tile tile) => FindTiles(tile).Count;

        public List<GridPos> FindTiles(Tile tile)
        {
            var found = new List<GridPos>();
            for (int i = 0; i < Map.CellCount; i++)
            {
                GridPos pos = Map.PositionOf(i);
                if (Map[pos] == tile) found.Add(pos);
            }

            return found;
        }

        /// <summary>
        /// A cell is visible when it has line of sight to the player AND some light reaches it,
        /// either from the lantern or from a lit brazier.
        /// </summary>
        public void UpdateVision(GridPos eye, int lanternRadius)
        {
            Array.Clear(_lineOfSight, 0, _lineOfSight.Length);
            Array.Clear(_brazierLight, 0, _brazierLight.Length);
            Array.Clear(_visible, 0, _visible.Length);

            FieldOfView.Compute(eye, SightLimit, Map.BlocksSight, p => Mark(_lineOfSight, p));
            foreach (GridPos brazier in FindTiles(Tile.BrazierLit))
            {
                FieldOfView.Compute(brazier, BrazierRadius, Map.BlocksSight, p => Mark(_brazierLight, p));
            }

            for (int i = 0; i < _visible.Length; i++)
            {
                GridPos pos = Map.PositionOf(i);
                if (_lineOfSight[i] && (_brazierLight[i] || eye.IsWithinRadius(pos, lanternRadius)))
                {
                    _visible[i] = true;
                    Map.MarkExplored(pos);
                }
            }

            foreach (FloorItem item in Items)
            {
                item.Seen |= IsVisible(item.Position);
            }
        }

        private void Mark(bool[] layer, GridPos pos)
        {
            if (Map.Contains(pos)) layer[Map.IndexOf(pos)] = true;
        }
    }
}

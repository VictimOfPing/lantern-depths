using System;
using System.Collections.Generic;
using LanternDepths.Core.Common;
using LanternDepths.Core.Pathfinding;

namespace LanternDepths.Core.World
{
    public sealed class FloorLayout
    {
        public FloorLayout(DungeonMap map, List<Room> rooms, GridPos start, GridPos goal)
        {
            Map = map;
            Rooms = rooms;
            Start = start;
            Goal = goal;
        }

        public DungeonMap Map { get; }

        /// <summary>Rooms[0] is always the room the player starts in.</summary>
        public List<Room> Rooms { get; }
        public GridPos Start { get; }

        /// <summary>The stairs, or the boss position on the last floor.</summary>
        public GridPos Goal { get; }
    }

    /// <summary>
    /// Binary space partitioning: the map is split into a tree of areas, every leaf gets a room and
    /// the two halves of every split are joined by a corridor. Joining siblings bottom-up means the
    /// whole tree ends up connected without a repair pass.
    /// </summary>
    public sealed class DungeonGenerator
    {
        public const int Width = 48;
        public const int Height = 32;
        private const int MinLeafSize = 9;

        private readonly Rng _rng;
        private readonly DungeonMap _map = new DungeonMap(Width, Height);
        private readonly List<Room> _rooms = new List<Room>();

        private DungeonGenerator(Rng rng)
        {
            _rng = rng;
        }

        public static FloorLayout Generate(Rng rng) => new DungeonGenerator(rng).BuildRegularFloor();

        public static FloorLayout GenerateBossFloor(Rng rng) => new DungeonGenerator(rng).BuildBossFloor();

        private FloorLayout BuildRegularFloor()
        {
            SplitAndBuild(1, 1, Width - 2, Height - 2);
            AddLoops(2);

            // Start in a random room and put the stairs in the room that takes longest to reach.
            int startIndex = _rng.Next(_rooms.Count);
            (_rooms[0], _rooms[startIndex]) = (_rooms[startIndex], _rooms[0]);
            GridPos start = _rooms[0].Center;
            DistanceMap distances = DistanceMap.FromGoal(_map, start);

            GridPos stairs = _rooms[1].Center;
            foreach (Room room in _rooms)
            {
                if (distances[room.Center] > distances[stairs])
                {
                    stairs = room.Center;
                }
            }

            _map[stairs] = Tile.StairsDown;
            AddDoors();
            AddPillars(start);
            AddBraziers(2, start);
            return new FloorLayout(_map, _rooms, start, stairs);
        }

        private FloorLayout BuildBossFloor()
        {
            var entry = new Room(4, 13, 7, 6);
            var arena = new Room(20, 6, 21, 19);
            _rooms.Add(entry);
            _rooms.Add(arena);
            Carve(entry);
            Carve(arena);
            CarveCorridor(entry.Center, arena.Center);
            AddDoors();

            // Four braziers around the centre. The exact offset varies so runs do not feel identical.
            GridPos center = arena.Center;
            int dx = _rng.Range(5, 7);
            int dy = _rng.Range(4, 6);
            foreach (int sx in new[] { -1, 1 })
            {
                foreach (int sy in new[] { -1, 1 })
                {
                    _map[new GridPos(center.X + sx * dx, center.Y + sy * dy)] = Tile.BrazierUnlit;
                }
            }

            return new FloorLayout(_map, _rooms, entry.Center, center);
        }

        /// <summary>Returns the index of a room inside the area, used by the parent to connect both halves.</summary>
        private int SplitAndBuild(int x, int y, int width, int height)
        {
            bool canSplitX = width >= MinLeafSize * 2;
            bool canSplitY = height >= MinLeafSize * 2;
            if (!canSplitX && !canSplitY)
            {
                return AddRoom(x, y, width, height);
            }

            bool splitX = canSplitX && (!canSplitY || width > height * 5 / 4 || _rng.Chance(50));
            int first;
            int second;
            if (splitX)
            {
                int cut = _rng.Range(MinLeafSize, width - MinLeafSize);
                first = SplitAndBuild(x, y, cut, height);
                second = SplitAndBuild(x + cut, y, width - cut, height);
            }
            else
            {
                int cut = _rng.Range(MinLeafSize, height - MinLeafSize);
                first = SplitAndBuild(x, y, width, cut);
                second = SplitAndBuild(x, y + cut, width, height - cut);
            }

            CarveCorridor(_rooms[first].Center, _rooms[second].Center);
            return _rng.Chance(50) ? first : second;
        }

        private int AddRoom(int x, int y, int width, int height)
        {
            int roomWidth = _rng.Range(5, Math.Min(width - 2, 11));
            int roomHeight = _rng.Range(4, Math.Min(height - 2, 9));
            int roomX = x + _rng.Range(1, width - roomWidth - 1);
            int roomY = y + _rng.Range(1, height - roomHeight - 1);
            var room = new Room(roomX, roomY, roomWidth, roomHeight);
            Carve(room);

            // Cutting the corners gives some rooms a rounder shape.
            if (roomWidth >= 6 && roomHeight >= 6 && _rng.Chance(40))
            {
                _map[new GridPos(roomX, roomY)] = Tile.Wall;
                _map[new GridPos(roomX + roomWidth - 1, roomY)] = Tile.Wall;
                _map[new GridPos(roomX, roomY + roomHeight - 1)] = Tile.Wall;
                _map[new GridPos(roomX + roomWidth - 1, roomY + roomHeight - 1)] = Tile.Wall;
            }

            _rooms.Add(room);
            return _rooms.Count - 1;
        }

        private void Carve(Room room)
        {
            for (int y = room.Y; y < room.Y + room.Height; y++)
            {
                for (int x = room.X; x < room.X + room.Width; x++)
                {
                    _map[new GridPos(x, y)] = Tile.Floor;
                }
            }
        }

        /// <summary>L-shaped corridor between two cells.</summary>
        private void CarveCorridor(GridPos from, GridPos to)
        {
            GridPos corner = _rng.Chance(50) ? new GridPos(to.X, from.Y) : new GridPos(from.X, to.Y);
            CarveLine(from, corner);
            CarveLine(corner, to);
        }

        private void CarveLine(GridPos from, GridPos to)
        {
            var step = new GridPos(Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
            for (GridPos pos = from; pos != to; pos += step)
            {
                _map[pos] = Tile.Floor;
            }

            _map[to] = Tile.Floor;
        }

        /// <summary>A pure tree only has dead ends; a few extra corridors create loops to escape through.</summary>
        private void AddLoops(int count)
        {
            for (int i = 0; i < count; i++)
            {
                int a = _rng.Next(_rooms.Count);
                int b = _rng.Next(_rooms.Count);
                if (a != b)
                {
                    CarveCorridor(_rooms[a].Center, _rooms[b].Center);
                }
            }
        }

        private void AddDoors()
        {
            foreach (Room room in _rooms)
            {
                for (int x = room.X; x < room.X + room.Width; x++)
                {
                    TryPlaceDoor(new GridPos(x, room.Y - 1), horizontalWall: true);
                    TryPlaceDoor(new GridPos(x, room.Y + room.Height), horizontalWall: true);
                }

                for (int y = room.Y; y < room.Y + room.Height; y++)
                {
                    TryPlaceDoor(new GridPos(room.X - 1, y), horizontalWall: false);
                    TryPlaceDoor(new GridPos(room.X + room.Width, y), horizontalWall: false);
                }
            }
        }

        private void TryPlaceDoor(GridPos pos, bool horizontalWall)
        {
            var along = horizontalWall ? new GridPos(1, 0) : new GridPos(0, 1);
            var across = horizontalWall ? new GridPos(0, 1) : new GridPos(1, 0);
            bool isGap = _map[pos] == Tile.Floor
                && _map[pos + along] == Tile.Wall && _map[pos - along] == Tile.Wall
                && _map[pos + across] == Tile.Floor && _map[pos - across] == Tile.Floor;
            if (isGap && _rng.Chance(55))
            {
                _map[pos] = Tile.DoorClosed;
            }
        }

        private void AddPillars(GridPos start)
        {
            foreach (Room room in _rooms)
            {
                if (room.Width < 7 || room.Height < 6 || !_rng.Chance(45))
                {
                    continue;
                }

                TryPlaceObstacle(new GridPos(room.X + 2, room.Y + 2), Tile.Wall, start);
                TryPlaceObstacle(new GridPos(room.X + room.Width - 3, room.Y + 2), Tile.Wall, start);
                TryPlaceObstacle(new GridPos(room.X + 2, room.Y + room.Height - 3), Tile.Wall, start);
                TryPlaceObstacle(new GridPos(room.X + room.Width - 3, room.Y + room.Height - 3), Tile.Wall, start);
            }
        }

        private void AddBraziers(int count, GridPos start)
        {
            for (int attempt = 0; attempt < 200 && count > 0; attempt++)
            {
                Room room = _rooms[_rng.Range(1, _rooms.Count - 1)];
                var pos = new GridPos(
                    _rng.Range(room.X, room.X + room.Width - 1),
                    _rng.Range(room.Y, room.Y + room.Height - 1));
                if (TryPlaceObstacle(pos, Tile.BrazierUnlit, start))
                {
                    count--;
                }
            }
        }

        /// <summary>
        /// Only cells whose eight neighbours are all plain floor are used: that ring stays walkable,
        /// so an obstacle can never cut the map in two.
        /// </summary>
        private bool TryPlaceObstacle(GridPos pos, Tile obstacle, GridPos start)
        {
            if (_map[pos] != Tile.Floor || pos == start)
            {
                return false;
            }

            foreach (GridPos direction in GridPos.Directions)
            {
                if (_map[pos + direction] != Tile.Floor)
                {
                    return false;
                }
            }

            _map[pos] = obstacle;
            return true;
        }
    }
}

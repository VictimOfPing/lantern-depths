using System;
using System.Collections.Generic;
using LanternDepths.Core.Common;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Pathfinding
{
    /// <summary>
    /// A "Dijkstra map": the cost from every cell to the nearest goal. It is computed once per turn
    /// from the player and shared by all monsters, which simply roll downhill.
    /// </summary>
    public sealed class DistanceMap
    {
        public const int StepCost = 10;
        public const int Unreachable = int.MaxValue / 4;

        private readonly DungeonMap _map;
        private readonly int[] _values;

        private DistanceMap(DungeonMap map, int[] values)
        {
            _map = map;
            _values = values;
        }

        public int this[GridPos pos] => _map.Contains(pos) ? _values[_map.IndexOf(pos)] : Unreachable;

        public static DistanceMap FromGoal(DungeonMap map, GridPos goal) => FromGoals(map, new[] { goal });

        public static DistanceMap FromGoals(DungeonMap map, IEnumerable<GridPos> goals)
        {
            var values = new int[map.CellCount];
            Array.Fill(values, Unreachable);
            var open = new Queue<GridPos>();
            foreach (GridPos goal in goals)
            {
                values[map.IndexOf(goal)] = 0;
                open.Enqueue(goal);
            }

            // Every step costs the same, so a plain breadth-first flood already visits cells in order.
            while (open.Count > 0)
            {
                GridPos pos = open.Dequeue();
                int nextValue = values[map.IndexOf(pos)] + StepCost;
                foreach (GridPos direction in GridPos.Directions)
                {
                    GridPos next = pos + direction;
                    if (map.CanStep(pos, next) && nextValue < values[map.IndexOf(next)])
                    {
                        values[map.IndexOf(next)] = nextValue;
                        open.Enqueue(next);
                    }
                }
            }

            return new DistanceMap(map, values);
        }

        /// <summary>
        /// Flips the map into one that leads away from the goals. Multiplying by -1.2 and relaxing again
        /// makes creatures run past the threat towards open space instead of hiding in the nearest dead end.
        /// </summary>
        public DistanceMap ToFleeMap()
        {
            var values = new int[_values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = _values[i] >= Unreachable ? Unreachable : -_values[i] * 12 / 10;
            }

            var result = new DistanceMap(_map, values);
            result.Relax();
            return result;
        }

        /// <summary>
        /// The free neighbour with the lowest value. With <paramref name="allowSideways"/> a cell of equal
        /// value is accepted too, which lets a group spread around its target.
        /// </summary>
        public GridPos? Downhill(GridPos from, Func<GridPos, bool> isBlocked, bool allowSideways = false)
        {
            GridPos? best = null;
            int bestValue = allowSideways ? this[from] + 1 : this[from];
            foreach (GridPos direction in GridPos.Directions)
            {
                GridPos next = from + direction;
                if (this[next] < bestValue && _map.CanStep(from, next) && !isBlocked(next))
                {
                    best = next;
                    bestValue = this[next];
                }
            }

            return best;
        }

        /// <summary>
        /// Dijkstra from many starting values at once: lowers every cell to its best neighbour plus one step.
        /// </summary>
        private void Relax()
        {
            var open = new MinHeap<int>();
            for (int i = 0; i < _values.Length; i++)
            {
                if (_values[i] < Unreachable) open.Push(_values[i], i);
            }

            while (open.Count > 0)
            {
                int index = open.Pop(out int value);
                if (value > _values[index])
                {
                    continue;
                }

                GridPos pos = _map.PositionOf(index);
                foreach (GridPos direction in GridPos.Directions)
                {
                    GridPos next = pos + direction;
                    if (!_map.CanStep(pos, next))
                    {
                        continue;
                    }

                    int nextIndex = _map.IndexOf(next);
                    if (value + StepCost < _values[nextIndex])
                    {
                        _values[nextIndex] = value + StepCost;
                        open.Push(value + StepCost, nextIndex);
                    }
                }
            }
        }
    }
}

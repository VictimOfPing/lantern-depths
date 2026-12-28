using System.Collections.Generic;
using System.Linq;
using LanternDepths.Core.Common;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Pathfinding
{
    /// <summary>Auto-explore and click-to-travel. Uses only what the player already knows about the map.</summary>
    public static class Navigator
    {
        /// <summary>
        /// Direction of the next step towards the closest unexplored edge or item worth taking,
        /// or null when nothing reachable is left.
        /// </summary>
        public static GridPos? NextExploreStep(GameSession session)
        {
            FloorState floor = session.Floor;
            var goals = new List<GridPos>();
            for (int i = 0; i < floor.Map.CellCount; i++)
            {
                GridPos pos = floor.Map.PositionOf(i);
                if (IsKnownWalkable(floor.Map, pos) && IsFrontier(floor.Map, pos))
                {
                    goals.Add(pos);
                }
            }

            goals.AddRange(floor.Items
                .Where(i => i.Seen && !i.Discarded
                    && i.Position != session.Player.Position && session.Player.Inventory.CanAdd(i.Id))
                .Select(i => i.Position));
            return StepTowards(session, goals);
        }

        /// <summary>Direction of the next step on the shortest known route to a cell, or null.</summary>
        public static GridPos? NextTravelStep(GameSession session, GridPos goal)
        {
            DungeonMap map = session.Floor.Map;
            if (!map.IsExplored(goal))
            {
                return null;
            }

            List<GridPos>? path = AStar.FindPath(
                map, session.Player.Position, goal,
                p => !map.IsExplored(p) ? -1 : IsVisiblyOccupied(session, p) ? 60 : 0);
            return path == null || path.Count == 0 ? (GridPos?)null : path[0] - session.Player.Position;
        }

        private static GridPos? StepTowards(GameSession session, List<GridPos> goals)
        {
            if (goals.Count == 0)
            {
                return null;
            }

            // Rolling downhill on a multi-goal distance map leads to whichever goal is closest.
            DistanceMap distances = DistanceMap.FromGoals(session.Floor.Map, goals);
            GridPos position = session.Player.Position;
            GridPos? next = distances.Downhill(
                position, p => !session.Floor.Map.IsExplored(p) || IsVisiblyOccupied(session, p), allowSideways: false);
            return next == null ? (GridPos?)null : next.Value - position;
        }

        private static bool IsVisiblyOccupied(GameSession session, GridPos pos) =>
            session.Floor.IsVisible(pos) && session.Floor.MonsterAt(pos) != null;

        private static bool IsKnownWalkable(DungeonMap map, GridPos pos) => map.IsExplored(pos) && map.IsWalkable(pos);

        private static bool IsFrontier(DungeonMap map, GridPos pos) =>
            GridPos.Directions.Any(d => map.Contains(pos + d) && !map.IsExplored(pos + d));
    }
}

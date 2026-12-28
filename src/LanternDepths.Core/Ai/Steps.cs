using System;
using System.Collections.Generic;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.Session;

namespace LanternDepths.Core.Ai
{
    /// <summary>Movement building blocks used by the state machine and the tactics.</summary>
    internal static class Steps
    {
        /// <summary>Occupied cells are passable for planning but expensive, so monsters walk around each other.</summary>
        private const int OccupiedCost = 40;

        public static bool CanStrikePlayer(Monster monster, GameSession session) =>
            session.Floor.Map.CanStep(monster.Position, session.Player.Position);

        public static bool IsOccupied(GridPos pos, GameSession session) =>
            pos == session.Player.Position || session.Floor.MonsterAt(pos) != null;

        /// <summary>Follows the shared distance map towards the player.</summary>
        public static bool TowardsPlayer(Monster monster, GameSession session)
        {
            GridPos? next = session.ToPlayer.Downhill(
                monster.Position, p => IsOccupied(p, session), allowSideways: true);
            return MoveIfPossible(monster, next, session);
        }

        public static bool AwayFromPlayer(Monster monster, GameSession session)
        {
            GridPos? next = session.FromPlayer.Downhill(monster.Position, p => IsOccupied(p, session));
            return MoveIfPossible(monster, next, session);
        }

        /// <summary>A* to a remembered place that is not the player's current position.</summary>
        public static bool TowardsTarget(Monster monster, GameSession session)
        {
            if (monster.Target == null)
            {
                return false;
            }

            List<GridPos>? path = AStar.FindPath(
                session.Floor.Map, monster.Position, monster.Target.Value,
                p => session.Floor.MonsterAt(p) != null ? OccupiedCost : 0);
            if (path == null || path.Count == 0 || IsOccupied(path[0], session))
            {
                return false;
            }

            session.MoveActor(monster, path[0]);
            return true;
        }

        /// <summary>One step to a random free neighbour accepted by the filter.</summary>
        public static bool Random(Monster monster, GameSession session, Func<GridPos, bool>? filter = null)
        {
            var options = new List<GridPos>();
            foreach (GridPos direction in GridPos.Directions)
            {
                GridPos next = monster.Position + direction;
                if (session.Floor.Map.CanStep(monster.Position, next)
                    && !IsOccupied(next, session)
                    && (filter == null || filter(next)))
                {
                    options.Add(next);
                }
            }

            return options.Count > 0 && MoveIfPossible(monster, session.Rng.Pick(options), session);
        }

        private static bool MoveIfPossible(Monster monster, GridPos? next, GameSession session)
        {
            if (next == null)
            {
                return false;
            }

            session.MoveActor(monster, next.Value);
            return true;
        }
    }
}

using System.Collections.Generic;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Ai
{
    /// <summary>
    /// The state machine shared by all monsters:
    /// Asleep/Wandering -> Hunting when the player is noticed, Hunting -> Searching when lost,
    /// Searching -> Wandering when the trail goes cold, and Fleeing for a few turns after a scare.
    /// What "hunting" means is delegated to one <see cref="HuntTactic"/> per monster kind.
    /// </summary>
    public static class MonsterBrain
    {
        private const int SearchTurns = 12;
        private const int WakeChance = 45;

        private static readonly Dictionary<MonsterKind, HuntTactic> Tactics = new Dictionary<MonsterKind, HuntTactic>
        {
            [MonsterKind.Rat] = new RatTactic(),
            [MonsterKind.Moth] = new MothTactic(),
            [MonsterKind.Archer] = new ArcherTactic(),
            [MonsterKind.Shade] = new ShadeTactic(),
            [MonsterKind.Brute] = new BruteTactic(),
            [MonsterKind.Acolyte] = new AcolyteTactic(),
            [MonsterKind.Boss] = new BossTactic(),
        };

        internal static void TakeTurn(Monster monster, GameSession session)
        {
            if (monster.StunTurns > 0)
            {
                monster.StunTurns--;
                return;
            }

            if (monster.Cooldown > 0)
            {
                monster.Cooldown--;
            }

            // A prepared blow always lands, even if the target has walked out of sight.
            if (monster.WindUp != null)
            {
                session.MonsterSlam(monster);
                return;
            }

            UpdateState(monster, session);
            switch (monster.State)
            {
                case MonsterState.Wandering:
                    Wander(monster, session);
                    break;
                case MonsterState.Hunting:
                    Tactics[monster.Kind].Hunt(monster, session);
                    break;
                case MonsterState.Searching:
                    Search(monster, session);
                    break;
                case MonsterState.Fleeing:
                    Flee(monster, session);
                    break;
            }
        }

        /// <summary>
        /// Line of sight is symmetric, so the player's own field of view answers "can it see me?" for free.
        /// How far a monster notices depends mostly on how brightly the lantern burns.
        /// </summary>
        public static bool CanNotice(Monster monster, GameSession session)
        {
            if (!session.Floor.HasLineOfSight(monster.Position))
            {
                return false;
            }

            return monster.Position.DistanceTo(session.Player.Position) <= NoticeRange(monster.Kind, session);
        }

        private static int NoticeRange(MonsterKind kind, GameSession session)
        {
            int light = session.Floor.IsLitByBrazier(session.Player.Position)
                ? System.Math.Max(session.Player.LightRadius, FloorState.BrazierRadius)
                : session.Player.LightRadius;
            return kind switch
            {
                MonsterKind.Moth => light * 2,
                MonsterKind.Shade => 10,
                MonsterKind.Boss => FloorState.SightLimit,
                _ => light + 2,
            };
        }

        private static void UpdateState(Monster monster, GameSession session)
        {
            bool notices = CanNotice(monster, session);
            switch (monster.State)
            {
                case MonsterState.Asleep:
                    if (notices && session.Rng.Chance(WakeChance)) StartHunting(monster, session);
                    break;

                case MonsterState.Wandering:
                case MonsterState.Searching:
                    if (notices) StartHunting(monster, session);
                    break;

                case MonsterState.Hunting:
                    if (notices)
                    {
                        monster.Target = session.Player.Position;
                    }
                    else
                    {
                        monster.State = MonsterState.Searching;
                        monster.StateTurns = SearchTurns;
                        monster.Target ??= session.Player.Position;
                    }

                    break;

                case MonsterState.Fleeing:
                    if (--monster.StateTurns <= 0) StartHunting(monster, session);
                    break;
            }
        }

        private static void StartHunting(Monster monster, GameSession session)
        {
            if (monster.IsUnaware)
            {
                Tactics[monster.Kind].OnAlerted(monster);
                session.Emit(new GameEvent(GameEventType.Alerted, monster.Id, to: monster.Position));
            }

            monster.State = MonsterState.Hunting;
            monster.Target = session.Player.Position;
        }

        private static void Wander(Monster monster, GameSession session)
        {
            if (monster.Target == null || monster.Target == monster.Position)
            {
                monster.Target = session.Rng.Pick(session.Floor.Rooms).Center;
            }

            // Strolling at half speed makes wanderers easier to spot and avoid.
            if (session.Rng.Chance(50) && !Steps.TowardsTarget(monster, session))
            {
                monster.Target = null;
            }
        }

        private static void Search(Monster monster, GameSession session)
        {
            bool arrived = monster.Target == null || monster.Target == monster.Position;
            if (--monster.StateTurns <= 0 || arrived)
            {
                monster.State = MonsterState.Wandering;
                monster.Target = null;
                return;
            }

            Steps.TowardsTarget(monster, session);
        }

        private static void Flee(Monster monster, GameSession session)
        {
            // Cornered animals bite.
            if (!Steps.AwayFromPlayer(monster, session) && Steps.CanStrikePlayer(monster, session))
            {
                session.MonsterAttack(monster);
            }
        }
    }
}

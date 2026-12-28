using System.Collections.Generic;
using System.Linq;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Ai
{
    /// <summary>
    /// How one kind of monster behaves once it has noticed the player. Tactics hold no state of their own
    /// (timers live on the monster), so a single instance serves every monster and saving is trivial.
    /// </summary>
    internal abstract class HuntTactic
    {
        public abstract void Hunt(Monster monster, GameSession session);

        /// <summary>Called when an unaware monster first notices the player.</summary>
        public virtual void OnAlerted(Monster monster)
        {
        }
    }

    /// <summary>Charges in, but a wounded rat runs unless enough of the pack is around.</summary>
    internal sealed class RatTactic : HuntTactic
    {
        private const int FearTurns = 7;

        public override void Hunt(Monster monster, GameSession session)
        {
            bool hurt = monster.Hp * 2 < monster.MaxHp;
            int packmates = session.Floor.Monsters.Count(
                m => m != monster && m.Kind == MonsterKind.Rat && m.Position.DistanceTo(monster.Position) <= 3);
            if (hurt && packmates < 2 && session.Rng.Chance(50))
            {
                monster.State = MonsterState.Fleeing;
                monster.StateTurns = FearTurns;
                if (Steps.AwayFromPlayer(monster, session)) return;
            }

            if (Steps.CanStrikePlayer(monster, session))
            {
                session.MonsterAttack(monster);
            }
            else
            {
                Steps.TowardsPlayer(monster, session);
            }
        }
    }

    /// <summary>Flutters erratically towards the light and drains oil when it lands a hit.</summary>
    internal sealed class MothTactic : HuntTactic
    {
        public override void Hunt(Monster monster, GameSession session)
        {
            if (session.Rng.Chance(30) && Steps.Random(monster, session))
            {
                return;
            }

            if (!Steps.CanStrikePlayer(monster, session))
            {
                Steps.TowardsPlayer(monster, session);
            }
            else if (session.MonsterAttack(monster) && session.Status == GameStatus.Playing)
            {
                session.DrainOil();
            }
        }
    }

    /// <summary>Shoots every other turn and backs off when the player gets close.</summary>
    internal sealed class ArcherTactic : HuntTactic
    {
        private const int Range = 7;
        private const int DarknessPenalty = 35;

        public override void Hunt(Monster monster, GameSession session)
        {
            int distance = monster.Position.DistanceTo(session.Player.Position);
            bool canShoot = monster.Cooldown == 0 && distance <= Range;

            if (distance <= 2 && !canShoot && Steps.AwayFromPlayer(monster, session))
            {
                return;
            }

            if (canShoot)
            {
                // A dim target is hard to hit: shuttering the lantern is a real defence against archers.
                bool dim = session.Player.LightRadius <= Lantern.ShutteredRadius
                    && !session.Floor.IsLitByBrazier(session.Player.Position);
                session.MonsterAttack(monster, ranged: true, accuracyPenalty: dim ? DarknessPenalty : 0);
                monster.Cooldown = 2;
            }
            else if (distance > Range - 1)
            {
                Steps.TowardsPlayer(monster, session);
            }
        }
    }

    /// <summary>
    /// Circles just outside a bright light, lunging now and then. When the lantern burns low and no brazier
    /// protects the player it simply attacks, and hits harder.
    /// </summary>
    internal sealed class ShadeTactic : HuntTactic
    {
        private const int BrightRadius = 5;
        private const int LurkTurns = 6;
        private const int DarkBonus = 3;

        public override void Hunt(Monster monster, GameSession session)
        {
            bool dark = session.Player.LightRadius < BrightRadius
                && !session.Floor.IsLitByBrazier(session.Player.Position);
            if (Steps.CanStrikePlayer(monster, session))
            {
                session.MonsterAttack(monster, bonusAttack: dark ? DarkBonus : 0);
                return;
            }

            // Cooldown counts the lurking turns; at zero the shade commits until the player shakes it off.
            if (dark || monster.Cooldown == 0)
            {
                Steps.TowardsPlayer(monster, session);
                return;
            }

            if (session.Floor.IsVisible(monster.Position))
            {
                Steps.AwayFromPlayer(monster, session);
            }
            else
            {
                Steps.Random(monster, session, p => !session.Floor.IsVisible(p));
            }
        }

        public override void OnAlerted(Monster monster) => monster.Cooldown = LurkTurns;
    }

    /// <summary>Moves every other turn and announces its slam one turn ahead.</summary>
    internal sealed class BruteTactic : HuntTactic
    {
        public override void Hunt(Monster monster, GameSession session)
        {
            if (monster.Cooldown > 0)
            {
                return;
            }

            if (Steps.CanStrikePlayer(monster, session))
            {
                monster.WindUp = session.Player.Position;
                monster.Cooldown = 3;
                session.Emit(new GameEvent(GameEventType.WindUp, monster.Id, monster.Position, session.Player.Position));
                session.Say("The stone brute raises its fists!", MessageTone.Important);
            }
            else
            {
                Steps.TowardsPlayer(monster, session);
                monster.Cooldown = 2;
            }
        }
    }

    /// <summary>Support caster: heals a wounded ally, then summons rats, then throws embers.</summary>
    internal sealed class AcolyteTactic : HuntTactic
    {
        private const int Range = 6;
        private const int MaxSummons = 3;

        public override void Hunt(Monster monster, GameSession session)
        {
            int distance = monster.Position.DistanceTo(session.Player.Position);
            if (monster.Cooldown == 0 && (HealAlly(monster, session) || SummonRat(monster, session)))
            {
                monster.Cooldown = 6;
                return;
            }

            if (distance <= 3 && session.Rng.Chance(60) && Steps.AwayFromPlayer(monster, session))
            {
                return;
            }

            if (distance > Range)
            {
                Steps.TowardsPlayer(monster, session);
            }
            else if (session.Rng.Chance(55))
            {
                session.MonsterAttack(monster, ranged: true);
            }
        }

        private static bool HealAlly(Monster monster, GameSession session)
        {
            Monster? wounded = session.Floor.Monsters.Find(
                m => m != monster && m.HealthFraction < 0.7 && m.Position.DistanceTo(monster.Position) <= 5);
            if (wounded == null)
            {
                return false;
            }

            int healed = wounded.Heal(10);
            session.Emit(new GameEvent(GameEventType.Healed, wounded.Id, to: wounded.Position, amount: healed));
            session.Say("The ash acolyte mends " + GameSession.WithArticle(wounded) + ".", MessageTone.Bad);
            return true;
        }

        private static bool SummonRat(Monster monster, GameSession session)
        {
            if (session.Floor.Monsters.Count(m => m.Summoned) >= MaxSummons)
            {
                return false;
            }

            foreach (GridPos cell in FloorPopulator.CellsAround(session.Floor, monster.Position))
            {
                if (cell == session.Player.Position) continue;
                session.Spawn(MonsterKind.Rat, cell, summoned: true);
                session.Say("The ash acolyte calls a rat out of the walls.", MessageTone.Bad);
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Three phases. It always snuffs braziers and prepares sweeping blows; below two thirds of its health
    /// it also calls shades, and below one third it blinks next to a distant player.
    /// </summary>
    internal sealed class BossTactic : HuntTactic
    {
        private const int MaxShades = 2;

        public override void Hunt(Monster monster, GameSession session)
        {
            int phase = monster.HealthFraction > 0.66 ? 1 : monster.HealthFraction > 0.33 ? 2 : 3;
            if (monster.Cooldown == 0 && UsePower(monster, session, phase))
            {
                monster.Cooldown = phase == 1 ? 9 : 7;
                return;
            }

            if (Steps.CanStrikePlayer(monster, session))
            {
                if (session.Rng.Chance(30))
                {
                    monster.WindUp = monster.Position;
                    session.Emit(new GameEvent(GameEventType.WindUp, monster.Id, monster.Position, monster.Position));
                    session.Say("The Wick Eater draws a deep breath. Get away!", MessageTone.Important);
                }
                else
                {
                    session.MonsterAttack(monster);
                }

                return;
            }

            Steps.TowardsPlayer(monster, session);
        }

        private static bool UsePower(Monster monster, GameSession session, int phase)
        {
            if (phase == 3 && monster.Position.DistanceTo(session.Player.Position) > 3)
            {
                List<GridPos> landing = FloorPopulator.CellsAround(session.Floor, session.Player.Position)
                    .Where(p => p != session.Player.Position)
                    .ToList();
                if (landing.Count > 0)
                {
                    GridPos from = monster.Position;
                    monster.Position = session.Rng.Pick(landing);
                    session.Emit(new GameEvent(GameEventType.Teleported, monster.Id, from, monster.Position));
                    session.Say("The Wick Eater pours through the dark towards you.", MessageTone.Bad);
                    return true;
                }
            }

            int shades = session.Floor.Monsters.Count(m => m.Kind == MonsterKind.Shade);
            if (phase >= 2 && shades < MaxShades && session.Rng.Chance(50))
            {
                foreach (GridPos cell in FloorPopulator.CellsAround(session.Floor, monster.Position))
                {
                    if (cell == session.Player.Position) continue;
                    session.Spawn(MonsterKind.Shade, cell, summoned: true);
                    session.Say("A shade peels off the Wick Eater.", MessageTone.Bad);
                    return true;
                }
            }

            List<GridPos> lit = session.Floor.FindTiles(Tile.BrazierLit);
            if (lit.Count == 0)
            {
                return false;
            }

            session.SnuffBrazier(session.Rng.Pick(lit));
            return true;
        }
    }
}

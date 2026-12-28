using System;
using System.Collections.Generic;
using System.Linq;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Simulation
{
    /// <summary>
    /// A rule-based player used for soak tests, balancing and the demo mode. It only looks at what a human
    /// could see on screen and plays sensibly, not perfectly.
    /// </summary>
    public sealed class AutoPlayer
    {
        private static readonly PerkId[] PerkPriority =
        {
            PerkId.KeenEdge, PerkId.ThickSkin, PerkId.Hearty, PerkId.SecondWind, PerkId.BloodPrice,
            PerkId.LightFeet, PerkId.SlowWick, PerkId.KnifeDancer, PerkId.BrightFlame,
        };

        private readonly GameSession _session;

        public AutoPlayer(GameSession session)
        {
            _session = session;
        }

        private Player Player => _session.Player;
        private FloorState Floor => _session.Floor;

        /// <summary>Takes one decision. Does nothing once the run is over.</summary>
        public void Step()
        {
            if (_session.Status == GameStatus.ChoosingPerk)
            {
                PerkId best = PerkPriority.First(p => _session.PerkOffer.Contains(p));
                _session.ChoosePerk(_session.PerkOffer.ToList().IndexOf(best));
                return;
            }

            if (_session.Status == GameStatus.Playing && !_session.Perform(Decide()))
            {
                // Whatever went wrong, passing the turn keeps the simulation moving.
                _session.Perform(PlayerAction.Wait());
            }
        }

        private PlayerAction Decide()
        {
            List<Monster> threats = Floor.Monsters
                .Where(m => Floor.IsVisible(m.Position))
                .OrderBy(m => m.Position.DistanceTo(Player.Position))
                .ThenBy(m => m.Hp)
                .ToList();

            return Dodge()
                ?? Survive(threats)
                ?? (threats.Count > 0 ? Fight(threats) : null)
                ?? Maintain()
                ?? Explore();
        }

        /// <summary>Leaves cells that are about to be hit.</summary>
        private PlayerAction? Dodge()
        {
            HashSet<GridPos> danger = new HashSet<GridPos>(_session.ThreatenedCells());
            if (!danger.Contains(Player.Position))
            {
                return null;
            }

            foreach (GridPos direction in GridPos.Directions)
            {
                GridPos next = Player.Position + direction;
                if (Floor.Map.CanStep(Player.Position, next) && !danger.Contains(next) && Floor.MonsterAt(next) == null)
                {
                    return PlayerAction.Move(direction);
                }
            }

            return null;
        }

        private PlayerAction? Survive(List<Monster> threats)
        {
            double health = Player.HealthFraction;
            if (health < 0.4)
            {
                PlayerAction? potion = Use(ItemId.HealingPotion);
                if (potion != null) return potion;
            }

            if (threats.Count == 0)
            {
                return null;
            }

            if (health < 0.25 && threats[0].Kind != MonsterKind.Boss)
            {
                PlayerAction? escape = Use(ItemId.BlinkScroll);
                if (escape != null) return escape;
            }

            bool bigFight = threats.Count >= 3 || threats[0].Kind == MonsterKind.Boss;
            if (bigFight || health < 0.35)
            {
                PlayerAction? spell = Use(ItemId.FirestormScroll) ?? Use(ItemId.FlareScroll);
                if (spell != null) return spell;
            }

            return bigFight && Player.MightTurns == 0 ? Use(ItemId.MightPotion) : null;
        }

        private PlayerAction? Fight(List<Monster> threats)
        {
            // Lighting a brazier in reach is worth a turn during the boss fight.
            if (_session.IsBossFloor && AdjacentBrazier() is GridPos brazier)
            {
                return PlayerAction.Move(brazier - Player.Position);
            }

            Monster? adjacent = threats.Find(m => Floor.Map.CanStep(Player.Position, m.Position));
            if (adjacent != null)
            {
                return PlayerAction.Move(adjacent.Position - Player.Position);
            }

            Monster? target = threats.Find(_session.CanThrowAt);
            if (target != null)
            {
                return PlayerAction.Throw(target.Position);
            }

            // Let melee monsters come to us, which usually means getting the first hit.
            Monster nearest = threats[0];
            bool comesToUs = nearest.State == MonsterState.Hunting
                && nearest.Kind != MonsterKind.Archer && nearest.Kind != MonsterKind.Acolyte
                && nearest.Kind != MonsterKind.Shade;
            if (comesToUs && nearest.Position.DistanceTo(Player.Position) == 2)
            {
                return PlayerAction.Wait();
            }

            return Travel(nearest.Position);
        }

        private PlayerAction? Maintain()
        {
            if (Player.Lantern.Fraction < 0.45 && Use(ItemId.OilFlask) is PlayerAction refill)
            {
                return refill;
            }

            if (BetterGearSlot() is int slot)
            {
                return PlayerAction.UseItem(slot);
            }

            // Rest only while there is light to spare: regeneration costs oil.
            bool wantsRest = Player.HealthFraction < 0.55 && Player.Lantern.Fraction > 0.4 && !_session.IsBossFloor;
            return wantsRest ? PlayerAction.Wait() : (PlayerAction?)null;
        }

        private int? BetterGearSlot()
        {
            for (int i = 0; i < Player.Inventory.Slots.Count; i++)
            {
                ItemDef def = Player.Inventory.Slots[i].Def;
                ItemDef? worn = Player.Inventory.EquippedIn(def.Category);
                bool better = def.IsEquipment && (worn == null || Score(def) > Score(worn));
                if (better) return i;
            }

            return null;
        }

        private static int Score(ItemDef def) =>
            def.Id == ItemId.EmberBlade ? 100 : def.Attack * 10 + def.Defense * 10 + def.Accuracy / 2;

        private PlayerAction Explore()
        {
            if (AdjacentBrazier() is GridPos brazier)
            {
                return PlayerAction.Move(brazier - Player.Position);
            }

            if (KnownBrazierStep() is GridPos towardsBrazier)
            {
                return PlayerAction.Move(towardsBrazier);
            }

            if (Navigator.NextExploreStep(_session) is GridPos step)
            {
                return PlayerAction.Move(step);
            }

            GridPos stairs = Floor.FindTiles(Tile.StairsDown).Where(Floor.Map.IsExplored)
                .DefaultIfEmpty(Player.Position).First();
            if (stairs != Player.Position && Travel(stairs) is PlayerAction travel)
            {
                return travel;
            }

            return Floor.Map[Player.Position] == Tile.StairsDown ? PlayerAction.Descend() : Shuffle();
        }

        /// <summary>Something is in the way: step aside and let it pass.</summary>
        private PlayerAction Shuffle()
        {
            GridPos direction = GridPos.Directions[_session.Turn % GridPos.Directions.Length];
            return Floor.Map.CanStep(Player.Position, Player.Position + direction)
                ? PlayerAction.Move(direction)
                : PlayerAction.Wait();
        }

        private GridPos? AdjacentBrazier()
        {
            foreach (GridPos direction in GridPos.Directions)
            {
                GridPos pos = Player.Position + direction;
                if (Floor.Map[pos] == Tile.BrazierUnlit) return pos;
            }

            return null;
        }

        private GridPos? KnownBrazierStep()
        {
            foreach (GridPos brazier in Floor.FindTiles(Tile.BrazierUnlit).Where(Floor.Map.IsExplored))
            {
                // Braziers stand on open floor, so the cell to the west is always free to stand on.
                GridPos beside = brazier + new GridPos(-1, 0);
                if (Navigator.NextTravelStep(_session, beside) is GridPos step)
                {
                    return step;
                }
            }

            return null;
        }

        private PlayerAction? Travel(GridPos goal) =>
            Navigator.NextTravelStep(_session, goal) is GridPos step ? PlayerAction.Move(step) : (PlayerAction?)null;

        private PlayerAction? Use(ItemId id)
        {
            int slot = Player.Inventory.IndexOf(id);
            return slot < 0 ? (PlayerAction?)null : PlayerAction.UseItem(slot);
        }
    }
}

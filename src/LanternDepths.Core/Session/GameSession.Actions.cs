using System.Collections.Generic;
using System.Linq;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Session
{
    public sealed partial class GameSession
    {
        public const int ThrowRange = 7;
        public const int FlareStunTurns = 4;
        private const int MothDrainTurns = 10;
        private const int BrazierOilTurns = 30;

        private enum ActionOutcome
        {
            Invalid,
            FreeAction,
            TookTurn,
        }

        private ActionOutcome Execute(PlayerAction action)
        {
            switch (action.Type)
            {
                case ActionType.Move:
                    return MovePlayer(action.Target);
                case ActionType.Wait:
                    return ActionOutcome.TookTurn;
                case ActionType.Throw:
                    return ThrowKnife(action.Target);
                case ActionType.UseItem:
                    return UseItem(action.Slot);
                case ActionType.DropItem:
                    return DropItem(action.Slot);
                case ActionType.Descend:
                    return Descend();
                default:
                    Player.Lantern.Shuttered = !Player.Lantern.Shuttered;
                    Emit(new GameEvent(GameEventType.ShutterToggled, Player.Id, to: Player.Position));
                    Say(Player.Lantern.Shuttered
                        ? "You close the shutter. Less light, less attention."
                        : "You open the shutter.");
                    return ActionOutcome.FreeAction;
            }
        }

        /// <summary>True when a knife can be thrown at the monster right now.</summary>
        public bool CanThrowAt(Monster monster) =>
            Floor.IsVisible(monster.Position)
            && monster.Position.DistanceTo(Player.Position) <= ThrowRange
            && Player.Inventory.CountOf(ItemId.ThrowingKnife) > 0;

        private ActionOutcome MovePlayer(GridPos direction)
        {
            GridPos from = Player.Position;
            GridPos to = from + direction;
            if (from.DistanceTo(to) != 1)
            {
                return ActionOutcome.Invalid;
            }

            if (Floor.Map[to] == Tile.BrazierUnlit)
            {
                LightBrazier(to);
                return ActionOutcome.TookTurn;
            }

            if (!Floor.Map.CanStep(from, to))
            {
                return ActionOutcome.Invalid;
            }

            if (Floor.MonsterAt(to) is Monster monster)
            {
                Emit(new GameEvent(GameEventType.Attacked, Player.Id, from, to));
                StrikeMonster(monster, Player.Attack, Player.Accuracy);
                return ActionOutcome.TookTurn;
            }

            MoveActor(Player, to);
            PickUpItem();
            if (Floor.Map[to] == Tile.StairsDown)
            {
                Say("Stairs lead down.");
            }

            return ActionOutcome.TookTurn;
        }

        private void LightBrazier(GridPos pos)
        {
            Floor.Map[pos] = Tile.BrazierLit;
            Player.Lantern.Refill(BrazierOilTurns * Lantern.UnitsPerTurn);
            Emit(new GameEvent(GameEventType.BrazierLit, Player.Id, to: pos));
            Say("The brazier catches. You top up your lantern.", MessageTone.Good);
            UpdateBossArmor();
        }

        internal void SnuffBrazier(GridPos pos)
        {
            Floor.Map[pos] = Tile.BrazierUnlit;
            Emit(new GameEvent(GameEventType.BrazierSnuffed, 0, to: pos));
            Say("The Wick Eater inhales and a brazier dies.", MessageTone.Bad);
            UpdateBossArmor();
        }

        /// <summary>The boss starts with 8 defense and loses 2 for every brazier burning in its arena.</summary>
        internal void UpdateBossArmor()
        {
            if (Boss is Monster boss)
            {
                boss.BaseDefense = 2 * Floor.CountTiles(Tile.BrazierUnlit);
            }
        }

        private void PickUpItem()
        {
            if (!(Floor.ItemAt(Player.Position) is FloorItem item))
            {
                return;
            }

            ItemDef def = ItemCatalog.Get(item.Id);
            string label = item.Count > 1 ? item.Count + " x " + def.Name : def.Name;
            if (!Player.Inventory.TryAdd(item.Id, item.Count))
            {
                Say("Your pack is full. " + label + " stays here.", MessageTone.Bad);
                return;
            }

            Floor.Items.Remove(item);
            Emit(new GameEvent(GameEventType.ItemPicked, Player.Id, to: Player.Position));
            Say("Picked up: " + label + ".", MessageTone.Loot);
        }

        private ActionOutcome ThrowKnife(GridPos target)
        {
            if (!(Floor.MonsterAt(target) is Monster monster) || !CanThrowAt(monster))
            {
                return ActionOutcome.Invalid;
            }

            Player.Inventory.RemoveOne(Player.Inventory.IndexOf(ItemId.ThrowingKnife));
            Emit(new GameEvent(GameEventType.Shot, Player.Id, Player.Position, target));
            StrikeMonster(monster, Player.ThrownAttack, Player.Accuracy);

            // Knives survive 3 times out of 4 and land near the target.
            if (Player.PerkRank(PerkId.KnifeDancer) > 0 || Rng.Chance(75))
            {
                DropOnFloor(ItemId.ThrowingKnife, 1, target);
            }

            return ActionOutcome.TookTurn;
        }

        private ActionOutcome DropItem(int slot)
        {
            if (slot < 0 || slot >= Player.Inventory.Slots.Count)
            {
                return ActionOutcome.Invalid;
            }

            ItemStack stack = Player.Inventory.Slots[slot];
            if (!DropOnFloor(stack.Id, stack.Count, Player.Position, discarded: true))
            {
                Say("There is no room to drop it here.");
                return ActionOutcome.Invalid;
            }

            Player.Inventory.RemoveStack(slot);
            Say("You drop the " + stack.Def.Name + ".");
            return ActionOutcome.TookTurn;
        }

        /// <summary>Places an item on the cell or the nearest free neighbour, merging equal stacks.</summary>
        private bool DropOnFloor(ItemId id, int count, GridPos near, bool discarded = false)
        {
            IEnumerable<GridPos> cells = new[] { near }
                .Concat(GridPos.Directions.Select(d => near + d).Where(p => Floor.Map.CanStep(near, p)));
            foreach (GridPos pos in cells)
            {
                FloorItem? existing = Floor.ItemAt(pos);
                if (existing != null && existing.Id == id && ItemCatalog.Get(id).Stacks)
                {
                    existing.Count += count;
                    return true;
                }

                if (existing == null && Floor.Map[pos] == Tile.Floor)
                {
                    Floor.Items.Add(new FloorItem(id, count, pos) { Discarded = discarded });
                    return true;
                }
            }

            return false;
        }

        private ActionOutcome Descend()
        {
            if (Floor.Map[Player.Position] != Tile.StairsDown)
            {
                Say("There are no stairs here.");
                return ActionOutcome.Invalid;
            }

            EnterFloor(FloorNumber + 1);
            return ActionOutcome.FreeAction;
        }

        private ActionOutcome UseItem(int slot)
        {
            if (slot < 0 || slot >= Player.Inventory.Slots.Count)
            {
                return ActionOutcome.Invalid;
            }

            ItemDef def = Player.Inventory.Slots[slot].Def;
            if (def.IsEquipment)
            {
                Player.Inventory.Equip(slot);
                Emit(new GameEvent(GameEventType.Equipped, Player.Id, to: Player.Position));
                Say("You equip the " + def.Name + ".");
                return ActionOutcome.TookTurn;
            }

            if (def.Category == ItemCategory.Thrown)
            {
                Say("Aim at a visible enemy to throw a knife.");
                return ActionOutcome.Invalid;
            }

            if (def.Id == ItemId.OilFlask && Player.Lantern.Fraction > 0.95)
            {
                Say("The lantern is already full.");
                return ActionOutcome.Invalid;
            }

            if (def.Id == ItemId.HealingPotion && Player.Hp == Player.MaxHp)
            {
                Say("You are not hurt.");
                return ActionOutcome.Invalid;
            }

            Player.Inventory.RemoveOne(slot);
            Emit(new GameEvent(GameEventType.ItemUsed, Player.Id, to: Player.Position));
            ApplyConsumable(def.Id);
            return ActionOutcome.TookTurn;
        }

        private void ApplyConsumable(ItemId id)
        {
            switch (id)
            {
                case ItemId.HealingPotion:
                    int healed = Player.Heal(8 + Player.MaxHp * 40 / 100);
                    Emit(new GameEvent(GameEventType.Healed, Player.Id, to: Player.Position, amount: healed));
                    Say("Warmth returns. +" + healed + " HP.", MessageTone.Good);
                    break;
                case ItemId.MightPotion:
                    Player.MightTurns = 25;
                    Say("Your arms feel light and terrible.", MessageTone.Good);
                    break;
                case ItemId.OilFlask:
                    Player.Lantern.Refill(Lantern.MaxOil / 3);
                    Emit(new GameEvent(GameEventType.OilRefilled, Player.Id, to: Player.Position));
                    Say("The flame grows tall again.", MessageTone.Good);
                    break;
                case ItemId.FlareScroll:
                    CastFlare();
                    break;
                case ItemId.FirestormScroll:
                    CastFirestorm();
                    break;
                case ItemId.BlinkScroll:
                    CastBlink();
                    break;
                case ItemId.MappingScroll:
                    CastMapping();
                    break;
            }
        }

        private void CastFlare()
        {
            Emit(new GameEvent(GameEventType.Flare, Player.Id, to: Player.Position));
            Say("White light floods the room!", MessageTone.Good);
            foreach (Monster monster in Floor.Monsters.Where(m => Floor.HasLineOfSight(m.Position)).ToList())
            {
                monster.WindUp = null;
                monster.StunTurns = monster.Kind == MonsterKind.Boss ? FlareStunTurns / 2 : FlareStunTurns;
                if (monster.Kind == MonsterKind.Shade)
                {
                    DamageMonster(monster, 12, critical: false);
                }
            }

            for (int i = 0; i < Floor.Map.CellCount; i++)
            {
                GridPos pos = Floor.Map.PositionOf(i);
                if (Floor.HasLineOfSight(pos)) Floor.Map.MarkExplored(pos);
            }
        }

        private void CastFirestorm()
        {
            Emit(new GameEvent(GameEventType.Firestorm, Player.Id, to: Player.Position));
            Say("Fire runs along the floor!", MessageTone.Good);
            foreach (Monster monster in Floor.Monsters.Where(m => Floor.IsVisible(m.Position)).ToList())
            {
                monster.State = MonsterState.Hunting;
                DamageMonster(monster, 10 + 2 * FloorNumber, critical: false);
            }
        }

        private void CastBlink()
        {
            List<GridPos> cells = Floor.FindTiles(Tile.Floor)
                .Where(p => p.DistanceTo(Player.Position) >= 10 && Floor.MonsterAt(p) == null)
                .ToList();
            if (cells.Count == 0)
            {
                return;
            }

            GridPos from = Player.Position;
            Player.Position = Rng.Pick(cells);
            Emit(new GameEvent(GameEventType.Teleported, Player.Id, from, Player.Position));
            Say("The world folds. You are somewhere else.", MessageTone.Good);
            PickUpItem();
        }

        private void CastMapping()
        {
            // Floor cells and the walls that touch them; solid rock in between stays unknown.
            foreach (GridPos pos in Enumerable.Range(0, Floor.Map.CellCount).Select(Floor.Map.PositionOf))
            {
                if (Floor.Map[pos] == Tile.Wall) continue;
                Floor.Map.MarkExplored(pos);
                foreach (GridPos direction in GridPos.Directions)
                {
                    Floor.Map.MarkExplored(pos + direction);
                }
            }

            Emit(new GameEvent(GameEventType.Mapped, Player.Id, to: Player.Position));
            Say("Lines of the floor burn into your mind.", MessageTone.Good);
        }

        internal void MoveActor(Actor actor, GridPos to)
        {
            GridPos from = actor.Position;
            if (Floor.Map[to] == Tile.DoorClosed)
            {
                Floor.Map[to] = Tile.DoorOpen;
                Emit(new GameEvent(GameEventType.DoorOpened, actor.Id, to: to));
            }

            actor.Position = to;
            Emit(new GameEvent(GameEventType.Moved, actor.Id, from, to));
        }

        private void StrikeMonster(Monster monster, int attack, int accuracy)
        {
            bool sneak = monster.IsUnaware;
            AttackResult result = Combat.Resolve(
                attack, accuracy, monster.Defense, monster.Evasion, Rng, sneakAttack: sneak);
            monster.Target = Player.Position;
            if (monster.IsUnaware || monster.State == MonsterState.Searching)
            {
                monster.State = MonsterState.Hunting;
            }

            if (!result.Hit)
            {
                Emit(new GameEvent(GameEventType.Missed, monster.Id, to: monster.Position));
                Say("You miss the " + ShortName(monster) + ".");
                return;
            }

            string verb = sneak ? "ambush" : result.Critical ? "carve into" : "hit";
            Say("You " + verb + " " + WithArticle(monster) + " for " + result.Damage + ".");
            DamageMonster(monster, result.Damage, result.Critical);
        }

        private void DamageMonster(Monster monster, int damage, bool critical)
        {
            monster.Hp -= damage;
            Emit(new GameEvent(
                GameEventType.Damaged, monster.Id, to: monster.Position, amount: damage, critical: critical));
            if (monster.IsAlive)
            {
                return;
            }

            Floor.Monsters.Remove(monster);
            Kills++;
            Emit(new GameEvent(GameEventType.Died, monster.Id, to: monster.Position));
            Say(Capitalize(WithArticle(monster)) + " dies.", MessageTone.Good);
            if (monster.Kind == MonsterKind.Boss)
            {
                Status = GameStatus.Won;
                Emit(new GameEvent(GameEventType.Victory, Player.Id, to: Player.Position));
                Say("The dark lets go. Light climbs the stairs with you.", MessageTone.Important);
                return;
            }

            int blood = Player.PerkRank(PerkId.BloodPrice) * 2;
            if (blood > 0 && Player.Heal(blood) is int healed && healed > 0)
            {
                Emit(new GameEvent(GameEventType.Healed, Player.Id, to: Player.Position, amount: healed));
            }

            if (!monster.Summoned)
            {
                GainXp(monster.Def.Xp);
                if (Rng.Chance(12))
                {
                    ItemId drop = FloorPopulator.PickItem(FloorNumber, Rng);
                    DropOnFloor(drop, FloorPopulator.StackSize(drop, Rng), monster.Position);
                }
            }
        }

        /// <summary>A monster's basic attack, melee or ranged. Returns whether it hit.</summary>
        internal bool MonsterAttack(Monster monster, bool ranged = false, int bonusAttack = 0, int accuracyPenalty = 0)
        {
            Emit(new GameEvent(
                ranged ? GameEventType.Shot : GameEventType.Attacked, monster.Id, monster.Position, Player.Position));
            AttackResult result = Combat.Resolve(
                monster.Attack + bonusAttack, monster.Accuracy - accuracyPenalty, Player.Defense, Player.Evasion, Rng);
            if (!result.Hit)
            {
                Emit(new GameEvent(GameEventType.Missed, Player.Id, to: Player.Position));
                Say(Capitalize(WithArticle(monster)) + " misses you.");
                return false;
            }

            Say(
                Capitalize(WithArticle(monster)) + (ranged ? " shoots you for " : " hits you for ") + result.Damage + ".",
                MessageTone.Bad);
            DamagePlayer(result.Damage, result.Critical, monster);
            return true;
        }

        /// <summary>Resolves a prepared blow on every threatened cell. It cannot miss, only be avoided by moving.</summary>
        internal void MonsterSlam(Monster monster)
        {
            List<GridPos> area = BlowArea(monster).ToList();
            monster.WindUp = null;
            foreach (GridPos cell in area)
            {
                Emit(new GameEvent(GameEventType.Slam, monster.Id, monster.Position, cell));
            }

            if (!area.Contains(Player.Position))
            {
                Say(Capitalize(WithArticle(monster)) + " smashes empty stone.", MessageTone.Good);
                return;
            }

            int damage = System.Math.Max(1, monster.Attack * 3 / 2 - Player.Defense);
            Say(Capitalize(WithArticle(monster)) + " crushes you for " + damage + "!", MessageTone.Bad);
            DamagePlayer(damage, critical: true, monster);
        }

        internal void DrainOil()
        {
            Player.Lantern.Drain(MothDrainTurns * Lantern.UnitsPerTurn);
            Emit(new GameEvent(GameEventType.OilDrained, Player.Id, to: Player.Position));
            Say("The moth drinks from your lantern.", MessageTone.Bad);
        }

        private void DamagePlayer(int damage, bool critical, Monster source)
        {
            Player.Hp -= damage;
            Emit(new GameEvent(
                GameEventType.Damaged, Player.Id, to: Player.Position, amount: damage, critical: critical));
            if (Player.IsAlive)
            {
                return;
            }

            if (Player.PerkRank(PerkId.SecondWind) > 0 && !Player.SecondWindUsed)
            {
                Player.SecondWindUsed = true;
                Player.Hp = Player.MaxHp / 2;
                Emit(new GameEvent(GameEventType.Healed, Player.Id, to: Player.Position, amount: Player.Hp));
                Say("Second Wind! You refuse to fall.", MessageTone.Important);
                return;
            }

            Player.Hp = 0;
            Status = GameStatus.Dead;
            KilledBy = WithArticle(source);
            Emit(new GameEvent(GameEventType.Defeat, Player.Id, to: Player.Position));
            Say("You die on floor " + FloorNumber + ".", MessageTone.Important);
        }

        private static string ShortName(Monster monster) =>
            monster.Kind == MonsterKind.Boss ? "Wick Eater" : monster.Name;

        internal static string WithArticle(Monster monster) =>
            monster.Kind == MonsterKind.Boss ? monster.Name : "the " + monster.Name;

        internal static string Capitalize(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}

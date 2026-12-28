using System;
using System.Collections.Generic;
using System.Linq;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Ai;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Pathfinding;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Session
{
    public enum GameStatus
    {
        Playing,
        ChoosingPerk,
        Dead,
        Won,
    }

    /// <summary>
    /// One run of the game: the single entry point for a front end. Call <see cref="Perform"/> with an
    /// action, then read the state and replay <see cref="TakeEvents"/>. This half holds the state and the
    /// turn loop; GameSession.Actions.cs holds what actions do.
    /// </summary>
    public sealed partial class GameSession
    {
        public const int FinalFloor = 8;
        public const int PerkChoices = 3;

        private const int RegenerationInterval = 14;
        private const int ReinforcementInterval = 130;
        private const int MaxReinforcements = 3;

        private readonly ulong _runSeed;
        private readonly List<GameEvent> _events = new List<GameEvent>();
        private List<PerkId> _perkOffer = new List<PerkId>();
        private DistanceMap? _toPlayer;
        private DistanceMap? _fromPlayer;

        /// <summary>Creates an empty session; NewGame and SaveCodec fill it in.</summary>
        internal GameSession(string seedText)
        {
            SeedText = RunSeed.Normalize(seedText);
            _runSeed = RunSeed.ToNumber(SeedText);
            Rng = Rng.FromSeed(_runSeed);
        }

        public string SeedText { get; }
        public int FloorNumber { get; internal set; }
        public FloorState Floor { get; internal set; } = null!;
        public Player Player { get; } = new Player();
        public GameStatus Status { get; internal set; } = GameStatus.Playing;
        public MessageLog Log { get; } = new MessageLog();

        /// <summary>Turns taken in the whole run.</summary>
        public int Turn { get; internal set; }
        public int TurnsOnFloor { get; internal set; }
        public int Kills { get; internal set; }

        /// <summary>What ended the run, for the summary screen.</summary>
        public string? KilledBy { get; internal set; }

        /// <summary>Perks on offer while <see cref="Status"/> is ChoosingPerk.</summary>
        public IReadOnlyList<PerkId> PerkOffer => _perkOffer;

        public bool IsBossFloor => FloorNumber == FinalFloor;
        public Monster? Boss => Floor.Monsters.Find(m => m.Kind == MonsterKind.Boss);

        /// <summary>Drives combat and AI. Layouts use their own per-floor generators.</summary>
        internal Rng Rng { get; set; }
        internal int NextActorId { get; set; } = 1;
        internal int Reinforcements { get; set; }

        public static GameSession NewGame(string seedText)
        {
            var session = new GameSession(seedText);
            Player player = session.Player;
            player.Id = session.NextActorId++;
            player.Hp = player.MaxHp;
            player.Inventory.SetEquipped(ItemId.Dagger);
            player.Inventory.TryAdd(ItemId.HealingPotion);
            player.Inventory.TryAdd(ItemId.OilFlask);
            player.Inventory.TryAdd(ItemId.ThrowingKnife, 4);
            session.Say("Your lantern is full. It will not stay that way.", MessageTone.Important);
            session.EnterFloor(1);
            return session;
        }

        /// <summary>
        /// Executes an action and, if it took time, lets the monsters respond. Returns false when the action
        /// was impossible, in which case no turn passes.
        /// </summary>
        public bool Perform(PlayerAction action)
        {
            if (Status != GameStatus.Playing)
            {
                return false;
            }

            switch (Execute(action))
            {
                case ActionOutcome.Invalid:
                    return false;
                case ActionOutcome.FreeAction:
                    RefreshVision();
                    return true;
                default:
                    EndTurn();
                    return true;
            }
        }

        public void ChoosePerk(int index)
        {
            if (Status != GameStatus.ChoosingPerk || index < 0 || index >= _perkOffer.Count)
            {
                return;
            }

            PerkDef perk = PerkCatalog.Get(_perkOffer[index]);
            int maxHpBefore = Player.MaxHp;
            Player.AddPerk(perk.Id);
            Player.Heal(Player.MaxHp - maxHpBefore);
            Player.PendingPerks--;
            Say("You gain " + perk.Name + ".", MessageTone.Good);
            Status = GameStatus.Playing;
            _perkOffer.Clear();
            RefreshVision();
            OfferPerkIfPending();
        }

        /// <summary>Returns the events since the last call, in the order they happened.</summary>
        public List<GameEvent> TakeEvents()
        {
            var result = new List<GameEvent>(_events);
            _events.Clear();
            return result;
        }

        /// <summary>
        /// A creature the player can sense in the dark: in line of sight but outside the light. The front end
        /// draws only its eyes.
        /// </summary>
        public bool IsGlimpsed(Monster monster) =>
            !Floor.IsVisible(monster.Position)
            && Floor.HasLineOfSight(monster.Position)
            && monster.State != MonsterState.Asleep;

        /// <summary>Cells that will be hit next turn by monsters preparing a heavy blow.</summary>
        public IEnumerable<GridPos> ThreatenedCells() =>
            Floor.Monsters.Where(m => m.WindUp != null).SelectMany(BlowArea).Distinct();

        /// <summary>A brute hits one cell; the boss sweeps everything around itself.</summary>
        internal IEnumerable<GridPos> BlowArea(Monster monster)
        {
            if (monster.Kind == MonsterKind.Boss)
            {
                return GridPos.Directions.Select(d => monster.Position + d).Where(p => Floor.Map.IsWalkable(p));
            }

            return new[] { monster.WindUp!.Value };
        }

        /// <summary>Steps to the player from anywhere, computed at most once per player position.</summary>
        internal DistanceMap ToPlayer => _toPlayer ??= DistanceMap.FromGoal(Floor.Map, Player.Position);

        internal DistanceMap FromPlayer => _fromPlayer ??= ToPlayer.ToFleeMap();

        internal void Say(string text, MessageTone tone = MessageTone.Info) => Log.Add(text, tone, Turn);

        internal void Emit(GameEvent gameEvent) => _events.Add(gameEvent);

        internal void RefreshVision()
        {
            _toPlayer = null;
            _fromPlayer = null;
            Floor.UpdateVision(Player.Position, Player.LightRadius);
        }

        internal void RestorePerkOffer(List<PerkId> offer) => _perkOffer = offer;

        internal void EnterFloor(int number)
        {
            FloorNumber = number;
            TurnsOnFloor = 0;
            Reinforcements = 0;

            Rng layoutRng = Rng.FromSeed(RunSeed.ForFloor(_runSeed, number));
            FloorLayout layout = IsBossFloor
                ? DungeonGenerator.GenerateBossFloor(layoutRng)
                : DungeonGenerator.Generate(layoutRng);
            Floor = new FloorState(layout.Map, layout.Rooms);
            FloorPopulator.Populate(Floor, layout, number, IsBossFloor, layoutRng);
            foreach (Monster monster in Floor.Monsters)
            {
                monster.Id = NextActorId++;
            }

            UpdateBossArmor();
            Player.Position = layout.Start;
            RefreshVision();
            Emit(new GameEvent(GameEventType.FloorEntered, Player.Id, to: layout.Start, amount: number));
            Say(
                IsBossFloor
                    ? "Floor 8. Something down here eats light. Four cold braziers wait."
                    : "Floor " + number + ".",
                MessageTone.Important);
        }

        private void EndTurn()
        {
            Turn++;
            TurnsOnFloor++;
            RefreshVision();

            // Copy: monsters can die or be summoned while the list is being walked.
            foreach (Monster monster in Floor.Monsters.ToList())
            {
                if (Status != GameStatus.Playing) break;
                if (monster.IsAlive) MonsterBrain.TakeTurn(monster, this);
            }

            if (Status != GameStatus.Playing)
            {
                RefreshVision();
                return;
            }

            BurnLantern();
            if (Player.MightTurns > 0) Player.MightTurns--;
            if (Turn % RegenerationInterval == 0) Player.Heal(1);
            SpawnReinforcement();
            RefreshVision();
            OfferPerkIfPending();
        }

        private void BurnLantern()
        {
            double before = Player.Lantern.Fraction;
            Player.Lantern.Burn(Player.OilSavingPercent);
            double after = Player.Lantern.Fraction;
            if (before > 0.25 && after <= 0.25)
            {
                Say("The flame is getting low.", MessageTone.Bad);
            }
            else if (before > 0 && after <= 0)
            {
                Say("Your lantern goes out. The dark leans in.", MessageTone.Bad);
            }
        }

        /// <summary>Lingering has a price: now and then something new wanders in, out of sight.</summary>
        private void SpawnReinforcement()
        {
            if (IsBossFloor || Reinforcements >= MaxReinforcements || TurnsOnFloor % ReinforcementInterval != 0)
            {
                return;
            }

            for (int attempt = 0; attempt < 30; attempt++)
            {
                GridPos pos = Floor.Rooms[Rng.Next(Floor.Rooms.Count)].Center;
                bool free = Floor.Map[pos] == Tile.Floor && Floor.MonsterAt(pos) == null;
                if (free && pos.DistanceTo(Player.Position) > FloorState.SightLimit)
                {
                    Spawn(FloorPopulator.PickMonster(FloorNumber, Rng), pos, summoned: false);
                    Reinforcements++;
                    return;
                }
            }
        }

        internal Monster Spawn(MonsterKind kind, GridPos pos, bool summoned)
        {
            Monster monster = MonsterCatalog.Create(kind, FloorNumber);
            monster.Id = NextActorId++;
            monster.Position = pos;
            monster.Summoned = summoned;
            monster.State = summoned ? MonsterState.Hunting : MonsterState.Wandering;
            Floor.Monsters.Add(monster);
            if (summoned)
            {
                Emit(new GameEvent(GameEventType.Summoned, monster.Id, to: pos));
            }

            return monster;
        }

        private void GainXp(int amount)
        {
            Player.Xp += amount;
            while (Player.Xp >= Player.XpToNextLevel)
            {
                Player.Xp -= Player.XpToNextLevel;
                int maxHpBefore = Player.MaxHp;
                Player.Level++;
                Player.PendingPerks++;
                Player.Heal(Player.MaxHp - maxHpBefore + Player.MaxHp / 10);
                Say("You reach level " + Player.Level + "!", MessageTone.Good);
                Emit(new GameEvent(GameEventType.LevelUp, Player.Id, to: Player.Position, amount: Player.Level));
            }
        }

        private void OfferPerkIfPending()
        {
            if (Player.PendingPerks <= 0 || Status != GameStatus.Playing)
            {
                return;
            }

            List<PerkId> available = PerkCatalog.All
                .Where(p => Player.PerkRank(p.Id) < p.MaxRank)
                .Select(p => p.Id)
                .ToList();
            Rng.Shuffle(available);
            _perkOffer = available.Take(PerkChoices).ToList();
            Status = GameStatus.ChoosingPerk;
        }
    }
}

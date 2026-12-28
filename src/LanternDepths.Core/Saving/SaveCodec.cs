using System;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Saving
{
    /// <summary>The save text is damaged, edited or from another version.</summary>
    public sealed class SaveFormatException : Exception
    {
        public SaveFormatException(string message, Exception? inner = null)
            : base(message, inner)
        {
        }
    }

    /// <summary>
    /// Converts a session to JSON and back. The random generator state is included, so a resumed run
    /// continues exactly as it would have without the interruption.
    /// </summary>
    public static class SaveCodec
    {
        public const int CurrentVersion = 1;

        /// <summary>Symbol of each tile, indexed by the Tile enum.</summary>
        private const string TileSymbols = "#.+'>oO";

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        public static string Serialize(GameSession session) => JsonSerializer.Serialize(ToData(session), Options);

        public static GameSession Deserialize(string json)
        {
            try
            {
                SaveData data = JsonSerializer.Deserialize<SaveData>(json, Options)
                    ?? throw new SaveFormatException("The save is empty.");
                if (data.Version != CurrentVersion)
                {
                    throw new SaveFormatException("Unsupported save version " + data.Version + ".");
                }

                return FromData(data);
            }
            catch (Exception e) when (!(e is SaveFormatException))
            {
                // Bad JSON, missing lists, out-of-range positions: for the caller it is all the same.
                throw new SaveFormatException("The save cannot be read.", e);
            }
        }

        private static SaveData ToData(GameSession session)
        {
            Player player = session.Player;
            DungeonMap map = session.Floor.Map;
            var tiles = new StringBuilder(map.CellCount);
            var explored = new StringBuilder(map.CellCount);
            for (int i = 0; i < map.CellCount; i++)
            {
                GridPos pos = map.PositionOf(i);
                tiles.Append(TileSymbols[(int)map[pos]]);
                explored.Append(map.IsExplored(pos) ? '1' : '0');
            }

            return new SaveData
            {
                Version = CurrentVersion,
                Seed = session.SeedText,
                RngState = session.Rng.State,
                NextActorId = session.NextActorId,
                Floor = session.FloorNumber,
                Turn = session.Turn,
                TurnsOnFloor = session.TurnsOnFloor,
                Reinforcements = session.Reinforcements,
                Kills = session.Kills,
                Status = session.Status,
                PerkOffer = session.PerkOffer.ToList(),
                Player = new PlayerData
                {
                    Id = player.Id,
                    X = player.Position.X,
                    Y = player.Position.Y,
                    Hp = player.Hp,
                    Level = player.Level,
                    Xp = player.Xp,
                    PendingPerks = player.PendingPerks,
                    MightTurns = player.MightTurns,
                    SecondWindUsed = player.SecondWindUsed,
                    Oil = player.Lantern.Oil,
                    Shuttered = player.Lantern.Shuttered,
                    Perks = player.Perks.ToList(),
                    Equipped = new[] { player.Inventory.Weapon, player.Inventory.Armor, player.Inventory.Charm }
                        .Where(d => d != null).Select(d => d!.Id).ToList(),
                    Pack = player.Inventory.Slots
                        .Select(s => new StackData { Id = s.Id, Count = s.Count }).ToList(),
                },
                Map = new MapData
                {
                    Width = map.Width,
                    Height = map.Height,
                    Tiles = tiles.ToString(),
                    Explored = explored.ToString(),
                    Rooms = session.Floor.Rooms
                        .Select(r => new RoomData { X = r.X, Y = r.Y, Width = r.Width, Height = r.Height }).ToList(),
                },
                Monsters = session.Floor.Monsters.Select(ToData).ToList(),
                Items = session.Floor.Items.Select(i => new FloorItemData
                {
                    Id = i.Id,
                    Count = i.Count,
                    X = i.Position.X,
                    Y = i.Position.Y,
                    Seen = i.Seen,
                    Discarded = i.Discarded,
                }).ToList(),
                Log = session.Log.Messages.Select(m => new MessageData
                {
                    Text = m.Text,
                    Tone = m.Tone,
                    Turn = m.Turn,
                    Count = m.Count,
                }).ToList(),
            };
        }

        private static MonsterData ToData(Monster monster) => new MonsterData
        {
            Id = monster.Id,
            Kind = monster.Kind,
            X = monster.Position.X,
            Y = monster.Position.Y,
            Hp = monster.Hp,
            MaxHp = monster.MaxHp,
            Attack = monster.Attack,
            State = monster.State,
            StateTurns = monster.StateTurns,
            Cooldown = monster.Cooldown,
            StunTurns = monster.StunTurns,
            Summoned = monster.Summoned,
            Target = ToArray(monster.Target),
            WindUp = ToArray(monster.WindUp),
        };

        private static GameSession FromData(SaveData data)
        {
            var session = new GameSession(data.Seed)
            {
                Rng = Rng.FromState(data.RngState),
                NextActorId = data.NextActorId,
                FloorNumber = data.Floor,
                Turn = data.Turn,
                TurnsOnFloor = data.TurnsOnFloor,
                Reinforcements = data.Reinforcements,
                Kills = data.Kills,
                Status = data.Status,
                Floor = RestoreFloor(data),
            };
            session.RestorePerkOffer(data.PerkOffer);
            RestorePlayer(session.Player, data.Player);
            foreach (MessageData message in data.Log)
            {
                session.Log.Restore(new LogMessage(message.Text, message.Tone, message.Turn, message.Count));
            }

            if (!session.Floor.Map.IsWalkable(session.Player.Position))
            {
                throw new SaveFormatException("The player is inside a wall.");
            }

            session.UpdateBossArmor();
            session.RefreshVision();
            return session;
        }

        private static FloorState RestoreFloor(SaveData data)
        {
            var map = new DungeonMap(data.Map.Width, data.Map.Height);
            for (int i = 0; i < map.CellCount; i++)
            {
                GridPos pos = map.PositionOf(i);
                int tile = TileSymbols.IndexOf(data.Map.Tiles[i]);
                map[pos] = tile >= 0 ? (Tile)tile : throw new SaveFormatException("Unknown tile symbol.");
                if (data.Map.Explored[i] == '1') map.MarkExplored(pos);
            }

            var floor = new FloorState(map, data.Map.Rooms.Select(r => new Room(r.X, r.Y, r.Width, r.Height)).ToList());
            foreach (MonsterData m in data.Monsters)
            {
                floor.Monsters.Add(new Monster(m.Kind, m.MaxHp, m.Attack)
                {
                    Id = m.Id,
                    Position = new GridPos(m.X, m.Y),
                    Hp = m.Hp,
                    State = m.State,
                    StateTurns = m.StateTurns,
                    Cooldown = m.Cooldown,
                    StunTurns = m.StunTurns,
                    Summoned = m.Summoned,
                    Target = ToPosition(m.Target),
                    WindUp = ToPosition(m.WindUp),
                });
            }

            foreach (FloorItemData item in data.Items)
            {
                floor.Items.Add(new FloorItem(item.Id, item.Count, new GridPos(item.X, item.Y))
                {
                    Seen = item.Seen,
                    Discarded = item.Discarded,
                });
            }

            return floor;
        }

        private static void RestorePlayer(Player player, PlayerData data)
        {
            player.Id = data.Id;
            player.Position = new GridPos(data.X, data.Y);
            player.Level = data.Level;
            player.Xp = data.Xp;
            player.PendingPerks = data.PendingPerks;
            player.MightTurns = data.MightTurns;
            player.SecondWindUsed = data.SecondWindUsed;
            player.Lantern.Oil = data.Oil;
            player.Lantern.Shuttered = data.Shuttered;
            foreach (PerkId perk in data.Perks) player.AddPerk(perk);
            foreach (ItemId id in data.Equipped) player.Inventory.SetEquipped(id);
            foreach (StackData stack in data.Pack) player.Inventory.TryAdd(stack.Id, stack.Count);
            player.Hp = data.Hp;
        }

        private static int[]? ToArray(GridPos? pos) => pos == null ? null : new[] { pos.Value.X, pos.Value.Y };

        private static GridPos? ToPosition(int[]? pair) =>
            pair == null ? (GridPos?)null : new GridPos(pair[0], pair[1]);
    }
}

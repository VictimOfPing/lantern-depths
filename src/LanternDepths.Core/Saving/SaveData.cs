using System.Collections.Generic;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Items;
using LanternDepths.Core.Session;

namespace LanternDepths.Core.Saving
{
    // Plain data objects that define the save file format. They are separate from the game classes so the
    // rules can be refactored without silently changing what is written to disk.

    public sealed class SaveData
    {
        public int Version { get; set; }
        public string Seed { get; set; } = "";
        public ulong RngState { get; set; }
        public int NextActorId { get; set; }
        public int Floor { get; set; }
        public int Turn { get; set; }
        public int TurnsOnFloor { get; set; }
        public int Reinforcements { get; set; }
        public int Kills { get; set; }
        public GameStatus Status { get; set; }
        public List<PerkId> PerkOffer { get; set; } = new List<PerkId>();
        public PlayerData Player { get; set; } = new PlayerData();
        public MapData Map { get; set; } = new MapData();
        public List<MonsterData> Monsters { get; set; } = new List<MonsterData>();
        public List<FloorItemData> Items { get; set; } = new List<FloorItemData>();
        public List<MessageData> Log { get; set; } = new List<MessageData>();
    }

    public sealed class PlayerData
    {
        public int Id { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Hp { get; set; }
        public int Level { get; set; }
        public int Xp { get; set; }
        public int PendingPerks { get; set; }
        public int MightTurns { get; set; }
        public bool SecondWindUsed { get; set; }
        public int Oil { get; set; }
        public bool Shuttered { get; set; }
        public List<PerkId> Perks { get; set; } = new List<PerkId>();
        public List<ItemId> Equipped { get; set; } = new List<ItemId>();
        public List<StackData> Pack { get; set; } = new List<StackData>();
    }

    public sealed class StackData
    {
        public ItemId Id { get; set; }
        public int Count { get; set; }
    }

    public sealed class MapData
    {
        public int Width { get; set; }
        public int Height { get; set; }

        /// <summary>One character per cell, row by row; see SaveCodec for the symbols.</summary>
        public string Tiles { get; set; } = "";

        /// <summary>'1' for every explored cell.</summary>
        public string Explored { get; set; } = "";
        public List<RoomData> Rooms { get; set; } = new List<RoomData>();
    }

    public sealed class RoomData
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }

    public sealed class MonsterData
    {
        public int Id { get; set; }
        public MonsterKind Kind { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Hp { get; set; }
        public int MaxHp { get; set; }
        public int Attack { get; set; }
        public MonsterState State { get; set; }
        public int StateTurns { get; set; }
        public int Cooldown { get; set; }
        public int StunTurns { get; set; }
        public bool Summoned { get; set; }
        public int[]? Target { get; set; }
        public int[]? WindUp { get; set; }
    }

    public sealed class FloorItemData
    {
        public ItemId Id { get; set; }
        public int Count { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool Seen { get; set; }
        public bool Discarded { get; set; }
    }

    public sealed class MessageData
    {
        public string Text { get; set; } = "";
        public MessageTone Tone { get; set; }
        public int Turn { get; set; }
        public int Count { get; set; }
    }
}

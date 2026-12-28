using LanternDepths.Core.Common;

namespace LanternDepths.Core.Session
{
    public enum GameEventType
    {
        Moved,
        Attacked,
        Missed,
        Damaged,
        Died,
        Healed,
        Shot,
        WindUp,
        Slam,
        Summoned,
        OilDrained,
        OilRefilled,
        ItemPicked,
        ItemUsed,
        Equipped,
        DoorOpened,
        BrazierLit,
        BrazierSnuffed,
        Flare,
        Firestorm,
        Teleported,
        Mapped,
        ShutterToggled,
        LevelUp,
        FloorEntered,
        Alerted,
        Victory,
        Defeat,
    }

    /// <summary>
    /// Something that happened during a turn, in order. The core never waits for animations: it resolves
    /// the whole turn at once and the front end replays these events at its own pace.
    /// </summary>
    public readonly struct GameEvent
    {
        public GameEvent(
            GameEventType type, int actorId = 0, GridPos from = default, GridPos to = default,
            int amount = 0, bool critical = false)
        {
            Type = type;
            ActorId = actorId;
            From = from;
            To = to;
            Amount = amount;
            Critical = critical;
        }

        public GameEventType Type { get; }
        public int ActorId { get; }
        public GridPos From { get; }
        public GridPos To { get; }
        public int Amount { get; }
        public bool Critical { get; }
    }
}

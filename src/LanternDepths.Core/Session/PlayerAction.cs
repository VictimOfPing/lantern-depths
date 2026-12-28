using LanternDepths.Core.Common;

namespace LanternDepths.Core.Session
{
    public enum ActionType
    {
        Move,
        Wait,
        Throw,
        UseItem,
        DropItem,
        Descend,
        ToggleShutter,
    }

    /// <summary>A command from the player. The same type is used by the keyboard, the mouse and the bot.</summary>
    public readonly struct PlayerAction
    {
        private PlayerAction(ActionType type, GridPos target, int slot)
        {
            Type = type;
            Target = target;
            Slot = slot;
        }

        public ActionType Type { get; }

        /// <summary>Direction for Move, map cell for Throw.</summary>
        public GridPos Target { get; }
        public int Slot { get; }

        /// <summary>Walk, attack or light a brazier, depending on what is in that direction.</summary>
        public static PlayerAction Move(GridPos direction) => new PlayerAction(ActionType.Move, direction, -1);
        public static PlayerAction Wait() => new PlayerAction(ActionType.Wait, default, -1);
        public static PlayerAction Throw(GridPos target) => new PlayerAction(ActionType.Throw, target, -1);
        public static PlayerAction UseItem(int slot) => new PlayerAction(ActionType.UseItem, default, slot);
        public static PlayerAction DropItem(int slot) => new PlayerAction(ActionType.DropItem, default, slot);
        public static PlayerAction Descend() => new PlayerAction(ActionType.Descend, default, -1);
        public static PlayerAction ToggleShutter() => new PlayerAction(ActionType.ToggleShutter, default, -1);

        public override string ToString() => $"{Type} {Target} {Slot}";
    }
}

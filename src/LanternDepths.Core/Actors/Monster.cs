using LanternDepths.Core.Common;

namespace LanternDepths.Core.Actors
{
    public enum MonsterKind
    {
        Rat,
        Moth,
        Archer,
        Shade,
        Brute,
        Acolyte,
        Boss,
    }

    /// <summary>States of the monster state machine; transitions live in Ai/MonsterBrain.cs.</summary>
    public enum MonsterState
    {
        Asleep,
        Wandering,
        Hunting,
        Searching,
        Fleeing,
    }

    public sealed class Monster : Actor
    {
        internal Monster(MonsterKind kind, int maxHp, int attack)
        {
            Kind = kind;
            MaxHp = maxHp;
            Attack = attack;
            Hp = maxHp;
            BaseDefense = Def.Defense;
        }

        public MonsterKind Kind { get; }
        public MonsterDef Def => MonsterCatalog.Get(Kind);
        public override string Name => Def.Name;
        public override int MaxHp { get; }
        public override int Attack { get; }

        /// <summary>Changes only for the boss, whose armor depends on the braziers.</summary>
        internal int BaseDefense { get; set; }
        public override int Defense => BaseDefense;
        public override int Accuracy => Def.Accuracy;
        public override int Evasion => Def.Evasion;

        public MonsterState State { get; internal set; } = MonsterState.Asleep;

        /// <summary>Where the player was last noticed, or the wandering destination.</summary>
        public GridPos? Target { get; internal set; }

        /// <summary>Turns left in the current Searching or Fleeing state.</summary>
        public int StateTurns { get; internal set; }

        /// <summary>General-purpose timer owned by the tactic of each monster kind (reload, spell, lunge).</summary>
        public int Cooldown { get; internal set; }

        /// <summary>Set while a heavy blow is being prepared; it lands on the next turn.</summary>
        public GridPos? WindUp { get; internal set; }
        public int StunTurns { get; internal set; }

        /// <summary>Summoned creatures give no experience, so they cannot be farmed.</summary>
        public bool Summoned { get; internal set; }

        /// <summary>The monster has not noticed the player: the first hit is a sneak attack.</summary>
        public bool IsUnaware => State == MonsterState.Asleep || State == MonsterState.Wandering;
    }
}

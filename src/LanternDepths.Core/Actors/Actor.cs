using System;
using LanternDepths.Core.Common;

namespace LanternDepths.Core.Actors
{
    /// <summary>What the player and the monsters have in common.</summary>
    public abstract class Actor
    {
        /// <summary>Stable id the renderer uses to follow an actor between turns.</summary>
        public int Id { get; internal set; }
        public GridPos Position { get; internal set; }
        public int Hp { get; internal set; }

        public abstract string Name { get; }
        public abstract int MaxHp { get; }
        public abstract int Attack { get; }
        public abstract int Defense { get; }

        /// <summary>Chance in percent to hit, before the target's evasion.</summary>
        public abstract int Accuracy { get; }
        public abstract int Evasion { get; }

        public bool IsAlive => Hp > 0;
        public double HealthFraction => (double)Hp / MaxHp;

        internal int Heal(int amount)
        {
            int before = Hp;
            Hp = Math.Min(MaxHp, Hp + amount);
            return Hp - before;
        }
    }
}

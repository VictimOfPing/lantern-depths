using System;
using LanternDepths.Core.Common;

namespace LanternDepths.Core.Session
{
    public readonly struct AttackResult
    {
        public AttackResult(bool hit, bool critical, int damage)
        {
            Hit = hit;
            Critical = critical;
            Damage = damage;
        }

        public bool Hit { get; }
        public bool Critical { get; }
        public int Damage { get; }
    }

    /// <summary>The attack formula, kept free of any game state so it can be tested on its own.</summary>
    public static class Combat
    {
        public const int CriticalChance = 6;

        /// <summary>
        /// Hit chance is accuracy minus evasion (clamped to 10-98%). Damage is attack ±20% minus defense,
        /// at least 1. Criticals and sneak attacks double the attack before defense is applied.
        /// </summary>
        public static AttackResult Resolve(
            int attack, int accuracy, int defense, int evasion, Rng rng, bool sneakAttack = false)
        {
            int hitChance = Math.Min(98, Math.Max(10, accuracy - evasion));
            if (!sneakAttack && !rng.Chance(hitChance))
            {
                return new AttackResult(false, false, 0);
            }

            bool critical = sneakAttack || rng.Chance(CriticalChance);
            int spread = Math.Max(1, attack / 5);
            int power = attack + rng.Range(-spread, spread);
            int damage = Math.Max(1, (critical ? power * 2 : power) - defense);
            return new AttackResult(true, critical, damage);
        }
    }
}

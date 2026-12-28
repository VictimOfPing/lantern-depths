using System;

namespace LanternDepths.Core.Actors
{
    /// <summary>
    /// The central resource. Oil is stored in hundredths of a turn, so percentage bonuses stay exact
    /// integers and the simulation remains deterministic.
    /// </summary>
    public sealed class Lantern
    {
        public const int UnitsPerTurn = 100;
        public const int MaxOil = 300 * UnitsPerTurn;
        public const int BaseMinRadius = 2;
        public const int BaseMaxRadius = 8;
        public const int ShutteredRadius = 3;

        public int Oil { get; internal set; } = MaxOil;

        /// <summary>A shuttered lantern burns a third of the oil and draws less attention, but shows less.</summary>
        public bool Shuttered { get; internal set; }

        public double Fraction => (double)Oil / MaxOil;
        public bool IsEmpty => Oil == 0;

        /// <summary>Full oil gives radius 8 and it shrinks step by step to 2; without oil only 1 is left.</summary>
        public int RadiusWithBonus(int bonus)
        {
            if (IsEmpty)
            {
                return 1;
            }

            int steps = BaseMaxRadius - BaseMinRadius;
            int radius = BaseMinRadius + (Oil * steps + MaxOil - 1) / MaxOil + bonus;
            return Shuttered ? Math.Min(radius, ShutteredRadius) : radius;
        }

        internal void Burn(int savingPercent)
        {
            int amount = UnitsPerTurn * (100 - savingPercent) / 100;
            if (Shuttered)
            {
                amount /= 3;
            }

            Drain(amount);
        }

        internal void Drain(int units) => Oil = Math.Max(0, Oil - units);

        internal void Refill(int units) => Oil = Math.Min(MaxOil, Oil + units);
    }
}

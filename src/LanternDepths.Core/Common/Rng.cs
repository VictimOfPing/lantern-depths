using System;
using System.Collections.Generic;

namespace LanternDepths.Core.Common
{
    /// <summary>
    /// PCG32 random generator. System.Random is avoided because its sequence is not guaranteed
    /// to be the same across runtimes and its state cannot be saved.
    /// </summary>
    public sealed class Rng
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;

        /// <summary>The whole generator state; storing it in a save makes the future reproducible.</summary>
        public ulong State { get; private set; }

        private Rng(ulong state)
        {
            State = state;
        }

        public static Rng FromSeed(ulong seed)
        {
            var rng = new Rng(unchecked(seed + Increment));
            rng.NextUInt();
            return rng;
        }

        public static Rng FromState(ulong state) => new Rng(state);

        public uint NextUInt()
        {
            unchecked
            {
                ulong old = State;
                State = old * Multiplier + Increment;
                uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
                int rotation = (int)(old >> 59);
                return (xorShifted >> rotation) | (xorShifted << (-rotation & 31));
            }
        }

        /// <summary>Uniform integer in [0, maxExclusive).</summary>
        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            }

            // Reject the few values that would make a plain modulo biased.
            uint bound = (uint)maxExclusive;
            uint threshold = (uint)((0x100000000UL - bound) % bound);
            uint value;
            do
            {
                value = NextUInt();
            }
            while (value < threshold);

            return (int)(value % bound);
        }

        /// <summary>Uniform integer in [min, max], both ends included.</summary>
        public int Range(int min, int max) => min + Next(max - min + 1);

        public bool Chance(int percent) => Next(100) < percent;

        public T Pick<T>(IReadOnlyList<T> items) => items[Next(items.Count)];

        public void Shuffle<T>(IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}

using System.Text;

namespace LanternDepths.Core.Common
{
    /// <summary>Turns the short text seed shown to the player into numbers for the generators.</summary>
    public static class RunSeed
    {
        public const int MaxLength = 10;
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        /// <summary>Keeps only letters and digits, upper-cased, so "ember 42" and "EMBER42" are the same run.</summary>
        public static string Normalize(string text)
        {
            var result = new StringBuilder(MaxLength);
            foreach (char c in text.ToUpperInvariant())
            {
                bool allowed = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                if (allowed && result.Length < MaxLength)
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }

        public static string FromNumber(ulong number)
        {
            Rng rng = Rng.FromSeed(number);
            var result = new StringBuilder(6);
            for (int i = 0; i < 6; i++)
            {
                result.Append(Alphabet[rng.Next(Alphabet.Length)]);
            }

            return result.ToString();
        }

        /// <summary>FNV-1a. string.GetHashCode is randomised per process, so it cannot be used here.</summary>
        public static ulong ToNumber(string seedText)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                foreach (char c in seedText)
                {
                    hash = (hash ^ c) * 1099511628211UL;
                }

                return hash;
            }
        }

        /// <summary>
        /// Independent seed for each floor, so the layout never depends on how earlier floors were played.
        /// </summary>
        public static ulong ForFloor(ulong runSeed, int floor)
        {
            unchecked
            {
                ulong z = runSeed + (ulong)floor * 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}

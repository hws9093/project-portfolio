namespace Claw
{
    public static class DaySeed
    {
        // FNV-1a over fixed-width integers and UTF-16 code units. No process-specific string hash.
        public static uint Key(int slotSeed, int day, string purpose, int stableId = 0)
        {
            unchecked
            {
                uint hash = 2166136261;
                AddInt(ref hash, slotSeed);
                AddInt(ref hash, day);
                AddInt(ref hash, stableId);
                foreach (char c in purpose)
                {
                    hash = (hash ^ (byte)c) * 16777619;
                    hash = (hash ^ (byte)(c >> 8)) * 16777619;
                }
                return hash;
            }
        }

        static void AddInt(ref uint hash, int value)
        {
            unchecked
            {
                for (int shift = 0; shift < 32; shift += 8)
                    hash = (hash ^ (byte)(value >> shift)) * 16777619;
            }
        }

        public static System.Random Random(int slotSeed, int day, string purpose, int stableId) =>
            new((int)(Fraction(slotSeed, day, purpose, stableId) * int.MaxValue));

        public static double Fraction(int slotSeed, int day, string purpose, int stableId = 0)
        {
            unchecked
            {
                uint value = Key(slotSeed, day, purpose, stableId);
                value ^= value >> 16;
                value *= 0x7feb352d;
                value ^= value >> 15;
                value *= 0x846ca68b;
                value ^= value >> 16;
                return value / 4294967296.0;
            }
        }
    }
}

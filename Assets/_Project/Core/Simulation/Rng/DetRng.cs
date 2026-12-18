using System.Runtime.CompilerServices;

namespace Core.Simulation
{
    public static class DetRng
    {
        public const int ChDecide = 1;
        public const int ChRumor = 2;
        public const int ChBetray = 3;
        public const int ChGoal = 4;
        public const int ChDefeat = 5;
        public const int ChAppend = 6;
        public const int ChMigrate = 7;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong SplitMix64(ref ulong s)
        {
            ulong z = (s += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong Hash(ulong seed, int entity, long tick, int ch)
        {
            ulong z = seed
                ^ (unchecked((ulong)entity) * 0x9E3779B97F4A7C15UL)
                ^ (unchecked((ulong)tick) << 20)
                ^ unchecked((ulong)ch);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Unit(ulong seed, int entity, long tick, int ch)
        {
            return (Hash(seed, entity, tick, ch) >> 40) * (1.0f / 16777216.0f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float UnitFromBase(ulong rngBase, long tick)
        {
            ulong z = rngBase ^ (unchecked((ulong)tick) << 20);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return ((z ^ (z >> 31)) >> 40) * (1.0f / 16777216.0f);
        }
    }

    public struct RngState
    {
        public ulong WorldSeed;
        public ulong Stream;

        public static RngState FromSeed(ulong seed)
        {
            ulong s = seed;
            ulong stream = DetRng.SplitMix64(ref s);
            if (stream == 0UL)
            {
                stream = 0x9E3779B97F4A7C15UL;
            }

            RngState state;
            state.WorldSeed = seed;
            state.Stream = stream;
            return state;
        }

        public ulong NextU64()
        {
            ulong x = Stream;
            if (x == 0UL)
            {
                x = WorldSeed != 0UL ? WorldSeed : 0x9E3779B97F4A7C15UL;
            }

            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            Stream = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        public float NextUnit()
        {
            return (NextU64() >> 40) * (1.0f / 16777216.0f);
        }
    }
}

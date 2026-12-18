using System;
using System.Runtime.CompilerServices;

namespace Core.Simulation
{
    public static class SimMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Pow25(float x)
        {
            if (x <= 0f) return 0f;
            return x * x * MathF.Sqrt(x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Clamp01(t);
        }
    }
}

using System;
using System.Runtime.CompilerServices;

namespace Core.Simulation
{
    public static class PsycheMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float EffectiveCourage(in CharacterRecord c, float bondWeight, in SimConfig k)
        {
            float val = c.CBase - k.CourageFearK * c.Fear - k.CourageStressK * c.Stress + bondWeight;
            return SimMath.Clamp(val, 0f, 100f);
        }

        public static void UpdatePerceivedEthics(ref Vec4f ehat, in Vec4f action, float alpha, float conf)
        {
            float w = SimMath.Clamp01(alpha * conf);
            float invW = 1f - w;
            ehat.X = SimMath.Clamp(invW * ehat.X + w * action.X, -1f, 1f);
            ehat.Y = SimMath.Clamp(invW * ehat.Y + w * action.Y, -1f, 1f);
            ehat.Z = SimMath.Clamp(invW * ehat.Z + w * action.Z, -1f, 1f);
            ehat.W = SimMath.Clamp(invW * ehat.W + w * action.W, -1f, 1f);
        }

        public static float MoralAlignment(in Vec4f e, in Vec4f ehat, in SimConfig k)
        {
            float dot = Vec4f.Dot(in e, in ehat);
            float normE = MathF.Sqrt(e.SqrMagnitude());
            if (normE < k.AlignMinEthicsNorm)
            {
                normE = k.AlignMinEthicsNorm;
            }

            float ehatSqr = ehat.SqrMagnitude();
            float smooth = k.AlignSmoothing;
            float denom = normE * MathF.Sqrt(ehatSqr + smooth * smooth);
            if (denom <= 0f)
            {
                return 0f;
            }

            return SimMath.Clamp(dot / denom, -1f, 1f);
        }
    }
}

using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Static fixed-capacity registries for stealth volumes and lanterns (zero GC, no FindAnyObjectByType).
    /// </summary>
    public static class StealthRegistry
    {
        public const int MaxShadows = 64;
        public const int MaxNoiseMasks = 32;
        public const int MaxCovers = 64;
        public const int MaxHidingSpots = 32;
        public const int MaxCrowds = 32;
        public const int MaxLanterns = 64;
        public const int MaxAlarms = 32;
        public const int MaxRestricted = 16;

        public static readonly ShadowVolume[] Shadows = new ShadowVolume[MaxShadows];
        public static int ShadowCount { get; private set; }

        public static readonly NoiseMaskZone[] NoiseMasks = new NoiseMaskZone[MaxNoiseMasks];
        public static int NoiseMaskCount { get; private set; }

        public static readonly CoverVolume[] Covers = new CoverVolume[MaxCovers];
        public static int CoverCount { get; private set; }

        public static readonly HidingSpot[] HidingSpots = new HidingSpot[MaxHidingSpots];
        public static int HidingSpotCount { get; private set; }

        public static readonly CrowdZone[] Crowds = new CrowdZone[MaxCrowds];
        public static int CrowdCount { get; private set; }

        public static readonly LanternNode[] Lanterns = new LanternNode[MaxLanterns];
        public static int LanternCount { get; private set; }

        public static readonly AlarmNode[] Alarms = new AlarmNode[MaxAlarms];
        public static int AlarmCount { get; private set; }

        public static readonly RestrictedZone[] RestrictedZones = new RestrictedZone[MaxRestricted];
        public static int RestrictedCount { get; private set; }

        public static void RegisterRestricted(RestrictedZone z)
        {
            if (z == null || RestrictedCount >= MaxRestricted) return;
            for (int i = 0; i < RestrictedCount; i++) if (RestrictedZones[i] == z) return;
            RestrictedZones[RestrictedCount++] = z;
        }

        public static void UnregisterRestricted(RestrictedZone z)
        {
            for (int i = 0; i < RestrictedCount; i++)
            {
                if (RestrictedZones[i] == z)
                {
                    RestrictedZones[i] = RestrictedZones[--RestrictedCount];
                    RestrictedZones[RestrictedCount] = null;
                    return;
                }
            }
        }

        public static bool IsPointRestricted(Vector3 worldPos)
        {
            for (int i = 0; i < RestrictedCount; i++)
            {
                RestrictedZone z = RestrictedZones[i];
                if (z != null && z.isActiveAndEnabled && z.ContainsPoint(worldPos))
                {
                    return true;
                }
            }
            return false;
        }

        public static void RegisterAlarm(AlarmNode a)
        {
            if (a == null || AlarmCount >= MaxAlarms) return;
            for (int i = 0; i < AlarmCount; i++) if (Alarms[i] == a) return;
            Alarms[AlarmCount++] = a;
        }

        public static void UnregisterAlarm(AlarmNode a)
        {
            for (int i = 0; i < AlarmCount; i++)
            {
                if (Alarms[i] == a)
                {
                    Alarms[i] = Alarms[--AlarmCount];
                    Alarms[AlarmCount] = null;
                    return;
                }
            }
        }

        public static AlarmNode FindNearestAlarm(Vector3 pos, float maxDist, bool requireUsable)
        {
            float bestSq = maxDist * maxDist;
            AlarmNode best = null;
            for (int i = 0; i < AlarmCount; i++)
            {
                AlarmNode a = Alarms[i];
                if (a == null || !a.isActiveAndEnabled) continue;
                if (requireUsable && !a.IsUsable) continue;
                float dSq = (a.transform.position - pos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = a;
                }
            }
            return best;
        }

        public static void RegisterShadow(ShadowVolume v)
        {
            if (v == null || ShadowCount >= MaxShadows) return;
            for (int i = 0; i < ShadowCount; i++) if (Shadows[i] == v) return;
            Shadows[ShadowCount++] = v;
        }

        public static void UnregisterShadow(ShadowVolume v)
        {
            for (int i = 0; i < ShadowCount; i++)
            {
                if (Shadows[i] == v)
                {
                    Shadows[i] = Shadows[--ShadowCount];
                    Shadows[ShadowCount] = null;
                    return;
                }
            }
        }

        public static void RegisterNoiseMask(NoiseMaskZone v)
        {
            if (v == null || NoiseMaskCount >= MaxNoiseMasks) return;
            for (int i = 0; i < NoiseMaskCount; i++) if (NoiseMasks[i] == v) return;
            NoiseMasks[NoiseMaskCount++] = v;
        }

        public static void UnregisterNoiseMask(NoiseMaskZone v)
        {
            for (int i = 0; i < NoiseMaskCount; i++)
            {
                if (NoiseMasks[i] == v)
                {
                    NoiseMasks[i] = NoiseMasks[--NoiseMaskCount];
                    NoiseMasks[NoiseMaskCount] = null;
                    return;
                }
            }
        }

        public static void RegisterCover(CoverVolume v)
        {
            if (v == null || CoverCount >= MaxCovers) return;
            for (int i = 0; i < CoverCount; i++) if (Covers[i] == v) return;
            Covers[CoverCount++] = v;
        }

        public static void UnregisterCover(CoverVolume v)
        {
            for (int i = 0; i < CoverCount; i++)
            {
                if (Covers[i] == v)
                {
                    Covers[i] = Covers[--CoverCount];
                    Covers[CoverCount] = null;
                    return;
                }
            }
        }

        public static void RegisterHidingSpot(HidingSpot v)
        {
            if (v == null || HidingSpotCount >= MaxHidingSpots) return;
            for (int i = 0; i < HidingSpotCount; i++) if (HidingSpots[i] == v) return;
            HidingSpots[HidingSpotCount++] = v;
        }

        public static void UnregisterHidingSpot(HidingSpot v)
        {
            for (int i = 0; i < HidingSpotCount; i++)
            {
                if (HidingSpots[i] == v)
                {
                    HidingSpots[i] = HidingSpots[--HidingSpotCount];
                    HidingSpots[HidingSpotCount] = null;
                    return;
                }
            }
        }

        public static void RegisterCrowd(CrowdZone v)
        {
            if (v == null || CrowdCount >= MaxCrowds) return;
            for (int i = 0; i < CrowdCount; i++) if (Crowds[i] == v) return;
            Crowds[CrowdCount++] = v;
        }

        public static void UnregisterCrowd(CrowdZone v)
        {
            for (int i = 0; i < CrowdCount; i++)
            {
                if (Crowds[i] == v)
                {
                    Crowds[i] = Crowds[--CrowdCount];
                    Crowds[CrowdCount] = null;
                    return;
                }
            }
        }

        public static void RegisterLantern(LanternNode v)
        {
            if (v == null || LanternCount >= MaxLanterns) return;
            for (int i = 0; i < LanternCount; i++) if (Lanterns[i] == v) return;
            Lanterns[LanternCount++] = v;
        }

        public static void UnregisterLantern(LanternNode v)
        {
            for (int i = 0; i < LanternCount; i++)
            {
                if (Lanterns[i] == v)
                {
                    Lanterns[i] = Lanterns[--LanternCount];
                    Lanterns[LanternCount] = null;
                    return;
                }
            }
        }

        public static bool IsPointInShadow(Vector3 worldPos)
        {
            for (int i = 0; i < ShadowCount; i++)
            {
                ShadowVolume s = Shadows[i];
                if (s != null && s.IsActive && s.ContainsPoint(worldPos))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsPointInNoiseMask(Vector3 worldPos, out float factor)
        {
            float best = 1f;
            bool masked = false;
            for (int i = 0; i < NoiseMaskCount; i++)
            {
                NoiseMaskZone m = NoiseMasks[i];
                if (m != null && m.IsActive && m.ContainsPoint(worldPos))
                {
                    masked = true;
                    if (m.MaskFactor < best)
                    {
                        best = m.MaskFactor;
                    }
                }
            }

            factor = best;
            return masked;
        }

        public static bool IsPointInCover(Vector3 worldPos)
        {
            for (int i = 0; i < CoverCount; i++)
            {
                CoverVolume c = Covers[i];
                if (c != null && c.ContainsPoint(worldPos))
                {
                    return true;
                }
            }

            return false;
        }

        public static HidingSpot FindNearestHidingSpot(Vector3 worldPos, float maxDist)
        {
            float bestSq = maxDist * maxDist;
            HidingSpot best = null;
            for (int i = 0; i < HidingSpotCount; i++)
            {
                HidingSpot h = HidingSpots[i];
                if (h == null || h.IsFull) continue;
                float dSq = (h.transform.position - worldPos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = h;
                }
            }

            return best;
        }

        public static LanternNode FindNearestLantern(Vector3 worldPos, float maxDist)
        {
            float bestSq = maxDist * maxDist;
            LanternNode best = null;
            for (int i = 0; i < LanternCount; i++)
            {
                LanternNode l = Lanterns[i];
                if (l == null) continue;
                float dSq = (l.transform.position - worldPos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = l;
                }
            }

            return best;
        }

        public static bool IsPointInCrowdZone(Vector3 worldPos)
        {
            for (int i = 0; i < CrowdCount; i++)
            {
                CrowdZone c = Crowds[i];
                if (c != null && c.ContainsPoint(worldPos))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

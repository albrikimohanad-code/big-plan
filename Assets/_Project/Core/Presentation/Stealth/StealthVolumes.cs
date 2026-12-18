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

    /// <summary>
    /// Marks a volume where Far vision cones shrink by 40% (* 0.6f).
    /// </summary>
    public sealed class ShadowVolume : MonoBehaviour
    {
        public float Radius = 4.0f;
        public Vector3 HalfExtents = new Vector3(3.0f, 2.0f, 3.0f);
        public bool UseBox = true;
        public bool IsActive = true;

        public bool ContainsPoint(Vector3 worldPos)
        {
            Vector3 delta = worldPos - transform.position;
            if (UseBox)
            {
                Vector3 local = transform.InverseTransformPoint(worldPos);
                return Mathf.Abs(local.x) <= HalfExtents.x
                    && Mathf.Abs(local.y) <= HalfExtents.y
                    && Mathf.Abs(local.z) <= HalfExtents.z;
            }

            return delta.sqrMagnitude <= Radius * Radius;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterShadow(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterShadow(this);
        }
    }

    /// <summary>
    /// Marks a zone (Forge, Bell Tower, Storm) that halves sound radius (MaskFactor = 0.5f).
    /// </summary>
    public sealed class NoiseMaskZone : MonoBehaviour
    {
        public string ZoneLabel = "Forge";
        public float Radius = 7.0f;
        [Range(0.1f, 1.0f)] public float MaskFactor = 0.5f;
        public bool IsActive = true;

        public bool ContainsPoint(Vector3 worldPos)
        {
            return (worldPos - transform.position).sqrMagnitude <= Radius * Radius;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterNoiseMask(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterNoiseMask(this);
        }
    }

    /// <summary>
    /// Marks a low-wall or corner cover snap volume.
    /// </summary>
    public sealed class CoverVolume : MonoBehaviour
    {
        public Vector3 HalfExtents = new Vector3(2.2f, 1.2f, 1.0f);

        public bool ContainsPoint(Vector3 worldPos)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            return Mathf.Abs(local.x) <= HalfExtents.x
                && Mathf.Abs(local.y) <= HalfExtents.y
                && Mathf.Abs(local.z) <= HalfExtents.z;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterCover(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterCover(this);
        }
    }

    /// <summary>
    /// Stash point (crate/hay/closet) for DragAndHideBody within 2.0m.
    /// </summary>
    public sealed class HidingSpot : MonoBehaviour
    {
        public float InteractRadius = 2.0f;
        public int Capacity = 2;
        public int OccupiedCount;

        public bool IsFull => OccupiedCount >= Capacity;

        public bool TryStashBody()
        {
            if (IsFull) return false;
            OccupiedCount++;
            return true;
        }

        public bool ReleaseBody()
        {
            if (OccupiedCount <= 0) return false;
            OccupiedCount--;
            return true;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterHidingSpot(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterHidingSpot(this);
        }
    }

    /// <summary>
    /// Marks a crowd blending zone (>= 3 civilians within 3.5m masks Unaware identity).
    /// </summary>
    public sealed class CrowdZone : MonoBehaviour
    {
        public float Radius = 4.5f;
        public int MinCivilians = 3;
        public float CivilianCheckRadius = 3.5f;

        public bool ContainsPoint(Vector3 worldPos)
        {
            return (worldPos - transform.position).sqrMagnitude <= Radius * Radius;
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterCrowd(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterCrowd(this);
        }
    }

    /// <summary>
    /// Toggleable lantern node. Point Light ALWAYS uses LightShadows.None (hard invariant).
    /// Extinguishing turns off the light, activates its linked ShadowVolume, and raises AnomalyFlagged.
    /// </summary>
    public sealed class LanternNode : MonoBehaviour
    {
        public const float DefaultRange = 7.0f;
        public const float ToggleRange = 2.2f;

        public Light PointLight;
        public ShadowVolume ShadowZone;
        public bool IsLit = true;
        public bool AnomalyFlagged;
        public float LightRange = DefaultRange;

        public void ConfigureLightInvariant()
        {
            if (PointLight != null)
            {
                PointLight.type = LightType.Point;
                PointLight.shadows = LightShadows.None;
                PointLight.range = LightRange;
                PointLight.enabled = IsLit;
            }

            if (ShadowZone != null)
            {
                ShadowZone.UseBox = false;
                ShadowZone.Radius = LightRange;
                ShadowZone.IsActive = !IsLit;
            }
        }

        public bool Toggle()
        {
            SetLit(!IsLit);
            return IsLit;
        }

        public void SetLit(bool lit)
        {
            if (IsLit == lit) return;
            IsLit = lit;
            AnomalyFlagged = !lit;
            ConfigureLightInvariant();
        }

        public void ClearAnomaly()
        {
            AnomalyFlagged = false;
        }

        private void Awake()
        {
            if (PointLight == null)
            {
                PointLight = GetComponentInChildren<Light>(true);
            }
            if (ShadowZone == null)
            {
                ShadowZone = GetComponent<ShadowVolume>();
            }
            ConfigureLightInvariant();
        }

        private void OnValidate()
        {
            if (PointLight != null)
            {
                PointLight.type = LightType.Point;
                PointLight.shadows = LightShadows.None;
                PointLight.range = LightRange;
            }
        }

        private void OnEnable()
        {
            StealthRegistry.RegisterLantern(this);
        }

        private void OnDisable()
        {
            StealthRegistry.UnregisterLantern(this);
        }
    }
}

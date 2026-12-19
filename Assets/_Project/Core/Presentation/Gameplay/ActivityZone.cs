using UnityEngine;

namespace Core.Presentation
{
    public enum ActivityKind : byte
    {
        Work = 0,
        MarketBuy = 1,
        MarketSell = 2,
        BlackMarket = 3,
        RestInn = 4
    }

    /// <summary>
    /// Fixed-capacity static registry for greybox ActivityZones (zero GC, no FindAnyObjectByType).
    /// </summary>
    public static class ActivityRegistry
    {
        public const int MaxZones = 32;
        public static readonly ActivityZone[] Zones = new ActivityZone[MaxZones];
        public static int ZoneCount { get; private set; }

        public static void Register(ActivityZone z)
        {
            if (z == null || ZoneCount >= MaxZones) return;
            for (int i = 0; i < ZoneCount; i++) if (Zones[i] == z) return;
            Zones[ZoneCount++] = z;
        }

        public static void Unregister(ActivityZone z)
        {
            for (int i = 0; i < ZoneCount; i++)
            {
                if (Zones[i] == z)
                {
                    Zones[i] = Zones[--ZoneCount];
                    Zones[ZoneCount] = null;
                    return;
                }
            }
        }

        public static ActivityZone FindNearest(Vector3 pos, float maxDist)
        {
            float bestSq = maxDist * maxDist;
            ActivityZone best = null;
            for (int i = 0; i < ZoneCount; i++)
            {
                ActivityZone z = Zones[i];
                if (z == null || !z.isActiveAndEnabled) continue;
                float dSq = (z.transform.position - pos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = z;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Lightweight greybox interactable zone for player Work, Buy, Sell, Black Market, and Rest (Phase 5 Batch 2).
    /// Interacted via contextual [F]; strictly zero per-frame allocations.
    /// </summary>
    public sealed class ActivityZone : MonoBehaviour
    {
        public const float DefaultInteractRange = 3.0f;

        public ActivityKind Kind = ActivityKind.Work;
        public string Label = "Work Shift";
        public float InteractRange = DefaultInteractRange;
        public int CoinDelta = 15;
        public int SupplyDelta;
        public int RestMinutes = 120;
        public int SimZoneId = -1; // Optional explicit SimZones ID (e.g., 12=Bakery, 17=Manor)

        private void OnEnable()
        {
            ActivityRegistry.Register(this);
        }

        private void OnDisable()
        {
            ActivityRegistry.Unregister(this);
        }

        public int ComputeEffectiveCoinDelta(float econMul)
        {
            float mul = econMul > 0.01f ? econMul : 1f;
            switch (Kind)
            {
                case ActivityKind.Work:
                    return Mathf.Max(1, Mathf.RoundToInt((CoinDelta != 0 ? Mathf.Abs(CoinDelta) : 15) * mul));
                case ActivityKind.MarketBuy:
                    return -Mathf.Max(1, Mathf.RoundToInt((CoinDelta != 0 ? Mathf.Abs(CoinDelta) : 10) * mul));
                case ActivityKind.MarketSell:
                    return Mathf.Max(1, Mathf.RoundToInt((CoinDelta != 0 ? Mathf.Abs(CoinDelta) : 14) * mul));
                default:
                    return 0;
            }
        }

        public string GetPromptLabel()
        {
            return GetPromptLabel(1f);
        }

        public string GetPromptLabel(float econMul)
        {
            int delta = ComputeEffectiveCoinDelta(econMul);
            switch (Kind)
            {
                case ActivityKind.Work: return "[F] Work (+" + delta + "g)";
                case ActivityKind.MarketBuy: return "[F] Buy Supply (-" + Mathf.Abs(delta) + "g)";
                case ActivityKind.MarketSell: return "[F] Sell Goods (+" + delta + "g)";
                case ActivityKind.BlackMarket: return "[F] Black Market";
                case ActivityKind.RestInn: return "[F] Rest (" + (RestMinutes / 60) + "h)";
                default: return "[F] Interact";
            }
        }
    }
}

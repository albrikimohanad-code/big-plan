using System;
using UnityEngine;

namespace WorldFoundation
{
    /// <summary>
    /// Configures regional asymmetric resources, currency pricing, and economic specialization per village.
    /// Fully authored via Inspector so designers define regional scarcity, trade incentives, and travel without touching code.
    /// </summary>
    [SelectionBase]
    [DisallowMultipleComponent]
    public sealed class RegionalEconomyAuthoring : MonoBehaviour
    {
        [Header("Regional Identity")]
        [Tooltip("The unique village ID matching WorldDefinition and VillageSceneDefinition.")]
        public string VillageId = "region_oak_village";

        [Tooltip("Geographic & cultural name of this village.")]
        public string RegionName = "Temperate Basin";

        [Header("Resource Specialization & Scarcity")]
        [Tooltip("Abundance multiplier for water (>1.0 = surplus export oasis, <0.5 = acute desert drought).")]
        [Range(0.1f, 4.0f)]
        public float WaterAbundance = 1.0f;

        [Tooltip("Abundance multiplier for food (>1.0 = fertile granary, <0.5 = barren mountain / cold deficit).")]
        [Range(0.1f, 4.0f)]
        public float FoodAbundance = 1.0f;

        [Tooltip("Circulating currency wealth multiplier (>1.0 = wealthy trade hub / silver mines, <0.5 = poor hamlet).")]
        [Range(0.1f, 4.0f)]
        public float CoinAbundance = 1.0f;

        [Header("Market Currency & Dynamic Pricing")]
        [Tooltip("Base price of 1 unit of food in Metallic Coins.")]
        [Range(0.5f, 20f)]
        public float BaseFoodPriceCoins = 3.0f;

        [Tooltip("Base price of 1 unit of water in Metallic Coins.")]
        [Range(0.5f, 20f)]
        public float BaseWaterPriceCoins = 2.0f;

        [Tooltip("Dynamic scarcity pricing multiplier exponent: price multiplies up to this cap when stock is critically scarce.")]
        [Range(1.0f, 4.0f)]
        public float ScarcityPriceMultiplier = 2.5f;

        [Header("Trade & Migration Drivers")]
        [Tooltip("Primary export commodity produced in abundance for travelling merchants.")]
        public string PrimaryExport = "Food Rations";

        [Tooltip("Primary commodity in deficit that drives locals to buy or migrate.")]
        public string PrimaryDeficit = "Fresh Water";

        [Header("Live Economic Telemetry")]
        [SerializeField] float liveMarketFoodPrice = 3.0f;
        [SerializeField] float liveMarketWaterPrice = 2.0f;
        [SerializeField] float liveVillageFoodStock = 0f;
        [SerializeField] float liveVillageWaterStock = 0f;
        [SerializeField] float liveCoinsInCirculation = 0f;

        WorldFoundationRunner runner;
        float nextUpdate;

        void Start()
        {
            runner = UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();
        }

        void Update()
        {
            if (Time.unscaledTime < nextUpdate || runner?.Survival == null) return;
            nextUpdate = Time.unscaledTime + 0.5f;

            var hab = runner.Survival.FindHabitat(VillageId);
            if (hab == null) return;

            liveVillageFoodStock = (float)hab.Food;
            liveVillageWaterStock = (float)hab.Water;

            // Live ground-truth market pricing from Kernel simulation
            liveMarketFoodPrice = (float)runner.Survival.FoodCoinPrice(VillageId);
            liveMarketWaterPrice = (float)runner.Survival.WaterCoinPrice(VillageId);

            float totalCoins = 0f;
            if (hab.Residents != null)
            {
                for (int i = 0; i < hab.Residents.Length; i++)
                {
                    totalCoins += (float)hab.Residents[i].Coins;
                }
            }
            liveCoinsInCirculation = totalCoins;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.84f, 0f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, 12f);
        }
    }
}

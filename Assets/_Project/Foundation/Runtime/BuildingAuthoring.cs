using System;
using UnityEngine;

namespace WorldFoundation
{
    public enum BuildingKind
    {
        House = 0,
        Camp = 1,
        RoughGround = 2,
        CommunalWarehouse = 3,
        MarketBazaar = 4,
        Bedroll = 5
    }

    /// <summary>
    /// Configures building physical properties, thermal insulation, storage capacity, and economic role.
    /// Fully inspectable by designers and writers without touching code.
    /// </summary>
    [SelectionBase]
    [DisallowMultipleComponent]
    public sealed class BuildingAuthoring : MonoBehaviour
    {
        [Header("Building Identity")]
        [Tooltip("Type of dwelling or civic building (House, Camp, Bedroll, Communal Warehouse, Market Bazaar).")]
        public BuildingKind Kind = BuildingKind.House;

        [Tooltip("Display name shown in Inspector and overhead world sign.")]
        public string BuildingName = "Dwelling";

        [Tooltip("The survivor profile assigned to this dwelling (if private).")]
        public SurvivorProfile Owner;

        [Header("Co-Ownership / الملكية المشتركة")]
        [Tooltip("Multi-owner partners if funded jointly.")]
        public System.Collections.Generic.List<SurvivorProfile> CoOwners = new System.Collections.Generic.List<SurvivorProfile>();
        [Tooltip("Percentage share of ownership for each partner (e.g. 60, 40).")]
        public System.Collections.Generic.List<float> CoOwnershipShares = new System.Collections.Generic.List<float>();

        public string GetOwnershipSummary()
        {
            if (CoOwners != null && CoOwners.Count > 1 && CoOwnershipShares != null && CoOwnershipShares.Count == CoOwners.Count)
            {
                var sb = new System.Text.StringBuilder("Co-Owners: ");
                for (int i = 0; i < CoOwners.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    string name = CoOwners[i] != null && CoOwners[i].Traits != null ? CoOwners[i].Traits.DisplayName : "Unknown";
                    sb.Append(name).Append(" (").Append(CoOwnershipShares[i].ToString("0")).Append("%)");
                }
                return sb.ToString();
            }
            if (Owner != null && Owner.Traits != null)
            {
                return $"Owner: {Owner.Traits.DisplayName} (100%)";
            }
            return "Public / ملكية عامة للقرية";
        }

        [Header("Thermal & Climate Protection")]
        [Range(0f, 3f)]
        [Tooltip("Cold insulation rating (1.2 - 2.0 protects against blizzards and hypothermia).")]
        public float ColdInsulation = 1.2f;

        [Range(0f, 1.5f)]
        [Tooltip("Thermal shading rating (0.8 - 1.0 buffers against scorched heatwaves).")]
        public float HeatShade = 0.8f;

        [Range(0f, 1f)]
        [Tooltip("Direct exposure to wind and weather (0 = fully enclosed, 1 = open air).")]
        public float WeatherExposure = 0.0f;

        [Header("Storage Capacities")]
        [Tooltip("Maximum food units stored inside.")]
        public float FoodStorageCapacity = 15f;

        [Tooltip("Maximum water units stored inside.")]
        public float WaterStorageCapacity = 15f;

        [Tooltip("Current live food stored.")]
        public float CurrentFoodStored = 0f;

        [Tooltip("Current live water stored.")]
        public float CurrentWaterStored = 0f;

        [Header("Comfort & Morale")]
        [Tooltip("Comfort bonus applied to occupants resting or sleeping here.")]
        public float ComfortBonus = 15f;

        [Header("Market & Economy")]
        [Tooltip("Whether this building serves as a public trading bazaar.")]
        public bool IsMarketStall = false;

        [Tooltip("Metallic coins kept in the market stall or building treasury.")]
        public float StoredCoins = 0f;

        [Header("Visual Connections")]
        public TextMesh SignLabel;
        public Renderer[] StructureRenderers;

        WorldFoundationRunner runner;
        float nextUpdate;
        string cachedVillageId;

        void Start()
        {
            runner = UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();
            EnsureCollider();
        }

        void EnsureCollider()
        {
            var col = GetComponent<Collider>();
            if (col == null)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(3f, 2.5f, 3f);
                box.center = new Vector3(0f, 1.25f, 0f);
            }
        }

        void Update()
        {
            if (Time.unscaledTime < nextUpdate || runner?.Survival == null) return;
            nextUpdate = Time.unscaledTime + 0.5f;

            if (string.IsNullOrEmpty(cachedVillageId))
            {
                var env = GetComponentInParent<VillageEnvironment>();
                if (env != null && env.Definition != null)
                {
                    cachedVillageId = env.Definition.VillageId;
                }
            }
            if (string.IsNullOrEmpty(cachedVillageId)) return;

            var hab = runner.Survival.FindHabitat(cachedVillageId);
            if (hab == null) return;

            if (Kind == BuildingKind.CommunalWarehouse)
            {
                CurrentFoodStored = (float)hab.WarehouseFoodStored;
                CurrentWaterStored = (float)hab.WarehouseWaterStored;
                if (SignLabel != null)
                {
                    SignLabel.text = $"{BuildingName}\n[Communal Granary]\nFood: {CurrentFoodStored:0.1}/{FoodStorageCapacity:0} | Water: {CurrentWaterStored:0.1}/{WaterStorageCapacity:0}\nStatus: {(hab.WarehouseLocked ? "LOCKED 🔒" : "OPEN 🔓")}";
                    if (Camera.main != null) SignLabel.transform.rotation = Camera.main.transform.rotation;
                }
                return;
            }

            if (Owner != null && hab.Residents != null)
            {
                for (int i = 0; i < hab.Residents.Length; i++)
                {
                    if (hab.Residents[i].ProfileId == Owner.Traits.Id)
                    {
                        CurrentFoodStored = (float)hab.Residents[i].HomeStoredFood;
                        CurrentWaterStored = (float)hab.Residents[i].HomeStoredWater;
                        StoredCoins = (float)hab.Residents[i].Coins;
                        if (SignLabel != null)
                        {
                            string tierStr = Kind == BuildingKind.House ? "House" : Kind == BuildingKind.Camp ? "Camp" : Kind == BuildingKind.Bedroll ? "Bedroll" : Kind == BuildingKind.RoughGround ? "Rough Ground" : "Dwelling";
                            SignLabel.text = $"{BuildingName}: {GetOwnershipSummary()}\n[{tierStr}]\nFood: {CurrentFoodStored:0.1}/{FoodStorageCapacity:0} | Water: {CurrentWaterStored:0.1}/{WaterStorageCapacity:0}\nCoins: {StoredCoins:0.0}";
                            if (Camera.main != null) SignLabel.transform.rotation = Camera.main.transform.rotation;
                        }
                        break;
                    }
                }
            }
        }

        void OnDrawGizmosSelected()
        {
            Color color;
            switch (Kind)
            {
                case BuildingKind.House: color = new Color(0.2f, 0.9f, 0.3f, 0.7f); break;
                case BuildingKind.Camp: color = new Color(0.9f, 0.7f, 0.2f, 0.7f); break;
                case BuildingKind.Bedroll: color = new Color(0.85f, 0.65f, 0.35f, 0.7f); break;
                case BuildingKind.RoughGround: color = new Color(0.5f, 0.5f, 0.5f, 0.4f); break;
                case BuildingKind.CommunalWarehouse: color = new Color(0.8f, 0.3f, 0.9f, 0.8f); break;
                case BuildingKind.MarketBazaar: color = new Color(1.0f, 0.85f, 0.1f, 0.8f); break;
                default: color = new Color(0.6f, 0.6f, 0.6f, 0.5f); break;
            }
            Gizmos.color = color;
            Gizmos.DrawWireCube(transform.position + Vector3.up * 1.5f, new Vector3(3f, 3f, 3f));
        }
    }
}

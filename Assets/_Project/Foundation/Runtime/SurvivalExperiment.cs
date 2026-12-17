using UnityEngine;
namespace WorldFoundation
{
    [CreateAssetMenu(menuName="World Foundation/Survival Experiment")]
    public sealed class SurvivalExperiment:ScriptableObject
    {
        public SurvivalRules Rules=new SurvivalRules();
        [Tooltip("Each profile appears once in every village. Shared assets ensure identical starting traits.")]
        public SurvivorProfile[] Profiles;
        public HabitatDefinition[] Habitats;
        public VillageNavigationData[] Navigation;
        [Header("Scale Benchmark")]
        public bool Enable500Benchmark = false;

        public void Apply500BenchmarkConfiguration()
        {
            if (Habitats == null || Habitats.Length == 0) return;
            for (int hIdx = 0; hIdx < Habitats.Length; hIdx++)
            {
                var h = Habitats[hIdx];
                if (h == null) continue;

                h.InitialFood = 8000.0;
                h.FoodCapacity = 20000.0;
                h.FoodRegrowthPerDay = 1500.0;
                h.InitialWater = 10000.0;
                h.WaterCapacity = 25000.0;
                h.WaterRenewalPerDay = 2000.0;
                h.HasPublicWarehouse = true;
                h.WarehouseFoodCapacity = 20000.0;
                h.WarehouseWaterCapacity = 25000.0;
                h.WarehouseFoodStored = 8000.0;
                h.WarehouseWaterStored = 10000.0;

                int cohortSize = 500;
                var placements = new SurvivorPlacement[cohortSize];
                for (int i = 0; i < cohortSize; i++)
                {
                    string profId = (Profiles != null && i < Profiles.Length && Profiles[i]?.Traits != null)
                        ? Profiles[i].Traits.Id
                        : (Profiles != null && Profiles.Length > 0 && Profiles[i % Profiles.Length]?.Traits != null)
                            ? Profiles[i % Profiles.Length].Traits.Id
                            : $"v01_p{i:D3}";

                    int district = i / 100;
                    int slot = i % 100;
                    double hx, hz, wx, wz, fx, fz;
                    switch (district)
                    {
                        case 0: // North District
                            hx = -12.0 + (slot % 10) * 2.6;
                            hz = 38.0 + (slot / 10) * 2.6;
                            wx = 0.0; wz = 25.0;
                            fx = -20.0; fz = 20.0;
                            break;
                        case 1: // East District
                            hx = 38.0 + (slot % 10) * 2.6;
                            hz = -12.0 + (slot / 10) * 2.6;
                            wx = 25.0; wz = 0.0;
                            fx = 20.0; fz = 20.0;
                            break;
                        case 2: // South District
                            hx = -12.0 + (slot % 10) * 2.6;
                            hz = -58.0 + (slot / 10) * 2.6;
                            wx = 0.0; wz = -25.0;
                            fx = 20.0; fz = -20.0;
                            break;
                        case 3: // West District
                            hx = -58.0 + (slot % 10) * 2.6;
                            hz = -12.0 + (slot / 10) * 2.6;
                            wx = -25.0; wz = 0.0;
                            fx = -20.0; fz = -20.0;
                            break;
                        default: // Central District
                            hx = -12.0 + (slot % 10) * 2.6;
                            hz = -12.0 + (slot / 10) * 2.6;
                            wx = 0.0; wz = 25.0;
                            fx = 20.0; fz = 20.0;
                            break;
                    }

                    placements[i] = new SurvivorPlacement
                    {
                        ProfileId = profId,
                        HomeX = System.Math.Round(hx, 1),
                        HomeZ = System.Math.Round(hz, 1),
                        WaterX = wx, WaterZ = wz,
                        FoodX = fx, FoodZ = fz,
                        ShelterX = System.Math.Round(hx, 1),
                        ShelterZ = System.Math.Round(hz, 1)
                    };
                }
                h.Placements = placements;
            }
        }

        public SurvivalSimulation Create(WorldClockClimate world)
        {
            if (Enable500Benchmark)
            {
                Apply500BenchmarkConfiguration();
            }
            if(Profiles==null) Profiles = System.Array.Empty<SurvivorProfile>();
            if(Habitats==null) Habitats = System.Array.Empty<HabitatDefinition>();
            var traits=new SurvivorTraits[Profiles.Length];for(int i=0;i<traits.Length;i++)traits[i]=Profiles[i]==null?null:Profiles[i].Traits;

            int villageCount = world != null && world.Villages != null ? world.Villages.Count : 0;
            var habitats = new HabitatDefinition[villageCount];
            for(int i = 0; i < villageCount; i++)
            {
                string vId = world.Villages[i].Definition.Id;
                var existingHab = System.Array.Find(Habitats, h => h != null && h.VillageId == vId);

                if (existingHab != null)
                {
                    var data = Navigation == null ? null : System.Array.Find(Navigation, n => n != null && n.Village != null && n.Village.VillageId == vId);
                    var grid = (data != null && data.Grid != null) ? data.Grid : (existingHab.Navigation ?? NavigationGrid.Open(100, 100, 1.0, -50.0, -50.0));
                    var copy = existingHab.Copy();
                    copy.Navigation = grid;
                    if (copy.Placements == null) copy.Placements = System.Array.Empty<SurvivorPlacement>();
                    if (copy.Resources == null) copy.Resources = System.Array.Empty<ResourceSiteDefinition>();
                    habitats[i] = copy;
                }
                else
                {
                    habitats[i] = new HabitatDefinition
                    {
                        VillageId = vId,
                        InitialFood = 0.0,
                        FoodCapacity = 0.0,
                        InitialWater = 0.0,
                        WaterCapacity = 0.0,
                        FoodRegrowthPerDay = 0.0,
                        WaterRenewalPerDay = 0.0,
                        HasPublicWarehouse = false,
                        WarehouseFoodCapacity = 0.0,
                        WarehouseWaterCapacity = 0.0,
                        WarehouseFoodStored = 0.0,
                        WarehouseWaterStored = 0.0,
                        Placements = System.Array.Empty<SurvivorPlacement>(),
                        Navigation = NavigationGrid.Open(100, 100, 1.0, -50.0, -50.0),
                        Resources = System.Array.Empty<ResourceSiteDefinition>()
                    };
                }
            }
            return new SurvivalSimulation(world,Rules,traits,habitats);
        }
    }
}


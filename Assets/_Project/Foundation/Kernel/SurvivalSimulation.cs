using System;
using System.Collections.Generic;
using System.Globalization;
namespace WorldFoundation
{
    // Unity-free authoritative model. LOD batches identical fixed ticks; it never changes their size or equations.
    public sealed partial class SurvivalSimulation
    {
        readonly WorldClockClimate world;readonly SurvivalRules rules;readonly SurvivorTraits[] profiles;readonly HabitatDefinition[] habitats;
        readonly SurvivorTraits[][] villageProfiles;readonly bool homogeneousCohort;
        readonly long[] pendingTicks;int dispatchCursor;
        readonly CrowdNavigation[] navigation;readonly HabitatState[] states;readonly int[] villageIndices;readonly string configurationHash;
        public IReadOnlyList<HabitatState> Habitats=>states;
        public IReadOnlyList<SurvivorTraits> Profiles=>profiles;
        public double StartMinutes {get;private set;}
        public double StepMinutes=>rules.StepMinutes;
        public double Minutes => world != null ? world.Minutes : 0.0;
        public CausalQuestNode[] Quests = new CausalQuestNode[16];
        public int QuestCount;
        public PlayerSquadState Squad = new PlayerSquadState();
        public WorldTransitState WorldTransit = new WorldTransitState();
        public NavigationGrid GetNavigationGrid(int village) => (village >= 0 && village < habitats.Length) ? habitats[village]?.Navigation : null;
        public CrowdNavigation GetCrowdNavigation(int village) => (village >= 0 && village < navigation.Length) ? navigation[village] : null;
        private long completedTransitTicks;
        public SurvivalSimulation(WorldClockClimate world,SurvivalRules rules,SurvivorTraits[] profiles,HabitatDefinition[] habitats)
        {
            this.world=world??throw new ArgumentNullException(nameof(world));this.rules=rules?.Copy()??throw new ArgumentNullException(nameof(rules));
            foreach(var v in world.Villages)if(v.Definition.Weather==null||!v.Definition.Weather.Valid)throw new ArgumentException("Configure valid weather before starting survival.");
            string error=rules.Validate();if(error!=null)throw new ArgumentException(error);
            if(profiles==null||habitats==null||habitats.Length!=world.Villages.Count)throw new ArgumentException("Every village requires a habitat and valid cohort.");
            this.profiles=new SurvivorTraits[profiles.Length];var ids=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<profiles.Length;i++){if(profiles[i]==null||(error=profiles[i].Validate())!=null||!ids.Add(profiles[i].Id))throw new ArgumentException(error??"Duplicate profile ID.");this.profiles[i]=profiles[i].Copy();}
            Array.Sort(this.profiles,(a,b)=>StringComparer.Ordinal.Compare(a.Id,b.Id));
            this.habitats=new HabitatDefinition[habitats.Length];states=new HabitatState[habitats.Length];pendingTicks=new long[habitats.Length];navigation=new CrowdNavigation[habitats.Length];villageIndices=new int[habitats.Length];ids.Clear();StartMinutes=world.Minutes;

            this.homogeneousCohort=(habitats.Length > 0 && habitats[0]?.Placements!=null&&habitats[0].Placements.Length==profiles.Length);
            this.villageProfiles=new SurvivorTraits[habitats.Length][];

            for(int i=0;i<habitats.Length;i++)
            {
                var h=habitats[i];if(h==null||!ids.Add(h.VillageId)||h.Placements==null)throw new ArgumentException("Invalid habitat identity or cohort size.");
                if(homogeneousCohort&&h.Placements.Length!=profiles.Length)throw new ArgumentException("Invalid cohort size.");
                int cohort=h.Placements.Length;
                if(cohort<0)throw new ArgumentException("Invalid cohort size.");
                int vi=FindVillage(h.VillageId);if(vi<0)throw new ArgumentException("Unknown habitat village.");villageIndices[i]=vi;
                if(!SurvivorTraits.Range(h.FoodCapacity,0,100000)||!SurvivorTraits.Range(h.WaterCapacity,0,100000)||!SurvivorTraits.Range(h.InitialFood,0,h.FoodCapacity)||!SurvivorTraits.Range(h.InitialWater,0,h.WaterCapacity)||!SurvivorTraits.Range(h.FoodRegrowthPerDay,0,100000)||!SurvivorTraits.Range(h.WaterRenewalPerDay,0,100000)||!SurvivorTraits.Range(h.WarehouseFoodCapacity,0,100000)||!SurvivorTraits.Range(h.WarehouseWaterCapacity,0,100000)||!SurvivorTraits.Range(h.WarehouseFoodStored,0,h.WarehouseFoodCapacity)||!SurvivorTraits.Range(h.WarehouseWaterStored,0,h.WarehouseWaterCapacity)||!SurvivorTraits.Range(h.MarketX,-100000,100000)||!SurvivorTraits.Range(h.MarketZ,-100000,100000))throw new ArgumentException("Invalid habitat resources.");
                var copy=h.Copy();Array.Sort(copy.Placements,(a,b)=>StringComparer.Ordinal.Compare(a.ProfileId,b.ProfileId));this.habitats[i]=copy;int maxNavCapacity=cohort+HabitatState.MaxVisitors;
                var navGrid = copy.Navigation ?? NavigationGrid.Open(100, 100, 1.0, -50.0, -50.0);
                navigation[i]=new CrowdNavigation(navGrid,maxNavCapacity);
                bool hasEnt = h.EntranceX != 0 || h.EntranceZ != 0;
                double entX = hasEnt ? h.EntranceX : (h.MarketX + 6.0);
                double entZ = hasEnt ? h.EntranceZ : (h.MarketZ + 6.0);
                bool hasExit = h.ExitX != 0 || h.ExitZ != 0;
                double exitX = hasExit ? h.ExitX : (h.MarketX - 6.0);
                double exitZ = hasExit ? h.ExitZ : (h.MarketZ - 6.0);
                copy.EntranceX = entX; copy.EntranceZ = entZ;
                copy.ExitX = exitX; copy.ExitZ = exitZ;
                var s=new HabitatState{VillageId=h.VillageId,Food=h.InitialFood,Water=h.InitialWater,HasPublicWarehouse=h.HasPublicWarehouse,HasMarket=h.HasMarket,WarehouseFoodStored=h.WarehouseFoodStored,WarehouseWaterStored=h.WarehouseWaterStored,WarehousePooledSurplus=h.HasPublicWarehouse?20.0:0.0,EntranceX=entX,EntranceZ=entZ,ExitX=exitX,ExitZ=exitZ,VacantHouses=h.VacantHouses,VacantCamps=h.VacantCamps,Residents=new SurvivorState[cohort]};states[i]=s;
                if(homogeneousCohort)
                {
                    this.villageProfiles[i]=this.profiles;
                }
                else
                {
                    this.villageProfiles[i]=new SurvivorTraits[cohort];
                    for(int p=0;p<cohort;p++)
                    {
                        string pid=copy.Placements[p].ProfileId;
                        int idx=ProfileIndex(pid);
                        if(idx<0)throw new ArgumentException($"Missing profile {pid}");
                        this.villageProfiles[i][p]=this.profiles[idx];
                    }
                }
                for(int p=0;p<cohort;p++)
                {
                    var place=copy.Placements[p];var t=this.villageProfiles[i][p];
                    if(place.ProfileId!=t.Id||!FinitePosition(place))throw new ArgumentException("Every habitat must contain each profile exactly once with valid positions.");
                    int homeCell=ResolveWalkableCell(copy.Navigation,ref place.HomeX,ref place.HomeZ);
                    int waterCell=ResolveWalkableCell(copy.Navigation,ref place.WaterX,ref place.WaterZ);
                    int foodCell=ResolveWalkableCell(copy.Navigation,ref place.FoodX,ref place.FoodZ);
                    if(!copy.Navigation.ValidCell(homeCell)||!copy.Navigation.ValidCell(waterCell)||!copy.Navigation.ValidCell(foodCell))throw new ArgumentException("Placement is outside baked navigation.");
                    int shelterCell=homeCell;
                    if(place.ShelterX!=0||place.ShelterZ!=0)
                    {
                        shelterCell=ResolveWalkableCell(copy.Navigation,ref place.ShelterX,ref place.ShelterZ);
                        if(!copy.Navigation.ValidCell(shelterCell))throw new ArgumentException("Shelter placement is outside baked navigation.");
                    }
                    double wakeOffset = ((t.Endurance - 50.0) * -0.3) + ((t.Prudence - 50.0) * -0.4) + ((p * 17) % 31 - 15);
                    wakeOffset = Math.Clamp(wakeOffset, -45.0, 45.0);
                    double initialCoins = t.InitialCoins > 0 ? t.InitialCoins : 12.0;
                    ShelterKind initialShelter = t.AssignedShelter != ShelterKind.RoughGround ? t.AssignedShelter : ShelterKind.RoughGround;
                    s.Residents[p]=new SurvivorState{VillageId=h.VillageId,ProfileId=t.Id,Health=t.MaxHealth,Food=t.InitialFood,Water=t.InitialWater,X=place.HomeX,Y=copy.Navigation.Elevations[homeCell],Z=place.HomeZ,LastMinute=StartMinutes,CurrentPhase=ResolveDayPhase(StartMinutes,wakeOffset),PhaseEnteredMinute=StartMinutes,LastMealMinute=-1,Coins=initialCoins,CurrentShelter=initialShelter,CircadianWakeOffset=wakeOffset,NextIdleWanderMinute=StartMinutes+0.35+(p%7)*0.05};
                }
            }
            InitializeSocial();configurationHash=ComputeHash();
            for (int i = 0; i < habitats.Length && i < this.habitats.Length; i++)
            {
                if (habitats[i]?.Navigation != null && this.habitats[i]?.Navigation != null)
                {
                    habitats[i].Navigation.CellOwnerResident = this.habitats[i].Navigation.CellOwnerResident;
                }
            }
        }
        public void EnsureDefaultEcosystem()
        {
            if (states == null) return;
            for (int i = 0; i < states.Length; i++)
            {
                var s = states[i];
                if (s == null) continue;
                if (s.WaterSourceCount == 0)
                {
                    s.WaterSources[0] = new WaterSourceSiteRecord
                    {
                        SiteId = 1, BodyKind = WaterBodyKind.Pond, NaturalPurity = WaterPurity.FreshPotable,
                        TreatedPurity = WaterPurity.FreshPotable, CenterX = 0.0, CenterZ = 25.0, Radius = 5.0,
                        StoredRawVolume = 5000.0, StoredTreatedVolume = 5000.0, ControllingOwner = -1, Active = true
                    };
                    s.WaterSources[1] = new WaterSourceSiteRecord
                    {
                        SiteId = 2, BodyKind = WaterBodyKind.River, NaturalPurity = WaterPurity.FreshPotable,
                        TreatedPurity = WaterPurity.FreshPotable, CenterX = 25.0, CenterZ = 0.0, Radius = 4.0,
                        StoredRawVolume = 10000.0, StoredTreatedVolume = 10000.0, ControllingOwner = -1, Active = true
                    };
                    s.WaterSources[2] = new WaterSourceSiteRecord
                    {
                        SiteId = 3, BodyKind = WaterBodyKind.Pond, NaturalPurity = WaterPurity.StagnantBrackish,
                        TreatedPurity = WaterPurity.PurifiedBottled, Facilities = WaterFacilityFlags.FilterDesalinationBuilt,
                        CenterX = 0.0, CenterZ = -25.0, Radius = 5.0, SalinityPpm = 2500.0,
                        StoredRawVolume = 4000.0, StoredTreatedVolume = 2000.0, ControllingOwner = -1, Active = true
                    };
                    s.WaterSources[3] = new WaterSourceSiteRecord
                    {
                        SiteId = 4, BodyKind = WaterBodyKind.Pond, NaturalPurity = WaterPurity.FreshPotable,
                        TreatedPurity = WaterPurity.FreshPotable, CenterX = -25.0, CenterZ = 0.0, Radius = 5.0,
                        StoredRawVolume = 5000.0, StoredTreatedVolume = 5000.0, ControllingOwner = -1, Active = true
                    };
                    s.WaterSourceCount = 4;
                }

                if (s.AgriculturalPlotCount == 0 && navigation != null && i < navigation.Length && navigation[i]?.Grid != null)
                {
                    s.AgriculturalPlots[0] = new AgriculturalPlotRecord
                    {
                        PlotId = 1, CropType = FoodCommodityKind.RawGrainWheat, Stage = CropGrowthStage.GoldenRipe,
                        GrowthProgress = 1.0f, SoilMoisture = 0.8f, WidthCells = 6, HeightCells = 6,
                        OriginCell = navigation[i].Grid.Cell(-20.0, 20.0), EstimatedYield = 100.0f, Active = true
                    };
                    s.AgriculturalPlots[1] = new AgriculturalPlotRecord
                    {
                        PlotId = 2, CropType = FoodCommodityKind.OrchardFruit, Stage = CropGrowthStage.GoldenRipe,
                        GrowthProgress = 1.0f, SoilMoisture = 0.9f, WidthCells = 6, HeightCells = 6,
                        OriginCell = navigation[i].Grid.Cell(20.0, 20.0), EstimatedYield = 80.0f, Active = true
                    };
                    s.AgriculturalPlots[2] = new AgriculturalPlotRecord
                    {
                        PlotId = 3, CropType = FoodCommodityKind.RawGrainWheat, Stage = CropGrowthStage.Vegetative,
                        GrowthProgress = 0.7f, SoilMoisture = 0.75f, WidthCells = 6, HeightCells = 6,
                        OriginCell = navigation[i].Grid.Cell(20.0, -20.0), EstimatedYield = 100.0f, Active = true
                    };
                    s.AgriculturalPlots[3] = new AgriculturalPlotRecord
                    {
                        PlotId = 4, CropType = FoodCommodityKind.WildBerry, Stage = CropGrowthStage.GoldenRipe,
                        GrowthProgress = 1.0f, SoilMoisture = 0.85f, WidthCells = 6, HeightCells = 6,
                        OriginCell = navigation[i].Grid.Cell(-20.0, -20.0), EstimatedYield = 60.0f, Active = true
                    };
                    s.AgriculturalPlotCount = 4;
                }

                if (s.FaunaCount == 0 && navigation != null && i < navigation.Length && navigation[i]?.Grid != null)
                {
                    s.Fauna[0] = new FaunaStateRecord
                    {
                        EntityId = 1, Kind = FaunaKind.RabbitSmall, Size = AnimalSize.Small,
                        CarcassType = FoodCommodityKind.SmallGameCarcass, X = -65.0, Z = 35.0,
                        Heading = 45.0f, Health = 20.0f, MaxSpeed = 2.4f, MeatYieldUnits = 1.0f, HideYieldUnits = 1.0f,
                        Active = true, NavCell = navigation[i].Grid.Cell(-65.0, 35.0)
                    };
                    s.Fauna[1] = new FaunaStateRecord
                    {
                        EntityId = 2, Kind = FaunaKind.RabbitSmall, Size = AnimalSize.Small,
                        CarcassType = FoodCommodityKind.SmallGameCarcass, X = 65.0, Z = -35.0,
                        Heading = 210.0f, Health = 20.0f, MaxSpeed = 2.4f, MeatYieldUnits = 1.0f, HideYieldUnits = 1.0f,
                        Active = true, NavCell = navigation[i].Grid.Cell(65.0, -35.0)
                    };
                    s.Fauna[2] = new FaunaStateRecord
                    {
                        EntityId = 3, Kind = FaunaKind.DeerMedium, Size = AnimalSize.Medium,
                        CarcassType = FoodCommodityKind.MediumGameCarcass, X = 65.0, Z = 45.0,
                        Heading = 90.0f, Health = 60.0f, MaxSpeed = 3.2f, MeatYieldUnits = 6.0f, HideYieldUnits = 3.0f,
                        Active = true, NavCell = navigation[i].Grid.Cell(65.0, 45.0)
                    };
                    s.Fauna[3] = new FaunaStateRecord
                    {
                        EntityId = 4, Kind = FaunaKind.DeerMedium, Size = AnimalSize.Medium,
                        CarcassType = FoodCommodityKind.MediumGameCarcass, X = -65.0, Z = -45.0,
                        Heading = 180.0f, Health = 60.0f, MaxSpeed = 3.2f, MeatYieldUnits = 6.0f, HideYieldUnits = 3.0f,
                        Active = true, NavCell = navigation[i].Grid.Cell(-65.0, -45.0)
                    };
                    s.Fauna[4] = new FaunaStateRecord
                    {
                        EntityId = 5, Kind = FaunaKind.BoarLarge, Size = AnimalSize.Large,
                        CarcassType = FoodCommodityKind.LargeGameCarcass, X = 0.0, Z = 75.0,
                        Heading = 0.0f, Health = 120.0f, MaxSpeed = 2.0f, MeatYieldUnits = 16.0f, HideYieldUnits = 6.0f,
                        Active = true, NavCell = navigation[i].Grid.Cell(0.0, 75.0)
                    };
                    s.Fauna[5] = new FaunaStateRecord
                    {
                        EntityId = 6, Kind = FaunaKind.BoarLarge, Size = AnimalSize.Large,
                        CarcassType = FoodCommodityKind.LargeGameCarcass, X = 0.0, Z = -75.0,
                        Heading = 180.0f, Health = 120.0f, MaxSpeed = 2.0f, MeatYieldUnits = 16.0f, HideYieldUnits = 6.0f,
                        Active = true, NavCell = navigation[i].Grid.Cell(0.0, -75.0)
                    };
                    s.FaunaCount = 6;
                }

                if (navigation != null && i < navigation.Length && navigation[i]?.Grid != null)
                {
                    navigation[i].Grid.SetSettlementFaunaBarrier(0.0, 0.0, 50.0);
                }
            }
        }
        public NavigationGrid GetNavigationGrid(string villageId)
        {
            if (this.habitats == null) return null;
            for (int i = 0; i < this.habitats.Length; i++)
                if (this.habitats[i].VillageId == villageId) return this.habitats[i].Navigation;
            return null;
        }
        static int ResolveWalkableCell(NavigationGrid grid,ref double x,ref double z)
        {
            if(grid==null)return -1;
            int cell=grid.Cell(x,z);
            if(grid.ValidCell(cell))return cell;
            int best=-1;
            double minDstSq=double.MaxValue;
            int centerCx=(int)Math.Round((x-grid.OriginX)/grid.CellSize);
            int centerCz=(int)Math.Round((z-grid.OriginZ)/grid.CellSize);
            int maxRange=Math.Max(grid.Width,grid.Height);
            for(int r=1;r<=maxRange;r++)
            {
                int minZ=Math.Max(0,centerCz-r),maxZ=Math.Min(grid.Height-1,centerCz+r);
                int minX=Math.Max(0,centerCx-r),maxX=Math.Min(grid.Width-1,centerCx+r);
                for(int cz=minZ;cz<=maxZ;cz++)
                {
                    bool edgeZ=cz==minZ||cz==maxZ;
                    for(int cx=minX;cx<=maxX;cx++)
                    {
                        if(!edgeZ&&cx!=minX&&cx!=maxX)continue;
                        int candidate=cz*grid.Width+cx;
                        if(grid.ValidCell(candidate))
                        {
                            double cX=grid.X(candidate),cZ=grid.Z(candidate);
                            double dSq=(cX-x)*(cX-x)+(cZ-z)*(cZ-z);
                            if(dSq<minDstSq){minDstSq=dSq;best=candidate;}
                        }
                    }
                }
                if(best>=0)break;
            }
            if(best>=0){x=grid.X(best);z=grid.Z(best);return best;}
            return cell;
        }
        static bool FinitePosition(SurvivorPlacement p)=>p!=null&&SurvivorTraits.Range(p.HomeX,-100000,100000)&&SurvivorTraits.Range(p.HomeZ,-100000,100000)&&SurvivorTraits.Range(p.WaterX,-100000,100000)&&SurvivorTraits.Range(p.WaterZ,-100000,100000)&&SurvivorTraits.Range(p.FoodX,-100000,100000)&&SurvivorTraits.Range(p.FoodZ,-100000,100000)&&SurvivorTraits.Range(p.ShelterX,-100000,100000)&&SurvivorTraits.Range(p.ShelterZ,-100000,100000);
        int FindVillage(string id){for(int i=0;i<world.Villages.Count;i++)if(world.Villages[i].Definition.Id==id)return i;return -1;}
        public HabitatState FindHabitat(string id){for(int i=0;i<states.Length;i++)if(states[i].VillageId==id)return states[i];return null;}
        public SurvivorPlacement[] VillagePlacements(string id){for(int i=0;i<habitats.Length;i++)if(habitats[i].VillageId==id)return habitats[i].Placements;return null;}
        public int ProfileIndex(string id){for(int i=0;i<profiles.Length;i++)if(profiles[i].Id==id)return i;return -1;}
        public int ResidentIndex(string villageId, string profileId)
        {
            int v = FindVillage(villageId);
            if (v < 0) return -1;
            var res = states[v].Residents;
            for (int p = 0; p < res.Length; p++)
                if (!res[p].Departed && res[p].ProfileId == profileId) return p;
            return -1;
        }
        public double WaterCoinPrice(string villageId)
        {
            int v = FindVillage(villageId);
            if (v < 0) return 2.0;
            double villageWater = states[v].Water;
            return Clamp(2.0 * ((habitats[v].WaterCapacity + 1.0) / (villageWater + 1.0)), 0.5, 5.0);
        }
        public double FoodCoinPrice(string villageId)
        {
            int v = FindVillage(villageId);
            if (v < 0) return 2.0;
            double villageFood = states[v].Food;
            return Clamp(2.0 * ((habitats[v].FoodCapacity + 1.0) / (villageFood + 1.0)), 0.5, 5.0);
        }
        public SurvivorTraits GetProfile(int villageIndex, int residentIndex) => villageProfiles[villageIndex][residentIndex];
        public IReadOnlyList<SurvivorTraits> VillageProfiles(int villageIndex) => villageProfiles[villageIndex];
        public SurvivorTraits FindProfile(string profileId) { int idx = ProfileIndex(profileId); return idx >= 0 ? profiles[idx] : null; }
        // Presentation observes the actual substeps; it must never write back into simulation state.
        public event Action<string,int,double,double,double,double> MotionSampled;
        public double OldestCompletedMinute
        {
            get { long tick=long.MaxValue;for(int i=0;i<states.Length;i++)tick=Math.Min(tick,states[i].CompletedTicks);return StartMinutes+(tick==long.MaxValue?0:tick)*rules.StepMinutes; }
        }
        public int LastRealtimeTicks {get;private set;}
        public double LastRealtimeMilliseconds {get;private set;}
        // Fair, incremental background work. Time and tick limits bound a frame, not the amount
        // of history simulated. The runner applies back-pressure rather than discarding ticks.
        public void UpdateRealtime(int maxTicks,double milliseconds)
        {
            long target=(long)Math.Floor((world.Minutes-StartMinutes)/rules.StepMinutes+1e-8);
            while (completedTransitTicks < target)
            {
                double transitTime = StartMinutes + completedTransitTicks * rules.StepMinutes;
                TickWorldTransit(transitTime + rules.StepMinutes, rules.StepMinutes);
                completedTransitTicks++;
            }
            long started=System.Diagnostics.Stopwatch.GetTimestamp();
            double frequency=System.Diagnostics.Stopwatch.Frequency;
            int work=0,idle=0;
            while(work<Math.Max(1,maxTicks)&&idle<states.Length)
            {
                int i=dispatchCursor;dispatchCursor=(dispatchCursor+1)%states.Length;
                if(states[i].CompletedTicks<target){CatchUp(i,states[i].CompletedTicks+1);work++;idle=0;}else idle++;
                if(work>0&&(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/frequency>=milliseconds)break;
            }
            LastRealtimeTicks=work;
            LastRealtimeMilliseconds=(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/frequency;
        }
        public void Update(bool synchronizeAll=false,int maxTicks=0)
        {
            long target=(long)Math.Floor((world.Minutes-StartMinutes)/rules.StepMinutes+1e-8);
            if(target<0)throw new InvalidOperationException("Restore population and clock together, not the clock alone.");
            int budget=synchronizeAll||maxTicks<=0?int.MaxValue:maxTicks;

            while (completedTransitTicks < target)
            {
                double transitTime = StartMinutes + completedTransitTicks * rules.StepMinutes;
                TickWorldTransit(transitTime + rules.StepMinutes, rules.StepMinutes);
                completedTransitTicks++;
            }

            // Always prioritize and service the Active on-screen village first
            // to ensure continuous buttery-smooth rendering without starvation.
            if(!synchronizeAll)
            {
                for(int i=0;i<states.Length;i++)
                {
                    if(world.Villages[villageIndices[i]].LOD==SimulationLOD.Active)
                    {
                        pendingTicks[i]=target;
                        int actCap=maxTicks<=0?budget:Math.Min(budget,Math.Max(1,maxTicks/2));
                        long actThrough=Math.Min(pendingTicks[i],states[i].CompletedTicks+actCap);
                        int actWork=(int)(actThrough-states[i].CompletedTicks);
                        if(actWork>0){CatchUp(i,actThrough);budget-=actWork;}
                        break;
                    }
                }
            }

            // Distribute remaining budget across background/distant villages.
            // Offline callers retain the interval-based LOD schedule; live frames use UpdateRealtime.
            int bgBudget=budget;
            for(int n=0;n<states.Length&&bgBudget>0;n++)
            {
                int i=(dispatchCursor+n)%states.Length;
                var lod=world.Villages[villageIndices[i]].LOD;
                if(!synchronizeAll&&lod==SimulationLOD.Active)continue;
                double interval=lod==SimulationLOD.Active?rules.StepMinutes:lod==SimulationLOD.Nearby?world.NearbyIntervalMinutes:world.DistantIntervalMinutes;
                if(synchronizeAll||(target-states[i].CompletedTicks)*rules.StepMinutes>=interval)pendingTicks[i]=target;
                pendingTicks[i]=Math.Max(states[i].CompletedTicks,Math.Min(target,pendingTicks[i]));
                long through=Math.Min(pendingTicks[i],states[i].CompletedTicks+bgBudget);int work=(int)(through-states[i].CompletedTicks);if(work>0){CatchUp(i,through);bgBudget-=work;budget-=work;}
                if(bgBudget==0){dispatchCursor=(i+1)%states.Length;return;}
            }
            dispatchCursor=(dispatchCursor+1)%states.Length;
        }

        public long VillagePendingTicks(string id)
        {
            long target=(long)Math.Floor((world.Minutes-StartMinutes)/rules.StepMinutes+1e-8);
            for(int i=0;i<states.Length;i++)if(states[i].VillageId==id)return Math.Max(0,target-states[i].CompletedTicks);
            return 0;
        }

        public void SynchronizeVillage(string id,int maxTicks=0)
        {
            long target=(long)Math.Floor((world.Minutes-StartMinutes)/rules.StepMinutes+1e-8);
            for(int i=0;i<states.Length;i++)
            {
                if(states[i].VillageId==id)
                {
                    long through=maxTicks<=0?target:Math.Min(target,states[i].CompletedTicks+maxTicks);
                    CatchUp(i,through);
                    break;
                }
            }
        }
        void CatchUp(int i,long target)
        {
            var s=states[i];if(target<s.CompletedTicks)throw new InvalidOperationException("Cannot rewind survival without a snapshot.");if(target==s.CompletedTicks)return;s.Dispatches++;
            while(s.CompletedTicks<target)
            {
                long tick=s.CompletedTicks;double time=StartMinutes+tick*rules.StepMinutes;
                world.SampleClimate(villageIndices[i],time+rules.StepMinutes*.5,out WeatherKind weather,out double air);
                var h=habitats[i];bool water=world.Villages[villageIndices[i]].Definition.Geography.HasFreshWater;
                double growth=(weather==WeatherKind.Snow||weather==WeatherKind.Heatwave?.25:weather==WeatherKind.Rain?1.2:1);
                if(DiscoveryEnabled)SocialTick(i,time,weather,water);
                else {s.Food=Math.Min(h.FoodCapacity,s.Food+h.FoodRegrowthPerDay*growth*rules.StepMinutes/1440);
                s.Water=water?Math.Min(h.WaterCapacity,s.Water+h.WaterRenewalPerDay*rules.StepMinutes/1440):0;}
                // Rotating service order prevents the first Inspector entry monopolizing a shared resource.
                int cohort=s.Residents.Length;
                for(int n=0;n<cohort;n++){int p=(int)((tick+n)%cohort);if(DiscoveryEnabled)DecideCircadian(i,p,time);else Decide(s.Residents[p],villageProfiles[i][p],h.Placements[p],s,water,time);}
                MoveResidents(i,tick);
                for(int n=0;n<cohort;n++){int p=(int)((tick+n)%cohort);Step(i,s.Residents[p],villageProfiles[i][p],h.Placements[p],s,water,time,weather,air,p);}
                UpdateTacticalPerception(i,rules.StepMinutes*60.0,time);
                TickCausalQuests(i,time+rules.StepMinutes,rules.StepMinutes);
                s.CompletedTicks++;
                if(MotionSampled!=null)for(int p=0;p<cohort;p++){var actor=s.Residents[p];MotionSampled(s.VillageId,p,time+rules.StepMinutes,actor.X,actor.Y,actor.Z);}
            }
        }
        void Decide(SurvivorState s,SurvivorTraits p,SurvivorPlacement place,HabitatState habitat,bool hasWater,double minute)
        {
            s.MovedMetres=0;if(!s.Alive||s.Departed||s.IsPossessed||s.IsUnconscious||s.Action==SurvivalAction.SquadControlled)return;
            double drinkAt=40-p.Prudence*.15,eatAt=45+p.Frugality*.15-p.Prudence*.1;
            bool walking=s.Action==SurvivalAction.ToWater||s.Action==SurvivalAction.ToFood||s.Action==SurvivalAction.Returning;
            if(!walking)
            {
                s.Action=SurvivalAction.Idle;
                if(s.Thirst>=drinkAt&&s.Water>0){double amount=Math.Min(s.Water,Math.Min(.5,s.Thirst/50));s.Water-=amount;s.Thirst=Math.Max(0,s.Thirst-amount*50);s.Action=SurvivalAction.Drinking;}
                else if(s.Hunger>=eatAt&&s.Food>0){double amount=Math.Min(s.Food,p.Frugality>=60?.5:1);s.Food-=amount;s.Hunger=Math.Max(0,s.Hunger-amount*30);s.Action=SurvivalAction.Eating;}
                else if(s.Water<.3&&minute>=s.NextWaterAttempt&&hasWater&&habitat.Water>.01)s.Action=SurvivalAction.ToWater;
                else if(s.Food<.5&&minute>=s.NextFoodAttempt&&habitat.Food>.01)s.Action=SurvivalAction.ToFood;
                else if(s.Fatigue>60-p.Prudence*.3||s.Health<p.MaxHealth*.5||(s.BodyTemperature<35.8||s.BodyTemperature>38.3)&&p.Prudence>45)s.Action=SurvivalAction.Resting;
                else if(Math.Abs(s.X-place.HomeX)+Math.Abs(s.Z-place.HomeZ)>.05)s.Action=SurvivalAction.Returning;
            }
        }
        static bool Traveling(SurvivorState s)=>s.Action==SurvivalAction.Searching||s.Action==SurvivalAction.Approaching||s.Action==SurvivalAction.Rendezvous||s.Action==SurvivalAction.ToWater||s.Action==SurvivalAction.ToFood||s.Action==SurvivalAction.Returning||s.Action==SurvivalAction.ToMarket||s.Action==SurvivalAction.ToShelter||s.Action==SurvivalAction.Patrolling||s.Action==SurvivalAction.Migrating||s.Action==SurvivalAction.Revolting||s.Action==SurvivalAction.SquadControlled;
        void MoveResidents(int village,long tick)
        {
            var group=states[village];var map=habitats[village].Navigation;var nav=navigation[village];bool moving=false;
            int cohort=group.Residents.Length;
            for(int p=0;p<cohort;p++)
            {
                bool isShadowMoving = Squad != null && Squad.ShadowExecutionActive && group.Residents[p].Action == SurvivalAction.SquadControlled && (Math.Abs(group.Residents[p].DestinationX) > 0.001 || Math.Abs(group.Residents[p].DestinationZ) > 0.001);
                bool canMove = group.Residents[p].Alive && !group.Residents[p].Departed && !group.Residents[p].IsUnconscious && (isShadowMoving || (!group.Residents[p].IsPossessed && Traveling(group.Residents[p])));
                if (canMove) moving = true;
                else { nav.Cancel(p); group.Residents[p].NavigationStatus = NavigationStatus.Idle; }
            }
            if(!moving)return;
            int substeps=(int)Math.Ceiling(rules.StepMinutes*60/.1);double seconds=rules.StepMinutes*60/substeps;
            for(int step=0;step<substeps;step++)for(int n=0;n<cohort;n++)
            {
                int p=(int)((tick+step+n)%cohort);var s=group.Residents[p];
                bool isShadowMoving = Squad != null && Squad.ShadowExecutionActive && s.Action == SurvivalAction.SquadControlled && (Math.Abs(s.DestinationX) > 0.001 || Math.Abs(s.DestinationZ) > 0.001);
                if(!s.Alive||s.Departed||s.IsUnconscious||(!isShadowMoving&&s.IsPossessed)||(!isShadowMoving&&!Traveling(s)))continue;
                var place=habitats[village].Placements[p];var profile=villageProfiles[village][p];
                if(DiscoveryEnabled&&social[village].Agents[p].Migrating)continue;
                if(DiscoveryEnabled&&WithinResourceReach(village,p)){SocialArrival(village,p,StartMinutes+(tick+1)*rules.StepMinutes);nav.Cancel(p);continue;}
                if(DiscoveryEnabled&&s.Action==SurvivalAction.Migrating)
                {
                    double dDest=Distance(s.X,s.Z,social[village].Agents[p].DestinationX,social[village].Agents[p].DestinationZ);
                    double dGate=(states[village].ExitX!=0||states[village].ExitZ!=0)?Distance(s.X,s.Z,states[village].ExitX,states[village].ExitZ):dDest;
                    if(dDest<=2.0||dGate<=2.5)
                    {
                        SocialArrival(village,p,StartMinutes+(tick+1)*rules.StepMinutes);
                        nav.Cancel(p);
                        continue;
                    }
                }
                double tx=s.Action==SurvivalAction.ToWater?place.WaterX:s.Action==SurvivalAction.ToFood?place.FoodX:place.HomeX;
                double tz=s.Action==SurvivalAction.ToWater?place.WaterZ:s.Action==SurvivalAction.ToFood?place.FoodZ:place.HomeZ;
                if(DiscoveryEnabled){tx=social[village].Agents[p].DestinationX;tz=social[village].Agents[p].DestinationZ;}
                if(s.Action==SurvivalAction.SquadControlled&&Squad!=null&&Squad.Members!=null)
                {
                    int memberSlot = -1;
                    for (int sm = 0; sm < Squad.Members.Length; sm++)
                    {
                        if (Squad.Members[sm].Active && Squad.Members[sm].VillageIndex == village && Squad.Members[sm].ResidentIndex == p)
                        {
                            memberSlot = sm;
                            break;
                        }
                    }

                    if (memberSlot >= 0 && (Math.Abs(s.DestinationX) > 0.001 || Math.Abs(s.DestinationZ) > 0.001))
                    {
                        tx = s.DestinationX;
                        tz = s.DestinationZ;
                        double distToGoal = Distance(s.X, s.Z, tx, tz);
                        if (distToGoal <= 0.5)
                        {
                            s.DestinationX = 0;
                            s.DestinationZ = 0;
                            Squad.Members[memberSlot].ShadowAction.Executed = true;
                            nav.Cancel(p);
                        }
                    }
                    else
                    {
                        int leaderSlot=Squad.ActiveControlledSlot;
                        if(leaderSlot>=0&&leaderSlot<Squad.Members.Length&&Squad.Members[leaderSlot].Active)
                        {
                            int lv=Squad.Members[leaderSlot].VillageIndex;
                            int lp=Squad.Members[leaderSlot].ResidentIndex;
                            if(lv>=0&&lv<states.Length&&lp>=0&&lp<states[lv].Residents.Length)
                            {
                                var leader=states[lv].Residents[lp];
                                double distToLeader=Distance(s.X,s.Z,leader.X,leader.Z);
                                if(distToLeader<=2.5)continue;
                                tx=leader.X;tz=leader.Z;
                            }
                        }
                    }

                    if (Squad.ShadowExecutionActive)
                    {
                        bool anyPending = false;
                        for (int sm = 0; sm < Squad.Members.Length; sm++)
                        {
                            if (Squad.Members[sm].Active && Squad.Members[sm].ShadowAction.Queued && !Squad.Members[sm].ShadowAction.Executed)
                            {
                                anyPending = true;
                                break;
                            }
                        }
                        if (!anyPending) Squad.ShadowExecutionActive = false;
                    }
                }
                double beforeX=s.X,beforeZ=s.Z;double speed=profile.WalkingMetresPerSecond*Math.Max(.2,s.Health/profile.MaxHealth)*(1-s.Fatigue*.005);
                if(s.Posture==TacticalPosture.Crouch)speed*=0.5;
                else if(s.Posture==TacticalPosture.Prone)speed*=0.25;
                bool arrived=nav.Move(p,map.Cell(tx,tz),speed,seconds,group.Residents);s.NavigationStatus=nav.Status(p);
                MotionSampled?.Invoke(group.VillageId,p,StartMinutes+tick*rules.StepMinutes+(step+1)*seconds/60,s.X,s.Y,s.Z);
                double movedDist=Math.Sqrt((s.X-beforeX)*(s.X-beforeX)+(s.Z-beforeZ)*(s.Z-beforeZ));
                s.MovedMetres+=movedDist;
                if(movedDist>0.001)s.FacingAngle=Math.Atan2(s.Z-beforeZ,s.X-beforeX);
                if(!arrived)
                {
                    if(DiscoveryEnabled&&s.Action==SurvivalAction.Migrating)
                    {
                        double dDest=Distance(s.X,s.Z,tx,tz);
                        double dGate=(states[village].ExitX!=0||states[village].ExitZ!=0)?Distance(s.X,s.Z,states[village].ExitX,states[village].ExitZ):dDest;
                        if(dDest<=2.0||dGate<=2.5)
                        {
                            SocialArrival(village,p,StartMinutes+(tick+1)*rules.StepMinutes);
                            nav.Cancel(p);
                            continue;
                        }
                    }
                    if(s.NavigationStatus==NavigationStatus.Unreachable){if(DiscoveryEnabled){SocialBlocked(village,p,StartMinutes+(tick+1)*rules.StepMinutes);nav.Cancel(p);continue;}double retry=StartMinutes+(tick+1)*rules.StepMinutes+30;if(s.Action==SurvivalAction.ToWater)s.NextWaterAttempt=retry;else if(s.Action==SurvivalAction.ToFood)s.NextFoodAttempt=retry;s.Action=SurvivalAction.Idle;nav.Cancel(p);}
                    continue;
                }
                if(DiscoveryEnabled){SocialArrival(village,p,StartMinutes+(tick+1)*rules.StepMinutes);nav.Cancel(p);continue;}
                if(s.Action==SurvivalAction.ToWater){double amount=Math.Min(group.Water,profile.WaterCarryCapacity-s.Water);s.Water+=amount;group.Water-=amount;}
                if(s.Action==SurvivalAction.ToFood){double amount=Math.Min(group.Food,profile.FoodCarryCapacity-s.Food);s.Food+=amount;group.Food-=amount;}
                s.Action=SurvivalAction.Gathering;nav.Cancel(p);
            }
        }
        void Step(int village,SurvivorState s,SurvivorTraits p,SurvivorPlacement place,HabitatState habitat,bool hasWater,double minute,WeatherKind weather,double air,int residentIndex)
        {
            if(!s.Alive||s.Departed)return;
            if(weather==WeatherKind.Unconfigured)throw new InvalidOperationException("Survival requires valid weather probabilities.");
            double dt=rules.StepMinutes,hours=dt/60;s.LastAirTemperature=air;s.LastWeather=weather;
            bool working=s.Action==SurvivalAction.Working;
            bool sleeping=s.Action==SurvivalAction.Sleeping;
            bool walking=s.MovedMetres>0;
            bool rest=s.Action==SurvivalAction.Resting||sleeping;
            double activity=working?2.2:sleeping?0.5:walking?1.5:rest?.75:1;
            s.Hunger=Clamp(s.Hunger+rules.HungerPerHour*p.Metabolism*activity*hours,0,100);
            s.Thirst=Clamp(s.Thirst+rules.ThirstPerHour*p.Metabolism*(activity+Math.Max(0,air-25)*.045)*hours,0,100);
            s.Fatigue=Clamp(s.Fatigue+(sleeping?-25.0:rest?-14.0:working?24-p.Endurance*.12:walking?12-p.Endurance*.06:2-p.Endurance*.01)*hours,0,100);
            s.PlantNutrition=Clamp(s.PlantNutrition-0.35*hours,0,100);
            s.AnimalNutrition=Clamp(s.AnimalNutrition-0.25*hours,0,100);
            if(s.WaterToxicity>0)s.WaterToxicity=Math.Max(0,s.WaterToxicity-(1.5*p.Metabolism)*hours);
            if(minute>=s.NauseaUntilMinute&&s.Action==SurvivalAction.SickNauseated)s.Action=SurvivalAction.Idle;
            if(s.Hunger>=90.0&&s.PlantNutrition<5.0&&s.AnimalNutrition<5.0)s.Health=Math.Max(0,s.Health-2.0*hours);
            bool rain=weather==WeatherKind.Rain||weather==WeatherKind.Storm||weather==WeatherKind.Snow;
            double shelterInsulation=0;
            double weatherExposure=1.0;
            double heatShade=0.0;
            var shelter=s.CurrentShelter!=ShelterKind.RoughGround?s.CurrentShelter:p.AssignedShelter;
            bool atHome=Distance(s.X,s.Z,place.HomeX,place.HomeZ)<=3.0;
            bool sheltered=sleeping||(atHome&&(rest||shelter!=ShelterKind.RoughGround));
            if(sheltered)
            {
                if(shelter==ShelterKind.House){shelterInsulation=p.ShelterColdInsulation>0?p.ShelterColdInsulation:1.2;weatherExposure=0.0;heatShade=p.ShelterHeatShade>0?p.ShelterHeatShade:0.8;}
                else if(shelter==ShelterKind.Camp){shelterInsulation=0.5;weatherExposure=0.3;heatShade=0.4;}
                else if(shelter==ShelterKind.Bedroll){shelterInsulation=0.2;weatherExposure=0.8;heatShade=0.2;}
                else{shelterInsulation=0.0;weatherExposure=1.0;heatShade=0.0;}
            }
            s.Wetness=Clamp(s.Wetness+(rain?35*(1-p.Waterproofing)*weatherExposure:-12-Math.Max(0,air-20))*hours,0,100);
            double totalInsulation=(p.Insulation+shelterInsulation)*(1-s.Wetness*.006);
            double lower=18-totalInsulation*12-p.ColdTolerance*.09;
            double upper=28+p.HeatTolerance*.09+(shelterInsulation>0?3.0:0.0);
            double coldGap=Math.Max(0,lower-air)*(1+s.Wetness*.005);
            double hotGap=Math.Max(0,air-upper)*(1.0-heatShade*0.75);
            double targetBody=37-coldGap*.22+hotGap*.24+(working?.45:walking?.2:0);
            s.BodyTemperature=Clamp(targetBody+(s.BodyTemperature-targetBody)*Math.Exp(-hours/rules.BodyResponseHours),20,45);
            double oldStarving=s.StarvingHours,oldDry=s.DehydratedHours;
            s.StarvingHours=s.Hunger>=85?s.StarvingHours+hours:0;s.DehydratedHours=s.Thirst>=85?s.DehydratedHours+hours:0;
            double cold=Math.Pow(Math.Max(0,35-s.BodyTemperature),1.5)*rules.ThermalDamagePerHour*hours;
            double heat=Math.Pow(Math.Max(0,s.BodyTemperature-39),1.5)*rules.ThermalDamagePerHour*hours;
            double hunger=(Math.Max(0,s.StarvingHours-rules.StarvationGraceHours)-Math.Max(0,oldStarving-rules.StarvationGraceHours))*rules.StarvationDamagePerHour;
            double thirst=(Math.Max(0,s.DehydratedHours-rules.DehydrationGraceHours)-Math.Max(0,oldDry-rules.DehydrationGraceHours))*rules.DehydrationDamagePerHour;
            hunger=Math.Max(0,hunger);thirst=Math.Max(0,thirst);double exhaustion=s.Fatigue>95?rules.ExhaustionDamagePerHour*hours:0;
            s.ColdDamage+=cold;s.HeatDamage+=heat;s.HungerDamage+=hunger;s.ThirstDamage+=thirst;s.FatigueDamage+=exhaustion;
            double damage=cold+heat+hunger+thirst+exhaustion,before=s.Health;
            s.Health=Math.Max(0,s.Health-damage);
            double moraleRate=(s.Hunger>70||s.Thirst>70||cold+heat>0)?-3:sleeping?(shelter==ShelterKind.House?2.0:shelter==ShelterKind.Camp?1.0:shelter==ShelterKind.Bedroll?0.0:-2.0):rest?2:.5;
            s.Morale=Clamp(s.Morale+moraleRate*hours,0,100);
            if(damage==0&&s.Hunger<60&&s.Thirst<60&&s.BodyTemperature>36&&s.BodyTemperature<38)s.Health=Math.Min(p.MaxHealth,s.Health+rules.RecoveryPerHour*hours);
            if(sleeping&&s.Hunger<70&&damage==0)s.Health=Math.Min(p.MaxHealth,s.Health+1.0*hours);
            if(working)s.LaborHours+=hours;
            s.LastMinute=minute+dt;
            if(s.Health<=0)
            {
                double dMin=minute+dt*Clamp(before/Math.Max(damage,1e-12),0,1);
                double max=cold;MortalityCause cause=MortalityCause.ColdExposure;
                if(heat>max){max=heat;cause=MortalityCause.HeatExposure;}
                if(thirst>max){max=thirst;cause=MortalityCause.Dehydration;}
                if(hunger>max){max=hunger;cause=MortalityCause.Starvation;}
                if(exhaustion>max)cause=MortalityCause.Exhaustion;
                TerminateSurvivor(village,residentIndex,cause,dMin);
            }
        }
        static double Clamp(double x,double lo,double hi)=>Math.Max(lo,Math.Min(hi,x));
        public SurvivorState EarliestDeath(){SurvivorState earliest=null;foreach(var h in states)foreach(var s in h.Residents)if(!s.Alive&&(earliest==null||s.DeathMinute<earliest.DeathMinute))earliest=s;return earliest;}
        string ComputeHash()
        {
            var b=new System.Text.StringBuilder(world.ConfigurationHash());
            // Public fields in these plain data records are the complete authored rule set.
            AppendFields(b,rules);AppendFields(b,rules.Social);foreach(var p in profiles)AppendFields(b,p);
            var sorted=(HabitatDefinition[])habitats.Clone();Array.Sort(sorted,(a,c)=>StringComparer.Ordinal.Compare(a.VillageId,c.VillageId));
            foreach(var h in sorted){AppendFields(b,h);foreach(var resource in h.Resources)AppendFields(b,resource);foreach(var p in h.Placements)AppendFields(b,p);AppendFields(b,h.Navigation);foreach(byte edge in h.Navigation.Edges)b.Append((char)(edge+256));foreach(float elevation in h.Navigation.Elevations)b.Append(elevation.ToString("R",CultureInfo.InvariantCulture)).Append('|');}
            ulong hash=14695981039346656037UL;unchecked{foreach(char c in b.ToString())hash=(hash^c)*1099511628211UL;}return hash.ToString("X16");
        }
        static void AppendFields(System.Text.StringBuilder b,object value)
        {
            var fields=value.GetType().GetFields();Array.Sort(fields,(a,c)=>StringComparer.Ordinal.Compare(a.Name,c.Name));
            foreach(var f in fields){if(f.FieldType.IsArray||f.Name=="DisplayName")continue;object v=f.GetValue(value);string text=v is double d?d.ToString("R",CultureInfo.InvariantCulture):v is IFormattable n?n.ToString(null,CultureInfo.InvariantCulture):v?.ToString()??"";b.Append(f.Name).Append(':').Append(text.Length).Append(':').Append(text);}
        }
        public SurvivalSnapshot CaptureSave()
        {
            Update(true);var result=new SurvivalSnapshot{ConfigurationHash=configurationHash,StartMinutes=StartMinutes,WorldMinutes=world.Minutes,Navigation=new NavigationVillageSave[states.Length],Habitats=new HabitatState[states.Length]};
            result.Quests = (CausalQuestNode[])Quests.Clone();
            result.QuestCount = QuestCount;
            result.Squad = Squad?.Copy() ?? new PlayerSquadState();
            result.WorldTransit = WorldTransit?.Copy() ?? new WorldTransitState();
            if(DiscoveryEnabled){result.Social=new SocialHabitatState[social.Length];for(int i=0;i<social.Length;i++)result.Social[i]=social[i].Copy();}
            for(int i=0;i<states.Length;i++){result.Navigation[i]=new NavigationVillageSave{VillageId=states[i].VillageId,Agents=navigation[i].Capture()};var h=states[i];var copy=new HabitatState{VillageId=h.VillageId,Food=h.Food,Water=h.Water,CompletedTicks=h.CompletedTicks,EntranceX=h.EntranceX,EntranceZ=h.EntranceZ,ExitX=h.ExitX,ExitZ=h.ExitZ,HasPublicWarehouse=h.HasPublicWarehouse,HasMarket=h.HasMarket,MarketOwnership=h.MarketOwnership?.Copy()??new BuildingOwnershipState{ConstructionCost=60.0},SiloOwnership=h.SiloOwnership?.Copy()??new BuildingOwnershipState{ConstructionCost=50.0},WaterFilterOwnership=h.WaterFilterOwnership?.Copy()??new BuildingOwnershipState{ConstructionCost=80.0},BottlingOwnership=h.BottlingOwnership?.Copy()??new BuildingOwnershipState{ConstructionCost=45.0},BakeryKitchenOwnership=h.BakeryKitchenOwnership?.Copy()??new BuildingOwnershipState{ConstructionCost=65.0},ButcherStationOwnership=h.ButcherStationOwnership?.Copy()??new BuildingOwnershipState{ConstructionCost=55.0},WaterSources=(WaterSourceSiteRecord[])h.WaterSources?.Clone()??new WaterSourceSiteRecord[HabitatState.MaxWaterSources],WaterSourceCount=h.WaterSourceCount,AgriculturalPlots=(AgriculturalPlotRecord[])h.AgriculturalPlots?.Clone()??new AgriculturalPlotRecord[HabitatState.MaxAgriculturalPlots],AgriculturalPlotCount=h.AgriculturalPlotCount,Fauna=(FaunaStateRecord[])h.Fauna?.Clone()??new FaunaStateRecord[HabitatState.MaxFaunaEntities],FaunaCount=h.FaunaCount,WarehouseFoodStored=h.WarehouseFoodStored,WarehouseWaterStored=h.WarehouseWaterStored,WarehousePooledSurplus=h.WarehousePooledSurplus,WarehouseKeeper=h.WarehouseKeeper,WarehouseLocked=h.WarehouseLocked,HoardingScore=h.HoardingScore,RevoltActive=h.RevoltActive,RevoltCooldown=h.RevoltCooldown,WarehouseResentment=h.WarehouseResentment,VillageTreasury=h.VillageTreasury,VacantHouses=h.VacantHouses,VacantCamps=h.VacantCamps,NoiseEvents=(NoiseEvent[])h.NoiseEvents?.Clone(),NoiseEventCount=h.NoiseEventCount,NoiseEventHead=h.NoiseEventHead,Quests=(CausalQuestNode[])h.Quests?.Clone(),QuestCount=h.QuestCount,Residents=new SurvivorState[h.Residents.Length]};for(int p=0;p<h.Residents.Length;p++)copy.Residents[p]=h.Residents[p].Copy();result.Habitats[i]=copy;}return result;
        }
        public void ValidateSave(SurvivalSnapshot save,double expectedMinutes)
        {
            if(save==null||(save.Version!=6&&save.Version!=7)||save.Navigation==null||save.Navigation.Length!=states.Length||save.ConfigurationHash!=configurationHash||save.WorldMinutes!=expectedMinutes||!SurvivorTraits.Range(save.StartMinutes,0,expectedMinutes)||save.Habitats==null||save.Habitats.Length!=states.Length)throw new ArgumentException("Survival save does not match this experiment.");
            if(save.Quests!=null)
            {
                if(save.QuestCount<0||save.QuestCount>save.Quests.Length)throw new ArgumentException("Invalid quest count.");
                for(int q=0;q<save.QuestCount;q++)
                {
                    if(!Enum.IsDefined(typeof(QuestObjectiveType),save.Quests[q].ObjectiveType)||!Enum.IsDefined(typeof(QuestState),save.Quests[q].State))throw new ArgumentException("Invalid quest state or objective.");
                }
            }
            if(save.Squad!=null)
            {
                if(save.Squad.ActiveControlledSlot<0||save.Squad.ActiveControlledSlot>=PlayerSquadState.MaxSquadSize)throw new ArgumentException("Invalid active controlled squad slot.");
                if(save.Squad.MemberCount<0||save.Squad.MemberCount>PlayerSquadState.MaxSquadSize)throw new ArgumentException("Invalid squad member count.");
                if(save.Squad.Members!=null)
                {
                    for(int sm=0;sm<save.Squad.Members.Length;sm++)
                    {
                        var m=save.Squad.Members[sm];
                        if(m.Active)
                        {
                            if(m.VillageIndex<0||m.VillageIndex>=states.Length||m.ResidentIndex<0||m.ResidentIndex>=habitats[m.VillageIndex].Placements.Length)throw new ArgumentException("Invalid squad member index.");
                        }
                    }
                }
            }
            if(save.WorldTransit!=null)
            {
                if(save.WorldTransit.ActiveCount<0||save.WorldTransit.ActiveCount>WorldTransitState.MaxConcurrentTravelers)throw new ArgumentException("Invalid world transit active count.");
                if(save.WorldTransit.Travelers==null||save.WorldTransit.Travelers.Length!=WorldTransitState.MaxConcurrentTravelers)throw new ArgumentException("Invalid world transit traveler capacity.");
            }
            ValidateSocial(save.Social,expectedMinutes);
            var navIds=new HashSet<string>();foreach(var nav in save.Navigation){int i=Array.FindIndex(habitats,h=>h.VillageId==nav?.VillageId);if(i<0||!navIds.Add(nav.VillageId))throw new ArgumentException("Invalid navigation identity.");navigation[i].Validate(nav.Agents);}
            long ticks=(long)Math.Floor((expectedMinutes-save.StartMinutes)/rules.StepMinutes+1e-8);var ids=new HashSet<string>();
            foreach(var h in save.Habitats)
            {
                int i=Array.FindIndex(habitats,d=>d.VillageId==h?.VillageId);
                int cohort=h.Residents!=null?h.Residents.Length:0;
                if(i<0||!ids.Add(h.VillageId)||h.CompletedTicks!=ticks||h.Residents==null||cohort<habitats[i].Placements.Length||cohort>1024||!SurvivorTraits.Range(h.Food,0,habitats[i].FoodCapacity)||!SurvivorTraits.Range(h.Water,0,habitats[i].WaterCapacity)||!SurvivorTraits.Range(h.WarehouseFoodStored,0,habitats[i].WarehouseFoodCapacity)||!SurvivorTraits.Range(h.WarehouseWaterStored,0,habitats[i].WarehouseWaterCapacity)||!SurvivorTraits.Range(h.WarehousePooledSurplus,0,1e9)||!SurvivorTraits.Range(h.HoardingScore,0,1e9)||!SurvivorTraits.Range(h.RevoltCooldown,0,1e9)||!SurvivorTraits.Range(h.WarehouseResentment,0,1e9)||h.WarehouseKeeper<-1||h.WarehouseKeeper>=cohort||h.WaterSourceCount<0||h.WaterSourceCount>HabitatState.MaxWaterSources||h.AgriculturalPlotCount<0||h.AgriculturalPlotCount>HabitatState.MaxAgriculturalPlots||h.FaunaCount<0||h.FaunaCount>HabitatState.MaxFaunaEntities)throw new ArgumentException("Invalid habitat save.");
                if(h.NoiseEvents!=null)
                {
                    if(h.NoiseEventHead<0||h.NoiseEventHead>=h.NoiseEvents.Length||h.NoiseEventCount<0||h.NoiseEventCount>h.NoiseEvents.Length)throw new ArgumentException("Invalid noise event indices.");
                }
                for(int p=0;p<cohort;p++)
                {
                    var s=h.Residents[p];
                    if(s==null||string.IsNullOrEmpty(s.ProfileId))throw new ArgumentException("Null or unprofiled survivor.");
                    var t=Array.Find(profiles,prof=>prof.Id==s.ProfileId);
                    if(t==null)throw new ArgumentException("Survivor profile not found: "+s.ProfileId);
                    if(s.VillageId!=h.VillageId||!SurvivorTraits.Range(s.Health,0,t.MaxHealth)||!SurvivorTraits.Range(s.Food,0,t.FoodCarryCapacity)||!SurvivorTraits.Range(s.Water,0,t.WaterCarryCapacity)||!SurvivorTraits.Range(s.Hunger,0,100)||!SurvivorTraits.Range(s.Thirst,0,100)||!SurvivorTraits.Range(s.Fatigue,0,100)||!SurvivorTraits.Range(s.Morale,0,100)||!SurvivorTraits.Range(s.Wetness,0,100)||!SurvivorTraits.Range(s.BodyTemperature,20,45)||!SurvivorTraits.Range(s.LastMinute,save.StartMinutes,expectedMinutes+1e-7)||!SurvivorTraits.Range(s.Y,-100000,100000)||!SurvivorTraits.Range(s.NextWaterAttempt,0,1440000060)||!SurvivorTraits.Range(s.NextFoodAttempt,0,1440000060)||!Enum.IsDefined(typeof(NavigationStatus),s.NavigationStatus)||(!s.Departed&&!habitats[i].Navigation.ValidCell(habitats[i].Navigation.Cell(s.X,s.Z)))||!SurvivorTraits.Range(s.X,-100000,100000)||!SurvivorTraits.Range(s.Z,-100000,100000)||!SurvivorTraits.Range(s.DeathMinute,-1,expectedMinutes)||!SurvivorTraits.Range(s.StarvingHours,0,1e9)||!SurvivorTraits.Range(s.DehydratedHours,0,1e9)||!SurvivorTraits.Range(s.LaborHours,0,1e9)||(!s.Departed&&s.Alive!=(s.Health>0))||(s.Alive&&s.Buried)||!SurvivorTraits.Range(s.HomeStoredFood,0,10000)||!SurvivorTraits.Range(s.HomeStoredWater,0,10000)||!SurvivorTraits.Range(s.PhaseEnteredMinute,0,expectedMinutes+1e-7)||!SurvivorTraits.Range(s.LastMealMinute,-1,expectedMinutes+1e-7)||s.MealsEatenToday<0||!SurvivorTraits.Range(s.Coins,0,10000000)||!SurvivorTraits.Range(s.PlantNutrition,0,100)||!SurvivorTraits.Range(s.AnimalNutrition,0,100)||!SurvivorTraits.Range(s.WaterToxicity,0,100)||!SurvivorTraits.Range(s.NauseaUntilMinute,0,1e9)||!Enum.IsDefined(typeof(DayPhase),s.CurrentPhase)||!Enum.IsDefined(typeof(ShelterKind),s.CurrentShelter)||!Enum.IsDefined(typeof(TacticalPosture),s.Posture)||!Enum.IsDefined(typeof(GuardAlertState),s.AlertState))throw new ArgumentException("Invalid survivor save.");
                    if(!Enum.IsDefined(typeof(SurvivalAction),s.Action)||!Enum.IsDefined(typeof(MortalityCause),s.DeathCause)||!Enum.IsDefined(typeof(WeatherKind),s.LastWeather)||!SurvivorTraits.Range(s.LastAirTemperature,-1000,1000)||s.Alive&&(s.DeathMinute!=-1||s.DeathCause!=MortalityCause.None||s.Action==SurvivalAction.Dead)||(!s.Alive&&!s.Departed&&(s.DeathMinute<save.StartMinutes||s.Action!=SurvivalAction.Dead||s.DeathCause==MortalityCause.None)))throw new ArgumentException("Invalid survival outcome metadata.");
                    if(s.Skills!=null)
                    {
                        for(int sk=0;sk<s.Skills.Length;sk++)
                        {
                            var ski=s.Skills[sk];
                            if(!SurvivorTraits.Range(ski.Cooldown,0,Math.Max(ski.MaxCooldown,10000))||ski.MaxCooldown<0)throw new ArgumentException("Invalid skill cooldown in save.");
                        }
                    }
                    foreach(var damage in new[]{s.ColdDamage,s.HeatDamage,s.HungerDamage,s.ThirstDamage,s.FatigueDamage})if(!SurvivorTraits.Range(damage,0,1e12))throw new ArgumentException("Invalid cumulative damage.");
                }
            }
        }
        public void TerminateSurvivor(int village, int residentIndex, MortalityCause cause, double deathMinute)
        {
            if (village < 0 || village >= states.Length) return;
            if (residentIndex < 0 || residentIndex >= states[village].Residents.Length) return;
            var s = states[village].Residents[residentIndex];
            var habitat = states[village];

            s.Health = 0;
            s.Action = SurvivalAction.Dead;
            s.DeathMinute = deathMinute;
            s.DeathCause = (cause != MortalityCause.None) ? cause : MortalityCause.Violence;
            s.IsPossessed = false;
            s.IsUnconscious = false;
            s.Posture = TacticalPosture.Stand;
            s.AlertState = GuardAlertState.Green;

            if (s.CurrentShelter == ShelterKind.House) habitat.VacantHouses++;
            else if (s.CurrentShelter == ShelterKind.Camp) habitat.VacantCamps++;
            s.CurrentShelter = ShelterKind.RoughGround;

            habitat.MarketOwnership?.RemoveCoOwner(residentIndex);
            habitat.SiloOwnership?.RemoveCoOwner(residentIndex);
            habitat.WaterFilterOwnership?.RemoveCoOwner(residentIndex);
            habitat.BottlingOwnership?.RemoveCoOwner(residentIndex);
            habitat.BakeryKitchenOwnership?.RemoveCoOwner(residentIndex);
            habitat.ButcherStationOwnership?.RemoveCoOwner(residentIndex);
            if (social != null && village < social.Length && social[village] != null)
            {
                social[village].WaterFilterOwnership?.RemoveCoOwner(residentIndex);
                social[village].BottlingOwnership?.RemoveCoOwner(residentIndex);
                social[village].BakeryKitchenOwnership?.RemoveCoOwner(residentIndex);
                social[village].ButcherStationOwnership?.RemoveCoOwner(residentIndex);
            }

            navigation[village]?.Cancel(residentIndex);

            if (Squad != null && Squad.IsMember(village, residentIndex))
            {
                Squad.RemoveMember(residentIndex);
            }
        }
        public bool RemoveSurvivor(string villageId, string profileId)
        {
            int v = FindVillage(villageId);
            if(v < 0) return false;
            int p = -1;
            for(int i=0;i<states[v].Residents.Length;i++)
            {
                if(states[v].Residents[i].ProfileId==profileId){p=i;break;}
            }
            if(p < 0) return false;
            var s = states[v].Residents[p];
            if(s.Departed) return false;
            if (s.CurrentShelter == ShelterKind.House) states[v].VacantHouses++;
            else if (s.CurrentShelter == ShelterKind.Camp) states[v].VacantCamps++;
            s.CurrentShelter = ShelterKind.RoughGround;
            states[v].MarketOwnership?.RemoveCoOwner(p);
            states[v].SiloOwnership?.RemoveCoOwner(p);
            states[v].WaterFilterOwnership?.RemoveCoOwner(p);
            states[v].BottlingOwnership?.RemoveCoOwner(p);
            states[v].BakeryKitchenOwnership?.RemoveCoOwner(p);
            states[v].ButcherStationOwnership?.RemoveCoOwner(p);
            if (social != null && v < social.Length && social[v] != null)
            {
                social[v].WaterFilterOwnership?.RemoveCoOwner(p);
                social[v].BottlingOwnership?.RemoveCoOwner(p);
                social[v].BakeryKitchenOwnership?.RemoveCoOwner(p);
                social[v].ButcherStationOwnership?.RemoveCoOwner(p);
            }
            s.Departed = true;
            s.Action = SurvivalAction.Idle;
            s.X = -99999.0; s.Z = -99999.0;
            navigation[v].Cancel(p);
            return true;
        }
        public void RestoreSave(SurvivalSnapshot save)
        {
            ValidateSave(save,world.Minutes);StartMinutes=save.StartMinutes;
            if(DiscoveryEnabled)for(int i=0;i<social.Length;i++)social[i]=Array.Find(save.Social,h=>h.VillageId==social[i].VillageId).Copy();
            if(save.Quests!=null){Quests=(CausalQuestNode[])save.Quests.Clone();QuestCount=save.QuestCount;}else{if(Quests==null)Quests=new CausalQuestNode[16];QuestCount=0;}
            if(save.Squad!=null)Squad=save.Squad.Copy();else Squad=new PlayerSquadState();
            if(save.WorldTransit!=null)WorldTransit=save.WorldTransit.Copy();else WorldTransit=new WorldTransitState();
            completedTransitTicks = (long)Math.Floor((world.Minutes - StartMinutes) / rules.StepMinutes + 1e-8);
            for(int i=0;i<states.Length;i++)
            {
                var source=Array.Find(save.Habitats,h=>h.VillageId==states[i].VillageId);
                var target=states[i];
                if(target.Residents.Length!=source.Residents.Length)
                {
                    target.Residents=new SurvivorState[source.Residents.Length];
                    villageProfiles[i]=new SurvivorTraits[source.Residents.Length];
                    habitats[i].Placements=new SurvivorPlacement[source.Residents.Length];
                    navigation[i].EnsureCapacity(source.Residents.Length+HabitatState.MaxVisitors);
                }
                navigation[i].Restore(Array.Find(save.Navigation,n=>n.VillageId==target.VillageId).Agents);
                target.Food=source.Food;target.Water=source.Water;target.CompletedTicks=source.CompletedTicks;
                target.EntranceX=source.EntranceX;target.EntranceZ=source.EntranceZ;target.ExitX=source.ExitX;target.ExitZ=source.ExitZ;
                target.HasPublicWarehouse=source.HasPublicWarehouse;target.HasMarket=source.HasMarket;
                if(source.MarketOwnership!=null)target.MarketOwnership=source.MarketOwnership.Copy();
                if(source.SiloOwnership!=null)target.SiloOwnership=source.SiloOwnership.Copy();
                if(source.WaterFilterOwnership!=null)target.WaterFilterOwnership=source.WaterFilterOwnership.Copy();
                if(source.BottlingOwnership!=null)target.BottlingOwnership=source.BottlingOwnership.Copy();
                if(source.BakeryKitchenOwnership!=null)target.BakeryKitchenOwnership=source.BakeryKitchenOwnership.Copy();
                if(source.ButcherStationOwnership!=null)target.ButcherStationOwnership=source.ButcherStationOwnership.Copy();
                if(source.WaterSources!=null){target.WaterSources=(WaterSourceSiteRecord[])source.WaterSources.Clone();target.WaterSourceCount=source.WaterSourceCount;}
                if(source.AgriculturalPlots!=null){target.AgriculturalPlots=(AgriculturalPlotRecord[])source.AgriculturalPlots.Clone();target.AgriculturalPlotCount=source.AgriculturalPlotCount;}
                if(source.Fauna!=null){target.Fauna=(FaunaStateRecord[])source.Fauna.Clone();target.FaunaCount=source.FaunaCount;}
                target.WarehouseFoodStored=source.WarehouseFoodStored;target.WarehouseWaterStored=source.WarehouseWaterStored;
                target.WarehousePooledSurplus=source.WarehousePooledSurplus;target.WarehouseKeeper=source.WarehouseKeeper;
                target.WarehouseLocked=source.WarehouseLocked;target.HoardingScore=source.HoardingScore;
                target.RevoltActive=source.RevoltActive;target.RevoltCooldown=source.RevoltCooldown;
                target.WarehouseResentment=source.WarehouseResentment;target.VillageTreasury=source.VillageTreasury;
                target.VacantHouses=source.VacantHouses;target.VacantCamps=source.VacantCamps;
                if(source.NoiseEvents!=null){target.NoiseEvents=(NoiseEvent[])source.NoiseEvents.Clone();target.NoiseEventCount=source.NoiseEventCount;target.NoiseEventHead=source.NoiseEventHead;}
                if(source.Quests!=null){target.Quests=(CausalQuestNode[])source.Quests.Clone();target.QuestCount=source.QuestCount;}
                pendingTicks[i]=target.CompletedTicks;
                for(int p=0;p<target.Residents.Length;p++)
                {
                    target.Residents[p]=source.Residents[p].Copy();
                    target.Residents[p].EnsureSkills();
                    villageProfiles[i][p]=Array.Find(profiles,prof=>prof.Id==target.Residents[p].ProfileId);
                }
            }
        }
        public FactionState[] VillageFactions(string village)
        {
            var s = SocialState(village);
            return s != null ? s.Factions : null;
        }
        public bool TryGetFaction(string village, int factionId, out FactionState faction)
        {
            faction = default;
            var s = SocialState(village);
            if (s == null || s.Factions == null || factionId <= 0) return false;
            for (int i = 0; i < s.Factions.Length; i++)
            {
                if (s.Factions[i].Id == factionId)
                {
                    faction = s.Factions[i];
                    return true;
                }
            }
            return false;
        }
        public TerritoryNodeRecord[] VillageTerritories(string village)
        {
            var s = SocialState(village);
            return s != null ? s.Territories : null;
        }
        public int VillageTerritoryCount(string village)
        {
            var s = SocialState(village);
            return s != null ? s.TerritoryCount : 0;
        }
        public bool TryGetTerritory(string village, int territoryId, out TerritoryNodeRecord territory)
        {
            territory = default;
            var s = SocialState(village);
            if (s == null || s.Territories == null || territoryId <= 0) return false;
            for (int i = 0; i < s.TerritoryCount; i++)
            {
                if (s.Territories[i].Id == territoryId && s.Territories[i].Active)
                {
                    territory = s.Territories[i];
                    return true;
                }
            }
            return false;
        }
        public static string FactionDisplayName(FactionKind kind, int id, string leaderName)
        {
            switch (kind)
            {
                case FactionKind.Commune: return string.IsNullOrEmpty(leaderName) ? $"Emerald Commune #{id}" : $"Emerald Commune ({leaderName})";
                case FactionKind.MerchantGuild: return string.IsNullOrEmpty(leaderName) ? $"Golden Trade Guild #{id}" : $"Golden Guild ({leaderName})";
                case FactionKind.SyndicateGang: return string.IsNullOrEmpty(leaderName) ? $"Crimson Syndicate #{id}" : $"Crimson Gang ({leaderName})";
                case FactionKind.DefenseLeague: return string.IsNullOrEmpty(leaderName) ? $"Azure Town Watch #{id}" : $"Azure Defense Watch ({leaderName})";
                case FactionKind.RebelParty: return string.IsNullOrEmpty(leaderName) ? $"Purple Vanguard Party #{id}" : $"Purple Vanguard Front ({leaderName})";
                case FactionKind.OutcastClan: return string.IsNullOrEmpty(leaderName) ? $"Turquoise Nomad Clan #{id}" : $"Turquoise Clan ({leaderName})";
                default: return $"Faction #{id}";
            }
        }
        public void SetPossessed(int village, int residentIndex, bool possessed)
        {
            if(village < 0 || village >= states.Length) return;
            if(residentIndex < 0 || residentIndex >= states[village].Residents.Length) return;
            var s = states[village].Residents[residentIndex];
            s.IsPossessed = possessed;
            if(social != null && village < social.Length && residentIndex < social[village].Agents.Length)
            {
                social[village].Agents[residentIndex].IsPossessed = possessed;
            }
            if(possessed)
            {
                navigation[village]?.Cancel(residentIndex);
                s.NavigationStatus = NavigationStatus.Idle;
                if(s.Action == SurvivalAction.Talking)
                {
                    EndConversation(village, residentIndex, world.Minutes);
                }
            }
        }
        public void SetPossessed(string villageId, string profileId, bool possessed)
        {
            int v = FindVillage(villageId);
            if(v < 0) return;
            int p = ResidentIndex(villageId, profileId);
            if(p < 0) return;
            SetPossessed(v, p, possessed);
        }
        public void SetPosture(int village, int residentIndex, TacticalPosture posture)
        {
            if(village < 0 || village >= states.Length) return;
            if(residentIndex < 0 || residentIndex >= states[village].Residents.Length) return;
            states[village].Residents[residentIndex].Posture = posture;
            if(social != null && village < social.Length && residentIndex < social[village].Agents.Length)
            {
                social[village].Agents[residentIndex].Posture = posture;
            }

            if (Squad != null && Squad.Members != null)
            {
                int activeSlot = Squad.ActiveControlledSlot;
                if (activeSlot >= 0 && activeSlot < Squad.Members.Length && Squad.Members[activeSlot].Active &&
                    Squad.Members[activeSlot].VillageIndex == village && Squad.Members[activeSlot].ResidentIndex == residentIndex)
                {
                    for (int m = 0; m < Squad.Members.Length; m++)
                    {
                        if (m != activeSlot && Squad.Members[m].Active)
                        {
                            int mv = Squad.Members[m].VillageIndex;
                            int mp = Squad.Members[m].ResidentIndex;
                            if (mv >= 0 && mv < states.Length && mp >= 0 && mp < states[mv].Residents.Length)
                            {
                                states[mv].Residents[mp].Posture = posture;
                                if (social != null && mv < social.Length && mp < social[mv].Agents.Length)
                                {
                                    social[mv].Agents[mp].Posture = posture;
                                }
                            }
                        }
                    }
                }
            }
        }
        public void SetPosture(string villageId, string profileId, TacticalPosture posture)
        {
            int v = FindVillage(villageId);
            if(v < 0) return;
            int p = ResidentIndex(villageId, profileId);
            if(p < 0) return;
            SetPosture(v, p, posture);
        }
        public bool MovePossessedAvatar(int village, int residentIndex, double newX, double newZ)
        {
            if(village < 0 || village >= states.Length) return false;
            if(residentIndex < 0 || residentIndex >= states[village].Residents.Length) return false;
            var s = states[village].Residents[residentIndex];
            if(!s.Alive || s.Departed || (!s.IsPossessed && s.Action != SurvivalAction.SquadControlled) || s.IsUnconscious) return false;
            var nav = habitats[village].Navigation;
            int cell = nav.Cell(newX, newZ);
            if(!nav.ValidCell(cell)) return false;
            double oldX = s.X, oldZ = s.Z;
            s.X = newX;
            s.Z = newZ;
            s.Y = nav.Elevations != null && cell >= 0 && cell < nav.Elevations.Length ? nav.Elevations[cell] : 0;
            double movedDist = Math.Sqrt((newX - oldX) * (newX - oldX) + (newZ - oldZ) * (newZ - oldZ));
            s.MovedMetres += movedDist;
            if(movedDist > 0.001) s.FacingAngle = Math.Atan2(newZ - oldZ, newX - oldX);
            return true;
        }
        public bool MovePossessedAvatar(string villageId, string profileId, double newX, double newZ)
        {
            int v = FindVillage(villageId);
            if(v < 0) return false;
            int p = ResidentIndex(villageId, profileId);
            if(p < 0) return false;
            return MovePossessedAvatar(v, p, newX, newZ);
        }
        public static double NormalizeAngle(double a)
        {
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a < -Math.PI) a += 2 * Math.PI;
            return a;
        }
        public bool HasLineOfSight(int village, double x0, double z0, double x1, double z1)
        {
            if (village < 0 || village >= habitats.Length) return false;
            var nav = habitats[village].Navigation;
            int c0 = nav.Cell(x0, z0);
            int c1 = nav.Cell(x1, z1);
            if (c0 == c1) return true;
            if (!nav.ValidCell(c0) || !nav.ValidCell(c1)) return false;
            int x = c0 % nav.Width, z = c0 / nav.Width;
            int targetX = c1 % nav.Width, targetZ = c1 / nav.Width;
            int dx = Math.Abs(targetX - x), dz = Math.Abs(targetZ - z);
            int sx = x < targetX ? 1 : -1, sz = z < targetZ ? 1 : -1;
            int err = dx - dz;
            while (x != targetX || z != targetZ)
            {
                int e2 = 2 * err;
                if (e2 > -dz) { err -= dz; x += sx; }
                if (e2 < dx) { err += dx; z += sz; }
                int cell = z * nav.Width + x;
                if (cell == c1) break;
                if (!nav.ValidCell(cell)) return false;
            }
            return true;
        }
        public void CheckCrimeWitnesses(int village, int perpetrator, SocialReason crimeReason)
        {
            if (village < 0 || village >= states.Length) return;
            var h = states[village];
            if (perpetrator < 0 || perpetrator >= h.Residents.Length) return;
            var perp = h.Residents[perpetrator];
            int cohort = h.Residents.Length;

            for (int w = 0; w < cohort; w++)
            {
                if (w == perpetrator) continue;
                var witness = h.Residents[w];
                if (!witness.Alive || witness.Departed || witness.IsUnconscious || witness.Action == SurvivalAction.Sleeping) continue;

                double dx = perp.X - witness.X;
                double dz = perp.Z - witness.Z;
                double distSq = dx * dx + dz * dz;
                if (distSq > 16.0 * 16.0) continue;

                double angleToPerp = Math.Atan2(dz, dx);
                double diff = Math.Abs(NormalizeAngle(angleToPerp - witness.FacingAngle));
                if (diff > 0.70) continue; // Outside 80-degree vision cone

                if (!HasLineOfSight(village, witness.X, witness.Z, perp.X, perp.Z)) continue;

                witness.AlertState = GuardAlertState.Red;
                witness.AlertTimer = 30.0;
                witness.SuspicionMeter = 1.0;
                witness.InvestigateX = perp.X;
                witness.InvestigateZ = perp.Z;

                if (DiscoveryEnabled && social != null && village < social.Length && social[village] != null)
                {
                    Log(village, w, perpetrator, SocialEventKind.Threatened, crimeReason, world.Minutes, evidence: EvidenceKind.Witnessed, confidence: 100);
                    if (w < social[village].Agents.Length && perpetrator < social[village].Agents[w].Relations.Length)
                    {
                        var rel = social[village].Agents[w].Relations[perpetrator];
                        rel.Suspicion = Math.Min(100, rel.Suspicion + 40);
                        rel.Trust = Math.Max(0, rel.Trust - 25);
                        rel.Affinity = Math.Max(-100, rel.Affinity - 30);
                    }
                }

                EmitNoise(village, witness.X, witness.Z, 12.0, w);
            }
        }
        public void EmitNoise(int village, double x, double z, double radius, int sourceActor)
        {
            if (village < 0 || village >= states.Length) return;
            var h = states[village];
            if (h.NoiseEvents == null || h.NoiseEvents.Length < 16) h.NoiseEvents = new NoiseEvent[16];
            h.NoiseEvents[h.NoiseEventHead] = new NoiseEvent { X = x, Z = z, Radius = radius, Minute = world.Minutes, SourceActor = sourceActor };
            h.NoiseEventHead = (h.NoiseEventHead + 1) % 16;
            if (h.NoiseEventCount < 16) h.NoiseEventCount++;

            int cohort = h.Residents.Length;
            for (int p = 0; p < cohort; p++)
            {
                if (p == sourceActor) continue;
                var s = h.Residents[p];
                if (!s.Alive || s.Departed || s.IsUnconscious) continue;
                double dist = Distance(s.X, s.Z, x, z);
                if (dist <= radius)
                {
                    if (s.AlertState != GuardAlertState.Red)
                    {
                        s.AlertState = GuardAlertState.Yellow;
                        s.AlertTimer = 15.0;
                        s.InvestigateX = x;
                        s.InvestigateZ = z;
                        s.FacingAngle = Math.Atan2(z - s.Z, x - s.X);
                        if (social != null && village < social.Length && p < social[village].Agents.Length)
                        {
                            social[village].Agents[p].AlertState = GuardAlertState.Yellow;
                        }
                    }
                }
            }
        }
        public void EmitNoise(string villageId, double x, double z, double radius, int sourceActor)
        {
            int v = FindVillage(villageId);
            if (v >= 0) EmitNoise(v, x, z, radius, sourceActor);
        }
        public void UpdateTacticalPerception(int village, double seconds) => UpdateTacticalPerception(village, seconds, world.Minutes);
        public void UpdateTacticalPerception(int village, double seconds, double minute)
        {
            if (village < 0 || village >= states.Length) return;
            var h = states[village];
            var nav = habitats[village].Navigation;
            int cohort = h.Residents.Length;

            bool isDay = ((int)(minute % 1440) / 60 >= 6) && ((int)(minute % 1440) / 60 < 18);

            bool hasAnyCorpses = false;
            bool hasAnyRevolters = false;
            for (int i = 0; i < cohort; i++)
            {
                var r = h.Residents[i];
                if (!r.Alive && !r.Buried) hasAnyCorpses = true;
                if (r.Alive && r.Action == SurvivalAction.Revolting) hasAnyRevolters = true;
            }

            for (int g = 0; g < cohort; g++)
            {
                var G = h.Residents[g];
                if (!G.Alive || G.Departed) continue;
                G.EnsureSkills();

                for (int k = 1; k < G.Skills.Length; k++)
                {
                    if (G.Skills[k].Cooldown > 0)
                        G.Skills[k].Cooldown = Math.Max(0f, G.Skills[k].Cooldown - (float)seconds);
                }
                if (G.Stamina < 100.0)
                    G.Stamina = Math.Min(100.0, G.Stamina + 10.0 * seconds);

                if (G.IsUnconscious)
                {
                    G.UnconsciousTimer -= seconds;
                    if (G.UnconsciousTimer <= 0)
                    {
                        int myCell = nav.Cell(G.X, G.Z);
                        bool occupied = false;
                        for (int o = 0; o < cohort; o++)
                        {
                            if (o != g && h.Residents[o].Alive && !h.Residents[o].IsUnconscious && nav.Cell(h.Residents[o].X, h.Residents[o].Z) == myCell)
                            {
                                occupied = true; break;
                            }
                        }
                        if (occupied)
                        {
                            for (int d = 0; d < 8; d++)
                            {
                                int n = nav.Neighbor(myCell, d);
                                if (nav.ValidCell(n)) { G.X = nav.X(n); G.Z = nav.Z(n); break; }
                            }
                        }
                        G.IsUnconscious = false;
                        G.UnconsciousTimer = 0;
                        G.AlertState = GuardAlertState.Yellow;
                        G.AlertTimer = 15.0;
                    }
                    continue;
                }

                if (G.AlertState == GuardAlertState.Yellow)
                {
                    double distToInvestigate = Distance(G.X, G.Z, G.InvestigateX, G.InvestigateZ);
                    if (distToInvestigate <= 2.0 || G.AlertTimer <= 0)
                    {
                        G.AlertTimer -= seconds;
                        if (G.AlertTimer <= 0)
                        {
                            G.AlertState = GuardAlertState.Green;
                            G.SuspicionMeter = 0;
                        }
                    }
                    else
                    {
                        G.AlertTimer -= seconds;
                    }
                }
                else if (G.AlertState == GuardAlertState.Red)
                {
                    G.AlertTimer -= seconds;
                    if (G.AlertTimer <= 0)
                    {
                        G.AlertState = GuardAlertState.Yellow;
                        G.AlertTimer = 15.0;
                    }
                }

                bool isGuard = villageProfiles[village][g].IsNightGuard || G.AlertState != GuardAlertState.Green;
                if (!isGuard && !hasAnyCorpses && !hasAnyRevolters)
                {
                    if (G.AlertState == GuardAlertState.Green && G.SuspicionMeter > 0)
                        G.SuspicionMeter = Math.Max(0.0, G.SuspicionMeter - 0.5 * seconds);
                    continue;
                }

                bool spottedAny = false;
                for (int t = 0; t < cohort; t++)
                {
                    if (t == g) continue;
                    var T = h.Residents[t];
                    if (T.Departed || T.IsUnconscious) continue;

                    // Unburied corpse spotting: any citizen or guard seeing an unburied body alerts to investigate
                    if (!T.Alive)
                    {
                        if (T.Buried) continue;
                        double cdx = T.X - G.X;
                        if (cdx > 16.0 || cdx < -16.0) continue;
                        double cdz = T.Z - G.Z;
                        if (cdz > 16.0 || cdz < -16.0) continue;
                        if (cdx * cdx + cdz * cdz > 16.0 * 16.0) continue;
                        double cAngle = Math.Atan2(cdz, cdx);
                        if (Math.Abs(NormalizeAngle(cAngle - G.FacingAngle)) > 0.70) continue;
                        if (!HasLineOfSight(village, G.X, G.Z, T.X, T.Z)) continue;

                        G.AlertState = GuardAlertState.Yellow;
                        G.AlertTimer = 25.0;
                        G.InvestigateX = T.X; G.InvestigateZ = T.Z;
                        spottedAny = true;
                        continue;
                    }

                    // Ordinary citizens only alert on active revolts or hostility
                    if (!isGuard && T.Action != SurvivalAction.Revolting) continue;

                    // Peaceful citizens going about daily business in daylight do not trigger guard suspicion
                    bool legitimateActivity = isDay && T.Posture == TacticalPosture.Stand && 
                        (T.Action == SurvivalAction.Working || T.Action == SurvivalAction.Trading || 
                         T.Action == SurvivalAction.ToMarket || T.Action == SurvivalAction.Gathering || 
                         T.Action == SurvivalAction.Drinking || T.Action == SurvivalAction.Eating || 
                         T.Action == SurvivalAction.Returning || T.Action == SurvivalAction.ToWater || 
                         T.Action == SurvivalAction.ToFood);

                    bool isHostile = (T.Action == SurvivalAction.Revolting);
                    if (social != null && village < social.Length && g < social[village].Agents.Length && t < social[village].Agents[g].Relations.Length)
                    {
                        var rel = social[village].Agents[g].Relations[t];
                        if (rel != null && (rel.Suspicion >= 80.0 || rel.Resentment >= 85.0)) isHostile = true;
                    }

                    if (legitimateActivity && !isHostile) continue;

                    double dx = T.X - G.X;
                    if (dx > 16.0 || dx < -16.0) continue;
                    double dz = T.Z - G.Z;
                    if (dz > 16.0 || dz < -16.0) continue;
                    double distSq = dx * dx + dz * dz;
                    if (distSq > 16.0 * 16.0) continue;
                    double dist = Math.Sqrt(distSq);

                    double angleToT = Math.Atan2(dz, dx);
                    double diff = Math.Abs(NormalizeAngle(angleToT - G.FacingAngle));
                    if (diff > 0.70) continue;

                    if (!HasLineOfSight(village, G.X, G.Z, T.X, T.Z)) continue;

                    if (dist <= 6.0)
                    {
                        G.SuspicionMeter = Math.Min(1.0, G.SuspicionMeter + 2.0 * seconds);
                        spottedAny = true;
                        G.InvestigateX = T.X; G.InvestigateZ = T.Z;
                        if (G.SuspicionMeter >= 1.0)
                        {
                            G.AlertState = GuardAlertState.Red;
                            G.AlertTimer = 30.0;
                        }
                    }
                    else
                    {
                        if (T.Posture == TacticalPosture.Stand)
                        {
                            G.SuspicionMeter = Math.Min(1.0, G.SuspicionMeter + 1.0 * seconds);
                            spottedAny = true;
                            G.InvestigateX = T.X; G.InvestigateZ = T.Z;
                            if (G.SuspicionMeter >= 1.0)
                            {
                                G.AlertState = GuardAlertState.Red;
                                G.AlertTimer = 30.0;
                            }
                            else if (G.AlertState == GuardAlertState.Green && G.SuspicionMeter >= 0.3)
                            {
                                G.AlertState = GuardAlertState.Yellow;
                                G.AlertTimer = 15.0;
                            }
                        }
                    }
                }

                if (!spottedAny)
                {
                    G.SuspicionMeter = Math.Max(0.0, G.SuspicionMeter - 0.5 * seconds);
                }
            }
        }
        public bool ExecuteSkill(int village, int actor, TacticalSkillId skill, double targetX, double targetZ, int targetActor)
        {
            if (village < 0 || village >= states.Length) return false;
            if (actor < 0 || actor >= states[village].Residents.Length) return false;
            var s = states[village].Residents[actor];
            if (!s.Alive || s.Departed || s.IsUnconscious) return false;
            s.EnsureSkills();

            int skillIdx = (int)skill;
            if (skillIdx <= 0 || skillIdx >= s.Skills.Length) return false;
            ref var sk = ref s.Skills[skillIdx];
            if (sk.Cooldown > 0 || s.Stamina < sk.StaminaCost) return false;

            var profile = villageProfiles[village][actor];
            var h = states[village];

            switch (skill)
            {
                case TacticalSkillId.Whistle:
                    EmitNoise(village, s.X, s.Z, sk.NoiseRadius, actor);
                    s.Stamina -= sk.StaminaCost;
                    sk.Cooldown = sk.MaxCooldown;
                    return true;

                case TacticalSkillId.Lockpick:
                    double whX = habitats[village].WarehouseX;
                    double whZ = habitats[village].WarehouseZ;
                    if (whX == 0 && whZ == 0)
                    {
                        whX = habitats[village].MarketX;
                        whZ = habitats[village].MarketZ;
                    }
                    double whDist = Distance(s.X, s.Z, whX, whZ);
                    if (whDist > sk.Range && (targetX == 0 && targetZ == 0 || Distance(s.X, s.Z, targetX, targetZ) > sk.Range)) return false;
                    h.WarehouseLocked = false;
                    EmitNoise(village, s.X, s.Z, sk.NoiseRadius, actor);
                    s.Stamina -= sk.StaminaCost;
                    sk.Cooldown = sk.MaxCooldown;
                    return true;

                case TacticalSkillId.SilentTakedown:
                    if (targetActor < 0 || targetActor >= h.Residents.Length || targetActor == actor) return false;
                    var targetS = h.Residents[targetActor];
                    if (!targetS.Alive || targetS.Departed || targetS.IsUnconscious) return false;
                    double distToTarget = Distance(s.X, s.Z, targetS.X, targetS.Z);
                    if (distToTarget > sk.Range) return false;
                    if (!HasLineOfSight(village, s.X, s.Z, targetS.X, targetS.Z)) return false;

                    if (targetS.AlertState == GuardAlertState.Red)
                    {
                        double angleToPlayer = Math.Atan2(s.Z - targetS.Z, s.X - targetS.X);
                        double diff = Math.Abs(NormalizeAngle(angleToPlayer - targetS.FacingAngle));
                        if (diff <= 0.70) return false;
                    }

                    targetS.IsUnconscious = true;
                    targetS.UnconsciousTimer = 30.0;
                    targetS.Action = SurvivalAction.Idle;
                    navigation[village]?.Cancel(targetActor);
                    EmitNoise(village, targetS.X, targetS.Z, sk.NoiseRadius, actor);
                    CheckCrimeWitnesses(village, actor, SocialReason.Distrust);
                    s.Stamina -= sk.StaminaCost;
                    sk.Cooldown = sk.MaxCooldown;
                    return true;

                case TacticalSkillId.FirstAid:
                    var healTarget = (targetActor >= 0 && targetActor < h.Residents.Length) ? h.Residents[targetActor] : s;
                    if (!healTarget.Alive || healTarget.Departed) return false;
                    if (healTarget != s && Distance(s.X, s.Z, healTarget.X, healTarget.Z) > sk.Range) return false;

                    var healProfile = (targetActor >= 0 && targetActor < h.Residents.Length) ? villageProfiles[village][targetActor] : profile;
                    healTarget.Health = Math.Min(healProfile.MaxHealth, healTarget.Health + healProfile.MaxHealth * 0.3);
                    s.Stamina -= sk.StaminaCost;
                    sk.Cooldown = sk.MaxCooldown;
                    return true;

                case TacticalSkillId.ThrowingKnife:
                    if (targetActor < 0 || targetActor >= h.Residents.Length || targetActor == actor) return false;
                    var knifeTarget = h.Residents[targetActor];
                    if (!knifeTarget.Alive || knifeTarget.Departed) return false;
                    double knifeDist = Distance(s.X, s.Z, knifeTarget.X, knifeTarget.Z);
                    if (knifeDist > sk.Range) return false;
                    if (!HasLineOfSight(village, s.X, s.Z, knifeTarget.X, knifeTarget.Z)) return false;

                    knifeTarget.Health = Math.Max(0, knifeTarget.Health - 50.0);
                    if (knifeTarget.Health <= 0)
                    {
                        TerminateSurvivor(village, targetActor, MortalityCause.Violence, world.Minutes);
                    }
                    EmitNoise(village, knifeTarget.X, knifeTarget.Z, sk.NoiseRadius, actor);
                    CheckCrimeWitnesses(village, actor, SocialReason.Distrust);
                    s.Stamina -= sk.StaminaCost;
                    sk.Cooldown = sk.MaxCooldown;
                    return true;

                case TacticalSkillId.SprintBurst:
                    s.Stamina -= sk.StaminaCost;
                    sk.Cooldown = sk.MaxCooldown;
                    EmitNoise(village, s.X, s.Z, sk.NoiseRadius, actor);
                    return true;

                default:
                    return false;
            }
        }
        public bool ExecuteSkill(string villageId, string profileId, TacticalSkillId skill, double targetX, double targetZ, string targetProfileId = null)
        {
            int v = FindVillage(villageId);
            if (v < 0) return false;
            int actor = ResidentIndex(villageId, profileId);
            if (actor < 0) return false;
            int targetActor = -1;
            if (!string.IsNullOrEmpty(targetProfileId))
            {
                targetActor = ResidentIndex(villageId, targetProfileId);
            }
            return ExecuteSkill(v, actor, skill, targetX, targetZ, targetActor);
        }

        public int ResidentIndex(int village, string profileId)
        {
            if (village < 0 || village >= states.Length || string.IsNullOrEmpty(profileId)) return -1;
            var res = states[village].Residents;
            for (int p = 0; p < res.Length; p++)
            {
                if (!res[p].Departed && (res[p].ProfileId == profileId || (villageProfiles[village] != null && villageProfiles[village][p] != null && villageProfiles[village][p].Id == profileId))) return p;
            }
            return -1;
        }

        public bool FindResidentAcrossVillages(string profileId, out int villageIndex, out int residentIndex)
        {
            villageIndex = -1;
            residentIndex = -1;
            if (string.IsNullOrEmpty(profileId)) return false;
            for (int v = 0; v < states.Length; v++)
            {
                int p = ResidentIndex(v, profileId);
                if (p >= 0 && states[v].Residents[p].Alive)
                {
                    villageIndex = v;
                    residentIndex = p;
                    return true;
                }
            }
            for (int v = 0; v < states.Length; v++)
            {
                int p = ResidentIndex(v, profileId);
                if (p >= 0)
                {
                    villageIndex = v;
                    residentIndex = p;
                    return true;
                }
            }
            return false;
        }

        public void InitializeDefaultQuests()
        {
            if (Quests == null || Quests.Length < 16) Quests = new CausalQuestNode[16];
            QuestCount = 0;

            double deadline = world.Minutes + 2880.0;
            string patientId = "v01_p03";
            string healerId = "v01_p02";
            string merchantId = "v01_p00";

            bool foundPatient = false, foundHealer = false;
            for (int p = 0; p < profiles.Length; p++)
            {
                if (profiles[p].Id == "v01_p03") foundPatient = true;
                if (profiles[p].Id == "v01_p02") foundHealer = true;
            }
            if (!foundPatient)
            {
                patientId = profiles.Length > 3 ? profiles[3].Id : (profiles.Length > 0 ? profiles[0].Id : "v01_p03");
            }
            if (!foundHealer)
            {
                healerId = profiles.Length > 2 ? profiles[2].Id : (profiles.Length > 0 ? profiles[0].Id : "v01_p02");
            }
            for (int p = 0; p < profiles.Length; p++)
            {
                if (profiles[p].Id == "v01_p04") { merchantId = "v01_p04"; break; }
            }
            if (merchantId != "v01_p04" && profiles.Length > 0 && profiles[0].Id != patientId && profiles[0].Id != healerId)
            {
                merchantId = profiles[0].Id;
            }

            // Node 1: Consult Healer
            Quests[QuestCount++] = new CausalQuestNode
            {
                NodeId = 1,
                QuestId = 1,
                QuestTitle = "Save Sick Mother",
                Description = "Consult Healer regarding your mother's sudden lethal illness.",
                TargetProfileId = healerId,
                PatientProfileId = patientId,
                ObjectiveType = QuestObjectiveType.Talk,
                DeadlineMinutes = deadline,
                State = QuestState.Active,
                TargetVillage = 0,
                ClueSummary = "Mother has mountain fever. Healer says rare Mountain Herb is the only cure.",
                ItemRequired = "",
                NextNodeOnSuccess = 2,
                NextNodeOnCorpse = 2
            };

            // Node 2: Obtain Mountain Herb
            Quests[QuestCount++] = new CausalQuestNode
            {
                NodeId = 2,
                QuestId = 1,
                QuestTitle = "Save Sick Mother",
                Description = "Obtain Mountain Herb from Merchant (V01) or forage in the mountains.",
                TargetProfileId = merchantId,
                PatientProfileId = patientId,
                ObjectiveType = QuestObjectiveType.Interrogate,
                DeadlineMinutes = deadline,
                State = QuestState.Inactive,
                TargetVillage = 0,
                ClueSummary = "Merchant hoards the herb in the communal warehouse, or search mountain slopes.",
                ItemRequired = "MountainHerb",
                NextNodeOnSuccess = 4,
                NextNodeOnCorpse = 3
            };

            // Node 3: Corpse Forensics - Search Silo with Ledger
            Quests[QuestCount++] = new CausalQuestNode
            {
                NodeId = 3,
                QuestId = 1,
                QuestTitle = "Save Sick Mother",
                Description = "Read recovered ledger to locate hidden herb in warehouse.",
                TargetProfileId = "",
                PatientProfileId = patientId,
                ObjectiveType = QuestObjectiveType.Breakout,
                DeadlineMinutes = deadline,
                State = QuestState.Inactive,
                TargetVillage = 0,
                ClueSummary = "Recovered ledger reveals Mountain Herb hidden behind false wall in Silo.",
                ItemRequired = "MountainHerb",
                NextNodeOnSuccess = 4,
                NextNodeOnCorpse = 4
            };

            // Node 4: Deliver Herb to Mother
            Quests[QuestCount++] = new CausalQuestNode
            {
                NodeId = 4,
                QuestId = 1,
                QuestTitle = "Save Sick Mother",
                Description = "Administer Mountain Herb to Mother before biological deadline expires.",
                TargetProfileId = patientId,
                PatientProfileId = patientId,
                ObjectiveType = QuestObjectiveType.Deliver,
                DeadlineMinutes = deadline,
                State = QuestState.Inactive,
                TargetVillage = 0,
                ClueSummary = "Hurry! The fever is consuming her vital organs.",
                ItemRequired = "MountainHerb",
                NextNodeOnSuccess = 0,
                NextNodeOnCorpse = 0
            };
        }

        public int AddQuest(CausalQuestNode node)
        {
            if (Quests == null || Quests.Length < 16) Quests = new CausalQuestNode[16];
            if (QuestCount < Quests.Length)
            {
                Quests[QuestCount] = node;
                return QuestCount++;
            }
            return -1;
        }

        public void ClearQuests()
        {
            QuestCount = 0;
            if (Quests != null) Array.Clear(Quests, 0, Quests.Length);
        }

        public bool TryGetActiveQuest(out CausalQuestNode quest)
        {
            for (int i = 0; i < QuestCount; i++)
            {
                if (Quests[i].State == QuestState.Active || Quests[i].State == QuestState.Mutated)
                {
                    quest = Quests[i];
                    return true;
                }
            }
            quest = default;
            return false;
        }

        public bool TryGetQuestNode(int nodeId, out CausalQuestNode node)
        {
            for (int i = 0; i < QuestCount; i++)
            {
                if (Quests[i].NodeId == nodeId)
                {
                    node = Quests[i];
                    return true;
                }
            }
            node = default;
            return false;
        }

        public bool SetQuestNodeState(int nodeId, QuestState newState)
        {
            for (int i = 0; i < QuestCount; i++)
            {
                if (Quests[i].NodeId == nodeId)
                {
                    Quests[i].State = newState;
                    return true;
                }
            }
            return false;
        }

        public void ActivateQuestNode(int nodeId)
        {
            for (int i = 0; i < QuestCount; i++)
            {
                if (Quests[i].NodeId == nodeId)
                {
                    Quests[i].State = QuestState.Active;
                }
            }
        }

        public void TickCausalQuests(int village, double currentMinute, double dtMinutes)
        {
            if (QuestCount <= 0 || Quests == null) return;

            for (int q = 0; q < QuestCount; q++)
            {
                if (Quests[q].State == QuestState.Active || Quests[q].State == QuestState.Mutated)
                {
                    // Check biological deadline
                    if (Quests[q].DeadlineMinutes > 0 && currentMinute >= Quests[q].DeadlineMinutes)
                    {
                        if (!string.IsNullOrEmpty(Quests[q].PatientProfileId))
                        {
                            if (FindResidentAcrossVillages(Quests[q].PatientProfileId, out int patV, out int patP))
                            {
                                var pat = states[patV].Residents[patP];
                                if (pat.Alive)
                                {
                                    TerminateSurvivor(patV, patP, MortalityCause.Exhaustion, currentMinute);

                                    if (DiscoveryEnabled && social != null && patV < social.Length && social[patV] != null)
                                    {
                                        Log(patV, patP, -1, SocialEventKind.Buried, SocialReason.Grief, currentMinute, evidence: EvidenceKind.Witnessed, confidence: 100);
                                        var agent = social[patV].Agents[patP];
                                        if (agent.Relations != null)
                                        {
                                            for (int r = 0; r < agent.Relations.Length; r++)
                                            {
                                                if (agent.Relations[r] != null)
                                                {
                                                    agent.Relations[r].AdjustResentment(30.0);
                                                    agent.Relations[r].AdjustTrust(-40.0);
                                                    states[patV].Residents[r].Morale = Math.Max(0, states[patV].Residents[r].Morale - 25.0);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        Quests[q].State = QuestState.FailedBiological;
                        Quests[q].ClueSummary = "Biological deadline expired. Patient succumbed to illness.";
                        continue;
                    }

                    // Check if patient deceased of other causes
                    if (!string.IsNullOrEmpty(Quests[q].PatientProfileId))
                    {
                        if (FindResidentAcrossVillages(Quests[q].PatientProfileId, out int patV, out int patP))
                        {
                            var pat = states[patV].Residents[patP];
                            if (!pat.Alive)
                            {
                                Quests[q].State = QuestState.FailedBiological;
                                Quests[q].ClueSummary = "Patient deceased. Quest failed biologically.";
                                continue;
                            }
                        }
                    }

                    // Check if living target profile died while objective was active
                    if (Quests[q].State == QuestState.Active &&
                        Quests[q].ObjectiveType != QuestObjectiveType.InvestigateCorpse &&
                        !string.IsNullOrEmpty(Quests[q].TargetProfileId) &&
                        Quests[q].TargetProfileId != Quests[q].PatientProfileId)
                    {
                        if (FindResidentAcrossVillages(Quests[q].TargetProfileId, out int tarV, out int tarP))
                        {
                            var tar = states[tarV].Residents[tarP];
                            if (!tar.Alive)
                            {
                                // Target died! Mutate quest to Corpse Forensics to prevent softlock
                                Quests[q].State = QuestState.Mutated;
                                Quests[q].ObjectiveType = QuestObjectiveType.InvestigateCorpse;
                                Quests[q].ClueSummary = "Target was slain or perished. Search corpse for clues.";
                            }
                        }
                    }
                }
            }
        }

        public bool InvestigateCorpse(int village, int actor, string corpseProfileId, out string clue)
        {
            clue = null;
            if (village < 0 || village >= states.Length) return false;
            var h = states[village];
            if (actor < 0 || actor >= h.Residents.Length) return false;
            var s = h.Residents[actor];
            if (!s.Alive || s.Departed) return false;

            int corpseIdx = ResidentIndex(village, corpseProfileId);
            if (corpseIdx < 0) return false;
            var corpse = h.Residents[corpseIdx];
            if (corpse.Alive && corpse.Action != SurvivalAction.Dead) return false;

            double dist = Distance(s.X, s.Z, corpse.X, corpse.Z);
            if (dist > 2.5) return false;

            bool matchedQuest = false;
            for (int q = 0; q < QuestCount; q++)
            {
                if ((Quests[q].State == QuestState.Active || Quests[q].State == QuestState.Mutated) &&
                    Quests[q].TargetProfileId == corpseProfileId)
                {
                    matchedQuest = true;
                    string item = !string.IsNullOrEmpty(Quests[q].ItemRequired) ? Quests[q].ItemRequired : "Ledger";
                    s.AddQuestItem(item);

                    clue = Quests[q].ClueSummary ?? "Recovered personal ledger detailing hidden supplies.";
                    Quests[q].State = QuestState.Succeeded;

                    int nextNode = Quests[q].NextNodeOnCorpse > 0 ? Quests[q].NextNodeOnCorpse : Quests[q].NextNodeOnSuccess;
                    if (nextNode > 0)
                    {
                        ActivateQuestNode(nextNode);
                    }

                    if (DiscoveryEnabled && social != null && village < social.Length && social[village] != null)
                    {
                        Log(village, actor, corpseIdx, SocialEventKind.Looted, SocialReason.Forensics, world.Minutes, evidence: EvidenceKind.Witnessed, confidence: 100);
                    }
                    break;
                }
            }

            if (!matchedQuest)
            {
                clue = "Searched remains. Found basic personal belongings.";
                if (corpse.Coins > 0)
                {
                    s.Coins += corpse.Coins;
                    corpse.Coins = 0;
                }
                if (DiscoveryEnabled && social != null && village < social.Length && social[village] != null)
                {
                    Log(village, actor, corpseIdx, SocialEventKind.Looted, SocialReason.Forensics, world.Minutes, evidence: EvidenceKind.Witnessed, confidence: 100);
                }
            }
            CheckCrimeWitnesses(village, actor, SocialReason.Forensics);
            return true;
        }

        public bool InvestigateCorpse(string villageId, string profileId, string corpseProfileId, out string clue)
        {
            clue = null;
            int v = FindVillage(villageId);
            if (v < 0) return false;
            int actor = ResidentIndex(villageId, profileId);
            if (actor < 0) return false;
            return InvestigateCorpse(v, actor, corpseProfileId, out clue);
        }

        public bool AdvanceQuestDialogue(int village, int actor, string targetProfileId, out string response)
        {
            response = null;
            if (village < 0 || village >= states.Length) return false;
            var h = states[village];
            if (actor < 0 || actor >= h.Residents.Length) return false;
            var s = h.Residents[actor];
            if (!s.Alive || s.Departed) return false;

            int targetIdx = ResidentIndex(village, targetProfileId);
            if (targetIdx < 0) return false;
            var target = h.Residents[targetIdx];
            if (!target.Alive || target.Departed) return false;

            double dist = Distance(s.X, s.Z, target.X, target.Z);
            if (dist > 2.5) return false;

            for (int q = 0; q < QuestCount; q++)
            {
                if (Quests[q].State == QuestState.Active && Quests[q].TargetProfileId == targetProfileId)
                {
                    if (Quests[q].ObjectiveType != QuestObjectiveType.Talk && Quests[q].ObjectiveType != QuestObjectiveType.Interrogate)
                        continue;

                    response = Quests[q].ClueSummary ?? "Quest information received.";
                    Quests[q].State = QuestState.Succeeded;

                    int next = Quests[q].NextNodeOnSuccess;
                    if (next > 0)
                    {
                        ActivateQuestNode(next);
                    }

                    if (DiscoveryEnabled && social != null && village < social.Length && social[village] != null)
                    {
                        Log(village, actor, targetIdx, SocialEventKind.Agreed, SocialReason.Quest, world.Minutes, evidence: EvidenceKind.Witnessed, confidence: 100);
                    }
                    return true;
                }
            }

            response = "Resident has no special information.";
            return false;
        }

        public bool AdvanceQuestDialogue(string villageId, string profileId, string targetProfileId, out string response)
        {
            response = null;
            int v = FindVillage(villageId);
            if (v < 0) return false;
            int actor = ResidentIndex(villageId, profileId);
            if (actor < 0) return false;
            return AdvanceQuestDialogue(v, actor, targetProfileId, out response);
        }

        public bool AdvanceQuestForage(int village, int actor, double herbX, double herbZ, out string result)
        {
            result = null;
            if (village < 0 || village >= states.Length) return false;
            var h = states[village];
            if (actor < 0 || actor >= h.Residents.Length) return false;
            var s = h.Residents[actor];
            if (!s.Alive || s.Departed) return false;

            double dist = Distance(s.X, s.Z, herbX, herbZ);
            if (dist > 2.5) return false;

            s.AddQuestItem("MountainHerb");
            result = "Harvested rare Mountain Herb from the wild.";

            for (int q = 0; q < QuestCount; q++)
            {
                if (Quests[q].State == QuestState.Active && Quests[q].ItemRequired == "MountainHerb")
                {
                    Quests[q].State = QuestState.Succeeded;
                    int next = Quests[q].NextNodeOnSuccess;
                    if (next > 0)
                    {
                        ActivateQuestNode(next);
                    }
                    break;
                }
            }
            return true;
        }

        public bool AdvanceQuestForage(string villageId, string profileId, double herbX, double herbZ, out string result)
        {
            result = null;
            int v = FindVillage(villageId);
            if (v < 0) return false;
            int actor = ResidentIndex(villageId, profileId);
            if (actor < 0) return false;
            return AdvanceQuestForage(v, actor, herbX, herbZ, out result);
        }

        public bool AdvanceQuestWarehouseLoot(int village, int actor, string item, out string result)
        {
            result = null;
            if (village < 0 || village >= states.Length) return false;
            var h = states[village];
            if (actor < 0 || actor >= h.Residents.Length) return false;
            var s = h.Residents[actor];
            if (!s.Alive || s.Departed) return false;

            double whX = habitats[village].WarehouseX;
            double whZ = habitats[village].WarehouseZ;
            if (whX == 0 && whZ == 0)
            {
                whX = habitats[village].MarketX;
                whZ = habitats[village].MarketZ;
            }
            if (Distance(s.X, s.Z, whX, whZ) > 3.0)
            {
                result = "Too far from village warehouse.";
                return false;
            }

            if (h.WarehouseLocked)
            {
                result = "Communal warehouse is locked. Lockpick required.";
                return false;
            }

            string actualItem = string.IsNullOrEmpty(item) ? "MountainHerb" : item;
            s.AddQuestItem(actualItem);
            CheckCrimeWitnesses(village, actor, SocialReason.Distrust);
            result = "Retrieved " + actualItem + " from warehouse storage.";

            for (int q = 0; q < QuestCount; q++)
            {
                if (Quests[q].State == QuestState.Active && Quests[q].ItemRequired == actualItem)
                {
                    Quests[q].State = QuestState.Succeeded;
                    int next = Quests[q].NextNodeOnSuccess;
                    if (next > 0)
                    {
                        ActivateQuestNode(next);
                    }
                    break;
                }
            }
            return true;
        }

        public bool AdvanceQuestWarehouseLoot(string villageId, string profileId, string item, out string result)
        {
            result = null;
            int v = FindVillage(villageId);
            if (v < 0) return false;
            int actor = ResidentIndex(villageId, profileId);
            if (actor < 0) return false;
            return AdvanceQuestWarehouseLoot(v, actor, item, out result);
        }

        public bool AdvanceQuestDeliver(int village, int actor, string patientProfileId, out string outcome)
        {
            outcome = null;
            if (village < 0 || village >= states.Length) return false;
            var h = states[village];
            if (actor < 0 || actor >= h.Residents.Length) return false;
            var s = h.Residents[actor];
            if (!s.Alive || s.Departed) return false;

            int patientIdx = ResidentIndex(village, patientProfileId);
            if (patientIdx < 0) return false;
            var patient = h.Residents[patientIdx];
            if (!patient.Alive || patient.Departed)
            {
                outcome = "Patient has already perished.";
                return false;
            }

            double dist = Distance(s.X, s.Z, patient.X, patient.Z);
            if (dist > 2.5) return false;

            int matchingQuest = -1;
            for (int q = 0; q < QuestCount; q++)
            {
                if (Quests[q].State == QuestState.Active && Quests[q].ObjectiveType == QuestObjectiveType.Deliver && Quests[q].PatientProfileId == patientProfileId)
                {
                    matchingQuest = q;
                    break;
                }
            }

            if (matchingQuest < 0)
            {
                outcome = "No active delivery quest for this patient.";
                return false;
            }

            string reqItem = string.IsNullOrEmpty(Quests[matchingQuest].ItemRequired) ? "MountainHerb" : Quests[matchingQuest].ItemRequired;
            if (!s.HasQuestItem(reqItem))
            {
                outcome = "You do not have the required " + reqItem + ".";
                return false;
            }

            s.RemoveQuestItem(reqItem);

            patient.Health = Math.Min(100.0, Math.Max(patient.Health, 85.0));
            patient.Morale = Math.Min(100.0, patient.Morale + 40.0);
            s.Morale = Math.Min(100.0, s.Morale + 30.0);

            Quests[matchingQuest].State = QuestState.Succeeded;
            Quests[matchingQuest].ClueSummary = "Medicine administered successfully. Patient fully recovered!";
            int next = Quests[matchingQuest].NextNodeOnSuccess;
            if (next > 0)
            {
                ActivateQuestNode(next);
            }

            if (DiscoveryEnabled && social != null && village < social.Length && social[village] != null)
            {
                Log(village, actor, patientIdx, SocialEventKind.SharedSupplies, SocialReason.Compassion, world.Minutes, evidence: EvidenceKind.Witnessed, confidence: 100);

                var patientAgent = social[village].Agents[patientIdx];
                if (patientAgent.Relations != null && actor >= 0 && actor < patientAgent.Relations.Length && patientAgent.Relations[actor] != null)
                {
                    patientAgent.Relations[actor].AdjustTrust(40.0);
                    patientAgent.Relations[actor].AdjustAffinity(35.0);
                }
            }

            outcome = "Medicine administered. Fever subsided and patient stabilized.";
            return true;
        }

        public bool AdvanceQuestDeliver(string villageId, string profileId, string patientProfileId, out string outcome)
        {
            outcome = null;
            int v = FindVillage(villageId);
            if (v < 0) return false;
            int actor = ResidentIndex(villageId, profileId);
            if (actor < 0) return false;
            return AdvanceQuestDeliver(v, actor, patientProfileId, out outcome);
        }

        public void InitializeDefaultSquad(string protagonistProfileId = "v01_p01")
        {
            if (Squad == null) Squad = new PlayerSquadState();
            Squad.MemberCount = 0;
            Squad.ActiveControlledSlot = 0;

            if (FindResidentAcrossVillages(protagonistProfileId, out int v, out int p))
            {
                Squad.Members[0] = new SquadMember
                {
                    SlotIndex = 0,
                    ProfileId = protagonistProfileId,
                    VillageIndex = v,
                    ResidentIndex = p,
                    Active = true,
                    IsControlled = true
                };
                Squad.MemberCount = 1;
                states[v].Residents[p].IsPossessed = true;
                states[v].Residents[p].Action = SurvivalAction.SquadControlled;
                states[v].Residents[p].EnsureSkills();
            }
        }

        public bool RecruitCompanion(int village, int actor, string targetProfileId, out string failureReason)
        {
            failureReason = null;
            if (Squad == null) Squad = new PlayerSquadState();
            if (Squad.MemberCount >= PlayerSquadState.MaxSquadSize)
            {
                failureReason = "Squad is full (maximum 4 members).";
                return false;
            }

            if (!FindResidentAcrossVillages(targetProfileId, out int tarV, out int tarP))
            {
                failureReason = "Target resident not found.";
                return false;
            }

            var tar = states[tarV].Residents[tarP];
            if (!tar.Alive || tar.Departed)
            {
                failureReason = "Target is deceased or departed.";
                return false;
            }

            for (int i = 0; i < PlayerSquadState.MaxSquadSize; i++)
            {
                if (Squad.Members[i].Active && Squad.Members[i].ProfileId == targetProfileId)
                {
                    failureReason = "Target is already in your tactical squad.";
                    return false;
                }
            }

            if (DiscoveryEnabled && social != null && village < social.Length && social[village] != null)
            {
                var ag = social[village].Agents[actor];
                if (ag.Relations != null && tarP >= 0 && tarP < ag.Relations.Length)
                {
                    var rel = ag.Relations[tarP];
                    if (rel != null && rel.Affinity < 40.0 && rel.Trust < 40.0)
                    {
                        failureReason = "Affinity too low (requires >= +40).";
                        return false;
                    }
                }
            }

            int freeSlot = -1;
            for (int i = 1; i < PlayerSquadState.MaxSquadSize; i++)
            {
                if (!Squad.Members[i].Active)
                {
                    freeSlot = i;
                    break;
                }
            }

            if (freeSlot < 0)
            {
                failureReason = "No available companion slot.";
                return false;
            }

            Squad.Members[freeSlot] = new SquadMember
            {
                SlotIndex = freeSlot,
                ProfileId = targetProfileId,
                VillageIndex = tarV,
                ResidentIndex = tarP,
                Active = true,
                IsControlled = false
            };
            Squad.MemberCount++;

            tar.Action = SurvivalAction.SquadControlled;
            tar.EnsureSkills();

            if (DiscoveryEnabled && social != null && village < social.Length && social[village] != null)
            {
                Log(village, actor, tarP, SocialEventKind.WorkedTogether, SocialReason.Friendship, world.Minutes, evidence: EvidenceKind.Witnessed, confidence: 100);
            }

            return true;
        }

        public bool RecruitCompanion(string villageId, string actorProfileId, string targetProfileId, out string failureReason)
        {
            failureReason = null;
            int v = FindVillage(villageId);
            if (v < 0) return false;
            int actor = ResidentIndex(villageId, actorProfileId);
            if (actor < 0) return false;
            return RecruitCompanion(v, actor, targetProfileId, out failureReason);
        }

        public bool DismissCompanion(int slotIndex, out string reason)
        {
            reason = null;
            if (Squad == null || slotIndex <= 0 || slotIndex >= PlayerSquadState.MaxSquadSize)
            {
                reason = "Cannot dismiss protagonist (Slot 0) or invalid slot.";
                return false;
            }

            if (!Squad.Members[slotIndex].Active)
            {
                reason = "Slot is empty.";
                return false;
            }

            int v = Squad.Members[slotIndex].VillageIndex;
            int p = Squad.Members[slotIndex].ResidentIndex;
            if (v >= 0 && v < states.Length && p >= 0 && p < states[v].Residents.Length)
            {
                var s = states[v].Residents[p];
                s.Action = SurvivalAction.Idle;
                s.IsPossessed = false;
            }

            Squad.Members[slotIndex] = new SquadMember { SlotIndex = slotIndex };
            Squad.MemberCount = Math.Max(1, Squad.MemberCount - 1);

            if (Squad.ActiveControlledSlot == slotIndex)
            {
                SwitchControlledSquadMember(0);
            }

            return true;
        }

        public bool SwitchControlledSquadMember(int slotIndex)
        {
            if (Squad == null || slotIndex < 0 || slotIndex >= PlayerSquadState.MaxSquadSize) return false;
            if (!Squad.Members[slotIndex].Active) return false;

            int oldSlot = Squad.ActiveControlledSlot;
            if (oldSlot >= 0 && oldSlot < PlayerSquadState.MaxSquadSize && Squad.Members[oldSlot].Active)
            {
                int ov = Squad.Members[oldSlot].VillageIndex;
                int op = Squad.Members[oldSlot].ResidentIndex;
                if (ov >= 0 && ov < states.Length && op >= 0 && op < states[ov].Residents.Length)
                {
                    states[ov].Residents[op].IsPossessed = false;
                }
                Squad.Members[oldSlot].IsControlled = false;
            }

            int nv = Squad.Members[slotIndex].VillageIndex;
            int np = Squad.Members[slotIndex].ResidentIndex;
            if (nv >= 0 && nv < states.Length && np >= 0 && np < states[nv].Residents.Length)
            {
                states[nv].Residents[np].IsPossessed = true;
            }
            Squad.Members[slotIndex].IsControlled = true;
            Squad.ActiveControlledSlot = slotIndex;
            return true;
        }

        public void ToggleShadowPlanning(bool enable)
        {
            if (Squad == null) return;
            Squad.ShadowPlanningActive = enable;
            if (!enable && !Squad.ShadowExecutionActive)
            {
                CancelShadowActions();
            }
        }

        public bool QueueShadowAction(int slotIndex, ShadowActionType actionType, double targetX, double targetZ, TacticalSkillId skillId = TacticalSkillId.None, string targetProfileId = null)
        {
            if (Squad == null || slotIndex < 0 || slotIndex >= PlayerSquadState.MaxSquadSize) return false;
            if (!Squad.Members[slotIndex].Active) return false;

            int targetActor = -1;
            if (!string.IsNullOrEmpty(targetProfileId))
            {
                int v = Squad.Members[slotIndex].VillageIndex;
                targetActor = ResidentIndex(v, targetProfileId);
            }

            Squad.Members[slotIndex].ShadowAction = new ShadowActionRecord
            {
                ActionType = actionType,
                TargetX = targetX,
                TargetZ = targetZ,
                SkillId = skillId,
                TargetProfileId = targetProfileId,
                TargetActorIndex = targetActor,
                Queued = true,
                Executed = false
            };
            return true;
        }

        public void ClearShadowAction(int slotIndex)
        {
            if (Squad == null || slotIndex < 0 || slotIndex >= PlayerSquadState.MaxSquadSize) return;
            Squad.Members[slotIndex].ShadowAction = new ShadowActionRecord();
        }

        public void CancelShadowActions()
        {
            if (Squad == null) return;
            Squad.ShadowPlanningActive = false;
            Squad.ShadowExecutionActive = false;
            for (int i = 0; i < PlayerSquadState.MaxSquadSize; i++)
            {
                Squad.Members[i].ShadowAction = new ShadowActionRecord();
            }
        }

        public bool ExecuteSynchronizedShadowActions()
        {
            if (Squad == null) return false;
            Squad.ShadowExecutionActive = true;
            Squad.ShadowPlanningActive = false;

            bool anyMoveInProgress = false;

            for (int i = 0; i < PlayerSquadState.MaxSquadSize; i++)
            {
                if (!Squad.Members[i].Active || !Squad.Members[i].ShadowAction.Queued) continue;

                var act = Squad.Members[i].ShadowAction;
                int v = Squad.Members[i].VillageIndex;
                int p = Squad.Members[i].ResidentIndex;
                if (v < 0 || v >= states.Length || p < 0 || p >= states[v].Residents.Length) continue;

                var memberState = states[v].Residents[p];
                if (!memberState.Alive || memberState.IsUnconscious)
                {
                    CancelShadowActions();
                    return false;
                }

                if (!string.IsNullOrEmpty(act.TargetProfileId))
                {
                    int targetIdx = ResidentIndex(v, act.TargetProfileId);
                    if (targetIdx >= 0)
                    {
                        var targetState = states[v].Residents[targetIdx];
                        if (!targetState.Alive)
                        {
                            Squad.Members[i].ShadowAction.Executed = true;
                            continue;
                        }
                    }
                }

                switch (act.ActionType)
                {
                    case ShadowActionType.Move:
                        memberState.DestinationX = act.TargetX;
                        memberState.DestinationZ = act.TargetZ;
                        if (Distance(memberState.X, memberState.Z, act.TargetX, act.TargetZ) <= 0.5)
                        {
                            Squad.Members[i].ShadowAction.Executed = true;
                            memberState.DestinationX = 0;
                            memberState.DestinationZ = 0;
                        }
                        else
                        {
                            Squad.Members[i].ShadowAction.Executed = false;
                            anyMoveInProgress = true;
                        }
                        break;

                    case ShadowActionType.Skill:
                        ExecuteSkill(v, p, act.SkillId, act.TargetX, act.TargetZ, act.TargetActorIndex);
                        Squad.Members[i].ShadowAction.Executed = true;
                        break;

                    case ShadowActionType.Takedown:
                        ExecuteSkill(v, p, TacticalSkillId.SilentTakedown, act.TargetX, act.TargetZ, act.TargetActorIndex);
                        Squad.Members[i].ShadowAction.Executed = true;
                        break;

                    case ShadowActionType.Lure:
                        ExecuteSkill(v, p, TacticalSkillId.Whistle, act.TargetX, act.TargetZ, -1);
                        Squad.Members[i].ShadowAction.Executed = true;
                        break;
                }
            }

            if (!anyMoveInProgress)
            {
                Squad.ShadowExecutionActive = false;
            }
            return true;
        }

        public bool InitiateTransit(string originVillageId, string profileId, string destVillageId, TravelerKind kind, TradeCargo cargo = default)
        {
            int origV = FindVillage(originVillageId);
            int destV = FindVillage(destVillageId);
            if (origV < 0 || destV < 0) return false;
            int actor = ResidentIndex(originVillageId, profileId);
            if (actor < 0) return false;
            return InitiateTransit(origV, actor, destV, kind, cargo);
        }

        public bool InitiateTransit(int originVillage, int residentIndex, int destVillage, TravelerKind kind, TradeCargo cargo = default)
        {
            if (originVillage < 0 || originVillage >= states.Length) return false;
            if (destVillage < 0 || destVillage >= states.Length) return false;
            if (residentIndex < 0 || residentIndex >= states[originVillage].Residents.Length) return false;

            var s = states[originVillage].Residents[residentIndex];
            if (!s.Alive || s.Departed) return false;

            if (WorldTransit == null) WorldTransit = new WorldTransitState();

            int slot = -1;
            for (int i = 0; i < WorldTransitState.MaxConcurrentTravelers; i++)
            {
                if (!WorldTransit.Travelers[i].Active)
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0) return false;

            var geoOrigin = world.Villages[villageIndices[originVillage]].Definition.Geography;
            var geoDest = world.Villages[villageIndices[destVillage]].Definition.Geography;
            double dx = (geoDest.MapXKm - geoOrigin.MapXKm);
            double dz = (geoDest.MapYKm - geoOrigin.MapYKm);
            double distKm = Math.Sqrt(dx * dx + dz * dz);
            if (distKm < 0.1) distKm = 12.0;

            double speedKmPerMin = 0.057; // 3.42 km/h
            double durationMins = distKm / speedKmPerMin;

            // 1-Tick Despawn: Free origin cell immediately
            s.Departed = true;
            s.Action = SurvivalAction.Idle;
            s.X = -99999.0;
            s.Z = -99999.0;
            navigation[originVillage].Cancel(residentIndex);
            s.NavigationStatus = NavigationStatus.Idle;

            if (DiscoveryEnabled && social != null && originVillage < social.Length && social[originVillage] != null)
            {
                social[originVillage].Agents[residentIndex].Migrating = false;
            }

            WorldTransit.Travelers[slot] = new TravelerRecord
            {
                Active = true,
                ProfileId = s.ProfileId,
                Kind = kind,
                Status = TravelerStatus.ActiveInTransit,
                OriginVillage = originVillage,
                DestinationVillage = destVillage,
                DepartureMinute = world.Minutes,
                ArrivalMinute = world.Minutes + durationMins,
                RoadDistanceKm = distKm,
                CurrentProgress = 0.0,
                StateSnapshot = s.Copy(),
                Cargo = cargo
            };
            WorldTransit.ActiveCount++;
            return true;
        }

        public void TickWorldTransit(double currentMinute, double dtMinutes)
        {
            if (WorldTransit == null || WorldTransit.ActiveCount == 0) return;

            for (int i = 0; i < WorldTransitState.MaxConcurrentTravelers; i++)
            {
                if (!WorldTransit.Travelers[i].Active) continue;

                ref var t = ref WorldTransit.Travelers[i];
                if (t.Status != TravelerStatus.ActiveInTransit) continue;

                double totalDuration = t.ArrivalMinute - t.DepartureMinute;
                if (totalDuration > 0)
                {
                    t.CurrentProgress = Math.Clamp((currentMinute - t.DepartureMinute) / totalDuration, 0.0, 1.0);
                }
                else
                {
                    t.CurrentProgress = 1.0;
                }

                if (t.StateSnapshot != null)
                {
                    var s = t.StateSnapshot;
                    s.Hunger = Math.Min(100.0, s.Hunger + 0.035 * dtMinutes);
                    s.Thirst = Math.Min(100.0, s.Thirst + 0.065 * dtMinutes);

                    if (s.Hunger >= 40.0 && s.Food >= 0.5)
                    {
                        s.Food -= 0.5;
                        s.Hunger = Math.Max(0.0, s.Hunger - 25.0);
                    }
                    if (s.Thirst >= 40.0 && s.Water >= 0.5)
                    {
                        s.Water -= 0.5;
                        s.Thirst = Math.Max(0.0, s.Thirst - 35.0);
                    }

                    if (s.Hunger >= 80.0 || s.Thirst >= 80.0)
                    {
                        s.Health = Math.Max(0.0, s.Health - 0.05 * dtMinutes);
                    }

                    if (s.Health <= 0.0)
                    {
                        s.Health = 0.0;
                        s.DeathMinute = currentMinute;
                        s.DeathCause = (s.Thirst >= 80.0) ? MortalityCause.Dehydration : MortalityCause.Starvation;
                        t.Status = TravelerStatus.PerishedInTransit;
                        t.Active = false;
                        WorldTransit.ActiveCount--;
                        continue;
                    }
                }

                if (currentMinute >= t.ArrivalMinute)
                {
                    CompleteTransitArrival(i);
                }
            }
        }

        public bool CompleteTransitArrival(int slot)
        {
            if (WorldTransit == null || slot < 0 || slot >= WorldTransitState.MaxConcurrentTravelers) return false;
            if (!WorldTransit.Travelers[slot].Active) return false;

            var t = WorldTransit.Travelers[slot];
            int targetV = t.DestinationVillage;
            if (targetV < 0 || targetV >= states.Length) return false;

            var profile = FindProfile(t.ProfileId);
            if (profile == null) return false;

            int targetP = -1;
            var res = states[targetV].Residents;
            for (int p = 0; p < res.Length; p++)
            {
                if (res[p].Departed || !res[p].Alive)
                {
                    targetP = p;
                    break;
                }
            }

            if (targetP < 0)
            {
                targetP = ExpandVillageSlot(targetV, profile);
            }

            var destState = states[targetV].Residents[targetP];
            var srcState = t.StateSnapshot;

            double spawnX = states[targetV].EntranceX;
            double spawnZ = states[targetV].EntranceZ;
            if (spawnX == 0 && spawnZ == 0)
            {
                spawnX = habitats[targetV].MarketX + 4.0;
                spawnZ = habitats[targetV].MarketZ + 4.0;
            }

            destState.VillageId = states[targetV].VillageId;
            destState.ProfileId = t.ProfileId;
            destState.X = spawnX;
            destState.Z = spawnZ;
            destState.Health = srcState.Health;
            destState.Food = srcState.Food;
            destState.Water = srcState.Water;
            destState.Coins = srcState.Coins;
            destState.Hunger = srcState.Hunger;
            destState.Thirst = srcState.Thirst;
            destState.Fatigue = srcState.Fatigue;
            destState.Morale = Math.Min(100.0, srcState.Morale + 15.0);
            destState.DeathMinute = -1;
            destState.DeathCause = MortalityCause.None;
            destState.Departed = false;
            destState.Action = SurvivalAction.Idle;
            destState.LastMinute = world.Minutes;
            destState.Skills = srcState.Skills;
            destState.QuestItem = srcState.QuestItem;
            destState.QuestInventory = srcState.QuestInventory;
            destState.QuestInventoryCount = srcState.QuestInventoryCount;
            destState.IsVisitor = (t.Kind == TravelerKind.Trader);
            destState.VisitorHomeVillage = (t.Kind == TravelerKind.Trader) ? t.OriginVillage : -1;
            destState.EnsureSkills();

            villageProfiles[targetV][targetP] = profile;

            // Handle Trader Commodity Sale
            if (t.Kind == TravelerKind.Trader && (t.Cargo.FoodUnits > 0 || t.Cargo.WaterUnits > 0))
            {
                double foodSold = Math.Min(t.Cargo.FoodUnits, habitats[targetV].FoodCapacity - states[targetV].Food);
                if (foodSold > 0)
                {
                    states[targetV].Food += foodSold;
                    destState.Coins += foodSold * 2.0;
                }
                double waterSold = Math.Min(t.Cargo.WaterUnits, habitats[targetV].WaterCapacity - states[targetV].Water);
                if (waterSold > 0)
                {
                    states[targetV].Water += waterSold;
                    destState.Coins += waterSold * 2.0;
                }
            }

            WorldTransit.Travelers[slot].Active = false;
            WorldTransit.Travelers[slot].Status = TravelerStatus.Arrived;
            WorldTransit.ActiveCount--;
            return true;
        }

        public int ExpandVillageSlot(int v, SurvivorTraits profile)
        {
            int oldLen = states[v].Residents.Length;
            int newLen = oldLen + 1;

            Array.Resize(ref states[v].Residents, newLen);
            states[v].Residents[oldLen] = new SurvivorState
            {
                VillageId = states[v].VillageId,
                ProfileId = profile.Id,
                Health = profile.MaxHealth,
                Food = profile.InitialFood,
                Water = profile.InitialWater,
                Departed = false,
                LastMinute = world.Minutes
            };

            Array.Resize(ref villageProfiles[v], newLen);
            villageProfiles[v][oldLen] = profile;

            double defX = states[v].EntranceX != 0 ? states[v].EntranceX : habitats[v].MarketX;
            double defZ = states[v].EntranceZ != 0 ? states[v].EntranceZ : habitats[v].MarketZ;

            Array.Resize(ref habitats[v].Placements, newLen);
            habitats[v].Placements[oldLen] = new SurvivorPlacement
            {
                ProfileId = profile.Id,
                HomeX = defX, HomeZ = defZ,
                WaterX = habitats[v].MarketX, WaterZ = habitats[v].MarketZ,
                FoodX = habitats[v].MarketX, FoodZ = habitats[v].MarketZ,
                ShelterX = defX, ShelterZ = defZ
            };

            navigation[v].EnsureCapacity(newLen + HabitatState.MaxVisitors);

            if (DiscoveryEnabled && social != null && v < social.Length && social[v] != null)
            {
                ExpandSocialAgent(v, newLen);
            }

            return oldLen;
        }
    }
}






using System;
namespace WorldFoundation
{
    public enum SurvivalAction { Idle, Resting, ToWater, ToFood, Returning, Drinking, Eating, Gathering, Dead, Searching, Approaching, Talking, Rendezvous, Working, Sleeping, Patrolling, ToMarket, Trading, ToShelter, EatingMeal, Migrating, Revolting, SquadControlled, WakingUp, BoilingWater, CookingMeal, HuntingFauna, TendingCrop, SickNauseated }
    public enum MortalityCause { None, ColdExposure, HeatExposure, Dehydration, Starvation, Exhaustion, Violence }
    public enum TacticalPosture { Stand = 0, Crouch = 1, Prone = 2 }
    public enum GuardAlertState { Green = 0, Yellow = 1, Red = 2 }
    public enum TacticalSkillId { None = 0, Whistle = 1, Lockpick = 2, SilentTakedown = 3, FirstAid = 4, ThrowingKnife = 5, SprintBurst = 6 }

    public enum WaterBodyKind : byte
    {
        None = 0,
        River = 1,
        Pond = 2,
        ArtesianWell = 3
    }

    public enum WaterPurity : byte
    {
        Toxic = 0,
        StagnantBrackish = 1,
        FreshPotable = 2,
        PurifiedBottled = 3
    }

    [Flags]
    public enum WaterFacilityFlags : byte
    {
        None = 0,
        IntakeBuilt = 1 << 0,
        FilterDesalinationBuilt = 1 << 1,
        BottlingLineBuilt = 1 << 2,
        DistributionDepot = 1 << 3
    }

    public enum CropGrowthStage : byte
    {
        Fallow = 0,
        Seedling = 1,
        Vegetative = 2,
        GoldenRipe = 3,
        Withered = 4
    }

    public enum FoodCommodityKind : byte
    {
        None = 0,
        WildBerry = 1,
        OrchardFruit = 2,
        RawGrainWheat = 10,
        MilledFlour = 11,
        BakedBread = 12,
        SmallGameCarcass = 20,
        MediumGameCarcass = 21,
        LargeGameCarcass = 22,
        RawMeatCut = 23,
        CookedMeatRoast = 24,
        HeartyStew = 30,
        EmergencyGruel = 31,
        PurifiedWaterBottle = 40
    }

    public enum FaunaKind : byte
    {
        RabbitSmall = 0,
        DeerMedium = 1,
        BoarLarge = 2
    }

    public enum AnimalSize : byte
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    [Serializable]
    public struct WaterSourceSiteRecord
    {
        public int SiteId;
        public WaterBodyKind BodyKind;
        public WaterPurity NaturalPurity;
        public WaterPurity TreatedPurity;
        public WaterFacilityFlags Facilities;
        public int AssociatedBuildingIndex;
        public double SalinityPpm;
        public double StoredRawVolume;
        public double StoredTreatedVolume;
        public double PurificationRateLph;
        public double BottlingRateBph;
        public int ControllingOwner;
        public int FactionId;
        public double BottledWaterPrice;
        public double CenterX, CenterZ;
        public double Radius;
        public bool Active;
    }

    [Serializable]
    public struct AgriculturalPlotRecord
    {
        public ushort PlotId;
        public FoodCommodityKind CropType;
        public CropGrowthStage Stage;
        public float GrowthProgress;
        public float SoilMoisture;
        public float WeedsLevel;
        public double SownMinute;
        public double RipeMinute;
        public double RotDeadlineMinute;
        public int OwnerResident;
        public int OriginCell;
        public byte WidthCells;
        public byte HeightCells;
        public float EstimatedYield;
        public bool Active;
    }

    [Serializable]
    public struct FaunaStateRecord
    {
        public ushort EntityId;
        public FaunaKind Kind;
        public AnimalSize Size;
        public FoodCommodityKind CarcassType;
        public double X, Y, Z;
        public float Heading;
        public float Health;
        public float MaxSpeed;
        public double FleeUntilMinute;
        public int ThreatActor;
        public float MeatYieldUnits;
        public float HideYieldUnits;
        public bool Active;
        public bool IsDead;
        public double DeathMinute;
        public int NavCell;
    }

    [Serializable]
    public struct TacticalSkillRecord
    {
        public TacticalSkillId SkillId;
        public float Cooldown;
        public float MaxCooldown;
        public float StaminaCost;
        public float Range;
        public float NoiseRadius;
    }

    [Serializable]
    public struct NoiseEvent
    {
        public double X;
        public double Z;
        public double Radius;
        public double Minute;
        public int SourceActor;
    }

    public enum QuestObjectiveType { Talk = 0, Interrogate = 1, Breakout = 2, Deliver = 3, ForageWild = 4, InvestigateCorpse = 5 }
    public enum QuestState { Inactive = 0, Active = 1, Succeeded = 2, FailedBiological = 3, Mutated = 4 }

    [Serializable]
    public struct CausalQuestNode
    {
        public int NodeId;
        public int QuestId;
        public string QuestTitle;
        public string Description;
        public string TargetProfileId;
        public string PatientProfileId;
        public QuestObjectiveType ObjectiveType;
        public double DeadlineMinutes;
        public QuestState State;
        public int TargetVillage;
        public string ClueSummary;
        public string ItemRequired;
        public int NextNodeOnSuccess;
        public int NextNodeOnCorpse;
    }

    public enum TravelerKind : byte
    {
        Migrant = 0,
        Trader = 1
    }

    public enum TravelerStatus : byte
    {
        ActiveInTransit = 0,
        Arrived = 1,
        PerishedInTransit = 2
    }

    [Serializable]
    public struct TradeCargo
    {
        public double FoodUnits;
        public double WaterUnits;
        public double HerbUnits;
        public double CoinValue;
    }

    [Serializable]
    public struct TravelerRecord
    {
        public bool Active;
        public string ProfileId;
        public TravelerKind Kind;
        public TravelerStatus Status;
        public int OriginVillage;
        public int DestinationVillage;
        public double DepartureMinute;
        public double ArrivalMinute;
        public double RoadDistanceKm;
        public double CurrentProgress; // 0.0 to 1.0
        public SurvivorState StateSnapshot;
        public TradeCargo Cargo;
    }

    [Serializable]
    public sealed class WorldTransitState
    {
        public const int MaxConcurrentTravelers = 32;
        public TravelerRecord[] Travelers = new TravelerRecord[MaxConcurrentTravelers];
        public int ActiveCount;

        public void Clear()
        {
            for (int i = 0; i < MaxConcurrentTravelers; i++)
                Travelers[i].Active = false;
            ActiveCount = 0;
        }

        public WorldTransitState Copy()
        {
            var c = (WorldTransitState)MemberwiseClone();
            if (Travelers != null)
            {
                c.Travelers = new TravelerRecord[Travelers.Length];
                for (int i = 0; i < Travelers.Length; i++)
                {
                    c.Travelers[i] = Travelers[i];
                    if (Travelers[i].StateSnapshot != null)
                        c.Travelers[i].StateSnapshot = Travelers[i].StateSnapshot.Copy();
                }
            }
            return c;
        }
    }

    public enum ShadowActionType { None = 0, Move = 1, Skill = 2, Takedown = 3, Lure = 4 }

    [Serializable]
    public struct ShadowActionRecord
    {
        public ShadowActionType ActionType;
        public double TargetX;
        public double TargetZ;
        public TacticalSkillId SkillId;
        public string TargetProfileId;
        public int TargetActorIndex;
        public bool Queued;
        public bool Executed;
    }

    [Serializable]
    public struct PlayerSquadInventory
    {
        public double Food;
        public double Water;
        public double Coins;
        public int Lockpicks;
        public int Medicine;
    }

    [Serializable]
    public struct SquadMember
    {
        public int SlotIndex;              // 0 = Tariq (Protagonist), 1..3 = Companions
        public string ProfileId;           // Immutable ProfileId (e.g. "v01_p01")
        public int VillageIndex;
        public int ResidentIndex;
        public bool Active;                // True if slot is occupied
        public bool IsControlled;          // True if player is directly piloting this hero
        public ShadowActionRecord ShadowAction;
    }

    [Serializable]
    public sealed class PlayerSquadState
    {
        public const int MaxSquadSize = 4;
        public SquadMember[] Members = new SquadMember[MaxSquadSize];
        public int MemberCount;
        public int ActiveControlledSlot;   // 0..3
        public PlayerSquadInventory SharedInventory;
        public bool ShadowPlanningActive;
        public bool ShadowExecutionActive;

        public PlayerSquadState()
        {
            for (int i = 0; i < MaxSquadSize; i++)
            {
                Members[i] = new SquadMember { SlotIndex = i };
            }
        }

        public PlayerSquadState Copy()
        {
            var c = (PlayerSquadState)MemberwiseClone();
            if (Members != null)
            {
                c.Members = new SquadMember[Members.Length];
                Array.Copy(Members, c.Members, Members.Length);
            }
            return c;
        }

        public bool IsMember(int residentIndex)
        {
            if (Members == null) return false;
            for (int i = 0; i < Members.Length; i++)
            {
                if (Members[i].Active && Members[i].ResidentIndex == residentIndex)
                    return true;
            }
            return false;
        }

        public bool IsMember(int villageIndex, int residentIndex)
        {
            if (Members == null) return false;
            for (int i = 0; i < Members.Length; i++)
            {
                if (Members[i].Active && Members[i].VillageIndex == villageIndex && Members[i].ResidentIndex == residentIndex)
                    return true;
            }
            return false;
        }

        public void RemoveMember(int residentIndex)
        {
            if (Members == null) return;
            for (int i = 0; i < Members.Length; i++)
            {
                if (Members[i].Active && Members[i].ResidentIndex == residentIndex)
                {
                    Members[i].Active = false;
                    Members[i].IsControlled = false;
                    MemberCount = Math.Max(0, MemberCount - 1);
                    break;
                }
            }
        }
    }
    [Serializable] public sealed class SurvivorTraits
    {
        public string Id, DisplayName;
        public double MaxHealth=100, Metabolism=1, ColdTolerance=30, HeatTolerance=30, Insulation=.7, Waterproofing=.3;
        public double Prudence=60, Frugality=50, Endurance=50, WalkingMetresPerSecond=0.95;
        public double Sociability=50, Cooperation=50, Generosity=50, Secrecy=30, Envy=30, Gossip=40;
        public double InitialFood=3, InitialWater=2, FoodCarryCapacity=4, WaterCarryCapacity=3;
        public bool IsNightGuard;
        public ShelterKind AssignedShelter=ShelterKind.RoughGround;
        public double StorageCapacity=10;
        public double InitialCoins=10;
        public double ShelterColdInsulation=1.2;
        public double ShelterHeatShade=0.8;
        public SurvivorTraits Copy()=>(SurvivorTraits)MemberwiseClone();
        public string Validate()
        {
            if(string.IsNullOrWhiteSpace(Id))return "Profile ID is required.";
            if(!Range(MaxHealth,1,300)||!Range(Metabolism,.2,3)||!Range(ColdTolerance,0,100)||!Range(HeatTolerance,0,100)||!Range(Insulation,0,2)||!Range(Waterproofing,0,1)||!Range(Prudence,0,100)||!Range(Frugality,0,100)||!Range(Endurance,0,100)||!Range(WalkingMetresPerSecond,.1,5))return "Invalid survivor traits.";
            if(!Range(Sociability,0,100)||!Range(Cooperation,0,100)||!Range(Generosity,0,100)||!Range(Secrecy,0,100)||!Range(Envy,0,100)||!Range(Gossip,0,100))return "Invalid social traits.";
            if(!Range(FoodCarryCapacity,0,100)||!Range(WaterCarryCapacity,0,100)||!Range(InitialFood,0,FoodCarryCapacity)||!Range(InitialWater,0,WaterCarryCapacity)||!Range(StorageCapacity,0,1000)||!Range(InitialCoins,0,100000)||!Range(ShelterColdInsulation,0,5)||!Range(ShelterHeatShade,0,1))return "Initial supplies must fit finite carrying capacities.";
            return null;
        }
        public static bool Range(double v,double lo,double hi)=>!double.IsNaN(v)&&!double.IsInfinity(v)&&v>=lo&&v<=hi;
    }
    [Serializable] public sealed class SurvivalRules
    {
        public double StepMinutes=1d/60, HungerPerHour=3, ThirstPerHour=5, StarvationGraceHours=8, DehydrationGraceHours=2;
        public double StarvationDamagePerHour=2, DehydrationDamagePerHour=4, ThermalDamagePerHour=4, ExhaustionDamagePerHour=.5, RecoveryPerHour=.3;
        public double BodyResponseHours=1.5;
        public SocialRules Social=new SocialRules();
        public SurvivalRules Copy(){var c=(SurvivalRules)MemberwiseClone();c.Social=Social?.Copy()??new SocialRules();return c;}
        public string Validate()
        {
            if(Social==null||Social.Validate()!=null)return Social?.Validate()??"Missing social rules.";
            if(!SurvivorTraits.Range(StepMinutes,1d/60,1)||Math.Abs(60/StepMinutes-Math.Round(60/StepMinutes))>1e-7)return "StepMinutes must divide an hour and be between 1/60 and 1.";
            if(!SurvivorTraits.Range(HungerPerHour,0,100)||!SurvivorTraits.Range(ThirstPerHour,0,100)||!SurvivorTraits.Range(StarvationGraceHours,0,1000)||!SurvivorTraits.Range(DehydrationGraceHours,0,1000)||!SurvivorTraits.Range(StarvationDamagePerHour,0,100)||!SurvivorTraits.Range(DehydrationDamagePerHour,0,100)||!SurvivorTraits.Range(ThermalDamagePerHour,0,100)||!SurvivorTraits.Range(ExhaustionDamagePerHour,0,100)||!SurvivorTraits.Range(RecoveryPerHour,0,100)||!SurvivorTraits.Range(BodyResponseHours,.05,24))return "Invalid survival rules.";
            return null;
        }
    }
    [Serializable] public sealed class SurvivorPlacement
    {
        public string ProfileId;public double HomeX,HomeZ,WaterX,WaterZ,FoodX,FoodZ,ShelterX,ShelterZ;
        public SurvivorPlacement Copy()=>(SurvivorPlacement)MemberwiseClone();
    }
    [Serializable] public sealed class HabitatDefinition
    {
        public string VillageId;
        public double Sociability=50, Cooperation=50, Generosity=50, Secrecy=30, Envy=30, Gossip=40;
        public double InitialFood=30,FoodCapacity=60,FoodRegrowthPerDay=12,InitialWater=80,WaterCapacity=100,WaterRenewalPerDay=80;
        public double MarketX, MarketZ;
        public double WarehouseX, WarehouseZ;
        public double EntranceX, EntranceZ;
        public double ExitX, ExitZ;
        public bool HasPublicWarehouse;
        public bool HasMarket;
        public int VacantHouses;
        public int VacantCamps;
        public double WarehouseFoodCapacity=100, WarehouseWaterCapacity=100, WarehouseFoodStored, WarehouseWaterStored;
        public SurvivorPlacement[] Placements;
        public ResourceSiteDefinition[] Resources=Array.Empty<ResourceSiteDefinition>();
        [NonSerialized] public NavigationGrid Navigation;
        public HabitatDefinition Copy(){var c=(HabitatDefinition)MemberwiseClone();c.Navigation=Navigation?.Copy();c.Resources=new ResourceSiteDefinition[Resources?.Length??0];for(int i=0;i<c.Resources.Length;i++)c.Resources[i]=Resources[i]?.Copy();c.Placements=new SurvivorPlacement[Placements.Length];for(int i=0;i<Placements.Length;i++)c.Placements[i]=Placements[i].Copy();return c;}
    }
    [Serializable] public sealed class SurvivorState
    {
        public string VillageId,ProfileId;
        public double Health,Hunger,Thirst,Fatigue,Morale=100,BodyTemperature=37,Wetness,Food,Water;
        public double X,Y,Z,LastMinute,DeathMinute=-1,StarvingHours,DehydratedHours;
        public double ColdDamage,HeatDamage,ThirstDamage,HungerDamage,FatigueDamage,LastAirTemperature;
        public WeatherKind LastWeather;
        public SurvivalAction Action;
        public NavigationStatus NavigationStatus;
        public double MovedMetres, NextWaterAttempt, NextFoodAttempt;
        public MortalityCause DeathCause;
        public bool Alive=>DeathMinute<0;
        public bool Buried;
        public double LaborHours;
        public DayPhase CurrentPhase;
        public double PhaseEnteredMinute;
        public double HomeStoredFood, HomeStoredWater;
        public double Coins;
        public int MealsEatenToday;
        public double LastMealMinute;
        public ShelterKind CurrentShelter;
        public bool Departed;
        public bool IsPossessed;
        public TacticalPosture Posture;
        public GuardAlertState AlertState;
        public double SuspicionMeter;
        public double InvestigateX, InvestigateZ;
        public double DestinationX, DestinationZ;
        public double AlertTimer;
        public double FacingAngle;
        public bool IsUnconscious;
        public double UnconsciousTimer;
        public double Stamina = 100.0;
        public TacticalSkillRecord[] Skills;
        public string QuestItem;
        public string[] QuestInventory = new string[8];
        public int QuestInventoryCount;
        public bool IsVisitor;
        public int VisitorHomeVillage = -1;
        public double WakingUpUntilMinute;
        public double NextIdleWanderMinute;
        public double CircadianWakeOffset;

        // --- Nutritional Physiology (Blittable, 8-byte aligned) ---
        public double PlantNutrition = 80.0;
        public double AnimalNutrition = 80.0;
        public double WaterToxicity = 0.0;
        public double NauseaUntilMinute;

        // --- FIFO Taste Fatigue (5 bytes state + 3 bytes explicit padding = 8 bytes) ---
        public byte LastMealKind0;
        public byte LastMealKind1;
        public byte LastMealKind2;
        public byte LastMealKind3;
        public byte MealRingHead;
        public byte PadNutr0, PadNutr1, PadNutr2;

        public void RecordMeal(byte foodKind)
        {
            switch (MealRingHead)
            {
                case 0: LastMealKind0 = foodKind; break;
                case 1: LastMealKind1 = foodKind; break;
                case 2: LastMealKind2 = foodKind; break;
                default: LastMealKind3 = foodKind; break;
            }
            MealRingHead = (byte)((MealRingHead + 1) & 3);
        }

        public int CountRecentMeals(byte foodKind)
        {
            int c = 0;
            if (LastMealKind0 == foodKind) c++;
            if (LastMealKind1 == foodKind) c++;
            if (LastMealKind2 == foodKind) c++;
            if (LastMealKind3 == foodKind) c++;
            return c;
        }

        public bool HasQuestItem(string item)
        {
            if (string.IsNullOrEmpty(item)) return true;
            if (QuestItem == item) return true;
            if (QuestInventory != null)
            {
                for (int i = 0; i < QuestInventoryCount; i++)
                    if (QuestInventory[i] == item) return true;
            }
            return false;
        }
        public void AddQuestItem(string item)
        {
            if (string.IsNullOrEmpty(item)) return;
            QuestItem = item;
            if (QuestInventory == null) QuestInventory = new string[8];
            for (int i = 0; i < QuestInventoryCount; i++)
                if (QuestInventory[i] == item) return;
            if (QuestInventoryCount < QuestInventory.Length)
            {
                QuestInventory[QuestInventoryCount++] = item;
            }
        }
        public void RemoveQuestItem(string item)
        {
            if (string.IsNullOrEmpty(item)) return;
            if (QuestItem == item) QuestItem = null;
            if (QuestInventory != null)
            {
                for (int i = 0; i < QuestInventoryCount; i++)
                {
                    if (QuestInventory[i] == item)
                    {
                        for (int j = i; j < QuestInventoryCount - 1; j++)
                            QuestInventory[j] = QuestInventory[j + 1];
                        QuestInventory[--QuestInventoryCount] = null;
                        break;
                    }
                }
            }
        }
        public void EnsureSkills()
        {
            if (Skills == null || Skills.Length < 7)
            {
                Skills = CreateDefaultSkills();
                if (Stamina <= 0) Stamina = 100.0;
            }
        }
        public static TacticalSkillRecord[] CreateDefaultSkills() => new[]
        {
            new TacticalSkillRecord { SkillId = TacticalSkillId.None },
            new TacticalSkillRecord { SkillId = TacticalSkillId.Whistle, MaxCooldown = 6.0f, StaminaCost = 5.0f, Range = 0.0f, NoiseRadius = 12.0f },
            new TacticalSkillRecord { SkillId = TacticalSkillId.Lockpick, MaxCooldown = 10.0f, StaminaCost = 15.0f, Range = 2.5f, NoiseRadius = 1.5f },
            new TacticalSkillRecord { SkillId = TacticalSkillId.SilentTakedown, MaxCooldown = 12.0f, StaminaCost = 25.0f, Range = 2.0f, NoiseRadius = 2.0f },
            new TacticalSkillRecord { SkillId = TacticalSkillId.FirstAid, MaxCooldown = 15.0f, StaminaCost = 20.0f, Range = 2.5f, NoiseRadius = 0.0f },
            new TacticalSkillRecord { SkillId = TacticalSkillId.ThrowingKnife, MaxCooldown = 8.0f, StaminaCost = 15.0f, Range = 10.0f, NoiseRadius = 1.0f },
            new TacticalSkillRecord { SkillId = TacticalSkillId.SprintBurst, MaxCooldown = 12.0f, StaminaCost = 30.0f, Range = 0.0f, NoiseRadius = 8.0f }
        };
        public SurvivorState Copy()
        {
            var c = (SurvivorState)MemberwiseClone();
            if (Skills != null) c.Skills = (TacticalSkillRecord[])Skills.Clone();
            if (QuestInventory != null) c.QuestInventory = (string[])QuestInventory.Clone();
            return c;
        }
    }
    [Serializable] public sealed class HabitatState
    {
        public const int MaxVisitors = 8;
        public const int MaxVillagePopulation = 64;
        public string VillageId;public double Food,Water;public long CompletedTicks,Dispatches;
        public double WarehouseX, WarehouseZ;
        public double EntranceX, EntranceZ;
        public double ExitX, ExitZ;
        public bool HasPublicWarehouse;
        public bool HasMarket;
        public BuildingOwnershipState MarketOwnership = new BuildingOwnershipState { ConstructionCost = 60.0 };
        public BuildingOwnershipState SiloOwnership = new BuildingOwnershipState { ConstructionCost = 50.0 };
        public BuildingOwnershipState WaterFilterOwnership = new BuildingOwnershipState { ConstructionCost = 80.0 };
        public BuildingOwnershipState BottlingOwnership = new BuildingOwnershipState { ConstructionCost = 45.0 };
        public BuildingOwnershipState BakeryKitchenOwnership = new BuildingOwnershipState { ConstructionCost = 65.0 };
        public BuildingOwnershipState ButcherStationOwnership = new BuildingOwnershipState { ConstructionCost = 55.0 };
        public const int MaxWaterSources = 16;
        public WaterSourceSiteRecord[] WaterSources = new WaterSourceSiteRecord[MaxWaterSources];
        public int WaterSourceCount;
        public const int MaxAgriculturalPlots = 24;
        public AgriculturalPlotRecord[] AgriculturalPlots = new AgriculturalPlotRecord[MaxAgriculturalPlots];
        public int AgriculturalPlotCount;
        public const int MaxFaunaEntities = 32;
        public FaunaStateRecord[] Fauna = new FaunaStateRecord[MaxFaunaEntities];
        public int FaunaCount;
        public double WarehouseFoodStored, WarehouseWaterStored;
        public double WarehousePooledSurplus;
        public int WarehouseKeeper=-1;
        public bool WarehouseLocked;
        public double HoardingScore;
        public bool RevoltActive;
        public double RevoltCooldown;
        public double WarehouseResentment;
        public double VillageTreasury;
        public int VacantHouses;
        public int VacantCamps;
        public NoiseEvent[] NoiseEvents = new NoiseEvent[16];
        public int NoiseEventCount;
        public int NoiseEventHead;
        public CausalQuestNode[] Quests = new CausalQuestNode[16];
        public int QuestCount;
        public SurvivorState[] Residents;
    }
    [Serializable] public sealed class SurvivalSnapshot
    {
        public int Version=7;public SocialHabitatState[] Social;public NavigationVillageSave[] Navigation;public string ConfigurationHash;public double StartMinutes,WorldMinutes;public HabitatState[] Habitats;
        public CausalQuestNode[] Quests;
        public int QuestCount;
        public PlayerSquadState Squad;
        public WorldTransitState WorldTransit;
    }
}




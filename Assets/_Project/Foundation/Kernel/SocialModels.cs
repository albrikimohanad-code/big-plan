using System;
namespace WorldFoundation
{
    public enum ShelterKind { RoughGround = 0, Bedroll = 1, Camp = 2, House = 3 }
    public enum DayPhase { NightSleep, Breakfast, MorningWork, Lunch, AfternoonWork, Market, EveningSocial, Transition }
    public enum ResourceKind { Food, Water }
    public enum EvidenceKind { Unknown, Inference, Hearsay, Witnessed }
    public enum SocialEventKind { Discovered, Depleted, Asked, Shared, Withheld, Inferred, Rumour, Corrected, Agreed, Returned, MissedMeeting, SharedSupplies, Refused, Searching, CorpseSighted, Looted, Buried, WorkedTogether, Threatened, Traded, LaborBargain, CharityFormed, WarehouseBuilt, WarehouseRevolt, ExploitationRebellion, MigrationDeparted, SecretLeaked, ShelterUpgraded, FactionFormed, TerritoryClaimed, TributeDemanded, TributePaid, TerritoryEnforced, UnknownResource, QuestBegun, QuestUpdated, QuestCompleted, QuestFailedBiological, FuneralHeld }
    public enum SocialReason { Need, Curiosity, Friendship, Distrust, Scarcity, Secrecy, Compassion, Envy, Appearance, Testimony, Promise, Exhaustion, Labor, Territory, Barter, Exploitation, Relief, Rebellion, Migration, Faction, Extortion, Protection, Tribute, Quest, Forensics, Grief }
    public enum CurrencyMode { CommodityBarter, MetallicCoin, VillageCredit }
    public enum LaborContractKind { None, ExploitedLabor, FairCooperation, CharitableRelief, WageLabor }
    public enum FactionKind { None = 0, Commune = 1, MerchantGuild = 2, SyndicateGang = 3, DefenseLeague = 4, RebelParty = 5, OutcastClan = 6, UnifierLeague = 7 }
    public enum SovereigntyKind : byte
    {
        Sovereign = 0,      // Independent original owner (own color)
        Confederated = 1,   // Consensual alliance / unifier (within parent, unified color)
        OccupiedVassal = 2, // Extorted by corrupt gang (GREY inside gang territory, pays tribute)
        Clandestine = 3     // Secret cell / Coup plotters (hidden inside parent, masked from enemies)
    }

    [Serializable]
    public struct TerritoryNodeRecord
    {
        public int Id;                     // Unique Territory ID (1..MaxTerritories)
        public int OriginOwnerResident;    // Original resident index (0..cohort-1, or -1 for communal/faction)
        public string OriginOwnerProfile;  // Profile ID of original owner
        public int ColorIndex;             // Assigned palette index (0..11)
        public int SuzerainFactionId;      // Controlling Faction ID (or -1 if purely independent)
        public int ParentTerritoryId;      // Parent territory if nested (-1 if root)
        public SovereigntyKind Sovereignty;// Sovereign, Confederated, OccupiedVassal, Clandestine
        public FactionKind Archetype;      // Commune, UnifierLeague, MerchantGuild, SyndicateGang, RebelParty
        public double CenterX, CenterZ;    // Focal center (hearth, shop, council)
        public double Radius;              // Boundary radius in metres
        public double Cohesion;            // Stability / loyalty (0..100)
        public double TributeRate;         // Tribute demanded if OccupiedVassal (0.0..0.40)
        public uint VisibilityMask;        // Faction mask: who has discovered / can see this territory
        public bool Active;                // In use
        public int Cell1, Cell2;           // Discrete bed cells on NavigationGrid
        public int CellCount;              // Number of discrete cells (e.g. 2 for Bedroll, 9 for Camp, 25 for House)
    }
    [Serializable] public struct FactionState
    {
        public int Id;
        public FactionKind Kind;
        public int Leader;
        public int ColorIndex;
        public double CenterX, CenterZ;
        public double Radius;
        public double Influence;
        public int MemberCount;
        public double FormedMinute;
        public int TerritoryResource;
        public double CouncilX, CouncilZ;
        public double MarketX, MarketZ;
        public double WarehouseX, WarehouseZ;
        public bool HasWarehouse;
        public double WarehouseFood, WarehouseWater, WarehouseCoins;
        public int WarehouseGuard;
        public double TributeDemanded;
    }
    [Serializable] public struct TradeOffer
    {
        public ResourceKind OfferedKind;
        public double OfferedAmount;
        public ResourceKind RequestedKind;
        public double RequestedAmount;
        public CurrencyMode Mode;
        public double PriceRatio;
    }
    [Serializable]
    public struct CoOwnerRecord
    {
        public int ActorIndex;       // Resident index within the village (0..cohortSize-1)
        public string ProfileId;     // Unique profile ID of the co-owner
        public double SharePercent;  // Equity share: 0.0 to 100.0%
        public double CoinsInvested; // Total coins contributed
    }
    [Serializable]
    public sealed class BuildingOwnershipState
    {
        public bool Constructed;
        public double ConstructionCost;
        public double TotalContributed;
        public int CoOwnerCount;
        public CoOwnerRecord[] CoOwners = new CoOwnerRecord[4]; // Fixed capacity of 4 co-owners (0 GC)

        public BuildingOwnershipState Copy()
        {
            var c = (BuildingOwnershipState)MemberwiseClone();
            if (CoOwners != null)
            {
                c.CoOwners = new CoOwnerRecord[CoOwners.Length];
                Array.Copy(CoOwners, c.CoOwners, CoOwners.Length);
            }
            return c;
        }

        public void AddContribution(int actorIndex, double coins, string profileId = null)
        {
            if (coins <= 0) return;
            TotalContributed += coins;

            // Check if actor already has an equity record
            for (int i = 0; i < CoOwnerCount; i++)
            {
                if (CoOwners[i].ActorIndex == actorIndex || (!string.IsNullOrEmpty(profileId) && CoOwners[i].ProfileId == profileId))
                {
                    CoOwners[i].CoinsInvested += coins;
                    if (!string.IsNullOrEmpty(profileId)) CoOwners[i].ProfileId = profileId;
                    CoOwners[i].ActorIndex = actorIndex;
                    RecalculateShares();
                    CheckConstruction();
                    return;
                }
            }

            // New investor
            if (CoOwnerCount < CoOwners.Length)
            {
                CoOwners[CoOwnerCount] = new CoOwnerRecord
                {
                    ActorIndex = actorIndex,
                    ProfileId = profileId,
                    CoinsInvested = coins,
                    SharePercent = 0.0
                };
                CoOwnerCount++;
            }
            RecalculateShares();
            CheckConstruction();
        }

        public void RemoveCoOwner(int actorIndex)
        {
            int found = -1;
            for (int i = 0; i < CoOwnerCount; i++)
            {
                if (CoOwners[i].ActorIndex == actorIndex)
                {
                    found = i;
                    break;
                }
            }
            if (found < 0) return;

            for (int i = found; i < CoOwnerCount - 1; i++)
            {
                CoOwners[i] = CoOwners[i + 1];
            }
            CoOwners[CoOwnerCount - 1] = default;
            CoOwnerCount--;

            RecalculateShares();
        }

        void RecalculateShares()
        {
            double remainingCoins = 0;
            for (int i = 0; i < CoOwnerCount; i++)
            {
                remainingCoins += CoOwners[i].CoinsInvested;
            }
            if (CoOwnerCount > 0 && remainingCoins > 0.001)
            {
                for (int i = 0; i < CoOwnerCount; i++)
                {
                    CoOwners[i].SharePercent = (CoOwners[i].CoinsInvested / remainingCoins) * 100.0;
                }
            }
        }

        void CheckConstruction()
        {
            if (!Constructed && TotalContributed >= ConstructionCost)
            {
                Constructed = true;
            }
        }
    }
    [Serializable] public sealed class SocialRules
    {
        public bool Enabled;
        public double PerceptionSeconds=3, SightMetres=14, ConversationMetres=3, ConversationSeconds=8, ContactCooldownMinutes=3, PartnerCooldownMinutes=20;
        public double MemoryHours=18, EmptyRevisitMinutes=120, SearchLegMetres=22, PactMinutes=45, RendezvousWaitMinutes=5, GatherSeconds=8;
        public double EmergencyConversationSeconds=2, QuestionRetryMinutes=30, MinimumUsefulPickup=.25, NoProgressMinutes=.5, BlockedResourceRetryMinutes=5, CriticalNeed=80;
        public int JournalCapacity=256;
        public SocialRules Copy()=>(SocialRules)MemberwiseClone();
        public string Validate()
        {
            if(!SurvivorTraits.Range(EmergencyConversationSeconds,1,30))return "Invalid emergency conversation duration.";
            if(!SurvivorTraits.Range(QuestionRetryMinutes,1,1440)||!SurvivorTraits.Range(MinimumUsefulPickup,.01,10)||!SurvivorTraits.Range(NoProgressMinutes,.1,10)||!SurvivorTraits.Range(BlockedResourceRetryMinutes,.1,1440)||!SurvivorTraits.Range(CriticalNeed,50,95))return "Invalid action lifecycle rules.";
            if(!SurvivorTraits.Range(PerceptionSeconds,1,60)||!SurvivorTraits.Range(SightMetres,2,80)||!SurvivorTraits.Range(ConversationMetres,1,8)||ConversationMetres>SightMetres||!SurvivorTraits.Range(ConversationSeconds,1,120)||!SurvivorTraits.Range(ContactCooldownMinutes,.1,1440)||!SurvivorTraits.Range(PartnerCooldownMinutes,.1,1440)||!SurvivorTraits.Range(MemoryHours,1,720)||!SurvivorTraits.Range(EmptyRevisitMinutes,1,10080)||!SurvivorTraits.Range(SearchLegMetres,2,100)||!SurvivorTraits.Range(PactMinutes,5,1440)||!SurvivorTraits.Range(RendezvousWaitMinutes,1,PactMinutes)||!SurvivorTraits.Range(GatherSeconds,1,120)||JournalCapacity<32||JournalCapacity>4096)return "Invalid discovery/social rules.";
            return null;
        }
    }
    [Serializable] public sealed class ResourceSiteDefinition
    {
        public string Id;public ResourceKind Kind;
        public double X,Z,Initial=6,Capacity=10,RenewalPerDay=2,DetectionMetres=9;
        public ResourceSiteDefinition Copy()=>(ResourceSiteDefinition)MemberwiseClone();
    }
    [Serializable] public sealed class ResourceKnowledge
    {
        public EvidenceKind Evidence;public double Confidence,ObservedMinute,ReceivedMinute,Quantity,RetryMinute;
        public int Source=-1,Origin=-1,Hops,Revision;public double UnreachableUntil;
        public ResourceKnowledge Copy()=>(ResourceKnowledge)MemberwiseClone();
    }
    [Serializable] public sealed class SocialRelation
    {
        public double Trust=50,Affinity,Resentment,Credibility=50,LastSeenMinute,LastX,LastZ,Suspicion;
        public bool Seen,CorpseSeen;public int AccusationSource=-1,AccusationOrigin=-1,AccusationHops;public double AccusationMinute;public EvidenceKind AccusationEvidence;
        public bool Spoke;public double LastConversationX,LastConversationZ,NextWaterQuestion,NextFoodQuestion,NextPactMinute,NextContactMinute;
        public int[] SharedResources,SharedRumours;public int AccusationRevision,ConsecutiveRefusals;
        public void AdjustResentment(double delta) => Resentment = Math.Max(0.0, Math.Min(100.0, Resentment + delta));
        public void AdjustTrust(double delta) => Trust = Math.Max(0.0, Math.Min(100.0, Trust + delta));
        public void AdjustAffinity(double delta) => Affinity = Math.Max(-100.0, Math.Min(100.0, Affinity + delta));
        public void AdjustSuspicion(double delta) => Suspicion = Math.Max(0.0, Math.Min(100.0, Suspicion + delta));
        public void AdjustCredibility(double delta) => Credibility = Math.Max(0.0, Math.Min(100.0, Credibility + delta));
        public SocialRelation Copy(){var c=(SocialRelation)MemberwiseClone();c.SharedResources=(int[])SharedResources.Clone();if(SharedRumours!=null)c.SharedRumours=(int[])SharedRumours.Clone();return c;}
    }
    [Serializable] public sealed class SocialAgentState
    {
        public ResourceKnowledge[] Knowledge;public SocialRelation[] Relations;public int[] Visits=new int[64];
        public uint RandomState;public double NextPerception,NextContact,BusyUntil,DestinationX,DestinationZ,GoalDeadline;
        public int TargetResource=-1,Partner=-1,PactPartner=-1,SearchSector=-1;
        public double MeetingX,MeetingZ,MeetingMinute,PactExpires;
        public bool ReturningToPartner,WaitingForPartner;
        public double LastProgressMinute,ProgressX,ProgressZ,DispersalFromX,DispersalFromZ,DispersalUntil;
        public int ClaimedResource=-1;
        public int AnchoredWaterResource=-1,AnchoredFoodResource=-1;
        public LaborContractKind ContractKind=LaborContractKind.None;
        public int ContractEmployer=-1;
        public double ContractExpires;
        public int OwnedResource=-1;
        public int EmployerAgent=-1;
        public int[] Employees=new int[4]{-1,-1,-1,-1};
        public int EmployeeCount;
        public double PatrolFromX,PatrolFromZ,PatrolToX,PatrolToZ;
        public int PatrolLeg;
        public double Desperation;
        public double BetrayalReadiness;
        public bool Migrating;
        public int MigrationTargetVillage=-1;
        public double RoadTransitProgress;
        public double WarehouseResentment;
        public int FactionId;
        public bool IsFactionLeader;
        public double FactionLoyalty;
        public int FactionRank;
        public double LastTributePaidMinute;
        public int ResidingTerritoryFactionId;
        public bool IsPossessed;
        public TacticalPosture Posture;
        public GuardAlertState AlertState;
        public bool IsUnconscious;
        public void ResetForMigrant(double minute)
        {
            IsPossessed = false;
            Posture = TacticalPosture.Stand;
            AlertState = GuardAlertState.Green;
            IsUnconscious = false;
            if (RandomState == 0)
                RandomState = (uint)((Math.Abs((int)minute) * 1000 + 1013904223) | 1);
            NextPerception = minute;
            NextContact = minute;
            BusyUntil = 0;
            DestinationX = DestinationZ = GoalDeadline = 0;
            TargetResource = -1;
            Partner = -1;
            PactPartner = -1;
            SearchSector = -1;
            MeetingX = MeetingZ = MeetingMinute = PactExpires = 0;
            ReturningToPartner = WaitingForPartner = false;
            LastProgressMinute = minute;
            ProgressX = ProgressZ = DispersalFromX = DispersalFromZ = DispersalUntil = 0;
            ClaimedResource = -1;
            AnchoredWaterResource = AnchoredFoodResource = -1;
            ContractKind = LaborContractKind.None;
            ContractEmployer = -1;
            ContractExpires = 0;
            OwnedResource = -1;
            EmployerAgent = -1;
            EmployeeCount = 0;
            if (Employees != null)
            {
                for (int i = 0; i < Employees.Length; i++) Employees[i] = -1;
            }
            PatrolFromX = PatrolFromZ = PatrolToX = PatrolToZ = 0;
            PatrolLeg = 0;
            Desperation = 0;
            BetrayalReadiness = 0;
            Migrating = false;
            MigrationTargetVillage = -1;
            RoadTransitProgress = 0;
            WarehouseResentment = 0;
            FactionId = 0;
            IsFactionLeader = false;
            FactionLoyalty = 50.0;
            FactionRank = 0;
            LastTributePaidMinute = 0;
            ResidingTerritoryFactionId = 0;

            if (Visits != null) Array.Clear(Visits, 0, Visits.Length);

            if (Knowledge != null)
            {
                for (int i = 0; i < Knowledge.Length; i++)
                {
                    if (Knowledge[i] != null)
                    {
                        Knowledge[i].Evidence = EvidenceKind.Unknown;
                        Knowledge[i].Confidence = 0;
                        Knowledge[i].ObservedMinute = 0;
                        Knowledge[i].ReceivedMinute = 0;
                        Knowledge[i].Quantity = 0;
                        Knowledge[i].RetryMinute = 0;
                        Knowledge[i].Source = -1;
                        Knowledge[i].Origin = -1;
                        Knowledge[i].Hops = 0;
                        Knowledge[i].Revision = 0;
                        Knowledge[i].UnreachableUntil = 0;
                    }
                }
            }

            if (Relations != null)
            {
                for (int i = 0; i < Relations.Length; i++)
                {
                    var rel = Relations[i];
                    if (rel != null)
                    {
                        rel.Trust = 50.0;
                        rel.Affinity = 0.0;
                        rel.Resentment = 0.0;
                        rel.Credibility = 50.0;
                        rel.LastSeenMinute = 0;
                        rel.LastX = rel.LastZ = 0;
                        rel.Suspicion = 0;
                        rel.Seen = false;
                        rel.CorpseSeen = false;
                        rel.AccusationSource = -1;
                        rel.AccusationOrigin = -1;
                        rel.AccusationHops = 0;
                        rel.AccusationMinute = 0;
                        rel.AccusationEvidence = EvidenceKind.Unknown;
                        rel.Spoke = false;
                        rel.LastConversationX = rel.LastConversationZ = 0;
                        rel.NextWaterQuestion = 0;
                        rel.NextFoodQuestion = 0;
                        rel.NextPactMinute = 0;
                        rel.NextContactMinute = 0;
                        rel.AccusationRevision = 0;
                        rel.ConsecutiveRefusals = 0;
                        if (rel.SharedResources != null)
                        {
                            for (int k = 0; k < rel.SharedResources.Length; k++) rel.SharedResources[k] = -1;
                        }
                        if (rel.SharedRumours != null)
                        {
                            for (int k = 0; k < rel.SharedRumours.Length; k++) rel.SharedRumours[k] = -1;
                        }
                    }
                }
            }
        }
        public SocialAgentState Copy()
        {
            var c=(SocialAgentState)MemberwiseClone();c.Visits=(int[])Visits.Clone();c.Knowledge=new ResourceKnowledge[Knowledge.Length];c.Relations=new SocialRelation[Relations.Length];
            for(int i=0;i<Knowledge.Length;i++)c.Knowledge[i]=Knowledge[i].Copy();for(int i=0;i<Relations.Length;i++)c.Relations[i]=Relations[i].Copy();
            c.Employees=(int[])Employees.Clone();
            return c;
        }
    }
    [Serializable] public struct SocialEvent
    {
        public long Sequence;public double Minute,Confidence,X,Z,ObservationMinute,ResourceQuantity;
        public int Actor,Listener,Subject,Resource,Origin,Hops;
        public SocialEventKind Kind;public SocialReason Reason;public EvidenceKind Evidence;
    }
    [Serializable] public sealed class SocialHabitatState
    {
        public string VillageId;public double[] Stock;public SocialAgentState[] Agents;
        public SocialEvent[] Journal;public int JournalCursor,JournalCount;public long EventSequence;
        public FactionState[] Factions=new FactionState[8];
        public int FactionCount;
        public int NextFactionId=1;
        public const int MaxTerritoryNodes=64;
        public TerritoryNodeRecord[] Territories=new TerritoryNodeRecord[MaxTerritoryNodes];
        public int TerritoryCount;
        public int NextTerritoryId=1;
        public const int MaxWaterSources = 16;
        public WaterSourceSiteRecord[] WaterSources = new WaterSourceSiteRecord[MaxWaterSources];
        public int WaterSourceCount;
        public const int MaxAgriculturalPlots = 24;
        public AgriculturalPlotRecord[] AgriculturalPlots = new AgriculturalPlotRecord[MaxAgriculturalPlots];
        public int AgriculturalPlotCount;
        public const int MaxFaunaEntities = 32;
        public FaunaStateRecord[] Fauna = new FaunaStateRecord[MaxFaunaEntities];
        public int FaunaCount;
        public BuildingOwnershipState WaterFilterOwnership = new BuildingOwnershipState { ConstructionCost = 80.0 };
        public BuildingOwnershipState BottlingOwnership = new BuildingOwnershipState { ConstructionCost = 45.0 };
        public BuildingOwnershipState BakeryKitchenOwnership = new BuildingOwnershipState { ConstructionCost = 65.0 };
        public BuildingOwnershipState ButcherStationOwnership = new BuildingOwnershipState { ConstructionCost = 55.0 };
        public SocialHabitatState Copy()
        {
            var c=(SocialHabitatState)MemberwiseClone();
            if(Stock!=null)c.Stock=(double[])Stock.Clone();
            if(Journal!=null)c.Journal=(SocialEvent[])Journal.Clone();
            if(Agents!=null){c.Agents=new SocialAgentState[Agents.Length];for(int i=0;i<Agents.Length;i++)c.Agents[i]=Agents[i]?.Copy();}
            if(Factions!=null)c.Factions=(FactionState[])Factions.Clone();
            if(Territories!=null)c.Territories=(TerritoryNodeRecord[])Territories.Clone();
            else c.Territories=new TerritoryNodeRecord[MaxTerritoryNodes];
            if(WaterSources!=null)c.WaterSources=(WaterSourceSiteRecord[])WaterSources.Clone();
            else c.WaterSources=new WaterSourceSiteRecord[MaxWaterSources];
            if(AgriculturalPlots!=null)c.AgriculturalPlots=(AgriculturalPlotRecord[])AgriculturalPlots.Clone();
            else c.AgriculturalPlots=new AgriculturalPlotRecord[MaxAgriculturalPlots];
            if(Fauna!=null)c.Fauna=(FaunaStateRecord[])Fauna.Clone();
            else c.Fauna=new FaunaStateRecord[MaxFaunaEntities];
            if(WaterFilterOwnership!=null)c.WaterFilterOwnership=WaterFilterOwnership.Copy();
            if(BottlingOwnership!=null)c.BottlingOwnership=BottlingOwnership.Copy();
            if(BakeryKitchenOwnership!=null)c.BakeryKitchenOwnership=BakeryKitchenOwnership.Copy();
            if(ButcherStationOwnership!=null)c.ButcherStationOwnership=ButcherStationOwnership.Copy();
            return c;
        }
    }
}

namespace Core.Simulation
{
    /// <summary>
    /// Explains WHY a character chose their current action based on real world &amp; personal causality.
    /// Zero GC, byte-backed for compact snapshots and hashing.
    /// </summary>
    public enum DecisionReason : byte
    {
        None = 0,
        Exhausted = 1,
        DarkSafety = 2,
        DemandUrgency = 3,
        NeedMoney = 4,
        NeedFood = 5,
        RoutineWork = 6,
        UnpaidStrike = 7,
        NoTool = 8,
        JobUnsafe = 9,
        HungryDelay = 10,
        ThirstyDelay = 11,
        RestedOff = 12,
        SocialBond = 13,
        GossipRumor = 14,
        FearEscape = 15,
        OrderedPatrol = 16,
        RefusedOrder = 17,
        VacuumDrift = 18,
        NightOpportunity = 19,
        SeekTavernCrowd = 20,
        HealVillage = 21,
        GuardRuler = 22
    }

    /// <summary>
    /// Explains WHY the village leader (or acting senior guard) issued a patrol directive.
    /// </summary>
    public enum DirectiveReason : byte
    {
        None = 0,
        RoutinePresence = 1,
        RecentBreach = 2,
        DarkCrimeRisk = 3,
        LowFoodUnrest = 4,
        UnpaidUnrest = 5,
        ExternalThreat = 6,
        VacuumSelfDefense = 7
    }

    public static class CausalLabels
    {
        public static string GetReason(byte reason)
        {
            return GetReason((DecisionReason)reason);
        }

        public static string GetReason(DecisionReason reason)
        {
            switch (reason)
            {
                case DecisionReason.Exhausted: return "Exhausted (low energy)";
                case DecisionReason.DarkSafety: return "Unsafe darkness";
                case DecisionReason.DemandUrgency: return "High market demand";
                case DecisionReason.NeedMoney: return "Needs coins";
                case DecisionReason.NeedFood: return "Needs food";
                case DecisionReason.RoutineWork: return "Normal shift";
                case DecisionReason.UnpaidStrike: return "Unpaid wages (skipping)";
                case DecisionReason.NoTool: return "Broken/missing tool";
                case DecisionReason.JobUnsafe: return "Recent crime at job";
                case DecisionReason.HungryDelay: return "Delayed: eating first";
                case DecisionReason.ThirstyDelay: return "Delayed: drinking first";
                case DecisionReason.RestedOff: return "Well-off: resting";
                case DecisionReason.SocialBond: return "Seeking company";
                case DecisionReason.GossipRumor: return "Sharing rumors";
                case DecisionReason.FearEscape: return "Fleeing danger";
                case DecisionReason.OrderedPatrol: return "Obeying patrol order";
                case DecisionReason.RefusedOrder: return "Refused order (unpaid)";
                case DecisionReason.VacuumDrift: return "No leader (guarding home)";
                case DecisionReason.NightOpportunity: return "Cover of darkness";
                case DecisionReason.SeekTavernCrowd: return "Crowd at tavern";
                case DecisionReason.HealVillage: return "Treating village need";
                case DecisionReason.GuardRuler: return "Securing leadership";
                default: return "Idle";
            }
        }

        public static string GetDirective(byte reason)
        {
            return GetDirective((DirectiveReason)reason);
        }

        public static string GetDirective(DirectiveReason reason)
        {
            switch (reason)
            {
                case DirectiveReason.RoutinePresence: return "Routine watch";
                case DirectiveReason.RecentBreach: return "Recent breach";
                case DirectiveReason.DarkCrimeRisk: return "Night crime risk";
                case DirectiveReason.LowFoodUnrest: return "Bread shortage unrest";
                case DirectiveReason.UnpaidUnrest: return "Unpaid wage unrest";
                case DirectiveReason.ExternalThreat: return "External hostility";
                case DirectiveReason.VacuumSelfDefense: return "Leader vacuum";
                default: return "No order";
            }
        }

        public static string GetZoneName(int zoneId)
        {
            if (zoneId >= 0 && zoneId < SimZones.FamilyCount)
            {
                return "Home #" + (zoneId + 1);
            }
            switch (zoneId)
            {
                case SimZones.ZoneWork: return "Farm";
                case SimZones.ZoneMarketBuy: return "Market Buy";
                case SimZones.ZoneMarketSell: return "Market Sell";
                case SimZones.ZoneBlackMarket: return "Black Market";
                case SimZones.ZoneRestInn: return "Tavern";
                case SimZones.ZonePlaza: return "Plaza";
                case SimZones.ZoneBakery: return "Bakery";
                case SimZones.ZoneMine: return "Iron Mine";
                case SimZones.ZoneSmithy: return "Smithy";
                case SimZones.ZoneClinic: return "Clinic";
                case SimZones.ZoneBarracks: return "Barracks";
                case SimZones.ZoneManor: return "Manor";
                case SimZones.ZoneTradeGate: return "Trade Gate";
                default: return "Plaza";
            }
        }
    }
}

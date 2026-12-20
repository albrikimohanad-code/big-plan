namespace Core.Simulation
{
    public struct BreachReport
    {
        public byte Kind;
        public byte Pad;
        public short Zone;
        public int ByCharacterId;
        public long Tick;
    }

    public struct WorldNodeRecord
    {
        public const byte FlagRevealed = 1;
        public const byte FlagFogged = 2;
        public const byte FlagAppended = 4;

        public int PersistentNodeId;
        public byte Type;
        public byte EraId;
        public byte Flags;
        public byte PlayableSlot;
        public float Stability;
        public int LeaderId;
        public int VacuumMinutes;
        public float P0;
        public float P1;
        public float P2;
        public float P3;
        public float P4;
        public float P5;
        public float RepTrust;
        public float RepFear;
        public BreachReport B0;
        public BreachReport B1;
        public BreachReport B2;
        public float ExtMilitary;
        public float ExtInfluence;
        public float ExtEconomy;
        public float ExtHostility;
        public float MapX;
        public float MapY;
        public int CharBlockStart;
        public short BorderGateNode;
        public short SecuritySlotStart;
        public int Treasury;
        public int Till;
        public ushort StockGrain;
        public ushort StockBread;
        public ushort StockOre;
        public ushort StockTools;
        public ushort StockRemedy;
        public ushort StockMeal;
        public ushort StockTimber;
        public ushort StockSalt;
        public byte PriceGrain;
        public byte PriceBread;
        public byte PriceOre;
        public byte PriceTools;
        public byte PriceRemedy;
        public byte PriceMeal;
        public byte PriceTimber;
        public byte PriceSalt;
        public byte TaxPct;
        public byte UnpaidDays;
        public int PatrolIssuerId;
        public byte PatrolZone;
        public byte PatrolReason;
        public byte PatrolUrgency;
        public long PatrolExpiryTick;
    }

    public struct WorldLink
    {
        public short A;
        public short B;
        public ushort TravelMinutes;
        public byte Danger;
        public byte Flags;
    }

    public struct NodeSeed
    {
        public int PersistentNodeId;
        public byte EraId;
        public float MapX;
        public float MapY;
        public int ResidentCount;
        public float P0;
        public float P1;
        public float P2;
        public float P3;
        public float P4;
        public float P5;
    }
}

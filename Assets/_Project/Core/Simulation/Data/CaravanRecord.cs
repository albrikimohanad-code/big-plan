namespace Core.Simulation
{
    public enum CaravanState : byte
    {
        Idle = 0,
        InTransit = 1,
        Ambushed = 2
    }

    /// <summary>
    /// Blittable fixed-slot inter-village trade caravan record.
    /// EscrowCoins guarantees exact MoneySupply conservation across transit, delivery, and ambush refunds.
    /// </summary>
    public struct CaravanRecord
    {
        public int CaravanId;
        public byte LinkIdx;
        public byte OriginNode;
        public byte DestNode;
        public byte GoodId;
        public byte State;
        public byte Flags;
        public ushort Qty;
        public int EscrowCoins;
        public long DepartTick;
        public long ArriveTick;
    }
}

namespace Core.Simulation
{
    public struct SecuritySlotState
    {
        public short Node;
        public byte SlotIndex;
        public byte Counters;
        public byte State;
        public byte Pad;
        public int ReinforcementChar;
        public long ActivatedTick;
    }
}

namespace Core.Simulation
{
    public struct CharacterRecord
    {
        public ulong PersistentGuid;
        public int CharacterId;
        public short HomeNode;
        public short CurrentNode;
        public byte Life;
        public byte Ai;
        public byte Profession;
        public byte Flags;
        public int AuthoredPackId;
        public Vec4f Ethics;
        public float CBase;
        public short Trait0;
        public short Trait1;
        public uint UniversalProf;
        public short Skill0;
        public short Skill1;
        public short Skill2;
        public short Passive;
        public short ConsItem0;
        public short ConsItem1;
        public short ConsItem2;
        public short ConsItem3;
        public byte ConsCount0;
        public byte ConsCount1;
        public byte ConsCount2;
        public byte ConsCount3;
        public float Hunger;
        public float Thirst;
        public float Fear;
        public float Stress;
        public float Despair;
        public short Zone;
        public ushort CellX;
        public ushort CellZ;
        public byte FamilyId;
        public byte CurrentAction;
        public int Coins;
        public ushort FoodPts;
        public ushort WorkMin;
        public byte ToolDur;
        public byte JobSite;
        public float Energy;
        public byte LastReason;
        public byte RumorCount;
        public byte MemoryCount;
        public int DeprivedTicks;
        public long LastSimTick;
    }
}

namespace Core.Simulation
{
    public struct ClueDef
    {
        public int ClueId;
        public bool Critical;
        public byte RouteKind0;
        public byte RouteKind1;
        public byte RouteKind2;
        public int HolderRole0;
        public int HolderRole1;
        public int HolderRole2;
    }

    public struct RoleDef
    {
        public int RoleId;
        public short Node;
        public byte Pillar;
        public bool IsLeader;
        public int HeirRole0;
        public int HeirRole1;
    }

    public struct SecuritySlotDef
    {
        public short Node;
        public byte SlotIndex;
        public byte Counters;
    }

    public struct ValidationIssue
    {
        public string Rule;
        public string Detail;
    }

    public sealed class ContentManifest
    {
        public NodeSeed[] Nodes;
        public WorldLink[] Links;
        public ClueDef[] Clues;
        public RoleDef[] Roles;
        public SecuritySlotDef[] Slots;
    }
}

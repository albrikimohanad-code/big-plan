namespace Core.Simulation
{
    public enum LifeState : byte
    {
        Alive = 0,
        Dying = 1,
        Dead = 2,
        Captured = 3,
        Missing = 4
    }

    public enum AiState : byte
    {
        Simulated = 0,
        ClaimedByStorylet = 1,
        PlayerControlled = 2,
        Companion = 3
    }

    public enum LodTier : byte
    {
        Active = 0,
        SameVillage = 1,
        Background = 2
    }

    public enum NodeType : byte
    {
        Playable = 0,
        AbstractExternal = 1
    }

    public enum Pillar : byte
    {
        Governance = 0,
        Security = 1,
        Supply = 2,
        Health = 3,
        Information = 4,
        Underworld = 5
    }

    public enum BlockerType : byte
    {
        None = 0,
        Fear = 1,
        Funds = 2,
        Timing = 3,
        Waiting = 4,
        Intel = 5
    }

    public enum BondState : byte
    {
        Stranger = 0,
        Acquainted = 1,
        Friend = 2,
        Compromised = 3,
        Hostile = 4
    }

    public enum RelationType : byte
    {
        Kin = 0,
        Friend = 1,
        Rival = 2,
        Romance = 3,
        Employer = 4,
        Faction = 5
    }

    public enum JumpReason : byte
    {
        None = 0,
        Travel = 1,
        Rest = 2,
        Defeat = 3
    }

    public enum BreachKind : byte
    {
        Rooftop = 0,
        Sewer = 1,
        Disguise = 2,
        Night = 3,
        Poison = 4,
        Crowd = 5,
        Lockpick = 6,
        Bribe = 7
    }

    public enum SlotState : byte
    {
        Dormant = 0,
        Activating = 1,
        Active = 2,
        Destroyed = 3
    }

    public enum GoalStatus : byte
    {
        Pending = 0,
        Blocked = 1,
        Executing = 2,
        Done = 3,
        Failed = 4
    }

    public enum ActionId : byte
    {
        Idle = 0,
        Work = 1,
        Eat = 2,
        Drink = 3,
        Forage = 4,
        StealFood = 5,
        Sleep = 6,
        Socialize = 7,
        Gossip = 8,
        Patrol = 9,
        PursueGoal = 10,
        Hide = 11,
        Flee = 12
    }
}

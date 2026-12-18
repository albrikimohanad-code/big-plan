namespace Core.Simulation
{
    public struct SimConfig
    {
        public float GameMinutesPerSecond;
        public float PlanningSlowFactor;
        public int DecisionCadenceTicks;
        public float ActiveIntervalSec;
        public float SameVillageIntervalSec;
        public float BackgroundIntervalSec;
        public int BackgroundSlicePerFrame;
        public int CatchUpStepsPerFrame;
        public float HungerPerHour;
        public float ThirstPerHour;
        public float FearDecayPerHour;
        public float StressDecayPerHour;
        public int StarveTicks;
        public float SurvivalSoftFloor;
        public float SurvivalHardFloor;
        public float CourageFearK;
        public float CourageStressK;
        public float AlignSmoothing;
        public float AlignMinEthicsNorm;
        public float WInit;
        public float WDeep;
        public float WAlign;
        public float WRep;
        public float SpamK;
        public int SpamDecayPerDay;
        public float BondEnterS;
        public float BondEnterT;
        public float BondEnterAlign;
        public float BondEnterFaith;
        public float BondExitS;
        public float FaithA;
        public float FaithB;
        public float BetrayThreshold;
        public float DeceptionJump;
        public int ClueEvery;
        public float RumorDecay;
        public float BlameMax;
        public float ImpulseDecay;
        public int ImpulseMaxDepth;
        public int DramaCap;
        public int VacuumMinutes;
        public float GoalTrustMin;
        public float GoalTrustMax;
        public int DefeatMinMinutes;
        public int DefeatMaxMinutes;
        public int MaxCompanions;
        public int CompanionGraceDays;

        public static SimConfig Default()
        {
            SimConfig c = new SimConfig();
            c.GameMinutesPerSecond = 0.06f;
            c.PlanningSlowFactor = 0.05f;
            c.DecisionCadenceTicks = 5;
            c.ActiveIntervalSec = 0.15f;
            c.SameVillageIntervalSec = 1.5f;
            c.BackgroundIntervalSec = 10f;
            c.BackgroundSlicePerFrame = 30;
            c.CatchUpStepsPerFrame = 60000;
            c.HungerPerHour = 4f;
            c.ThirstPerHour = 6f;
            c.FearDecayPerHour = 15f;
            c.StressDecayPerHour = 2f;
            c.StarveTicks = 1440;
            c.SurvivalSoftFloor = 70f;
            c.SurvivalHardFloor = 90f;
            c.CourageFearK = 0.6f;
            c.CourageStressK = 0.25f;
            c.AlignSmoothing = 0.5f;
            c.AlignMinEthicsNorm = 0.1f;
            c.WInit = 0.25f;
            c.WDeep = 0.55f;
            c.WAlign = 20f;
            c.WRep = 0.15f;
            c.SpamK = 0.8f;
            c.SpamDecayPerDay = 1;
            c.BondEnterS = 70f;
            c.BondEnterT = 45f;
            c.BondEnterAlign = 0.15f;
            c.BondEnterFaith = 60f;
            c.BondExitS = 50f;
            c.FaithA = 1.2f;
            c.FaithB = 0.5f;
            c.BetrayThreshold = 55f;
            c.DeceptionJump = 0.85f;
            c.ClueEvery = 25;
            c.RumorDecay = 0.85f;
            c.BlameMax = 0.7f;
            c.ImpulseDecay = 0.45f;
            c.ImpulseMaxDepth = 3;
            c.DramaCap = 2;
            c.VacuumMinutes = 4320;
            c.GoalTrustMin = 20f;
            c.GoalTrustMax = 35f;
            c.DefeatMinMinutes = 720;
            c.DefeatMaxMinutes = 1440;
            c.MaxCompanions = 2;
            c.CompanionGraceDays = 3;
            return c;
        }
    }
}

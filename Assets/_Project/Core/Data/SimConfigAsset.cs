using Core.Simulation;
using UnityEngine;

namespace Core.Data
{
    [CreateAssetMenu(fileName = "SimConfigAsset", menuName = "Core/Data/Sim Config Asset")]
    public sealed class SimConfigAsset : ScriptableObject
    {
        [Header("Clock & Scheduling")]
        public float GameMinutesPerSecond = 0.06f;
        public float PlanningSlowFactor = 0.05f;
        public int DecisionCadenceTicks = 5;
        public float ActiveIntervalSec = 0.15f;
        public float SameVillageIntervalSec = 1.5f;
        public float BackgroundIntervalSec = 10f;
        public int BackgroundSlicePerFrame = 30;
        public int CatchUpStepsPerFrame = 60000;

        [Header("Physiology")]
        public float HungerPerHour = 4f;
        public float ThirstPerHour = 6f;
        public float FearDecayPerHour = 15f;
        public float StressDecayPerHour = 2f;
        public int StarveTicks = 1440;
        public float SurvivalSoftFloor = 70f;
        public float SurvivalHardFloor = 90f;
        public float CourageFearK = 0.6f;
        public float CourageStressK = 0.25f;

        [Header("Relations & Bonds")]
        public float AlignSmoothing = 0.5f;
        public float AlignMinEthicsNorm = 0.1f;
        public float WInit = 0.25f;
        public float WDeep = 0.55f;
        public float WAlign = 20f;
        public float WRep = 0.15f;
        public float SpamK = 0.8f;
        public int SpamDecayPerDay = 1;
        public float BondEnterS = 70f;
        public float BondEnterT = 45f;
        public float BondEnterAlign = 0.15f;
        public float BondEnterFaith = 60f;
        public float BondExitS = 50f;
        public float FaithA = 1.2f;
        public float FaithB = 0.5f;
        public float BetrayThreshold = 55f;
        public float DeceptionJump = 0.85f;
        public int ClueEvery = 25;

        [Header("Rumors, Goals & Consequences")]
        public float RumorDecay = 0.85f;
        public float BlameMax = 0.7f;
        public float ImpulseDecay = 0.45f;
        public int ImpulseMaxDepth = 3;
        public int DramaCap = 2;
        public int VacuumMinutes = 4320;
        public float GoalTrustMin = 20f;
        public float GoalTrustMax = 35f;
        public int DefeatMinMinutes = 720;
        public int DefeatMaxMinutes = 1440;
        public int MaxCompanions = 2;
        public int CompanionGraceDays = 3;

        public SimConfig ToSimConfig()
        {
            SimConfig c = SimConfig.Default();
            c.GameMinutesPerSecond = GameMinutesPerSecond;
            c.PlanningSlowFactor = PlanningSlowFactor;
            c.DecisionCadenceTicks = DecisionCadenceTicks;
            c.ActiveIntervalSec = ActiveIntervalSec;
            c.SameVillageIntervalSec = SameVillageIntervalSec;
            c.BackgroundIntervalSec = BackgroundIntervalSec;
            c.BackgroundSlicePerFrame = BackgroundSlicePerFrame;
            c.CatchUpStepsPerFrame = CatchUpStepsPerFrame;
            c.HungerPerHour = HungerPerHour;
            c.ThirstPerHour = ThirstPerHour;
            c.FearDecayPerHour = FearDecayPerHour;
            c.StressDecayPerHour = StressDecayPerHour;
            c.StarveTicks = StarveTicks;
            c.SurvivalSoftFloor = SurvivalSoftFloor;
            c.SurvivalHardFloor = SurvivalHardFloor;
            c.CourageFearK = CourageFearK;
            c.CourageStressK = CourageStressK;
            c.AlignSmoothing = AlignSmoothing;
            c.AlignMinEthicsNorm = AlignMinEthicsNorm;
            c.WInit = WInit;
            c.WDeep = WDeep;
            c.WAlign = WAlign;
            c.WRep = WRep;
            c.SpamK = SpamK;
            c.SpamDecayPerDay = SpamDecayPerDay;
            c.BondEnterS = BondEnterS;
            c.BondEnterT = BondEnterT;
            c.BondEnterAlign = BondEnterAlign;
            c.BondEnterFaith = BondEnterFaith;
            c.BondExitS = BondExitS;
            c.FaithA = FaithA;
            c.FaithB = FaithB;
            c.BetrayThreshold = BetrayThreshold;
            c.DeceptionJump = DeceptionJump;
            c.ClueEvery = ClueEvery;
            c.RumorDecay = RumorDecay;
            c.BlameMax = BlameMax;
            c.ImpulseDecay = ImpulseDecay;
            c.ImpulseMaxDepth = ImpulseMaxDepth;
            c.DramaCap = DramaCap;
            c.VacuumMinutes = VacuumMinutes;
            c.GoalTrustMin = GoalTrustMin;
            c.GoalTrustMax = GoalTrustMax;
            c.DefeatMinMinutes = DefeatMinMinutes;
            c.DefeatMaxMinutes = DefeatMaxMinutes;
            c.MaxCompanions = MaxCompanions;
            c.CompanionGraceDays = CompanionGraceDays;
            return c;
        }

        public static SimConfigAsset CreateRuntimeDefault()
        {
            SimConfigAsset asset = CreateInstance<SimConfigAsset>();
            asset.hideFlags = HideFlags.DontSave;
            return asset;
        }
    }
}

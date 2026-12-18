using System;

namespace Core.Simulation.Tests
{
    public static class ZeroGcTests
    {
        public static void Register(TestRegistry r)
        {
            r.Add("ZeroGC.OneDayFrameAnd24hCatchUp", OneDayFrameAndCatchUpZeroGc);
        }

        private static void OneDayFrameAndCatchUpZeroGc()
        {
            SimWorld w = SchedulerParityTests.BuildWorld6Nodes(314159UL, 65);
            var s = new SimScheduler(w);

            // Warm up all code paths (JIT, barriers, catch-up, event queue)
            double secPerTick = 1.0 / w.Config.GameMinutesPerSecond;
            for (int i = 0; i < 120; i++)
            {
                s.Frame(secPerTick);
            }
            w.Clock.RequestJump(1440, JumpReason.Rest);
            while (!s.CatchUp(w.Config.CatchUpStepsPerFrame))
            {
            }

            // Measure exact allocations across 1 full game day of Frame() + 24h CatchUp()
            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int i = 0; i < 1440; i++)
            {
                s.Frame(secPerTick);
            }

            w.Clock.RequestJump(1440, JumpReason.Rest);
            while (!s.CatchUp(w.Config.CatchUpStepsPerFrame))
            {
            }

            long after = GC.GetAllocatedBytesForCurrentThread();
            long delta = after - before;
            Check.Eq(delta, 0L, "Hot path (1 day Frame + 24h CatchUp) must allocate 0 bytes, got " + delta);
        }
    }
}

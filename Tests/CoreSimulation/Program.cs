using System;
using System.Diagnostics;

namespace Core.Simulation.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            string filter = null;
            for (int i = 0; i < args.Length; i++)
            {
                if ((args[i] == "-Filter" || args[i] == "--filter") && i + 1 < args.Length)
                {
                    filter = args[i + 1];
                    i++;
                }
            }

            var registry = new TestRegistry();
            SchemaPersistenceTests.Register(registry);
            MathBehaviorTests.Register(registry);
            SchedulerParityTests.Register(registry);
            HeadlessValidatorTests.Register(registry);
            ZeroGcTests.Register(registry);
            SnapshotAndDefeatTests.Register(registry);
            EconomyTests.Register(registry);
            CausalRoutineTests.Register(registry);

            int passed = 0;
            int failed = 0;
            int skipped = 0;
            var sw = new Stopwatch();

            for (int i = 0; i < registry.Tests.Count; i++)
            {
                TestEntry entry = registry.Tests[i];
                if (filter != null && entry.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    skipped++;
                    continue;
                }

                sw.Restart();
                try
                {
                    entry.Fn();
                    sw.Stop();
                    Console.WriteLine("PASS " + entry.Name + " (" + sw.Elapsed.TotalMilliseconds.ToString("F2") + " ms)");
                    passed++;
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    Console.WriteLine("FAIL " + entry.Name + " (" + sw.Elapsed.TotalMilliseconds.ToString("F2") + " ms): " + ex.Message);
                    failed++;
                }
            }

            Console.WriteLine("SUMMARY: passed=" + passed + " failed=" + failed + " skipped=" + skipped + " total=" + registry.Tests.Count);
            return failed;
        }
    }
}

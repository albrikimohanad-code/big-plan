namespace Core.Simulation
{
    public sealed class SimScheduler
    {
        public readonly SimWorld World;
        public readonly EventQueue Events;

        private readonly BarrierSystems _barriers;
        private readonly WorldTravel _travel;
        private LodTier[] _tiers;

        private int _activeNode;
        private long _lastBarrierTick;
        private double _activeAccumSec;
        private double _sameVillageAccumSec;
        private double _backgroundAccumSec;
        private int _bgCursor;
        private int _catchUpCursor;

        public SimScheduler(SimWorld w)
        {
            World = w;
            int maxChars = SimWorld.MaxNodes * SimWorld.SlotsPerPlayableNode;
            int eqCap = maxChars * 8;
            if (eqCap < 4096)
            {
                eqCap = 4096;
            }

            Events = new EventQueue(eqCap);
            _barriers = new BarrierSystems(w);
            _travel = new WorldTravel(SimWorld.MaxNodes);
            _tiers = new LodTier[maxChars];
            _activeNode = 0;
            _lastBarrierTick = w.Clock.Tick;
            _activeAccumSec = 0.0;
            _sameVillageAccumSec = 0.0;
            _backgroundAccumSec = 0.0;
            _bgCursor = 0;
            _catchUpCursor = 0;

            SetActiveNode(0);
        }

        public int ActiveNode
        {
            get { return _activeNode; }
        }

        public int TravelMinutes(int nodeA, int nodeB)
        {
            return _travel.TravelMinutes(World, nodeA, nodeB);
        }

        public void SetActiveNode(int node)
        {
            _activeNode = node;
            int count = World.CharacterCount;
            EnsureTierCapacity(count);
            for (int c = 0; c < count; c++)
            {
                if (World.Characters[c].CurrentNode == node)
                {
                    _tiers[c] = LodTier.SameVillage;
                }
                else
                {
                    _tiers[c] = LodTier.Background;
                }
            }
        }

        public void SetTier(int c, LodTier t)
        {
            if (c < 0)
            {
                return;
            }
            if (c >= _tiers.Length && c < World.CharacterCount)
            {
                EnsureTierCapacity(World.CharacterCount);
            }
            if (c < _tiers.Length)
            {
                _tiers[c] = t;
            }
        }

        public LodTier GetTier(int c)
        {
            if (c >= 0 && c < _tiers.Length)
            {
                return _tiers[c];
            }
            return LodTier.Background;
        }

        private void EnsureTierCapacity(int required)
        {
            if (required <= _tiers.Length)
            {
                return;
            }
            int newLen = _tiers.Length;
            while (newLen < required)
            {
                newLen += SimWorld.SlotsPerPlayableNode * 4;
            }
            var resized = new LodTier[newLen];
            for (int i = 0; i < _tiers.Length; i++)
            {
                resized[i] = _tiers[i];
            }
            _tiers = resized;
        }

        public void Frame(double realSeconds)
        {
            if (World.Clock.InJump)
            {
                CatchUp(World.Config.CatchUpStepsPerFrame);
                return;
            }

            int advanced = World.Clock.Advance(realSeconds, in World.Config);
            if (advanced > 0 && (long)advanced * (long)World.CharacterCount > World.Config.CatchUpStepsPerFrame)
            {
                World.Clock.RequestJump(advanced, JumpReason.None);
                CatchUp(World.Config.CatchUpStepsPerFrame);
                return;
            }
            if (advanced > 0)
            {
                World.Clock.Tick += advanced;
            }
            long targetTick = World.Clock.Tick;

            // Process any crossed hour/day barriers in strict ascending order
            long nextBarrier = NextHourAfter(_lastBarrierTick);
            while (nextBarrier <= targetTick)
            {
                RunBarrierAt(nextBarrier);
                nextBarrier += 60;
            }

            if (advanced <= 0 && realSeconds <= 0.0)
            {
                return;
            }

            // If pending ticks * chars exceeds frame budget, advance via CatchUp-style budget
            long pendingTicks = targetTick - _lastBarrierTick;
            if (pendingTicks > 0 && pendingTicks * (long)World.CharacterCount > World.Config.CatchUpStepsPerFrame)
            {
                AdvanceAllToBudgeted(targetTick, World.Config.CatchUpStepsPerFrame);
                return;
            }

            EnsureTierCapacity(World.CharacterCount);

            _activeAccumSec += realSeconds;
            _sameVillageAccumSec += realSeconds;
            _backgroundAccumSec += realSeconds;

            bool doActive = _activeAccumSec >= World.Config.ActiveIntervalSec;
            bool doSame = _sameVillageAccumSec >= World.Config.SameVillageIntervalSec;
            bool doBg = _backgroundAccumSec >= World.Config.BackgroundIntervalSec;

            if (doActive)
            {
                _activeAccumSec = 0.0;
            }
            if (doSame)
            {
                _sameVillageAccumSec = 0.0;
            }
            if (doBg)
            {
                _backgroundAccumSec = 0.0;
            }

            int charCount = World.CharacterCount;
            if (doActive || doSame)
            {
                for (int c = 0; c < charCount; c++)
                {
                    if (World.Characters[c].Life == (byte)LifeState.Dead)
                    {
                        continue;
                    }
                    LodTier tier = _tiers[c];
                    if ((tier == LodTier.Active && doActive) || (tier == LodTier.SameVillage && doSame))
                    {
                        EnsureAt(c, targetTick);
                    }
                }
            }

            if (doBg && charCount > 0)
            {
                int slice = World.Config.BackgroundSlicePerFrame;
                if (slice < 1)
                {
                    slice = 1;
                }
                int processed = 0;
                int checkedCount = 0;
                while (processed < slice && checkedCount < charCount)
                {
                    int c = _bgCursor;
                    _bgCursor++;
                    if (_bgCursor >= charCount)
                    {
                        _bgCursor = 0;
                    }
                    checkedCount++;

                    if (World.Characters[c].Life == (byte)LifeState.Dead)
                    {
                        continue;
                    }
                    if (_tiers[c] == LodTier.Background)
                    {
                        EnsureAt(c, targetTick);
                        processed++;
                    }
                }
            }
        }

        public bool CatchUp(int maxCharacterSteps)
        {
            if (maxCharacterSteps < 1)
            {
                maxCharacterSteps = 1;
            }

            if (!World.Clock.InJump)
            {
                return true;
            }

            long jumpTarget = World.Clock.JumpTarget;
            int remaining = maxCharacterSteps;
            int charCount = World.CharacterCount;

            while (remaining > 0)
            {
                long nextBarrier = NextHourAfter(_lastBarrierTick);
                long stepTo = nextBarrier <= jumpTarget ? nextBarrier : jumpTarget;

                bool allDone = true;
                int checkedCount = 0;
                while (checkedCount < charCount && remaining > 0)
                {
                    int c = _catchUpCursor;
                    _catchUpCursor++;
                    if (_catchUpCursor >= charCount)
                    {
                        _catchUpCursor = 0;
                    }
                    checkedCount++;

                    ref CharacterRecord ch = ref World.Characters[c];
                    if (ch.Life == (byte)LifeState.Dead)
                    {
                        continue;
                    }

                    if (ch.Life != (byte)LifeState.Dead && ch.LastSimTick < stepTo && remaining > 0)
                    {
                        remaining -= CharacterStepper.StepSpan(World, Events, c, stepTo, remaining);
                    }

                    if (ch.Life != (byte)LifeState.Dead && ch.LastSimTick < stepTo)
                    {
                        allDone = false;
                        // Roll cursor back to revisit this character next frame
                        _catchUpCursor = c;
                        break;
                    }
                }

                if (!allDone)
                {
                    // Check if any char still lags behind stepTo
                    return false;
                }

                // Double check no skipped char before firing barrier
                for (int c = 0; c < charCount; c++)
                {
                    if (World.Characters[c].Life != (byte)LifeState.Dead && World.Characters[c].LastSimTick < stepTo)
                    {
                        _catchUpCursor = c;
                        return false;
                    }
                }

                World.Clock.Tick = stepTo;
                if (stepTo == nextBarrier)
                {
                    ExecuteBarrier(stepTo);
                    _lastBarrierTick = stepTo;
                }

                if (stepTo >= jumpTarget)
                {
                    World.Clock.JumpTarget = 0;
                    World.Clock.Jump = JumpReason.None;
                    _catchUpCursor = 0;
                    return true;
                }
            }

            return false;
        }

        public void EnsureAt(int c, long tick)
        {
            if (c < 0 || c >= World.CharacterCount)
            {
                return;
            }
            long cur = World.Characters[c].LastSimTick;
            if (World.Characters[c].Life != (byte)LifeState.Dead && cur < tick)
            {
                long span = tick - cur;
                while (span > 0 && World.Characters[c].Life != (byte)LifeState.Dead)
                {
                    int chunk = span > int.MaxValue ? int.MaxValue : (int)span;
                    int done = CharacterStepper.StepSpan(World, Events, c, tick, chunk);
                    if (done <= 0)
                    {
                        break;
                    }
                    span -= done;
                }
            }
        }

        public void AdvanceAllTo(long tick)
        {
            int charCount = World.CharacterCount;
            for (int c = 0; c < charCount; c++)
            {
                long cur = World.Characters[c].LastSimTick;
                if (World.Characters[c].Life != (byte)LifeState.Dead && cur < tick)
                {
                    long span = tick - cur;
                    while (span > 0 && World.Characters[c].Life != (byte)LifeState.Dead)
                    {
                        int chunk = span > int.MaxValue ? int.MaxValue : (int)span;
                        int done = CharacterStepper.StepSpan(World, Events, c, tick, chunk);
                        if (done <= 0)
                        {
                            break;
                        }
                        span -= done;
                    }
                }
            }
        }

        private void AdvanceAllToBudgeted(long targetTick, int budget)
        {
            int remaining = budget;
            int charCount = World.CharacterCount;
            for (int i = 0; i < charCount && remaining > 0; i++)
            {
                int c = _catchUpCursor;
                _catchUpCursor++;
                if (_catchUpCursor >= charCount)
                {
                    _catchUpCursor = 0;
                }
                if (World.Characters[c].Life != (byte)LifeState.Dead && World.Characters[c].LastSimTick < targetTick)
                {
                    remaining -= CharacterStepper.StepSpan(World, Events, c, targetTick, remaining);
                }
            }
        }

        private void RunBarrierAt(long barrierTick)
        {
            AdvanceAllTo(barrierTick);
            long savedTick = World.Clock.Tick;
            World.Clock.Tick = barrierTick;
            ExecuteBarrier(barrierTick);
            World.Clock.Tick = savedTick;
            _lastBarrierTick = barrierTick;
        }

        private void ExecuteBarrier(long barrierTick)
        {
            _barriers.Hour(World, Events);
            if ((barrierTick % 1440) == 0)
            {
                _barriers.Day(World, Events);
            }
        }

        private static long NextHourAfter(long tick)
        {
            return ((tick / 60) + 1) * 60;
        }
    }
}

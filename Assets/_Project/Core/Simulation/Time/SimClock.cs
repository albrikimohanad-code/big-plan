namespace Core.Simulation
{
    public struct SimClock
    {
        public long Tick;
        public long JumpTarget;
        public double Accum;
        public float Scale;
        public JumpReason Jump;

        public int Day
        {
            get { return (int)(Tick / 1440L); }
        }

        public int MinuteOfDay
        {
            get
            {
                long m = Tick % 1440L;
                return (int)(m < 0L ? m + 1440L : m);
            }
        }

        public bool InJump
        {
            get { return JumpTarget > Tick; }
        }

        public int Advance(double realSeconds, in SimConfig cfg)
        {
            if (JumpTarget > Tick)
            {
                return 0;
            }

            if (realSeconds <= 0.0 || Scale <= 0f)
            {
                return 0;
            }

            Accum += realSeconds * (double)cfg.GameMinutesPerSecond * (double)Scale;
            int whole = (int)Accum;
            if (whole > 0)
            {
                Accum -= whole;
            }

            return whole;
        }

        public void RequestJump(int minutes, JumpReason r)
        {
            if (minutes <= 0)
            {
                return;
            }

            long target = Tick + minutes;
            if (target > JumpTarget)
            {
                JumpTarget = target;
            }

            Jump = r;
        }
    }
}

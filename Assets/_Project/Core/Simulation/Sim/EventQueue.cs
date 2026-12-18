namespace Core.Simulation
{
    public static class SimEventKind
    {
        public const byte None = 0;
        public const byte CharacterDied = 1;
        public const byte CrimeWitnessed = 2;
        public const byte Gossip = 3;
        public const byte LeadershipLost = 4;
        public const byte GoalCompleted = 5;
        public const byte BetrayalLeak = 6;
    }

    public struct SimEvent
    {
        public long Tick;
        public int SourceId;
        public int LocalSeq;
        public int A;
        public int B;
        public byte Kind;
        public float Value;
    }

    public sealed class EventQueue
    {
        private readonly SimEvent[] _heap;
        private int _count;

        public EventQueue(int capacity)
        {
            if (capacity < 16)
            {
                capacity = 16;
            }
            _heap = new SimEvent[capacity];
            _count = 0;
        }

        public int Count
        {
            get { return _count; }
        }

        public int Capacity
        {
            get { return _heap.Length; }
        }

        public void Clear()
        {
            _count = 0;
        }

        public bool Push(in SimEvent e)
        {
            if (_count >= _heap.Length)
            {
                return false;
            }

            int idx = _count++;
            _heap[idx] = e;
            SiftUp(idx);
            return true;
        }

        public bool TryPopUntil(long tick, out SimEvent e)
        {
            if (_count == 0 || _heap[0].Tick > tick)
            {
                e = default;
                return false;
            }

            e = _heap[0];
            _count--;
            if (_count > 0)
            {
                _heap[0] = _heap[_count];
                SiftDown(0);
            }
            return true;
        }

        private void SiftUp(int idx)
        {
            while (idx > 0)
            {
                int parent = (idx - 1) >> 1;
                if (Compare(in _heap[idx], in _heap[parent]) >= 0)
                {
                    break;
                }
                SimEvent tmp = _heap[idx];
                _heap[idx] = _heap[parent];
                _heap[parent] = tmp;
                idx = parent;
            }
        }

        private void SiftDown(int idx)
        {
            while (true)
            {
                int left = (idx << 1) + 1;
                if (left >= _count)
                {
                    break;
                }
                int right = left + 1;
                int smallest = left;
                if (right < _count && Compare(in _heap[right], in _heap[left]) < 0)
                {
                    smallest = right;
                }
                if (Compare(in _heap[smallest], in _heap[idx]) >= 0)
                {
                    break;
                }
                SimEvent tmp = _heap[idx];
                _heap[idx] = _heap[smallest];
                _heap[smallest] = tmp;
                idx = smallest;
            }
        }

        private static int Compare(in SimEvent a, in SimEvent b)
        {
            if (a.Tick != b.Tick)
            {
                return a.Tick < b.Tick ? -1 : 1;
            }
            if (a.SourceId != b.SourceId)
            {
                return a.SourceId < b.SourceId ? -1 : 1;
            }
            if (a.LocalSeq != b.LocalSeq)
            {
                return a.LocalSeq < b.LocalSeq ? -1 : 1;
            }
            return 0;
        }
    }
}

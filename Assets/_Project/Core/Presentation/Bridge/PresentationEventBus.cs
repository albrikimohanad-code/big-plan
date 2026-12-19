using UnityEngine;

namespace Core.Presentation
{
    public enum GuardAlertState : byte
    {
        Unaware = 0,
        Suspicious = 1,
        ActiveAlert = 2,
        Lockdown = 3
    }

    public enum OrderStatus : byte
    {
        GreenGuaranteed = 0,
        YellowModified = 1,
        RedLocked = 2
    }

    public enum PresentationEventKind : byte
    {
        None = 0,
        NoiseEmitted = 1,
        GuardAlertChanged = 2,
        PartnerCalled = 3,
        WitnessReported = 4,
        LanternToggled = 5,
        ActionCompleted = 6,
        ActionFailed = 7,
        IntelCaptured = 8,
        CompanionDowned = 9,
        CompanionStabilized = 10,
        PlanningModeChanged = 11,
        OrderQueued = 12,
        OrdersExecuted = 13,
        PlayerDefeated = 14,
        InputModeChanged = 15,
        DefeatJumpCompleted = 16,
        SaveCompleted = 17,
        LoadCompleted = 18,
        SaveLoadFailed = 19,
        BreachAdapted = 20,
        TravelStarted = 21,
        TravelCompleted = 22,
        CourierRumorDispatched = 23,
        RestCompleted = 24
    }

    public struct PresentationEvent
    {
        public PresentationEventKind Kind;
        public int ActorCharIdx;
        public int TargetCharIdx;
        public int AuxInt;
        public float Value;
        public Vector3 WorldPos;
        public long SimTick;
    }

    public sealed class PresentationEventBus
    {
        public const int Capacity = 128;

        private readonly PresentationEvent[] _buffer = new PresentationEvent[Capacity];
        private int _head;
        private int _tail;
        private int _count;
        private int _totalPublished;
        private long _droppedCount;

        public int Count
        {
            get { return _count; }
        }

        public int TotalPublished
        {
            get { return _totalPublished; }
        }

        public long DroppedCount
        {
            get { return _droppedCount; }
        }

        public void Publish(in PresentationEvent evt)
        {
            if (_count == Capacity)
            {
                _tail = (_tail + 1) % Capacity;
                _count--;
                _droppedCount++;
            }

            _buffer[_head] = evt;
            _head = (_head + 1) % Capacity;
            _count++;
            _totalPublished++;
        }

        public bool TryDequeue(out PresentationEvent evt)
        {
            if (_count == 0)
            {
                evt = default(PresentationEvent);
                return false;
            }

            evt = _buffer[_tail];
            _tail = (_tail + 1) % Capacity;
            _count--;
            return true;
        }

        public int CopyRecent(PresentationEvent[] destination, int maxCount)
        {
            if (destination == null || maxCount <= 0 || _count == 0)
            {
                return 0;
            }

            int n = _count;
            if (n > maxCount)
            {
                n = maxCount;
            }
            if (n > destination.Length)
            {
                n = destination.Length;
            }

            int start = _head - n;
            if (start < 0)
            {
                start += Capacity;
            }

            for (int i = 0; i < n; i++)
            {
                destination[i] = _buffer[(start + i) % Capacity];
            }

            return n;
        }

        public void Clear()
        {
            _head = 0;
            _tail = 0;
            _count = 0;
        }
    }
}

using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    /// <summary>
    /// Fixed 64-slot ring queue that caps NavMeshAgent.SetDestination calls to at most 3 per frame.
    /// Zero GC allocations during Enqueue and Update.
    /// </summary>
    public sealed class NavPathBudget : MonoBehaviour
    {
        public const int QueueCapacity = 64;
        public const int MaxPerFrame = 3;

        private struct PathRequest
        {
            public NavMeshAgent Agent;
            public Vector3 Destination;
            public bool Valid;
        }

        private readonly PathRequest[] _queue = new PathRequest[QueueCapacity];
        private int _head;
        private int _tail;
        private int _count;
        private int _lastDrainedCount;

        public int PendingCount => _count;
        public int LastDrainedCount => _lastDrainedCount;

        public bool Enqueue(NavMeshAgent agent, Vector3 destination)
        {
            if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
            {
                return false;
            }

            // Coalesce if the same agent already has a pending request.
            for (int i = 0; i < _count; i++)
            {
                int idx = (_head + i) & (QueueCapacity - 1);
                if (_queue[idx].Valid && _queue[idx].Agent == agent)
                {
                    _queue[idx].Destination = destination;
                    return true;
                }
            }

            if (_count >= QueueCapacity)
            {
                return false;
            }

            _queue[_tail].Agent = agent;
            _queue[_tail].Destination = destination;
            _queue[_tail].Valid = true;
            _tail = (_tail + 1) & (QueueCapacity - 1);
            _count++;
            return true;
        }

        public void Clear()
        {
            for (int i = 0; i < QueueCapacity; i++)
            {
                _queue[i].Agent = null;
                _queue[i].Valid = false;
            }

            _head = 0;
            _tail = 0;
            _count = 0;
            _lastDrainedCount = 0;
        }

        public int DrainImmediate(int maxCount)
        {
            int limit = maxCount < MaxPerFrame ? maxCount : MaxPerFrame;
            int drained = 0;

            while (_count > 0 && drained < limit)
            {
                PathRequest req = _queue[_head];
                _queue[_head].Agent = null;
                _queue[_head].Valid = false;
                _head = (_head + 1) & (QueueCapacity - 1);
                _count--;

                if (req.Valid && req.Agent != null && req.Agent.isActiveAndEnabled && req.Agent.isOnNavMesh)
                {
                    req.Agent.SetDestination(req.Destination);
                    drained++;
                }
            }

            _lastDrainedCount = drained;
            return drained;
        }

        private void Update()
        {
            DrainImmediate(MaxPerFrame);
        }
    }
}

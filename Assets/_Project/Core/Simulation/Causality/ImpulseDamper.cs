using System;

namespace Core.Simulation
{
    public sealed class ImpulseDamper
    {
        private readonly int _capacity;
        private readonly int[] _queueChar;
        private readonly int[] _queueDepth;
        private readonly float[] _queueVal;
        private readonly int[] _visitedStamp;
        private int _stamp;

        public ImpulseDamper(int capacity)
        {
            if (capacity < 16)
            {
                capacity = 16;
            }
            _capacity = capacity;
            _queueChar = new int[capacity];
            _queueDepth = new int[capacity];
            _queueVal = new float[capacity];
            _visitedStamp = new int[capacity];
            _stamp = 0;
        }

        public int Propagate(SimWorld w, int sourceChar, float impulse0, out int top1, out int top2)
        {
            top1 = -1;
            top2 = -1;

            if (w == null || sourceChar < 0 || sourceChar >= w.CharacterCount)
            {
                return 0;
            }

            int maxDepth = w.Config.ImpulseMaxDepth;
            if (maxDepth <= 1)
            {
                return 0;
            }

            int nChars = w.CharacterCount;
            if (nChars > _capacity)
            {
                nChars = _capacity;
            }

            _stamp++;
            if (_stamp == int.MaxValue)
            {
                Array.Clear(_visitedStamp, 0, _visitedStamp.Length);
                _stamp = 1;
            }

            float decay = SimMath.Clamp(w.Config.ImpulseDecay, 0f, 1f);
            float top1Mag = 0f;
            float top2Mag = 0f;

            int head = 0;
            int tail = 0;
            _queueChar[tail] = sourceChar;
            _queueDepth[tail] = 0;
            _queueVal[tail] = impulse0;
            tail++;

            if (sourceChar < _visitedStamp.Length)
            {
                _visitedStamp[sourceChar] = _stamp;
            }

            int affected = 0;

            while (head < tail)
            {
                int cur = _queueChar[head];
                int depth = _queueDepth[head];
                float val = _queueVal[head];
                head++;

                int nextDepth = depth + 1;
                if (nextDepth >= maxDepth)
                {
                    continue;
                }

                int begin = w.EdgeBegin(cur);
                int end = w.EdgeEnd(cur);
                for (int e = begin; e < end; e++)
                {
                    ref RelationshipEdge edge = ref w.Edges[e];
                    if (edge.Weight == 0)
                    {
                        continue;
                    }

                    int targetIdx = FindCharIndex(w, edge.TargetId);
                    if (targetIdx < 0 || targetIdx >= nChars)
                    {
                        continue;
                    }

                    if (_visitedStamp[targetIdx] == _stamp)
                    {
                        continue;
                    }

                    if (w.Characters[targetIdx].Life != (byte)LifeState.Alive)
                    {
                        continue;
                    }

                    float nextVal = val * decay * (edge.Weight * 0.01f);
                    float mag = MathF.Abs(nextVal);
                    if (mag < 0.001f)
                    {
                        continue;
                    }

                    _visitedStamp[targetIdx] = _stamp;
                    affected++;

                    if (mag > top1Mag)
                    {
                        top2Mag = top1Mag;
                        top2 = top1;
                        top1Mag = mag;
                        top1 = targetIdx;
                    }
                    else if (mag > top2Mag)
                    {
                        top2Mag = mag;
                        top2 = targetIdx;
                    }

                    if (tail < _capacity && nextDepth + 1 < maxDepth)
                    {
                        _queueChar[tail] = targetIdx;
                        _queueDepth[tail] = nextDepth;
                        _queueVal[tail] = nextVal;
                        tail++;
                    }
                }
            }

            // Drama Cap: only top-2 affected receive major stress/fear reaction
            int cap = w.Config.DramaCap;
            if (cap >= 1 && top1 >= 0)
            {
                ApplyMajorReaction(ref w.Characters[top1], top1Mag);
            }
            if (cap >= 2 && top2 >= 0)
            {
                ApplyMajorReaction(ref w.Characters[top2], top2Mag);
            }

            return affected;
        }

        private static void ApplyMajorReaction(ref CharacterRecord ch, float mag)
        {
            float delta = SimMath.Clamp(mag, 0f, 35f);
            ch.Stress = SimMath.Clamp(ch.Stress + delta, 0f, 100f);
            ch.Fear = SimMath.Clamp(ch.Fear + delta * 0.5f, 0f, 100f);
        }

        private static int FindCharIndex(SimWorld w, int characterId)
        {
            if (characterId >= 0 && characterId < w.CharacterCount && w.Characters[characterId].CharacterId == characterId)
            {
                return characterId;
            }
            for (int i = 0; i < w.CharacterCount; i++)
            {
                if (w.Characters[i].CharacterId == characterId)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}

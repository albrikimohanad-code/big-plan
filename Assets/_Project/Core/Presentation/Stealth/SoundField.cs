using UnityEngine;

namespace Core.Presentation
{
    public enum NoiseKind : byte
    {
        Footstep = 0,
        PebbleOrWhistle = 1,
        Takedown = 2,
        LanternBreak = 3,
        Voice = 4,
        Alarm = 5
    }

    /// <summary>
    /// Zero-GC sound emission & masking hub.
    /// Multiplies base radius by SimBridge.NoiseMul(sourceCharIdx) and by NoiseMaskZone.MaskFactor (0.5f)
    /// when emitted inside an active NoiseMaskZone (Forge, Bell Tower, Storm).
    /// </summary>
    public sealed class SoundField : MonoBehaviour
    {
        public static SoundField Instance { get; private set; }

        public const int MaxGuards = 64;

        private readonly GuardAwarenessController[] _guards = new GuardAwarenessController[MaxGuards];
        private int _guardCount;

        private SimBridge _bridge;

        public float LastEffectiveRadius { get; private set; }
        public bool LastWasMasked { get; private set; }
        public int RegisteredGuardCount => _guardCount;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[SoundField] Duplicate SoundField on " + name);
                return;
            }
            Instance = this;
            _bridge = GetComponent<SimBridge>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetBridge(SimBridge bridge)
        {
            _bridge = bridge;
        }

        public void RegisterGuard(GuardAwarenessController guard)
        {
            if (guard == null || _guardCount >= MaxGuards) return;
            for (int i = 0; i < _guardCount; i++)
            {
                if (_guards[i] == guard) return;
            }
            _guards[_guardCount++] = guard;
        }

        public void UnregisterGuard(GuardAwarenessController guard)
        {
            for (int i = 0; i < _guardCount; i++)
            {
                if (_guards[i] == guard)
                {
                    _guards[i] = _guards[--_guardCount];
                    _guards[_guardCount] = null;
                    return;
                }
            }
        }

        public GuardAwarenessController GetGuard(int index)
        {
            if (index < 0 || index >= _guardCount) return null;
            return _guards[index];
        }

        /// <summary>
        /// Computes effective sound radius (pure query, zero side effects).
        /// </summary>
        public float ComputeEffectiveRadius(Vector3 pos, float baseRadius, int sourceCharIdx, out bool masked)
        {
            float mul = 1f;
            if (_bridge == null) _bridge = SimBridge.Instance;
            if (_bridge != null && sourceCharIdx >= 0)
            {
                mul = _bridge.NoiseMul(sourceCharIdx);
            }

            masked = StealthRegistry.IsPointInNoiseMask(pos, out float maskFactor);
            float effective = baseRadius * mul * (masked ? maskFactor : 1f);
            return effective < 0f ? 0f : effective;
        }

        /// <summary>
        /// Emits a noise pulse and notifies registered guards within the effective radius.
        /// </summary>
        public int EmitNoise(Vector3 pos, float baseRadius, int sourceCharIdx, NoiseKind kind)
        {
            float effectiveRadius = ComputeEffectiveRadius(pos, baseRadius, sourceCharIdx, out bool masked);
            LastEffectiveRadius = effectiveRadius;
            LastWasMasked = masked;

            float rSq = effectiveRadius * effectiveRadius;
            int heardCount = 0;
            bool isDistraction = kind == NoiseKind.PebbleOrWhistle || kind == NoiseKind.Voice;

            for (int i = 0; i < _guardCount; i++)
            {
                GuardAwarenessController g = _guards[i];
                if (g == null || !g.isActiveAndEnabled) continue;
                if (g.Rig != null && (g.Rig.IsUnconscious || g.Rig.IsBound || g.Rig.IsHidden)) continue;

                float dSq = (g.transform.position - pos).sqrMagnitude;
                if (dSq <= rSq)
                {
                    g.OnHearNoise(pos, effectiveRadius, kind, isDistraction);
                    heardCount++;
                }
            }

            if (_bridge != null)
            {
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.NoiseEmitted,
                    ActorCharIdx = sourceCharIdx,
                    TargetCharIdx = heardCount,
                    AuxInt = (int)kind,
                    Value = effectiveRadius,
                    WorldPos = pos,
                    SimTick = _bridge.Clock.Tick
                };
                _bridge.Bus.Publish(in evt);
            }

            return heardCount;
        }
    }
}

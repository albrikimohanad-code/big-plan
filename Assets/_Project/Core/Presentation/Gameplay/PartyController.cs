using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Manages the active field party: Player (slot 0) + up to 2 Companions (slots 1..2).
    /// Handles Tab character switching, 45s companion Dying bleedout timer, and stabilization.
    /// Zero per-frame GC allocations.
    /// </summary>
    public sealed class PartyController : MonoBehaviour
    {
        public const int MaxCompanions = 2;
        public const int MaxPartySize = 1 + MaxCompanions;
        public const float BleedoutDurationSec = 45.0f;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public InputRouter Input;
        public PlayerMotor Motor;
        public CharacterViewPool Pool;
        public SoundField Sound;

        private readonly CharacterViewRig[] _slots = new CharacterViewRig[MaxPartySize];
        private readonly float[] _bleedoutRemaining = new float[MaxPartySize];
        private readonly bool[] _isDowned = new bool[MaxPartySize];
        private readonly bool[] _isDead = new bool[MaxPartySize];
        private int _activeSlot;
        private bool _autoPopulated;

        public int ActiveSlot
        {
            get { return _activeSlot; }
        }

        public CharacterViewRig ActiveRig
        {
            get
            {
                if (_activeSlot >= 0 && _activeSlot < MaxPartySize)
                {
                    return _slots[_activeSlot];
                }
                return null;
            }
        }

        public int ActiveCharIdx
        {
            get
            {
                CharacterViewRig r = ActiveRig;
                return r != null ? r.CharIdx : 0;
            }
        }

        public int PartyCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < MaxPartySize; i++)
                {
                    if (_slots[i] != null) count++;
                }
                return count;
            }
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Input == null) Input = GetComponent<InputRouter>();
            if (Input == null) Input = GetComponentInParent<InputRouter>();

            if (Motor == null) Motor = GetComponent<PlayerMotor>();
            if (Motor == null) Motor = GetComponentInParent<PlayerMotor>();

            if (Pool == null) Pool = GetComponent<CharacterViewPool>();
            if (Pool == null) Pool = GetComponentInParent<CharacterViewPool>();

            if (Sound == null) Sound = GetComponent<SoundField>();
            if (Sound == null) Sound = GetComponentInParent<SoundField>();
            if (Sound == null) Sound = SoundField.Instance;
        }

        private void Start()
        {
            AutoPopulateFromPoolIfNeeded();
        }

        public void AutoPopulateFromPoolIfNeeded()
        {
            if (_autoPopulated || Pool == null || !Pool.IsPrewarmed) return;

            int companionSlot = 1;
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                CharacterViewRig rig = Pool.GetRig(i);
                if (rig == null || !rig.IsActive) continue;

                if (rig.Role == CharacterRole.Player && _slots[0] == null)
                {
                    _slots[0] = rig;
                }
                else if (rig.Role == CharacterRole.Companion && companionSlot < MaxPartySize)
                {
                    if (_slots[companionSlot] == null)
                    {
                        _slots[companionSlot] = rig;
                        companionSlot++;
                    }
                }
            }

            if (_slots[0] != null)
            {
                _autoPopulated = true;
                ApplyActiveControl(_activeSlot);
            }
        }

        public void RegisterPartyMember(int slot, CharacterViewRig rig)
        {
            if (slot < 0 || slot >= MaxPartySize) return;
            _slots[slot] = rig;
            _bleedoutRemaining[slot] = 0f;
            _isDowned[slot] = false;
            _isDead[slot] = false;
            _autoPopulated = true;

            if (slot == _activeSlot && rig != null)
            {
                ApplyActiveControl(slot);
            }
        }

        public CharacterViewRig GetSlotRig(int slot)
        {
            if (slot < 0 || slot >= MaxPartySize) return null;
            return _slots[slot];
        }

        public float GetBleedoutRemaining(int slot)
        {
            if (slot < 0 || slot >= MaxPartySize) return 0f;
            return _bleedoutRemaining[slot];
        }

        public bool IsSlotDowned(int slot)
        {
            if (slot < 0 || slot >= MaxPartySize) return false;
            return _isDowned[slot];
        }

        public bool IsSlotDead(int slot)
        {
            if (slot < 0 || slot >= MaxPartySize) return false;
            return _isDead[slot];
        }

        public int FindSlotByRig(CharacterViewRig rig)
        {
            if (rig == null) return -1;
            for (int i = 0; i < MaxPartySize; i++)
            {
                if (_slots[i] == rig) return i;
            }
            return -1;
        }

        public int FindNearestDyingCompanion(Vector3 worldPos, float maxDist)
        {
            float bestSq = maxDist * maxDist;
            int bestSlot = -1;
            for (int i = 0; i < MaxPartySize; i++)
            {
                if (!_isDowned[i] || _isDead[i] || _slots[i] == null) continue;
                float dSq = (_slots[i].transform.position - worldPos).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    bestSlot = i;
                }
            }
            return bestSlot;
        }

        public bool DownCompanion(int slot)
        {
            if (slot < 0 || slot >= MaxPartySize || _slots[slot] == null || _isDead[slot]) return false;
            if (_isDowned[slot]) return true;

            CharacterViewRig rig = _slots[slot];
            _isDowned[slot] = true;
            _bleedoutRemaining[slot] = BleedoutDurationSec;
            rig.IsDying = true;
            rig.SetPostureVisual(false, true);

            if (Bridge != null && Bridge.IsInitialized)
            {
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.CompanionDowned,
                    ActorCharIdx = rig.CharIdx,
                    TargetCharIdx = slot,
                    AuxInt = slot,
                    Value = BleedoutDurationSec,
                    WorldPos = rig.transform.position,
                    SimTick = Bridge.Clock.Tick
                };
                Bridge.Bus.Publish(in evt);
            }

            if (slot == _activeSlot)
            {
                SwitchToNextAvailable();
            }

            return true;
        }

        public bool StabilizeCompanion(int slot)
        {
            if (slot < 0 || slot >= MaxPartySize || !_isDowned[slot] || _isDead[slot]) return false;

            CharacterViewRig rig = _slots[slot];
            _isDowned[slot] = false;
            _bleedoutRemaining[slot] = 0f;
            if (rig != null)
            {
                rig.IsDying = false;
                rig.IsUnconscious = false;
                rig.SetPostureVisual(false, false);
            }

            if (Bridge != null && Bridge.IsInitialized)
            {
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.CompanionStabilized,
                    ActorCharIdx = ActiveCharIdx,
                    TargetCharIdx = rig != null ? rig.CharIdx : -1,
                    AuxInt = slot,
                    Value = 0f,
                    WorldPos = rig != null ? rig.transform.position : Vector3.zero,
                    SimTick = Bridge.Clock.Tick
                };
                Bridge.Bus.Publish(in evt);
            }

            return true;
        }

        public bool SwitchToSlot(int slot)
        {
            if (slot < 0 || slot >= MaxPartySize) return false;
            if (_slots[slot] == null || _isDowned[slot] || _isDead[slot]) return false;
            _activeSlot = slot;
            ApplyActiveControl(slot);
            return true;
        }

        public bool RecruitRig(CharacterViewRig rig, out int assignedSlot)
        {
            assignedSlot = -1;
            if (rig == null || !rig.IsActive || rig.IsUnconscious || rig.IsDying) return false;
            for (int i = 0; i < MaxPartySize; i++)
            {
                if (_slots[i] == rig)
                {
                    assignedSlot = i;
                    return false; // Already in party
                }
            }

            // Fill free companion slot first, otherwise replace slot 2 (keeping slot 0 player).
            int target = -1;
            for (int i = 1; i < MaxPartySize; i++)
            {
                if (_slots[i] == null || _isDead[i])
                {
                    target = i;
                    break;
                }
            }
            if (target < 0) target = MaxPartySize - 1;

            CharacterViewRig previous = _slots[target];
            if (previous != null && previous.Role == CharacterRole.Companion)
            {
                previous.Role = CharacterRole.Civilian;
            }

            rig.Role = CharacterRole.Companion;
            _slots[target] = rig;
            _isDowned[target] = false;
            _isDead[target] = false;
            _bleedoutRemaining[target] = 0f;
            assignedSlot = target;
            return true;
        }

        public bool SwitchToNextAvailable()
        {
            for (int offset = 1; offset <= MaxPartySize; offset++)
            {
                int next = (_activeSlot + offset) % MaxPartySize;
                if (_slots[next] != null && !_isDowned[next] && !_isDead[next])
                {
                    _activeSlot = next;
                    ApplyActiveControl(next);
                    return true;
                }
            }
            return false;
        }

        private void ApplyActiveControl(int slot)
        {
            CharacterViewRig rig = _slots[slot];
            if (rig == null) return;

            if (Motor != null)
            {
                Motor.SetControlledTarget(rig.transform);
            }

            if (Sound == null) Sound = SoundField.Instance;
            if (Sound != null)
            {
                int guardCount = Sound.RegisteredGuardCount;
                for (int i = 0; i < guardCount; i++)
                {
                    GuardAwarenessController g = Sound.GetGuard(i);
                    if (g != null)
                    {
                        g.SetPlayerTarget(rig.transform);
                    }
                }
            }
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (!_autoPopulated) AutoPopulateFromPoolIfNeeded();

            if (Input != null && Input.Mode == InputMode.GameplayDirect && Input.SwitchCharacterPressed)
            {
                SwitchToNextAvailable();
            }

            float dt = Bridge != null ? Bridge.EffectiveDt(Time.unscaledDeltaTime) : Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            for (int i = 0; i < MaxPartySize; i++)
            {
                if (!_isDowned[i] || _isDead[i]) continue;

                _bleedoutRemaining[i] -= dt;
                if (_bleedoutRemaining[i] <= 0f)
                {
                    _bleedoutRemaining[i] = 0f;
                    _isDowned[i] = false;
                    _isDead[i] = true;
                    CharacterViewRig rig = _slots[i];
                    if (rig != null)
                    {
                        rig.IsDying = false;
                        rig.IsUnconscious = true;
                        rig.SetPostureVisual(false, true);
                    }
                }
            }
        }
    }
}

using Core.Data;
using Core.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    public enum GuardArchetype : byte
    {
        Regular = 0,
        Armored = 1,
        Lookout = 2,
        Officer = 3
    }

    /// <summary>
    /// 4-state guard awareness controller (Unaware -> Suspicious -> ActiveAlert -> Lockdown).
    /// - Enforces 2-distract partner call within 18m (resets after 90s uninterrupted Unaware).
    /// - Reports witnessed player identity to SimBridge.CommandReportWitness on ActiveAlert.
    /// - Escalates to Lockdown after >8s ActiveAlert or >=2 alerted guards.
    /// - Uses EffectiveDt = unscaledDeltaTime * bridge.TimeScale (zero Time.timeScale writes).
    /// </summary>
    public sealed class GuardAwarenessController : MonoBehaviour
    {
        public const float DistractResetSeconds = 90.0f;
        public const float PartnerCallRadius = 18.0f;
        public const float LockdownShoutRadius = 24.0f;
        public const float OfficerShoutRadius = 32.0f;
        public const float AlarmSeekRadius = 35.0f;
        public const int PartnerCallThreshold = 2;
        public const float LockdownDelaySeconds = 8.0f;
        public const float LoseSightSearchSeconds = 11.0f;
        public const float LockdownDurationSeconds = 18.0f;
        public const float OvershootDistance = 4.0f;
        public const float PauseLookDuration = 2.4f;
        public const float LocalSearchRadius = 7.0f;
        public const int MaxLocalSearchPoints = 2;
        public const float CatchRadius = 1.65f;
        public const float FarFillSeconds = 1.6f;
        public const int CurfewStartMinute = 1380; // 23:00
        public const int CurfewEndMinute = 300;    // 05:00

        // Shared village hostility gate (zero GC, zero extra MonoBehaviour).
        private static float _wantedTimer;
        private static string _wantedReason = string.Empty;
        private static float _disguiseTimer;
        private static int _lastHostilityTickFrame = -1;

        public static bool IsPlayerWanted => _wantedTimer > 0f;
        public static float WantedSecondsRemaining => _wantedTimer;
        public static bool IsPlayerDisguised => _disguiseTimer > 0f;
        public static string WantedReason => _wantedReason;

        public static void MarkWanted(float seconds, string reason)
        {
            if (seconds > _wantedTimer) _wantedTimer = seconds;
            _wantedReason = string.IsNullOrEmpty(reason) ? "Crime" : reason;
            _disguiseTimer = 0f;
        }

        public static void GrantDisguise(float seconds)
        {
            if (seconds > _disguiseTimer) _disguiseTimer = seconds;
        }

        public static void ClearWanted()
        {
            _wantedTimer = 0f;
            _wantedReason = string.Empty;
            _disguiseTimer = 0f;
        }

        public static bool IsCurfewActive(SimBridge bridge)
        {
            if (bridge == null || !bridge.IsInitialized) return false;
            int m = bridge.MinuteOfDay;
            return m >= CurfewStartMinute || m < CurfewEndMinute;
        }

        public static bool ShouldTreatPlayerAsHostile(GuardAwarenessController guard, Vector3 playerPos, SimBridge bridge)
        {
            if (guard != null && guard.State != GuardAlertState.Unaware) return true;
            if (_wantedTimer > 0f) return true;
            if (_disguiseTimer > 0f) return false;
            if (StealthRegistry.IsPointRestricted(playerPos)) return true;
            if (IsCurfewActive(bridge)) return true;
            return false;
        }

        public static string GetHostilityStatusLabel(Vector3 playerPos, SimBridge bridge)
        {
            if (_wantedTimer > 0f) return "WANTED (" + _wantedReason + ")";
            if (_disguiseTimer > 0f) return "DISGUISED";
            if (StealthRegistry.IsPointRestricted(playerPos)) return "TRESPASSING";
            if (IsCurfewActive(bridge)) return "CURFEW";
            return string.Empty;
        }

        private enum SearchSubState : byte
        {
            None = 0,
            MoveToLastKnown = 1,
            Overshoot = 2,
            PauseAndLook = 3,
            LocalRandomSearch = 4
        }

        public CharacterViewRig Rig;
        public VisionConeSensor Sensor;
        public int GuardCharIdx = -1;
        public bool IsArmored;
        public GuardArchetype Archetype = GuardArchetype.Regular;
        public Vector3[] PatrolWaypoints;
        private AlarmNode _seekingAlarm;

        [Header("Runtime State (Read-Only Debug)")]
        [SerializeField] private GuardAlertState _state = GuardAlertState.Unaware;
        [SerializeField] private int _distractCount;
        [SerializeField] private float _unawareTimer;
        [SerializeField] private float _suspicionMeter;
        [SerializeField] private float _activeAlertTimer;
        [SerializeField] private float _timeSinceSawPlayer;
        [SerializeField] private float _lockdownTimer;
        [SerializeField] private float _verbalLockTimer;
        [SerializeField] private bool _witnessReported;
        [SerializeField] private bool _partnerCalledForStreak;
        [SerializeField] private int _patrolIndex;

        [SerializeField] private SimBridge _bridge;
        [SerializeField] private NavPathBudget _pathBudget;
        [SerializeField] private SoundField _soundField;
        [SerializeField] private GreyboxMaterialPalette _palette;
        [SerializeField] private Transform _playerTarget;
        [SerializeField] private CharacterViewRig _playerRig;
        private Vector3 _lastInvestigatePos;
        private bool _hasInvestigateTarget;
        private Vector3 _lastKnownPlayerPos;
        private Vector3 _lastSeenMoveDir;
        private bool _hasLastKnownPlayerPos;
        private bool _sawPlayerThisTick;
        private SearchSubState _searchSubState;
        private float _searchPhaseTimer;
        private int _searchPointsVisited;
        private Vector3 _searchTargetPos;
        private float _lookBaseYaw;
        private uint _searchRng = 0x9E3779B9u;

        public GuardAlertState State => _state;
        public int DistractCount => _distractCount;
        public float SuspicionMeter => _suspicionMeter;
        public float ActiveAlertTimer => _activeAlertTimer;
        public bool WitnessReported => _witnessReported;
        public bool PartnerCalledForStreak => _partnerCalledForStreak;
        public bool IsVerbalLocked => _verbalLockTimer > 0f;

        public void Initialize(
            CharacterViewRig rig,
            VisionConeSensor sensor,
            SimBridge bridge,
            NavPathBudget pathBudget,
            SoundField soundField,
            GreyboxMaterialPalette palette,
            Transform playerTarget,
            int guardCharIdx,
            bool isArmored,
            Vector3[] patrolWaypoints)
        {
            Rig = rig;
            Sensor = sensor;
            _bridge = bridge;
            _pathBudget = pathBudget;
            _soundField = soundField;
            _palette = palette;
            _playerTarget = playerTarget;
            if (playerTarget != null) _playerRig = playerTarget.GetComponent<CharacterViewRig>();
            GuardCharIdx = guardCharIdx;
            IsArmored = isArmored;
            Archetype = isArmored ? GuardArchetype.Armored : GuardArchetype.Regular;
            PatrolWaypoints = patrolWaypoints;

            ApplyArchetypeTuning();

            if (Rig != null)
            {
                Rig.IsArmored = isArmored;
                Rig.AlertState = _state;
                Rig.ApplyPaletteMaterial(_palette);
            }

            if (_soundField != null)
            {
                _soundField.RegisterGuard(this);
            }
        }

        public void SetArchetype(GuardArchetype archetype)
        {
            Archetype = archetype;
            if (archetype == GuardArchetype.Armored) IsArmored = true;
            if (Rig != null) Rig.IsArmored = IsArmored;
            ApplyArchetypeTuning();
        }

        public float EffectiveShoutRadius()
        {
            return Archetype == GuardArchetype.Officer ? OfficerShoutRadius : LockdownShoutRadius;
        }

        public float EffectiveFarFillSeconds()
        {
            return Archetype == GuardArchetype.Lookout ? 1.0f : FarFillSeconds;
        }

        private void ApplyArchetypeTuning()
        {
            if (Sensor == null) return;
            if (Archetype == GuardArchetype.Lookout)
            {
                Sensor.FarRange = 18.0f;
                Sensor.FarHalfAngle = 28.0f;
            }
            else if (Archetype == GuardArchetype.Officer)
            {
                Sensor.FarRange = 15.0f;
                Sensor.FarHalfAngle = 38.0f;
            }
        }

        public void SetPlayerTarget(Transform playerTarget)
        {
            _playerTarget = playerTarget;
            _playerRig = playerTarget != null ? playerTarget.GetComponent<CharacterViewRig>() : null;
        }

        private void Awake()
        {
            if (Rig == null) Rig = GetComponent<CharacterViewRig>();
            if (Sensor == null) Sensor = GetComponent<VisionConeSensor>();
        }

        private void OnEnable()
        {
            if (_soundField == null) _soundField = SoundField.Instance;
            if (_soundField != null) _soundField.RegisterGuard(this);
        }

        private void OnDisable()
        {
            if (_soundField != null) _soundField.UnregisterGuard(this);
        }

        private void Update()
        {
            if (_bridge == null) _bridge = SimBridge.Instance;
            float dt = _bridge != null ? _bridge.EffectiveDt(Time.unscaledDeltaTime) : Time.unscaledDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            TickAwareness(dt);
        }

        public void TickAwareness(float dt)
        {
            if (Rig != null && (Rig.IsUnconscious || Rig.IsBound || Rig.IsHidden))
            {
                if (Sensor != null && Sensor.ConesVisible) Sensor.ConesVisible = false;
                return;
            }

            if (Sensor != null && !Sensor.ConesVisible)
            {
                Sensor.ConesVisible = true;
            }

            if (_lastHostilityTickFrame != Time.frameCount)
            {
                _lastHostilityTickFrame = Time.frameCount;
                if (_wantedTimer > 0f)
                {
                    _wantedTimer -= dt;
                    if (_wantedTimer <= 0f)
                    {
                        _wantedTimer = 0f;
                        _wantedReason = string.Empty;
                    }
                }
                if (_disguiseTimer > 0f)
                {
                    _disguiseTimer -= dt;
                    if (_disguiseTimer < 0f) _disguiseTimer = 0f;
                }
            }

            if (_verbalLockTimer > 0f)
            {
                _verbalLockTimer -= dt;
                if (_verbalLockTimer < 0f) _verbalLockTimer = 0f;
            }

            // Detect player via dual-depth vision cone, gated by real hostility context
            // (already alerted, Wanted for crime, RestrictedZone trespassing, or Night Curfew).
            VisionDetectionResult sight = VisionDetectionResult.None;
            if (Sensor != null && _playerTarget != null && ShouldTreatPlayerAsHostile(this, _playerTarget.position, _bridge))
            {
                bool playerCrouched = _playerRig != null && _playerRig.IsCrouched;
                bool playerInShadow = StealthRegistry.IsPointInShadow(_playerTarget.position);
                sight = Sensor.EvaluateTarget(_playerTarget.position, playerCrouched, playerInShadow);

                // Crowd blend masks Unaware identity when >= 3 civilians stand within 3.5m inside a CrowdZone.
                if (_state == GuardAlertState.Unaware && sight == VisionDetectionResult.Far && IsTargetCrowdBlended(_playerTarget.position))
                {
                    sight = VisionDetectionResult.None;
                }
            }

            _sawPlayerThisTick = (sight != VisionDetectionResult.None) && _playerTarget != null;

            if (sight == VisionDetectionResult.Near)
            {
                RecordPlayerSighting(_playerTarget.position);
                _lastInvestigatePos = _playerTarget.position;
                _hasInvestigateTarget = true;
                _timeSinceSawPlayer = 0f;
                _lockdownTimer = 0f;
                _searchSubState = SearchSubState.None;
                _suspicionMeter = 1f;
                TransitionTo(GuardAlertState.ActiveAlert, true);
            }
            else if (sight == VisionDetectionResult.Far)
            {
                RecordPlayerSighting(_playerTarget.position);
                _lastInvestigatePos = _playerTarget.position;
                _hasInvestigateTarget = true;
                _timeSinceSawPlayer = 0f;
                _searchSubState = SearchSubState.None;
                if (_state == GuardAlertState.Lockdown) _lockdownTimer = 0f;
                _suspicionMeter = Mathf.Min(1f, _suspicionMeter + dt / EffectiveFarFillSeconds());
                if (_state == GuardAlertState.Unaware)
                {
                    TransitionTo(GuardAlertState.Suspicious, false);
                }
                else if (_state == GuardAlertState.Suspicious && _suspicionMeter >= 1f)
                {
                    TransitionTo(GuardAlertState.ActiveAlert, true);
                }
            }
            else
            {
                _suspicionMeter = Mathf.Max(0f, _suspicionMeter - dt * 0.2f);
            }

            // Check extinguished lanterns within sight range.
            if (_state == GuardAlertState.Unaware)
            {
                CheckLanternAnomalies();
            }

            // State-specific timers.
            switch (_state)
            {
                case GuardAlertState.Unaware:
                    _unawareTimer += dt;
                    if (_unawareTimer >= DistractResetSeconds)
                    {
                        _distractCount = 0;
                        _partnerCalledForStreak = false;
                        _unawareTimer = 0f;
                    }
                    StepPatrol();
                    break;

                case GuardAlertState.Suspicious:
                    _unawareTimer = 0f;
                    if (_hasInvestigateTarget && _verbalLockTimer <= 0f)
                    {
                        QueueMove(_lastInvestigatePos);
                        _hasInvestigateTarget = false;
                    }
                    else if (_suspicionMeter <= 0.01f && ArrivedAtDestination())
                    {
                        TransitionTo(GuardAlertState.Unaware, false);
                    }
                    break;

                case GuardAlertState.ActiveAlert:
                    _unawareTimer = 0f;
                    _activeAlertTimer += dt;
                    if (_sawPlayerThisTick && _playerTarget != null)
                    {
                        _timeSinceSawPlayer = 0f;
                        _searchSubState = SearchSubState.None;
                        RecordPlayerSighting(_playerTarget.position);
                        QueueMove(_playerTarget.position);
                        if ((_playerTarget.position - transform.position).sqrMagnitude <= CatchRadius * CatchRadius)
                        {
                            TriggerPlayerCatch();
                        }
                    }
                    else
                    {
                        _timeSinceSawPlayer += dt;
                        bool finishedSearch = StepLostSightSearch(dt);
                        if (finishedSearch || _timeSinceSawPlayer >= LoseSightSearchSeconds)
                        {
                            _searchSubState = SearchSubState.None;
                            _activeAlertTimer = 0f;
                            _suspicionMeter = 0.25f;
                            TransitionTo(GuardAlertState.Suspicious, false);
                            break;
                        }
                    }

                    if ((_activeAlertTimer > LockdownDelaySeconds && _timeSinceSawPlayer < 2.0f) || CountAlertedGuards() >= 2)
                    {
                        Vector3 alertPos = _hasLastKnownPlayerPos ? _lastKnownPlayerPos : transform.position;
                        TransitionTo(GuardAlertState.Lockdown, false);
                        EscalateVillageToLockdown(alertPos);
                    }
                    break;

                case GuardAlertState.Lockdown:
                    _unawareTimer = 0f;
                    if (_sawPlayerThisTick && _playerTarget != null)
                    {
                        _lockdownTimer = 0f;
                        _timeSinceSawPlayer = 0f;
                        _searchSubState = SearchSubState.None;
                        RecordPlayerSighting(_playerTarget.position);
                        QueueMove(_playerTarget.position);
                        if ((_playerTarget.position - transform.position).sqrMagnitude <= CatchRadius * CatchRadius)
                        {
                            TriggerPlayerCatch();
                        }
                    }
                    else
                    {
                        _lockdownTimer += dt;
                        _timeSinceSawPlayer += dt;
                        bool finishedSearch = StepLostSightSearch(dt);
                        if (finishedSearch || _lockdownTimer >= LockdownDurationSeconds)
                        {
                            _searchSubState = SearchSubState.None;
                            _lockdownTimer = 0f;
                            _activeAlertTimer = 0f;
                            _suspicionMeter = 0.25f;
                            TransitionTo(GuardAlertState.Suspicious, false);
                        }
                    }
                    break;
            }
        }

        public void OnHearNoise(Vector3 pos, float effectiveRadius, NoiseKind kind, bool countsAsDistraction)
        {
            if (Rig != null && (Rig.IsUnconscious || Rig.IsBound || Rig.IsHidden)) return;
            // Ignore a guard's own Alarm shout pulse.
            if (kind == NoiseKind.Alarm && (pos - transform.position).sqrMagnitude < 0.04f) return;

            _lastInvestigatePos = pos;
            _hasInvestigateTarget = true;
            _unawareTimer = 0f;

            // Only player-origin distractions advance the 2-distract partner call streak (never guard shouts).
            if (countsAsDistraction && kind != NoiseKind.Alarm)
            {
                RegisterDistraction(pos);
            }

            if (_state == GuardAlertState.Unaware)
            {
                TransitionTo(GuardAlertState.Suspicious, false);
            }
            else if (kind != NoiseKind.Alarm || _searchSubState == SearchSubState.None)
            {
                QueueMove(pos);
            }
        }

        public void ApplyVerbalDistract(Transform speaker, float lockSeconds)
        {
            if (Rig != null && (Rig.IsUnconscious || Rig.IsBound || Rig.IsHidden)) return;
            if (_state != GuardAlertState.Unaware) return;

            _verbalLockTimer = lockSeconds;
            _unawareTimer = 0f;

            if (speaker != null)
            {
                Vector3 dir = speaker.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(dir.normalized);
                }
                RegisterDistraction(speaker.position);
            }
            else
            {
                RegisterDistraction(transform.position);
            }
        }

        public void OnFailedArmoredTakedown(Vector3 attackerPos)
        {
            _lastInvestigatePos = attackerPos;
            _lastKnownPlayerPos = attackerPos;
            _hasInvestigateTarget = true;
            _hasLastKnownPlayerPos = true;
            _timeSinceSawPlayer = 0f;
            _suspicionMeter = 1f;
            TransitionTo(GuardAlertState.ActiveAlert, true);
        }

        public void OnPartnerCallReceived(Vector3 investigatePos)
        {
            if (Rig != null && (Rig.IsUnconscious || Rig.IsBound || Rig.IsHidden)) return;
            _lastInvestigatePos = investigatePos;
            _hasInvestigateTarget = true;
            _unawareTimer = 0f;
            if (_state == GuardAlertState.Unaware)
            {
                TransitionTo(GuardAlertState.Suspicious, false);
            }
        }

        public void ForceAlertState(GuardAlertState newState, bool reportWitness)
        {
            TransitionTo(newState, reportWitness);
        }

        public void ForceLockdownAt(Vector3 lastKnownPos)
        {
            _lastKnownPlayerPos = lastKnownPos;
            _hasLastKnownPlayerPos = true;
            _lastInvestigatePos = lastKnownPos;
            _hasInvestigateTarget = true;
            _lockdownTimer = 0f;
            _timeSinceSawPlayer = 0f;
            _searchSubState = SearchSubState.None;
            TransitionTo(GuardAlertState.Lockdown, false);
        }

        /// <summary>
        /// Clears alert/lockdown memory after a 12-24h defeat recovery time jump so guards
        /// do not chase the respawned player across the map immediately.
        /// </summary>
        public void ResetAwarenessAfterTimeJump()
        {
            ClearWanted();
            _suspicionMeter = 0f;
            _activeAlertTimer = 0f;
            _timeSinceSawPlayer = 0f;
            _lockdownTimer = 0f;
            _unawareTimer = 0f;
            _verbalLockTimer = 0f;
            _distractCount = 0;
            _partnerCalledForStreak = false;
            _witnessReported = false;
            _hasInvestigateTarget = false;
            _hasLastKnownPlayerPos = false;
            _sawPlayerThisTick = false;
            _lastSeenMoveDir = Vector3.zero;
            _searchSubState = SearchSubState.None;
            _searchPhaseTimer = 0f;
            _searchPointsVisited = 0;
            _seekingAlarm = null;

            TransitionTo(GuardAlertState.Unaware, false);

            if (Rig != null && Rig.NavAgent != null && Rig.NavAgent.isActiveAndEnabled && Rig.NavAgent.isOnNavMesh)
            {
                Rig.NavAgent.ResetPath();
            }
        }

        private void RegisterDistraction(Vector3 targetPos)
        {
            _distractCount++;
            if (_distractCount >= PartnerCallThreshold && !_partnerCalledForStreak)
            {
                _partnerCalledForStreak = true;
                CallNearestPartner(targetPos);
            }
        }

        private bool CallNearestPartner(Vector3 targetPos)
        {
            if (_soundField == null) _soundField = SoundField.Instance;
            if (_soundField == null) return false;

            // Physical shout radius attenuated by NoiseMaskZone (Forge, Bell Tower, etc.).
            float effectiveRadius = _soundField.ComputeEffectiveRadius(transform.position, PartnerCallRadius, GuardCharIdx, out _);
            float bestSq = effectiveRadius * effectiveRadius;
            GuardAwarenessController best = null;
            int count = _soundField.RegisteredGuardCount;

            for (int i = 0; i < count; i++)
            {
                GuardAwarenessController other = _soundField.GetGuard(i);
                if (other == null || other == this || !other.isActiveAndEnabled) continue;
                if (other.State != GuardAlertState.Unaware) continue;
                if (other.Rig != null && (other.Rig.IsUnconscious || other.Rig.IsBound || other.Rig.IsHidden)) continue;

                float dSq = (other.transform.position - transform.position).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = other;
                }
            }

            if (best == null) return false;

            // Emit Alarm pulse so nearby guards hear the shout without triggering recursive distraction streaks.
            _soundField.EmitNoise(transform.position, PartnerCallRadius, GuardCharIdx, NoiseKind.Alarm);
            best.OnPartnerCallReceived(targetPos);

            if (_bridge != null)
            {
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.PartnerCalled,
                    ActorCharIdx = GuardCharIdx,
                    TargetCharIdx = best.GuardCharIdx,
                    AuxInt = _distractCount,
                    Value = Mathf.Sqrt(bestSq),
                    WorldPos = targetPos,
                    SimTick = _bridge.Clock.Tick
                };
                _bridge.Bus.Publish(in evt);
            }

            return true;
        }

        private void TransitionTo(GuardAlertState next, bool reportWitness)
        {
            if (_state != next)
            {
                GuardAlertState prev = _state;
                _state = next;

                if (next == GuardAlertState.ActiveAlert)
                {
                    _activeAlertTimer = 0f;
                    _timeSinceSawPlayer = 0f;
                }
                else if (next == GuardAlertState.Lockdown)
                {
                    _lockdownTimer = 0f;
                }

                if (Rig != null)
                {
                    Rig.AlertState = next;
                    Rig.ApplyPaletteMaterial(_palette);
                }

                if (_bridge != null)
                {
                    PresentationEvent evt = new PresentationEvent
                    {
                        Kind = PresentationEventKind.GuardAlertChanged,
                        ActorCharIdx = GuardCharIdx,
                        TargetCharIdx = (int)next,
                        AuxInt = (int)prev,
                        Value = _suspicionMeter,
                        WorldPos = transform.position,
                        SimTick = _bridge.Clock.Tick
                    };
                    _bridge.Bus.Publish(in evt);
                }
            }

            if (reportWitness && !_witnessReported && _bridge != null)
            {
                _witnessReported = true;
                Vec4f ethics = new Vec4f(-0.4f, 0.2f, -0.5f, 0.0f);
                _bridge.CommandReportWitness(GuardCharIdx >= 0 ? GuardCharIdx : 0, in ethics, 1.0f, 0.8f, true);
            }
        }

        private void CheckLanternAnomalies()
        {
            for (int i = 0; i < StealthRegistry.LanternCount; i++)
            {
                LanternNode lantern = StealthRegistry.Lanterns[i];
                if (lantern == null || !lantern.AnomalyFlagged || lantern.IsLit) continue;
                float dSq = (lantern.transform.position - transform.position).sqrMagnitude;
                if (dSq <= 10f * 10f)
                {
                    lantern.ClearAnomaly();
                    _lastInvestigatePos = lantern.transform.position;
                    _hasInvestigateTarget = true;
                    TransitionTo(GuardAlertState.Suspicious, false);
                    return;
                }
            }
        }

        private bool IsTargetCrowdBlended(Vector3 pos)
        {
            if (!StealthRegistry.IsPointInCrowdZone(pos)) return false;
            CharacterViewPool pool = GetComponentInParent<CharacterViewPool>();
            if (pool == null) return false;
            return pool.CountCiviliansNear(pos, 3.5f) >= 3;
        }

        private int CountAlertedGuards()
        {
            if (_soundField == null) return _state >= GuardAlertState.ActiveAlert ? 1 : 0;
            int alerted = 0;
            int n = _soundField.RegisteredGuardCount;
            for (int i = 0; i < n; i++)
            {
                GuardAwarenessController g = _soundField.GetGuard(i);
                if (g != null && g.State >= GuardAlertState.ActiveAlert) alerted++;
            }
            return alerted;
        }

        private void EscalateVillageToLockdown(Vector3 lastKnownPos)
        {
            if (_soundField == null) _soundField = SoundField.Instance;
            if (_soundField == null) return;

            float baseShout = EffectiveShoutRadius();
            float effectiveRadius = _soundField.ComputeEffectiveRadius(transform.position, baseShout, GuardCharIdx, out _);
            float rSq = effectiveRadius * effectiveRadius;
            _soundField.EmitNoise(transform.position, baseShout, GuardCharIdx, NoiseKind.Alarm);

            int heardCount = 0;
            int n = _soundField.RegisteredGuardCount;
            for (int i = 0; i < n; i++)
            {
                GuardAwarenessController g = _soundField.GetGuard(i);
                if (g == null || g == this) continue;
                if (g.Rig != null && (g.Rig.IsUnconscious || g.Rig.IsBound || g.Rig.IsHidden)) continue;
                if ((g.transform.position - transform.position).sqrMagnitude <= rSq)
                {
                    heardCount++;
                    if (g.State != GuardAlertState.Lockdown)
                    {
                        g.ForceLockdownAt(lastKnownPos);
                    }
                }
            }

            // If no partner was inside shout range, sprint toward the nearest usable AlarmNode within 35m.
            if (heardCount == 0 && StealthRegistry.AlarmCount > 0)
            {
                AlarmNode alarm = StealthRegistry.FindNearestAlarm(transform.position, AlarmSeekRadius, true);
                if (alarm != null)
                {
                    _seekingAlarm = alarm;
                    QueueMove(alarm.transform.position);
                    if ((alarm.transform.position - transform.position).sqrMagnitude <= AlarmNode.RingRange * AlarmNode.RingRange)
                    {
                        if (alarm.TryRing(_soundField, GuardCharIdx))
                        {
                            _seekingAlarm = null;
                        }
                    }
                }
            }
        }

        private void RecordPlayerSighting(Vector3 worldPos)
        {
            if (_hasLastKnownPlayerPos)
            {
                Vector3 delta = worldPos - _lastKnownPlayerPos;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.01f)
                {
                    _lastSeenMoveDir = delta.normalized;
                }
            }
            _lastKnownPlayerPos = worldPos;
            _hasLastKnownPlayerPos = true;
        }

        /// <summary>
        /// Realistic lost-sight sequence: MoveToLastKnown -> Overshoot -> PauseAndLook -> LocalRandomSearch.
        /// Returns true once the local search finishes.
        /// </summary>
        private bool StepLostSightSearch(float dt)
        {
            if (!_hasLastKnownPlayerPos)
            {
                return true;
            }

            if (_searchSubState == SearchSubState.None)
            {
                _searchSubState = SearchSubState.MoveToLastKnown;
                _searchPhaseTimer = 0f;
                _searchPointsVisited = 0;
                _searchTargetPos = _lastKnownPlayerPos;
                QueueMove(_searchTargetPos);
            }

            _searchPhaseTimer += dt;

            switch (_searchSubState)
            {
                case SearchSubState.MoveToLastKnown:
                    if (_seekingAlarm != null)
                    {
                        if (!_seekingAlarm.IsUsable)
                        {
                            _seekingAlarm = null;
                        }
                        else if ((_seekingAlarm.transform.position - transform.position).sqrMagnitude <= AlarmNode.RingRange * AlarmNode.RingRange)
                        {
                            _seekingAlarm.TryRing(_soundField, GuardCharIdx);
                            _seekingAlarm = null;
                        }
                        else
                        {
                            QueueMove(_seekingAlarm.transform.position);
                            break;
                        }
                    }
                    if (ArrivedAtDestination() || _searchPhaseTimer >= 4.5f)
                    {
                        if (_lastSeenMoveDir.sqrMagnitude > 0.25f)
                        {
                            Vector3 candidate = _lastKnownPlayerPos + _lastSeenMoveDir * OvershootDistance;
                            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3.0f, NavMesh.AllAreas))
                            {
                                _searchSubState = SearchSubState.Overshoot;
                                _searchPhaseTimer = 0f;
                                _searchTargetPos = hit.position;
                                QueueMove(_searchTargetPos);
                                break;
                            }
                        }
                        EnterPauseAndLook();
                    }
                    break;

                case SearchSubState.Overshoot:
                    if (ArrivedAtDestination() || _searchPhaseTimer >= 2.5f)
                    {
                        EnterPauseAndLook();
                    }
                    break;

                case SearchSubState.PauseAndLook:
                    float sweepYaw = Mathf.Sin((_searchPhaseTimer / PauseLookDuration) * Mathf.PI * 2f) * 55f;
                    transform.rotation = Quaternion.Euler(0f, _lookBaseYaw + sweepYaw, 0f);
                    if (_searchPhaseTimer >= PauseLookDuration)
                    {
                        if (_searchPointsVisited < MaxLocalSearchPoints && TryPickLocalSearchPoint(out Vector3 pt))
                        {
                            _searchPointsVisited++;
                            _searchSubState = SearchSubState.LocalRandomSearch;
                            _searchPhaseTimer = 0f;
                            _searchTargetPos = pt;
                            QueueMove(pt);
                        }
                        else
                        {
                            return true;
                        }
                    }
                    break;

                case SearchSubState.LocalRandomSearch:
                    if (ArrivedAtDestination() || _searchPhaseTimer >= 3.2f)
                    {
                        EnterPauseAndLook();
                    }
                    break;
            }

            return false;
        }

        private void EnterPauseAndLook()
        {
            _searchSubState = SearchSubState.PauseAndLook;
            _searchPhaseTimer = 0f;
            _lookBaseYaw = transform.eulerAngles.y;
            if (Rig != null && Rig.NavAgent != null && Rig.NavAgent.isActiveAndEnabled && Rig.NavAgent.isOnNavMesh)
            {
                Rig.NavAgent.ResetPath();
            }
        }

        private bool TryPickLocalSearchPoint(out Vector3 result)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float angle = NextUnitFloat() * Mathf.PI * 2f;
                float radius = 3.5f + NextUnitFloat() * (LocalSearchRadius - 3.5f);
                Vector3 candidate = _lastKnownPlayerPos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    result = hit.position;
                    return true;
                }
            }
            result = _lastKnownPlayerPos;
            return false;
        }

        private float NextUnitFloat()
        {
            uint x = _searchRng == 0u ? (uint)(GuardCharIdx + 17) * 0x9E3779B9u : _searchRng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _searchRng = x;
            return (x & 0x00FFFFFFu) / 16777216f;
        }

        private void TriggerPlayerCatch()
        {
            if (_bridge != null)
            {
                int byId = Rig != null ? Rig.EntityId : GuardCharIdx;
                _bridge.CommandDefeat(BreachKind.Night, 0, byId);
            }
        }

        private void StepPatrol()
        {
            if (_verbalLockTimer > 0f || PatrolWaypoints == null || PatrolWaypoints.Length == 0) return;
            if (!ArrivedAtDestination()) return;

            // Follow autonomous Ruler/Officer PatrolDirective when urgency is elevated.
            if (_bridge != null && _bridge.IsInitialized && _bridge.ActiveNodeIndex >= 0)
            {
                ref readonly WorldNodeRecord node = ref _bridge.GetActiveNode();
                if (node.PatrolIssuerId >= 0 && node.UnpaidDays < 2)
                {
                    if (TryGetDirectiveWorldPoint(node.PatrolZone, _patrolIndex, out Vector3 cmdPos))
                    {
                        _patrolIndex++;
                        QueueMove(cmdPos);
                        return;
                    }
                }
            }

            Vector3 next = PatrolWaypoints[_patrolIndex % PatrolWaypoints.Length];
            _patrolIndex = (_patrolIndex + 1) % PatrolWaypoints.Length;
            QueueMove(next);
        }

        private bool TryGetDirectiveWorldPoint(int zoneId, int step, out Vector3 pos)
        {
            for (int i = 0; i < ActivityRegistry.ZoneCount; i++)
            {
                ActivityZone z = ActivityRegistry.Zones[i];
                if (z != null && z.SimZoneId == zoneId)
                {
                    float ang = ((step + GuardCharIdx) & 3) * (Mathf.PI * 0.5f);
                    pos = z.transform.position + new Vector3(Mathf.Cos(ang) * 3.5f, 0f, Mathf.Sin(ang) * 3.5f);
                    return true;
                }
            }
            pos = Vector3.zero;
            return false;
        }

        private void QueueMove(Vector3 dest)
        {
            if (Rig == null || Rig.NavAgent == null || !Rig.NavAgent.isActiveAndEnabled) return;
            if (_pathBudget != null)
            {
                _pathBudget.Enqueue(Rig.NavAgent, dest);
            }
            else if (Rig.NavAgent.isOnNavMesh)
            {
                Rig.NavAgent.SetDestination(dest);
            }
        }

        private bool ArrivedAtDestination()
        {
            if (Rig == null || Rig.NavAgent == null || !Rig.NavAgent.isActiveAndEnabled || !Rig.NavAgent.isOnNavMesh)
            {
                return true;
            }
            if (Rig.NavAgent.pathPending) return false;
            return Rig.NavAgent.remainingDistance <= Rig.NavAgent.stoppingDistance + 0.3f;
        }
    }
}

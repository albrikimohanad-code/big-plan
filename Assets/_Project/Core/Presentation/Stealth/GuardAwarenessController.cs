using Core.Data;
using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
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
        public const int PartnerCallThreshold = 2;
        public const float LockdownDelaySeconds = 8.0f;
        public const float CatchRadius = 1.65f;
        public const float FarFillSeconds = 1.6f;

        public CharacterViewRig Rig;
        public VisionConeSensor Sensor;
        public int GuardCharIdx = -1;
        public bool IsArmored;
        public Vector3[] PatrolWaypoints;

        [Header("Runtime State (Read-Only Debug)")]
        [SerializeField] private GuardAlertState _state = GuardAlertState.Unaware;
        [SerializeField] private int _distractCount;
        [SerializeField] private float _unawareTimer;
        [SerializeField] private float _suspicionMeter;
        [SerializeField] private float _activeAlertTimer;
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
            PatrolWaypoints = patrolWaypoints;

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

            if (_verbalLockTimer > 0f)
            {
                _verbalLockTimer -= dt;
                if (_verbalLockTimer < 0f) _verbalLockTimer = 0f;
            }

            // Detect player via dual-depth vision cone.
            VisionDetectionResult sight = VisionDetectionResult.None;
            if (Sensor != null && _playerTarget != null)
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

            if (sight == VisionDetectionResult.Near)
            {
                _lastInvestigatePos = _playerTarget.position;
                _hasInvestigateTarget = true;
                _suspicionMeter = 1f;
                TransitionTo(GuardAlertState.ActiveAlert, true);
            }
            else if (sight == VisionDetectionResult.Far)
            {
                _lastInvestigatePos = _playerTarget.position;
                _hasInvestigateTarget = true;
                _suspicionMeter = Mathf.Min(1f, _suspicionMeter + dt / FarFillSeconds);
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
                    if (_playerTarget != null)
                    {
                        QueueMove(_playerTarget.position);
                        if ((_playerTarget.position - transform.position).sqrMagnitude <= CatchRadius * CatchRadius)
                        {
                            TriggerPlayerCatch();
                        }
                    }

                    if (_activeAlertTimer > LockdownDelaySeconds || CountAlertedGuards() >= 2)
                    {
                        TransitionTo(GuardAlertState.Lockdown, false);
                        EscalateVillageToLockdown();
                    }
                    break;

                case GuardAlertState.Lockdown:
                    _unawareTimer = 0f;
                    if (_playerTarget != null)
                    {
                        QueueMove(_playerTarget.position);
                        if ((_playerTarget.position - transform.position).sqrMagnitude <= CatchRadius * CatchRadius)
                        {
                            TriggerPlayerCatch();
                        }
                    }
                    break;
            }
        }

        public void OnHearNoise(Vector3 pos, float effectiveRadius, NoiseKind kind, bool countsAsDistraction)
        {
            if (Rig != null && (Rig.IsUnconscious || Rig.IsBound || Rig.IsHidden)) return;

            _lastInvestigatePos = pos;
            _hasInvestigateTarget = true;
            _unawareTimer = 0f;

            if (countsAsDistraction)
            {
                RegisterDistraction(pos);
            }

            if (_state == GuardAlertState.Unaware)
            {
                TransitionTo(GuardAlertState.Suspicious, false);
            }
            else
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
            _hasInvestigateTarget = true;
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

            float bestSq = PartnerCallRadius * PartnerCallRadius;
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

        private void EscalateVillageToLockdown()
        {
            if (_soundField == null) return;
            int n = _soundField.RegisteredGuardCount;
            for (int i = 0; i < n; i++)
            {
                GuardAwarenessController g = _soundField.GetGuard(i);
                if (g != null && g.State != GuardAlertState.Lockdown)
                {
                    g.ForceAlertState(GuardAlertState.Lockdown, false);
                }
            }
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

            Vector3 next = PatrolWaypoints[_patrolIndex % PatrolWaypoints.Length];
            _patrolIndex = (_patrolIndex + 1) % PatrolWaypoints.Length;
            QueueMove(next);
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

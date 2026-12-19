using Core.Data;
using Core.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    public enum CivilianActivity : byte
    {
        Resting = 0,
        Working = 1,
        Errand = 2,
        Socializing = 3,
        Panicked = 4,
        BlockedGoal = 5
    }

    /// <summary>
    /// Drives visible daily routine movement, shared-material state markers, and sweeping
    /// Directional Light rotation from SimClock.MinuteOfDay with zero per-frame allocations.
    /// Auto-added onto CoreSystems by VillageLiveSyncController.Awake() if absent.
    /// </summary>
    public sealed class VillageLifePresenter : MonoBehaviour
    {
        private const int MaxEnqueuesPerFrame = 2;
        private const int MaxPendingBudgetThreshold = 32;
        private const float BaseQuadScale = 0.24f;
        private const float NavSampleRadius = 3.5f;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public CharacterViewPool Pool;
        public VillageLiveSyncController SyncController;
        public NavPathBudget PathBudget;
        public GreyboxMaterialPalette Palette;
        public Camera MainCam;
        public Light SunLight;

        private Vector3 _marketPos;
        private Vector3 _forgePos;
        private Vector3 _wellPos;
        private Vector3 _homeCenter;
        private float _homeRingRadius = 15f;
        private bool _landmarksInitialized;

        private readonly float[] _nextRoutineTime = new float[CharacterViewPool.Capacity];
        private readonly CivilianActivity[] _activities = new CivilianActivity[CharacterViewPool.Capacity];
        private readonly float[] _markerPhase = new float[CharacterViewPool.Capacity];
        private readonly Vector3[] _lastTarget = new Vector3[CharacterViewPool.Capacity];
        private readonly bool[] _hasTarget = new bool[CharacterViewPool.Capacity];

        private float _lastSunMinute = -999f;
        private int _activeCivilianCount;
        private int _movingCivilianCount;

        public int ActiveCivilianCount
        {
            get { return _activeCivilianCount; }
        }

        public int MovingCivilianCount
        {
            get { return _movingCivilianCount; }
        }

        public CivilianActivity GetActivityForSlot(int poolSlot)
        {
            if (poolSlot < 0 || poolSlot >= CharacterViewPool.Capacity)
            {
                return CivilianActivity.Resting;
            }
            return _activities[poolSlot];
        }

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Pool == null) Pool = GetComponent<CharacterViewPool>();
            if (Pool == null) Pool = GetComponentInParent<CharacterViewPool>();

            if (SyncController == null) SyncController = GetComponent<VillageLiveSyncController>();
            if (SyncController == null) SyncController = GetComponentInParent<VillageLiveSyncController>();

            if (PathBudget == null) PathBudget = GetComponent<NavPathBudget>();
            if (PathBudget == null) PathBudget = GetComponentInParent<NavPathBudget>();

            if (MainCam == null) MainCam = Camera.main;

            if (Palette == null && SyncController != null) Palette = SyncController.Palette;
            if (Palette == null && Pool != null) Palette = Pool.Palette;
            if (Palette == null && Bridge != null) Palette = Bridge.MaterialPalette;

            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                _nextRoutineTime[i] = 0.08f + (i % 16) * 0.14f;
                _markerPhase[i] = (i * 0.73f) % (Mathf.PI * 2f);
                _activities[i] = CivilianActivity.Resting;
                _hasTarget[i] = false;
            }
        }

        private void Start()
        {
            CacheSunLight();
            CacheLandmarks();
            UpdateSunRotation(true);
        }

        private void CacheSunLight()
        {
            if (SunLight != null)
            {
                return;
            }

            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
            {
                SunLight = RenderSettings.sun;
                return;
            }

            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    SunLight = lights[i];
                    return;
                }
            }
        }

        private void CacheLandmarks()
        {
            if (_landmarksInitialized)
            {
                return;
            }

            float clamp = VillageLiveSyncController.ActivePlayableHalfExtent;

            // Homes ring center from RecoveryAnchor positions if present.
            RecoveryAnchor[] anchors = FindObjectsByType<RecoveryAnchor>(FindObjectsInactive.Exclude);
            if (anchors != null && anchors.Length > 0)
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int i = 0; i < anchors.Length; i++)
                {
                    if (anchors[i] != null)
                    {
                        sum += anchors[i].transform.position;
                        count++;
                    }
                }
                _homeCenter = count > 0 ? (sum / count) : Vector3.zero;
            }
            else
            {
                _homeCenter = Vector3.zero;
            }
            _homeCenter.y = 0f;
            _homeRingRadius = Mathf.Clamp(clamp * 0.68f, 12f, Mathf.Max(18f, clamp * 0.85f));

            // Market / Plaza from CrowdZones if present.
            if (StealthRegistry.CrowdCount > 0)
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int i = 0; i < StealthRegistry.CrowdCount; i++)
                {
                    CrowdZone cz = StealthRegistry.Crowds[i];
                    if (cz != null)
                    {
                        sum += cz.transform.position;
                        count++;
                    }
                }
                _marketPos = count > 0 ? (sum / count) : Vector3.zero;
            }
            else
            {
                _marketPos = new Vector3(0f, 0f, 0f);
            }
            _marketPos.y = 0f;

            // Forge / Work from first active NoiseMaskZone.
            if (StealthRegistry.NoiseMaskCount > 0 && StealthRegistry.NoiseMasks[0] != null)
            {
                _forgePos = StealthRegistry.NoiseMasks[0].transform.position;
            }
            else
            {
                _forgePos = new Vector3(-clamp * 0.42f, 0f, clamp * 0.34f);
            }
            _forgePos.y = 0f;

            // Well / Water opposite Forge or near outer lantern cluster.
            if (StealthRegistry.LanternCount >= 2 && StealthRegistry.Lanterns[0] != null && StealthRegistry.Lanterns[1] != null)
            {
                Vector3 lPos = (StealthRegistry.Lanterns[0].transform.position + StealthRegistry.Lanterns[1].transform.position) * 0.5f;
                Vector3 away = _marketPos - _forgePos;
                away.y = 0f;
                if (away.sqrMagnitude > 1f)
                {
                    away.Normalize();
                    _wellPos = _marketPos + away * (clamp * 0.36f);
                }
                else
                {
                    _wellPos = lPos;
                }
            }
            else
            {
                _wellPos = new Vector3(clamp * 0.40f, 0f, -clamp * 0.28f);
            }
            _wellPos.y = 0f;

            _landmarksInitialized = true;
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized || Pool == null)
            {
                return;
            }

            if (MainCam == null)
            {
                MainCam = Camera.main;
            }

            if (Palette == null)
            {
                Palette = SyncController != null && SyncController.Palette != null
                    ? SyncController.Palette
                    : (Pool.Palette != null ? Pool.Palette : Bridge.MaterialPalette);
            }

            if (!_landmarksInitialized)
            {
                CacheLandmarks();
            }

            UpdateSunRotation(false);

            bool planning = Bridge.IsPlanningMode;
            float now = Time.unscaledTime;
            int minuteOfDay = Bridge.MinuteOfDay;
            int simCount = Bridge.CharacterCount;
            Quaternion camRot = MainCam != null ? MainCam.transform.rotation : Quaternion.identity;
            float speedScale = planning ? 0f : Mathf.Clamp(1f + Mathf.Log10(Mathf.Max(1f, Bridge.DebugTimeMultiplier)) * 0.35f, 1f, 2.0f);

            int activeCivs = 0;
            int movingCivs = 0;
            int enqueuedThisFrame = 0;
            bool canEnqueue = !planning && PathBudget != null && PathBudget.PendingCount < MaxPendingBudgetThreshold;

            for (int s = 0; s < CharacterViewPool.Capacity; s++)
            {
                CharacterViewRig rig = Pool.GetRig(s);
                if (rig == null || !rig.IsActive || rig.Role != CharacterRole.Civilian)
                {
                    continue;
                }

                if (rig.IsHidden || rig.IsUnconscious || rig.IsBound || rig.IsDying)
                {
                    if (rig.StateQuadRenderer != null && rig.StateQuadRenderer.enabled)
                    {
                        rig.StateQuadRenderer.enabled = false;
                    }
                    continue;
                }

                int charIdx = rig.CharIdx;
                if (charIdx < 0 || charIdx >= simCount)
                {
                    continue;
                }

                ref readonly CharacterRecord ch = ref Bridge.GetCharacter(charIdx);
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive)
                {
                    continue;
                }

                activeCivs++;
                ref readonly BlockedGoal goal = ref Bridge.GetGoal(charIdx);
                CivilianActivity act = ClassifyActivity(charIdx, minuteOfDay, in ch, in goal);
                _activities[s] = act;

                NavMeshAgent agent = rig.NavAgent;
                if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
                {
                    float desiredSpeed = GetSpeedForActivity(act) * (planning ? 0f : speedScale);
                    if (Mathf.Abs(agent.speed - desiredSpeed) > 0.05f)
                    {
                        agent.speed = desiredSpeed;
                    }

                    bool isMoving = agent.velocity.sqrMagnitude > 0.04f || (agent.hasPath && agent.remainingDistance > 0.45f);
                    if (isMoving)
                    {
                        movingCivs++;
                    }

                    if (canEnqueue && enqueuedThisFrame < MaxEnqueuesPerFrame && !rig.IsConversing && now >= _nextRoutineTime[s])
                    {
                        Vector3 dest = PickRoutineDestination(charIdx, s, act, minuteOfDay, now);
                        float distSqr = (_hasTarget[s] ? (dest - _lastTarget[s]).sqrMagnitude : 99f);
                        bool arrived = !agent.hasPath || agent.remainingDistance <= 0.75f;

                        if (arrived || distSqr > 1.5f)
                        {
                            if (NavMesh.SamplePosition(dest, out NavMeshHit hit, NavSampleRadius, NavMesh.AllAreas))
                            {
                                dest = hit.position;
                            }
                            if (PathBudget.Enqueue(agent, dest))
                            {
                                _lastTarget[s] = dest;
                                _hasTarget[s] = true;
                                enqueuedThisFrame++;
                            }
                        }

                        float cooldown = GetRepathCooldown(act, charIdx);
                        _nextRoutineTime[s] = now + cooldown;
                    }
                }

                UpdateStateMarker(s, rig, act, now, camRot);
            }

            _activeCivilianCount = activeCivs;
            _movingCivilianCount = movingCivs;
        }

        private void UpdateSunRotation(bool force)
        {
            if (SunLight == null || Bridge == null || !Bridge.IsInitialized)
            {
                return;
            }

            float minuteFloat = Bridge.MinuteOfDay + Mathf.Clamp01((float)Bridge.Clock.Accum);
            if (!force && Mathf.Abs(minuteFloat - _lastSunMinute) < 0.05f)
            {
                return;
            }

            _lastSunMinute = minuteFloat;
            float pitch = Bridge.CurrentSunAngle();
            float yaw = -30f + (minuteFloat / 1440f) * 360f;
            SunLight.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        private static CivilianActivity ClassifyActivity(int charIdx, int minuteOfDay, in CharacterRecord ch, in BlockedGoal goal)
        {
            if (ch.Fear >= 45f || ch.Stress >= 68f)
            {
                return CivilianActivity.Panicked;
            }

            if (goal.GoalDefId >= 0 && goal.Status == (byte)GoalStatus.Blocked)
            {
                return CivilianActivity.BlockedGoal;
            }

            if (ch.Thirst >= 55f || ch.Hunger >= 55f)
            {
                return CivilianActivity.Errand;
            }

            // Deterministic per-character schedule phase shift so the village moves cohesively yet organically.
            int bucket = (charIdx * 7 + (minuteOfDay / 90)) & 15;

            if (minuteOfDay >= 1320 || minuteOfDay < 330)
            {
                // Night: mostly resting homeward, with a visible minority patrolling/running errands so frame 0 feels alive.
                if (bucket < 9) return CivilianActivity.Resting;
                if (bucket < 13) return CivilianActivity.Errand;
                return CivilianActivity.Socializing;
            }

            if (minuteOfDay < 480)
            {
                // Dawn: waking up and heading out.
                if (bucket < 5) return CivilianActivity.Errand;
                if (bucket < 11) return CivilianActivity.Working;
                return CivilianActivity.Socializing;
            }

            if (minuteOfDay < 720)
            {
                // Morning: peak work & market errands.
                if (bucket < 9) return CivilianActivity.Working;
                if (bucket < 13) return CivilianActivity.Errand;
                return CivilianActivity.Socializing;
            }

            if (minuteOfDay < 840)
            {
                // Midday: lunch errands and socializing.
                if (bucket < 6) return CivilianActivity.Errand;
                if (bucket < 12) return CivilianActivity.Socializing;
                return CivilianActivity.Working;
            }

            if (minuteOfDay < 1080)
            {
                // Afternoon: work resumes.
                if (bucket < 8) return CivilianActivity.Working;
                if (bucket < 12) return CivilianActivity.Errand;
                return CivilianActivity.Socializing;
            }

            // Evening (18:00-22:00): social gathering then drifting home.
            if (bucket < 7) return CivilianActivity.Socializing;
            if (bucket < 11) return CivilianActivity.Errand;
            return CivilianActivity.Resting;
        }

        private Vector3 PickRoutineDestination(int charIdx, int slot, CivilianActivity act, int minuteOfDay, float now)
        {
            int step = Mathf.FloorToInt(now * 0.25f) + (minuteOfDay / 30);
            float angle = ((charIdx * 137.508f) + step * 47f) * Mathf.Deg2Rad;
            float jitter = 2.0f + ((charIdx * 19 + slot * 7 + step) % 6) * 0.75f;

            Vector3 anchor;
            switch (act)
            {
                case CivilianActivity.Working:
                    anchor = _forgePos;
                    break;
                case CivilianActivity.Errand:
                    anchor = ((charIdx + step) & 1) == 0 ? _wellPos : _marketPos;
                    jitter *= 1.15f;
                    break;
                case CivilianActivity.Socializing:
                    anchor = _marketPos;
                    jitter = 2.5f + ((charIdx * 13 + step) % 7) * 0.9f;
                    break;
                case CivilianActivity.Panicked:
                    anchor = ((charIdx + step) & 1) == 0 ? _homeCenter : _marketPos;
                    jitter = _homeRingRadius * 0.85f;
                    break;
                case CivilianActivity.BlockedGoal:
                    anchor = (charIdx % 3 == 0) ? _forgePos : ((charIdx % 3 == 1) ? _marketPos : _wellPos);
                    jitter = 4.5f;
                    break;
                default: // Resting (homes perimeter ring)
                    float homeAngle = (charIdx * 137.508f) * Mathf.Deg2Rad;
                    anchor = _homeCenter + new Vector3(Mathf.Cos(homeAngle) * _homeRingRadius, 0f, Mathf.Sin(homeAngle) * _homeRingRadius);
                    jitter = 1.8f;
                    break;
            }

            Vector3 candidate = anchor + new Vector3(Mathf.Cos(angle) * jitter, 0f, Mathf.Sin(angle) * jitter);
            candidate.x = Mathf.Clamp(candidate.x, VillageLiveSyncController.ActivePlayableMinX, VillageLiveSyncController.ActivePlayableMaxX);
            candidate.y = 0f;
            candidate.z = Mathf.Clamp(candidate.z, VillageLiveSyncController.ActivePlayableMinZ, VillageLiveSyncController.ActivePlayableMaxZ);
            return candidate;
        }

        private static float GetSpeedForActivity(CivilianActivity act)
        {
            switch (act)
            {
                case CivilianActivity.Panicked: return 2.75f;
                case CivilianActivity.Working: return 1.70f;
                case CivilianActivity.Errand: return 1.85f;
                case CivilianActivity.BlockedGoal: return 1.30f;
                case CivilianActivity.Socializing: return 1.25f;
                default: return 1.05f;
            }
        }

        private static float GetRepathCooldown(CivilianActivity act, int charIdx)
        {
            float stagger = (charIdx % 7) * 0.45f;
            switch (act)
            {
                case CivilianActivity.Panicked: return 2.2f + stagger * 0.5f;
                case CivilianActivity.Errand: return 4.8f + stagger;
                case CivilianActivity.Working: return 6.0f + stagger;
                case CivilianActivity.BlockedGoal: return 3.6f + stagger;
                case CivilianActivity.Socializing: return 5.5f + stagger;
                default: return 7.5f + stagger;
            }
        }

        private void UpdateStateMarker(int slot, CharacterViewRig rig, CivilianActivity act, float now, Quaternion camRot)
        {
            MeshRenderer qr = rig.StateQuadRenderer;
            if (qr == null)
            {
                return;
            }

            if (act == CivilianActivity.Resting || Palette == null)
            {
                if (qr.enabled)
                {
                    qr.enabled = false;
                }
                return;
            }

            Material mat = GetMarkerMaterial(act);
            if (mat == null)
            {
                if (qr.enabled)
                {
                    qr.enabled = false;
                }
                return;
            }

            if (!qr.enabled)
            {
                qr.enabled = true;
            }
            if (qr.sharedMaterial != mat)
            {
                qr.sharedMaterial = mat;
            }

            float p = _markerPhase[slot];
            float scale = BaseQuadScale;
            float zRot = 0f;

            switch (act)
            {
                case CivilianActivity.Panicked:
                    scale = 0.34f + 0.10f * Mathf.Abs(Mathf.Sin(now * 6.5f + p));
                    zRot = Mathf.Sin(now * 10f + p) * 18f;
                    break;
                case CivilianActivity.BlockedGoal:
                    scale = 0.28f + 0.05f * Mathf.Sin(now * 3.5f + p);
                    zRot = 45f;
                    break;
                case CivilianActivity.Working:
                    scale = 0.19f + 0.025f * Mathf.Sin(now * 2.2f + p);
                    zRot = 45f;
                    break;
                case CivilianActivity.Errand:
                    scale = 0.18f;
                    zRot = 0f;
                    break;
                case CivilianActivity.Socializing:
                    scale = 0.20f + 0.03f * Mathf.Sin(now * 1.8f + p);
                    zRot = 0f;
                    break;
            }

            Transform qt = qr.transform;
            qt.localScale = new Vector3(scale, scale, scale);
            qt.rotation = camRot * Quaternion.Euler(0f, 0f, zRot);
        }

        private Material GetMarkerMaterial(CivilianActivity act)
        {
            switch (act)
            {
                case CivilianActivity.Panicked:
                    return Palette.GuardAlert != null ? Palette.GuardAlert : Palette.PreviewRed;
                case CivilianActivity.BlockedGoal:
                    return Palette.GuardSuspicious != null ? Palette.GuardSuspicious : Palette.PreviewYellow;
                case CivilianActivity.Working:
                    return Palette.PreviewGreen != null ? Palette.PreviewGreen : Palette.Companion;
                case CivilianActivity.Errand:
                    return Palette.LanternOn != null ? Palette.LanternOn : Palette.PreviewYellow;
                case CivilianActivity.Socializing:
                    return Palette.Companion != null ? Palette.Companion : Palette.PreviewGreen;
                default:
                    return null;
            }
        }
    }
}

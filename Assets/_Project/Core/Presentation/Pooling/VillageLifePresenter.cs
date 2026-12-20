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
    /// Pure read-only visual presenter mirroring Core.Simulation state directly.
    /// Zero fake movement, zero random warps, zero parallel family assignments, zero sim writes.
    /// Drives day/night Directional Light rotation and overhead state markers from real
    /// CharacterRecord.CurrentAction, Fear, Hunger, Thirst, FamilyId, and BlockedGoal.
    /// </summary>
    public sealed class VillageLifePresenter : MonoBehaviour
    {
        private const float BaseQuadScale = 0.24f;

        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public CharacterViewPool Pool;
        public VillageLiveSyncController SyncController;
        public GreyboxMaterialPalette Palette;
        public Camera MainCam;
        public Light SunLight;

        private readonly CivilianActivity[] _activities = new CivilianActivity[CharacterViewPool.Capacity];
        private readonly float[] _markerPhase = new float[CharacterViewPool.Capacity];
        private readonly GameObject[] _carryDots = new GameObject[CharacterViewPool.Capacity];
        private readonly Renderer[] _carryRenderers = new Renderer[CharacterViewPool.Capacity];
        private readonly Vector3[] _bodyRestPos = new Vector3[CharacterViewPool.Capacity];
        private readonly Quaternion[] _bodyRestRot = new Quaternion[CharacterViewPool.Capacity];
        private readonly bool[] _hasBodyRest = new bool[CharacterViewPool.Capacity];
        private readonly bool[] _wasWorking = new bool[CharacterViewPool.Capacity];
        private Material[] _zoneCarryMats;
        private bool _carryMatsCached;

        private float _lastSunMinute = -999f;
        private int _activeCivilianCount;
        private int _movingCivilianCount;
        private int _workingVisualCount;

        public int AssignedFamilyCount => SimZones.FamilyCount;
        public int ActiveCivilianCount => _activeCivilianCount;
        public int MovingCivilianCount => _movingCivilianCount;
        public int WorkingVisualCount => _workingVisualCount;

        public int GetFamilyIdForSlot(int poolSlot)
        {
            if (Bridge == null || !Bridge.IsInitialized || Pool == null) return 0;
            CharacterViewRig rig = Pool.GetRig(poolSlot);
            if (rig == null || !rig.IsActive || rig.CharIdx < 0 || rig.CharIdx >= Bridge.CharacterCount) return 0;
            return Bridge.GetCharacter(rig.CharIdx).FamilyId;
        }

        public ActionId GetActionForSlot(int poolSlot)
        {
            if (Bridge == null || !Bridge.IsInitialized || Pool == null) return ActionId.Idle;
            CharacterViewRig rig = Pool.GetRig(poolSlot);
            if (rig == null || !rig.IsActive || rig.CharIdx < 0 || rig.CharIdx >= Bridge.CharacterCount) return ActionId.Idle;
            return (ActionId)Bridge.GetCharacter(rig.CharIdx).CurrentAction;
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

            if (MainCam == null) MainCam = Camera.main;

            if (Palette == null && Pool != null) Palette = Pool.Palette;
            if (Palette == null && SyncController != null) Palette = SyncController.Palette;
            if (Palette == null && Bridge != null) Palette = Bridge.MaterialPalette;

            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                _markerPhase[i] = (i * 0.73f) % (Mathf.PI * 2f);
                _activities[i] = CivilianActivity.Resting;
            }

            ResolveSunLight();
        }

        private void Start()
        {
            ResolveSunLight();
            UpdateSunRotation(true);
        }

        private void ResolveSunLight()
        {
            if (SunLight != null)
            {
                return;
            }

            if (RenderSettings.sun != null)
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

        private void UpdateSunRotation(bool force)
        {
            if (Bridge == null || !Bridge.IsInitialized)
            {
                return;
            }
            if (SunLight == null)
            {
                ResolveSunLight();
                if (SunLight == null)
                {
                    return;
                }
            }

            float minute = Bridge.MinuteOfDay;
            if (!force && Mathf.Abs(minute - _lastSunMinute) < 0.25f)
            {
                return;
            }
            _lastSunMinute = minute;

            float angle = Bridge.CurrentSunAngle();
            SunLight.transform.rotation = Quaternion.Euler(angle, -35f, 0f);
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
                Palette = (SyncController != null && SyncController.Palette != null)
                    ? SyncController.Palette
                    : (Pool.Palette != null ? Pool.Palette : Bridge.MaterialPalette);
            }

            UpdateSunRotation(false);

            float now = Time.unscaledTime;
            int simCount = Bridge.CharacterCount;
            Quaternion camRot = MainCam != null ? MainCam.transform.rotation : Quaternion.identity;

            int activeCivs = 0;
            int movingCivs = 0;
            int workingVisuals = 0;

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
                    UpdateWorkAnimation(s, rig, false, now);
                    if (_carryDots[s] != null && _carryDots[s].activeSelf) _carryDots[s].SetActive(false);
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
                    UpdateWorkAnimation(s, rig, false, now);
                    if (_carryDots[s] != null && _carryDots[s].activeSelf) _carryDots[s].SetActive(false);
                    continue;
                }

                activeCivs++;
                // Ruler scale cue inside the Manor (shrinks back under LeadershipVacuum).
                bool isRuler = ch.Profession == (byte)ProfessionId.Ruler && Bridge.GetActiveNode().VacuumMinutes == 0;
                float wantScale = isRuler ? 1.15f : 1.0f;
                if (Mathf.Abs(rig.transform.localScale.y - wantScale) > 0.02f)
                {
                    rig.transform.localScale = new Vector3(wantScale, wantScale, wantScale);
                }

                NavMeshAgent agent = rig.NavAgent;
                if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
                {
                    if (agent.velocity.sqrMagnitude > 0.04f || (agent.hasPath && agent.remainingDistance > 0.35f))
                    {
                        movingCivs++;
                    }
                }

                // Strictly mirror simulation truth — zero fake visual override.
                bool isWorking = ch.CurrentAction == (byte)ActionId.Work;
                if (isWorking)
                {
                    workingVisuals++;
                }

                float workBob = UpdateWorkAnimation(s, rig, isWorking, now);
                UpdateCarryDot(s, rig, in ch, isRuler, isWorking, workBob);

                ref readonly BlockedGoal goal = ref Bridge.GetGoal(charIdx);
                CivilianActivity act = MapActionToActivity((ActionId)ch.CurrentAction, in ch, in goal);
                if (isWorking && act == CivilianActivity.Resting)
                {
                    act = CivilianActivity.Working;
                }
                _activities[s] = act;
                UpdateStateMarker(s, rig, act, now, camRot);
            }

            _activeCivilianCount = activeCivs;
            _movingCivilianCount = movingCivs;
            _workingVisualCount = workingVisuals;
        }

        private static CivilianActivity MapActionToActivity(ActionId action, in CharacterRecord ch, in BlockedGoal goal)
        {
            if (ch.Fear >= 45f || action == ActionId.Flee || action == ActionId.Hide)
            {
                return CivilianActivity.Panicked;
            }
            if (goal.Status == (byte)GoalStatus.Blocked && goal.Blocker != (byte)BlockerType.None)
            {
                return CivilianActivity.BlockedGoal;
            }

            switch (action)
            {
                case ActionId.Work:
                case ActionId.Patrol:
                    return CivilianActivity.Working;
                case ActionId.Eat:
                case ActionId.Drink:
                case ActionId.Forage:
                case ActionId.StealFood:
                case ActionId.PursueGoal:
                    return CivilianActivity.Errand;
                case ActionId.Socialize:
                case ActionId.Gossip:
                    return CivilianActivity.Socializing;
                default:
                    return CivilianActivity.Resting;
            }
        }

        private void CacheCarryMaterials()
        {
            if (_carryMatsCached) return;
            _zoneCarryMats = new UnityEngine.Material[SimZones.ZoneCount];
            for (int i = 0; i < ActivityRegistry.ZoneCount; i++)
            {
                ActivityZone z = ActivityRegistry.Zones[i];
                if (z == null) continue;
                Renderer r = z.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null) continue;
                int zid = z.SimZoneId;
                if (zid >= 0 && zid < _zoneCarryMats.Length)
                {
                    _zoneCarryMats[zid] = r.sharedMaterial;
                }
                else if (z.Kind == ActivityKind.Work && _zoneCarryMats[SimZones.ZoneWork] == null)
                {
                    _zoneCarryMats[SimZones.ZoneWork] = r.sharedMaterial;
                }
                else if (z.Kind == ActivityKind.RestInn && _zoneCarryMats[SimZones.ZoneRestInn] == null)
                {
                    _zoneCarryMats[SimZones.ZoneRestInn] = r.sharedMaterial;
                }
            }
            _carryMatsCached = true;
        }

        private float UpdateWorkAnimation(int slot, CharacterViewRig rig, bool isWorking, float now)
        {
            if (rig.BodyRenderer == null) return 0f;
            Transform bt = rig.BodyRenderer.transform;
            if (!_hasBodyRest[slot])
            {
                _bodyRestPos[slot] = bt.localPosition;
                _bodyRestRot[slot] = bt.localRotation;
                _hasBodyRest[slot] = true;
            }

            if (!isWorking)
            {
                if (_wasWorking[slot])
                {
                    bt.localPosition = _bodyRestPos[slot];
                    bt.localRotation = _bodyRestRot[slot];
                    _wasWorking[slot] = false;
                }
                return 0f;
            }

            _wasWorking[slot] = true;
            float phase = _markerPhase[slot];
            float wave = Mathf.Sin(now * 4.5f + phase);
            float bob = Mathf.Abs(wave) * 0.14f;
            float tilt = wave * 9.0f;
            bt.localPosition = _bodyRestPos[slot] + new Vector3(0f, bob, 0f);
            bt.localRotation = _bodyRestRot[slot] * Quaternion.Euler(tilt, 0f, 0f);
            return bob;
        }

        private void UpdateCarryDot(int slot, CharacterViewRig rig, in CharacterRecord ch, bool isRuler, bool isWorking, float workBob)
        {
            bool show = isRuler || isWorking;
            if (!show)
            {
                if (_carryDots[slot] != null && _carryDots[slot].activeSelf)
                {
                    _carryDots[slot].SetActive(false);
                }
                return;
            }

            if (!_carryMatsCached) CacheCarryMaterials();
            Material mat = null;
            if (isRuler && Palette != null)
            {
                mat = Palette.LanternOn != null ? Palette.LanternOn : Palette.PreviewYellow;
            }
            else if (ch.JobSite < _zoneCarryMats.Length)
            {
                mat = _zoneCarryMats[ch.JobSite];
            }
            if (mat == null && Palette != null)
            {
                mat = Palette.PreviewGreen != null ? Palette.PreviewGreen : Palette.Companion;
            }

            GameObject dot = _carryDots[slot];
            if (dot == null)
            {
                dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dot.name = "CarryDot_" + slot;
                Collider col = dot.GetComponent<Collider>();
                if (col != null) Destroy(col);
                _carryDots[slot] = dot;
                _carryRenderers[slot] = dot.GetComponent<Renderer>();
            }

            if (!dot.activeSelf) dot.SetActive(true);
            float sz = isRuler ? 0.32f : 0.28f;
            dot.transform.localScale = new Vector3(sz, sz, sz);
            dot.transform.position = isRuler
                ? rig.transform.position + new Vector3(0f, 2.30f + workBob, 0f)
                : rig.transform.position + rig.transform.right * 0.48f + new Vector3(0f, 1.05f + workBob * 1.4f, 0f);
            if (_carryRenderers[slot] != null && mat != null && _carryRenderers[slot].sharedMaterial != mat)
            {
                _carryRenderers[slot].sharedMaterial = mat;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                if (_carryDots[i] != null) Destroy(_carryDots[i]);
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
                    scale = 0.32f + 0.05f * Mathf.Sin(now * 3.8f + p);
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

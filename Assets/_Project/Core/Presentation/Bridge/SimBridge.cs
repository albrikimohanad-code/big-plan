using Core.Data;
using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    public sealed class SimBridge : MonoBehaviour
    {
        public static SimBridge Instance { get; private set; }

        [Header("Direct SO Config (Phase 2)")]
        public SimConfigAsset SimConfigData;
        public VillageWhiteboxAsset VillageData;
        public SkillCatalogAsset SkillCatalog;
        public GreyboxMaterialPalette MaterialPalette;
        public TextAsset[] JsonConfigs;

        private IConfigProvider _configProvider;
        private SimWorld _world;
        private SimScheduler _scheduler;
        private readonly PresentationEventBus _bus = new PresentationEventBus();

        private SimConfigAsset _runtimeSimConfig;
        private VillageWhiteboxAsset _runtimeVillage;
        private SkillCatalogAsset _runtimeSkills;

        private CharacterRecord _emptyChar;
        private WorldNodeRecord _emptyNode;
        private bool _initialized;
        private bool _isPlanningMode;
        private bool _isSlowMo5Pct;

        public IConfigProvider ConfigProvider
        {
            get { return _configProvider; }
        }

        public SimWorld World
        {
            get { return _world; }
        }

        public SimScheduler Scheduler
        {
            get { return _scheduler; }
        }

        public PresentationEventBus Bus
        {
            get { return _bus; }
        }

        public bool IsInitialized
        {
            get { return _initialized; }
        }

        public bool IsPlanningMode
        {
            get { return _isPlanningMode; }
        }

        public bool IsSlowMo5Pct
        {
            get { return _isSlowMo5Pct; }
        }

        public SimClock Clock
        {
            get { return _world != null ? _world.Clock : default(SimClock); }
        }

        public float TimeScale
        {
            get { return _world != null ? _world.Clock.Scale : 1f; }
        }

        public int ActiveNodeIndex
        {
            get { return _scheduler != null ? _scheduler.ActiveNode : 0; }
        }

        public float EffectiveDt(float unscaledDt)
        {
            if (unscaledDt <= 0f)
            {
                return 0f;
            }
            return unscaledDt * TimeScale;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[SimBridge] Duplicate SimBridge detected on " + name);
                return;
            }

            Instance = this;
            InitializeIfNeeded();
        }

        public void InitializeIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            SimConfigAsset simAsset = SimConfigData;
            if (simAsset == null)
            {
                _runtimeSimConfig = SimConfigAsset.CreateRuntimeDefault();
                simAsset = _runtimeSimConfig;
            }

            VillageWhiteboxAsset villageAsset = VillageData;
            if (villageAsset == null)
            {
                _runtimeVillage = VillageWhiteboxAsset.CreateRuntimeDefault();
                villageAsset = _runtimeVillage;
            }

            SkillCatalogAsset skillAsset = SkillCatalog;
            if (skillAsset == null)
            {
                _runtimeSkills = SkillCatalogAsset.CreateRuntimeDefault();
                skillAsset = _runtimeSkills;
            }

            _configProvider = new DirectConfigProvider(simAsset, villageAsset, skillAsset, MaterialPalette, JsonConfigs);

            SimConfig cfg = simAsset.ToSimConfig();
            NodeSeed[] playable = new NodeSeed[1] { villageAsset.ToNodeSeed() };

            _world = SimWorld.Create(in cfg, villageAsset.WorldSeed, playable, null, null, 0);
            _scheduler = new SimScheduler(_world);
            _scheduler.SetActiveNode(0);

            _emptyChar = default(CharacterRecord);
            _emptyChar.CharacterId = -1;
            _emptyNode = default(WorldNodeRecord);
            _emptyNode.PersistentNodeId = -1;

            _isPlanningMode = false;
            _isSlowMo5Pct = false;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (_world.Clock.InJump)
            {
                _scheduler.CatchUp(_world.Config.CatchUpStepsPerFrame);
            }
            else
            {
                _scheduler.Frame(Time.unscaledDeltaTime);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_runtimeSimConfig != null)
            {
                DestroyImmediateOrRuntime(_runtimeSimConfig);
                _runtimeSimConfig = null;
            }

            if (_runtimeVillage != null)
            {
                DestroyImmediateOrRuntime(_runtimeVillage);
                _runtimeVillage = null;
            }

            if (_runtimeSkills != null)
            {
                DestroyImmediateOrRuntime(_runtimeSkills);
                _runtimeSkills = null;
            }
        }

        private static void DestroyImmediateOrRuntime(Object obj)
        {
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        public void SetPlanningMode(bool active, bool slowMo5Pct)
        {
            InitializeIfNeeded();

            _isPlanningMode = active;
            _isSlowMo5Pct = active && slowMo5Pct;

            float factor = active ? (slowMo5Pct ? _world.Config.PlanningSlowFactor : 0f) : 1f;
            SimCommands.SetTimeMode(_scheduler, factor);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.PlanningModeChanged,
                ActorCharIdx = -1,
                TargetCharIdx = -1,
                AuxInt = active ? 1 : 0,
                Value = factor,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public void CommandInteract(int c, float delta)
        {
            InitializeIfNeeded();
            SimCommands.PlayerInteract(_scheduler, c, delta);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.ActionCompleted,
                ActorCharIdx = SimCommands.PlayerActorId,
                TargetCharIdx = c,
                AuxInt = 0,
                Value = delta,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public void CommandReportWitness(int witness, in Vec4f action, float alpha, float sev, bool actorKnown)
        {
            InitializeIfNeeded();
            SimCommands.ReportPlayerAction(_scheduler, _scheduler.ActiveNode, witness, in action, alpha, sev, actorKnown);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.WitnessReported,
                ActorCharIdx = SimCommands.PlayerActorId,
                TargetCharIdx = witness,
                AuxInt = actorKnown ? 1 : 0,
                Value = sev,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public void CommandDefeat(BreachKind kind, short zone)
        {
            CommandDefeat(kind, zone, -1);
        }

        public void CommandDefeat(BreachKind kind, short zone, int byCharacterId)
        {
            InitializeIfNeeded();
            BreachReport report = new BreachReport
            {
                Kind = (byte)kind,
                Pad = 0,
                Zone = zone,
                ByCharacterId = byCharacterId,
                Tick = _world.Clock.Tick
            };
            SimCommands.PlayerDefeated(_scheduler, _scheduler.ActiveNode, in report);

            PresentationEvent evt = new PresentationEvent
            {
                Kind = PresentationEventKind.PlayerDefeated,
                ActorCharIdx = byCharacterId,
                TargetCharIdx = SimCommands.PlayerActorId,
                AuxInt = (int)kind,
                Value = zone,
                WorldPos = Vector3.zero,
                SimTick = _world.Clock.Tick
            };
            _bus.Publish(in evt);
        }

        public ref readonly CharacterRecord GetCharacter(int c)
        {
            if (_world != null && c >= 0 && c < _world.CharacterCount)
            {
                return ref _world.Characters[c];
            }
            return ref _emptyChar;
        }

        public ref readonly WorldNodeRecord GetActiveNode()
        {
            if (_world != null && _scheduler != null)
            {
                int node = _scheduler.ActiveNode;
                if (node >= 0 && node < _world.NodeCount)
                {
                    return ref _world.Nodes[node];
                }
            }
            return ref _emptyNode;
        }

        public float CooldownMul(int c)
        {
            if (_world == null || c < 0 || c >= _world.CharacterCount)
            {
                return 1f;
            }
            ref readonly CharacterRecord ch = ref _world.Characters[c];
            return TacticalModifiers.CooldownMultiplier(ch.Fear, ch.Stress);
        }

        public float NoiseMul(int c)
        {
            if (_world == null || c < 0 || c >= _world.CharacterCount)
            {
                return 1f;
            }
            ref readonly CharacterRecord ch = ref _world.Characters[c];
            return TacticalModifiers.NoiseMultiplier(ch.Fear);
        }

        public bool IsKillLocked(int actor, int target)
        {
            if (_world == null)
            {
                return false;
            }
            return TacticalModifiers.IsKillLocked(_world, actor, target);
        }
    }
}

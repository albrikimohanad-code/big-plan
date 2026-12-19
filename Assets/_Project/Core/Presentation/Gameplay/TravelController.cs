using Core.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Core.Presentation
{
    /// <summary>
    /// Coordinates inter-village travel (Phase 4) over SimBridge.CommandTravel,
    /// resetting guard alerts on arrival, recycling VillageLiveSyncController pool in-place
    /// (zero Instantiate/Destroy), and optionally switching scenes when requested.
    /// </summary>
    public sealed class TravelController : MonoBehaviour
    {
        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public VillageLiveSyncController LiveSync;
        public SoundField Sound;
        public SaveLoadController SaveLoad;
        public UniversalActionExecutor ActionExecutor;
        public ChapterTracker Chapters;

        [Header("Scene Loading")]
        public bool LoadSceneOnTravel = true;
        public string[] NodeSceneNames = new string[]
        {
            "Whitebox_Village01",
            "Whitebox_Village02",
            "Whitebox_Village03",
            "Whitebox_Village04",
            "Whitebox_Village05",
            "Whitebox_Village06"
        };

        private readonly PresentationEvent[] _eventScratch = new PresentationEvent[16];
        private int _lastBusTotal;
        private int _destinationNode = -1;
        private bool _isTraveling;
        private int _travelCount;
        private int _lastTravelMinutes;

        public bool IsTraveling => _isTraveling;
        public int DestinationNode => _destinationNode;
        public int TravelCount => _travelCount;
        public int LastTravelMinutes => _lastTravelMinutes;

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (LiveSync == null) LiveSync = GetComponent<VillageLiveSyncController>();
            if (LiveSync == null) LiveSync = GetComponentInParent<VillageLiveSyncController>();

            if (Sound == null) Sound = GetComponent<SoundField>();
            if (Sound == null) Sound = GetComponentInParent<SoundField>();
            if (Sound == null) Sound = SoundField.Instance;

            if (SaveLoad == null) SaveLoad = GetComponent<SaveLoadController>();
            if (SaveLoad == null) SaveLoad = GetComponentInParent<SaveLoadController>();

            if (ActionExecutor == null) ActionExecutor = GetComponent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = GetComponentInParent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = FindSingle<UniversalActionExecutor>();

            if (Chapters == null) Chapters = GetComponent<ChapterTracker>();
            if (Chapters == null) Chapters = GetComponentInParent<ChapterTracker>();
            if (Chapters == null) Chapters = FindSingle<ChapterTracker>();

            if (Bridge != null && Bridge.Bus != null)
            {
                _lastBusTotal = Bridge.Bus.TotalPublished;
            }
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized) return;

            PollTravelEvents();

            if (_isTraveling && !Bridge.IsInJump)
            {
                CompleteTravel();
            }
        }

        public bool RequestTravel(int targetNodeIdx)
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized) return false;
            if (targetNodeIdx == Bridge.ActiveNodeIndex) return false;

            int mins = Bridge.GetTravelMinutes(Bridge.ActiveNodeIndex, targetNodeIdx);
            if (mins < 0) return false;

            // Real road supply cost & deterministic ambush risk (anti-exploit from GDD matrix).
            int fromNode = Bridge.ActiveNodeIndex;
            Bridge.GetLinkDanger(fromNode, targetNodeIdx, out int danger);
            int supplyCost = danger >= 3 ? 2 : 1;
            SnapshotPlayerMeta(out int coins, out int supplies, out int chapter, out int clueMask);
            if (ActionExecutor != null)
            {
                if (supplies >= supplyCost)
                {
                    ActionExecutor.TrySpendSupplies(supplyCost);
                }
                else
                {
                    ActionExecutor.TrySpendCoins(15);
                }
            }
            ulong ambushRoll = DetRng.Hash(Bridge.World != null ? Bridge.World.Rng.WorldSeed : 1UL, targetNodeIdx, Bridge.Clock.Tick, 777);
            bool ambushed = (danger >= 3 && (ambushRoll % 3UL) == 0UL);
            if (ambushed && ActionExecutor != null)
            {
                ActionExecutor.TrySpendCoins(10);
                GreyboxHud hud = FindSingle<GreyboxHud>();
                if (hud != null) hud.ShowToast("Road ambush! Lost 10g traveling to " + Core.Data.StoryChapterCatalog.GetVillageName(targetNodeIdx));
            }
            else
            {
                GreyboxHud hud = FindSingle<GreyboxHud>();
                if (hud != null) hud.ShowToast("Traveling (" + mins + "m, -" + supplyCost + " sup)...");
            }

            if (!Bridge.CommandTravel(targetNodeIdx)) return false;

            _destinationNode = targetNodeIdx;
            _lastTravelMinutes = mins;
            _isTraveling = true;
            _travelCount++;

            if (!Bridge.IsInJump)
            {
                CompleteTravel();
            }
            return true;
        }

        public bool DispatchTestCrossVillageRumor(int targetNodeIdx, bool hostile)
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized) return false;

            Vec4f ethics = hostile
                ? new Vec4f(-0.7f, -0.5f, -0.6f, -0.4f)
                : new Vec4f(0.6f, 0.4f, 0.7f, 0.2f);
            return Bridge.CommandDispatchCrossVillageRumor(Bridge.ActiveNodeIndex, targetNodeIdx, in ethics, 0.9f);
        }

        private void PollTravelEvents()
        {
            PresentationEventBus bus = Bridge.Bus;
            int total = bus.TotalPublished;
            int delta = total - _lastBusTotal;
            if (delta <= 0) return;

            int toCopy = delta > _eventScratch.Length ? _eventScratch.Length : delta;
            int copied = bus.CopyRecent(_eventScratch, toCopy);
            _lastBusTotal = total;

            for (int i = 0; i < copied; i++)
            {
                if (_eventScratch[i].Kind == PresentationEventKind.TravelCompleted && _isTraveling)
                {
                    CompleteTravel();
                }
            }
        }

        private void CompleteTravel()
        {
            _isTraveling = false;

            SoundField sf = Sound != null ? Sound : SoundField.Instance;
            if (sf != null)
            {
                int count = sf.RegisteredGuardCount;
                for (int i = 0; i < count; i++)
                {
                    GuardAwarenessController g = sf.GetGuard(i);
                    if (g != null)
                    {
                        g.ResetAwarenessAfterTimeJump();
                    }
                }
            }

            bool switchingScene = false;
            string targetScene = null;
            if (LoadSceneOnTravel && Application.isPlaying && NodeSceneNames != null && _destinationNode >= 0 && _destinationNode < NodeSceneNames.Length)
            {
                targetScene = NodeSceneNames[_destinationNode];
                if (!string.IsNullOrEmpty(targetScene)
                    && SceneManager.GetActiveScene().name != targetScene
                    && Application.CanStreamedLevelBeLoaded(targetScene))
                {
                    switchingScene = true;
                }
            }

            if (switchingScene && Bridge != null)
            {
                SnapshotPlayerMeta(out int coins, out int supplies, out int chapter, out int clueMask);
                if (Bridge.StageTravelTransfer(_destinationNode, coins, supplies, chapter, clueMask))
                {
                    SceneManager.LoadScene(targetScene);
                    return;
                }
            }

            if (Bridge != null)
            {
                SnapshotPlayerMeta(out int coins, out int supplies, out int chapter, out int clueMask);
                Bridge.SavePlayerMetaState(coins, supplies, chapter, clueMask);
            }

            if (LiveSync != null)
            {
                LiveSync.OnActiveNodeChanged();
            }

            if (SaveLoad != null && !SaveLoad.IsBusy)
            {
                SaveLoad.RequestSaveAsync();
            }
        }

        private void SnapshotPlayerMeta(out int coins, out int supplies, out int chapter, out int clueMask)
        {
            if (ActionExecutor == null) ActionExecutor = GetComponent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = GetComponentInParent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = FindSingle<UniversalActionExecutor>();

            if (Chapters == null) Chapters = GetComponent<ChapterTracker>();
            if (Chapters == null) Chapters = GetComponentInParent<ChapterTracker>();
            if (Chapters == null) Chapters = FindSingle<ChapterTracker>();

            coins = ActionExecutor != null ? ActionExecutor.PlayerCoins : Bridge.GetPendingOrSavedCoins();
            supplies = ActionExecutor != null ? ActionExecutor.SupplyCount : Bridge.GetPendingOrSavedSupplies();
            if (Chapters != null)
            {
                Chapters.ExportState(out chapter, out clueMask);
            }
            else
            {
                Bridge.GetPendingOrSavedChapter(out chapter, out clueMask);
            }
        }

        private static T FindSingle<T>() where T : Component
        {
            T[] all = FindObjectsByType<T>(FindObjectsInactive.Exclude);
            return (all != null && all.Length > 0) ? all[0] : null;
        }
    }
}

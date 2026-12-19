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

        [Header("Scene Loading")]
        public bool LoadSceneOnTravel = true;
        public string[] NodeSceneNames = new string[] { "Whitebox_Village01", "Whitebox_Village02" };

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

            if (switchingScene && Bridge != null && Bridge.StageTravelTransfer(_destinationNode))
            {
                SceneManager.LoadScene(targetScene);
                return;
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
    }
}

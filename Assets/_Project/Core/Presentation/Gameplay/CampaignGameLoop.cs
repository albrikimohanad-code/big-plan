using Core.Data;
using Core.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Core.Presentation
{
    public enum CampaignEnding : byte
    {
        None = 0,
        Liberation = 1,
        BitterVictory = 2,
        ShadowLord = 3,
        TheDeal = 4,
        StrategicDefeat = 5
    }

    /// <summary>
    /// Orchestrates the complete greybox game loop against the GDD:
    /// - Role-Based Casting (auto-replaces dead/captured Role Holder)
    /// - Rule of Three Clues (Target alive / Chest or Body / Black Market)
    /// - 6-Chapter progression writing to Core.Simulation WorldChronicle
    /// - 4 Victory Endings + Strategic Defeat + Free Roam / Restart Campaign
    /// - Dynamic activation of TraitorEvidence and CapturedAllyCell props
    /// </summary>
    public sealed class CampaignGameLoop : MonoBehaviour
    {
        [Header("References (Auto-wired in Awake if null)")]
        public SimBridge Bridge;
        public ChapterTracker Chapters;
        public PartyController Party;
        public UniversalActionExecutor ActionExecutor;
        public GreyboxHud Hud;
        public CharacterViewPool Pool;

        private CampaignEnding _activeEnding = CampaignEnding.None;
        private bool _endingOverlayVisible;
        private bool _freeRoamAfterEnding;
        private int _cachedRoleHolderIdx = -1;
        private int _cachedRoleNode = -1;
        private bool _roleWasReplaced;
        private string _cachedRoleZoneName = "Unknown";
        private CharacterViewRig _cachedRoleRig;
        private GameObject _targetBeaconGo;
        private float _nextScanTime;

        public CampaignEnding ActiveEnding => _activeEnding;
        public bool IsEndingOverlayVisible => _endingOverlayVisible;
        public int CurrentRoleHolderCharIdx => _cachedRoleHolderIdx;
        public bool RoleHolderWasReplaced => _roleWasReplaced;
        public string CurrentRoleHolderZoneName => _cachedRoleZoneName;

        private void Awake()
        {
            if (Bridge == null) Bridge = GetComponent<SimBridge>();
            if (Bridge == null) Bridge = GetComponentInParent<SimBridge>();
            if (Bridge == null) Bridge = SimBridge.Instance;

            if (Chapters == null) Chapters = GetComponent<ChapterTracker>();
            if (Chapters == null) Chapters = GetComponentInParent<ChapterTracker>();
            if (Chapters == null) Chapters = FindSingle<ChapterTracker>();

            if (Party == null) Party = GetComponent<PartyController>();
            if (Party == null) Party = GetComponentInParent<PartyController>();

            if (ActionExecutor == null) ActionExecutor = GetComponent<UniversalActionExecutor>();
            if (ActionExecutor == null) ActionExecutor = GetComponentInParent<UniversalActionExecutor>();

            if (Hud == null) Hud = GetComponent<GreyboxHud>();
            if (Hud == null) Hud = GetComponentInParent<GreyboxHud>();
            if (Hud == null) Hud = FindSingle<GreyboxHud>();

            if (Pool == null) Pool = GetComponent<CharacterViewPool>();
            if (Pool == null) Pool = GetComponentInParent<CharacterViewPool>();
            if (Pool == null) Pool = FindSingle<CharacterViewPool>();
        }

        private static T FindSingle<T>() where T : Component
        {
            T[] all = FindObjectsByType<T>(FindObjectsInactive.Exclude);
            return (all != null && all.Length > 0) ? all[0] : null;
        }

        private void Start()
        {
            RefreshDynamicWorldState();
        }

        private void Update()
        {
            if (Bridge == null) Bridge = SimBridge.Instance;
            if (Bridge == null || !Bridge.IsInitialized) return;

            float now = Time.unscaledTime;
            if (now >= _nextScanTime)
            {
                _nextScanTime = now + 1.0f;
                RefreshDynamicWorldState();
            }

            UpdateTargetBeaconVisual(now);
        }

        private void UpdateTargetBeaconVisual(float now)
        {
            if (_cachedRoleRig == null || !_cachedRoleRig.IsActive || _cachedRoleRig.IsHidden)
            {
                if (_targetBeaconGo != null && _targetBeaconGo.activeSelf)
                {
                    _targetBeaconGo.SetActive(false);
                }
                return;
            }

            if (_targetBeaconGo == null)
            {
                _targetBeaconGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _targetBeaconGo.name = "TargetRoleBeacon";
                Collider col = _targetBeaconGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                _targetBeaconGo.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
                Renderer r = _targetBeaconGo.GetComponent<Renderer>();
                Material mat = null;
                VillageInteractable chest = VillageInteractableRegistry.FindByKind(VillageInteractableKind.ClueChest);
                if (chest != null)
                {
                    Renderer cr = chest.GetComponent<Renderer>();
                    if (cr != null) mat = cr.sharedMaterial;
                }
                if (mat == null && Bridge != null && Bridge.MaterialPalette != null)
                {
                    mat = Bridge.MaterialPalette.LanternOn != null ? Bridge.MaterialPalette.LanternOn : Bridge.MaterialPalette.PreviewYellow;
                }
                if (r != null && mat != null) r.sharedMaterial = mat;
            }

            if (!_targetBeaconGo.activeSelf) _targetBeaconGo.SetActive(true);
            float bob = 2.65f + Mathf.Sin(now * 3.5f) * 0.18f;
            _targetBeaconGo.transform.position = _cachedRoleRig.transform.position + new Vector3(0f, bob, 0f);
            _targetBeaconGo.transform.rotation = Quaternion.Euler(45f, now * 90f, 45f);
        }

        private void OnDestroy()
        {
            if (_targetBeaconGo != null) Destroy(_targetBeaconGo);
        }

        public static string GetZoneDisplayName(int zoneId)
        {
            if (zoneId >= 0 && zoneId < SimZones.FamilyCount) return "Home #" + (zoneId + 1);
            switch (zoneId)
            {
                case SimZones.ZoneWork: return "Work";
                case SimZones.ZoneMarketBuy: return "Buy Market";
                case SimZones.ZoneMarketSell: return "Sell Market";
                case SimZones.ZoneBlackMarket: return "Black Market";
                case SimZones.ZoneRestInn: return "Tavern";
                case SimZones.ZonePlaza: return "Plaza";
                case SimZones.ZoneBakery: return "Bakery";
                case SimZones.ZoneMine: return "Mine";
                case SimZones.ZoneSmithy: return "Smithy";
                case SimZones.ZoneClinic: return "Clinic";
                case SimZones.ZoneBarracks: return "Barracks";
                case SimZones.ZoneManor: return "Manor";
                case SimZones.ZoneTradeGate: return "Trade Gate";
                default: return "Village";
            }
        }

        private int ResolvePlayableCivilianTarget(int activeNode, out CharacterViewRig rigOut)
        {
            rigOut = null;
            if (Bridge == null || !Bridge.IsInitialized) return -1;
            if (Pool == null) Pool = FindSingle<CharacterViewPool>();

            int simLeader = Bridge.GetRoleHolderCharIdx(activeNode);
            if (Pool == null || !Pool.IsPrewarmed)
            {
                return simLeader;
            }

            // Never pick the Player, a Companion, or a Guard rig as the talkable civilian target.
            CharacterViewRig fallbackBest = null;
            float bestScore = -9999f;
            for (int i = 0; i < CharacterViewPool.Capacity; i++)
            {
                CharacterViewRig r = Pool.GetRig(i);
                if (r == null || !r.IsActive || r.Role != CharacterRole.Civilian) continue;
                if (r.CharIdx < 0 || r.CharIdx >= Bridge.CharacterCount) continue;
                ref readonly CharacterRecord ch = ref Bridge.GetCharacter(r.CharIdx);
                if (ch.CharacterId < 0 || (LifeState)ch.Life != LifeState.Alive) continue;

                if (r.CharIdx == simLeader)
                {
                    rigOut = r;
                    return r.CharIdx;
                }

                float score = ch.CBase + (100f - ch.Fear) * 0.25f + (ch.Profession == 0 ? 15f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    fallbackBest = r;
                }
            }

            if (fallbackBest != null)
            {
                rigOut = fallbackBest;
                return fallbackBest.CharIdx;
            }
            return simLeader;
        }

        public void RefreshDynamicWorldState()
        {
            if (Bridge == null || !Bridge.IsInitialized) return;

            int activeNode = Bridge.ActiveNodeIndex;
            int prevLeader = Bridge.GetNode(activeNode).LeaderId;
            _cachedRoleHolderIdx = ResolvePlayableCivilianTarget(activeNode, out _cachedRoleRig);
            _cachedRoleNode = activeNode;
            _roleWasReplaced = (_cachedRoleHolderIdx >= 0 && prevLeader >= 0 && _cachedRoleHolderIdx != prevLeader);
            _cachedRoleZoneName = (_cachedRoleHolderIdx >= 0 && _cachedRoleHolderIdx < Bridge.CharacterCount)
                ? GetZoneDisplayName(Bridge.GetCharacter(_cachedRoleHolderIdx).Zone)
                : "Unknown";

            // Sync TraitorEvidence prop when any Compromised ally reaches PlotProgress >= 25.
            int traitorIdx = Bridge.FindCompromisedWithEvidence(activeNode, 25);
            VillageInteractable evProp = VillageInteractableRegistry.FindByKind(VillageInteractableKind.TraitorEvidence);
            if (evProp != null)
            {
                evProp.LinkedCharIdx = traitorIdx;
                bool showEv = traitorIdx >= 0 && !evProp.IsConsumed;
                if (evProp.gameObject.activeSelf != showEv)
                {
                    evProp.gameObject.SetActive(showEv);
                }
            }

            // Sync CapturedAllyCell prop when any character in the world is Captured.
            int capIdx = Bridge.FindCapturedCharacter(activeNode);
            VillageInteractable capProp = VillageInteractableRegistry.FindByKind(VillageInteractableKind.CapturedAllyCell);
            if (capProp != null)
            {
                capProp.LinkedCharIdx = capIdx;
                bool showCap = capIdx >= 0 && !capProp.IsConsumed;
                if (capProp.gameObject.activeSelf != showCap)
                {
                    capProp.gameObject.SetActive(showCap);
                }
            }

            // Check strategic defeat only if no ending chosen yet and not free-roaming.
            if (!_freeRoamAfterEnding && _activeEnding == CampaignEnding.None)
            {
                CheckStrategicDefeat();
            }
        }

        public bool UnlockCurrentChapterClue(ClueAccessPath path, string sourceLabel)
        {
            if (Chapters == null) Chapters = FindSingle<ChapterTracker>();
            if (Chapters == null) return false;

            int ch = Chapters.CurrentChapter;
            bool newly = Chapters.UnlockClue(ch, path);
            if (Bridge != null)
            {
                int coins = ActionExecutor != null ? ActionExecutor.PlayerCoins : Bridge.GetPendingOrSavedCoins();
                int sup = ActionExecutor != null ? ActionExecutor.SupplyCount : Bridge.GetPendingOrSavedSupplies();
                Chapters.ExportState(out int ec, out int em);
                Bridge.SavePlayerMetaState(coins, sup, ec, em);
                if (newly)
                {
                    Bridge.RecordChronicleEvent(10, Bridge.ActiveNodeIndex, _cachedRoleHolderIdx, (ch + 1) * 10 + (int)path);
                }
            }

            if (Hud != null)
            {
                Hud.ShowToast(newly
                    ? "Clue unlocked (" + sourceLabel + ") for Ch." + (ch + 1) + "!"
                    : "Path confirmed (" + sourceLabel + ") for Ch." + (ch + 1));
            }
            return newly;
        }

        public bool TryAdvanceChapter()
        {
            if (Chapters == null) Chapters = FindSingle<ChapterTracker>();
            if (Chapters == null) return false;

            int prevCh = Chapters.CurrentChapter;
            if (!Chapters.TryAdvanceChapter())
            {
                if (Hud != null) Hud.ShowToast("Unlock Ch." + (prevCh + 1) + " clue first (Target / Chest / BlackMarket).");
                return false;
            }

            int nextCh = Chapters.CurrentChapter;
            if (Bridge != null)
            {
                int coins = ActionExecutor != null ? ActionExecutor.PlayerCoins : Bridge.GetPendingOrSavedCoins();
                int sup = ActionExecutor != null ? ActionExecutor.SupplyCount : Bridge.GetPendingOrSavedSupplies();
                Chapters.ExportState(out int ec, out int em);
                Bridge.SavePlayerMetaState(coins, sup, ec, em);
                Bridge.RecordChronicleEvent(11, Bridge.ActiveNodeIndex, -1, nextCh + 1);
            }

            // Reset ClueChest so next chapter's clue can also be retrieved from the chest.
            VillageInteractable chest = VillageInteractableRegistry.FindByKind(VillageInteractableKind.ClueChest);
            if (chest != null)
            {
                chest.IsConsumed = false;
            }

            StoryChapterDef def = Chapters.GetActiveChapterDef();
            if (Hud != null) Hud.ShowToast("Advanced to Ch." + (nextCh + 1) + ": " + def.Title);
            return true;
        }

        public bool CanChooseEnding()
        {
            if (Chapters == null) return false;
            return Chapters.CurrentChapter >= StoryChapterCatalog.ChapterCount - 1
                && Chapters.IsChapterClueUnlocked(StoryChapterCatalog.ChapterCount - 1);
        }

        public void TriggerEnding(CampaignEnding ending)
        {
            if (ending == CampaignEnding.None) return;
            _activeEnding = ending;
            _endingOverlayVisible = true;

            if (Bridge != null && Bridge.IsInitialized)
            {
                Bridge.SetEnding((byte)ending);
                Bridge.RecordChronicleEvent(99, Bridge.ActiveNodeIndex, -1, (int)ending);
            }

            if (Hud != null)
            {
                Hud.ShowToast("Ending reached: " + GetEndingDisplayName(ending));
            }
        }

        public void DismissOverlayForFreeRoam()
        {
            _endingOverlayVisible = false;
            _freeRoamAfterEnding = true;
        }

        public void RestartCampaign()
        {
            GuardAwarenessController.ClearWanted();
            SimBridge.ClearPendingTravelTransfer();
            _activeEnding = CampaignEnding.None;
            _endingOverlayVisible = false;
            _freeRoamAfterEnding = false;
            SceneManager.LoadScene("Whitebox_Village01");
        }

        public void CheckStrategicDefeat()
        {
            if (Bridge == null || !Bridge.IsInitialized || Bridge.NodeCount <= 0) return;

            float sumStab = 0f;
            for (int n = 0; n < Bridge.NodeCount; n++)
            {
                sumStab += Bridge.GetNode(n).Stability;
            }
            float avgStab = sumStab / Bridge.NodeCount;
            if (avgStab < 15f)
            {
                TriggerEnding(CampaignEnding.StrategicDefeat);
            }
        }

        public float ComputeAverageStability()
        {
            if (Bridge == null || !Bridge.IsInitialized || Bridge.NodeCount <= 0) return 0f;
            float sum = 0f;
            for (int n = 0; n < Bridge.NodeCount; n++)
            {
                sum += Bridge.GetNode(n).Stability;
            }
            return sum / Bridge.NodeCount;
        }

        public static string GetEndingDisplayName(CampaignEnding ending)
        {
            switch (ending)
            {
                case CampaignEnding.Liberation: return "Liberation (Free Region)";
                case CampaignEnding.BitterVictory: return "Bitter Victory (Order at a Cost)";
                case CampaignEnding.ShadowLord: return "Shadow Lord (Syndicate Rule)";
                case CampaignEnding.TheDeal: return "The Deal (Rail Coalition Pact)";
                case CampaignEnding.StrategicDefeat: return "Strategic Defeat (Compact Collapsed)";
                default: return "In Progress";
            }
        }

        public static string GetEndingSummary(CampaignEnding ending)
        {
            switch (ending)
            {
                case CampaignEnding.Liberation:
                    return "The frontier villages unite under local trust and break the iron grip.";
                case CampaignEnding.BitterVictory:
                    return "Order holds, but heavy tolls and sacrifices scar every village.";
                case CampaignEnding.ShadowLord:
                    return "Your shadow network replaces the council behind every closed door.";
                case CampaignEnding.TheDeal:
                    return "You broker a quiet pact with the Rail & Iron Coalition to end the siege.";
                case CampaignEnding.StrategicDefeat:
                    return "Regional stability collapsed below 15%. The Compact has fallen.";
                default:
                    return string.Empty;
            }
        }
    }
}

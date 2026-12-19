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

        private CampaignEnding _activeEnding = CampaignEnding.None;
        private bool _endingOverlayVisible;
        private bool _freeRoamAfterEnding;
        private int _cachedRoleHolderIdx = -1;
        private int _cachedRoleNode = -1;
        private bool _roleWasReplaced;
        private float _nextScanTime;

        public CampaignEnding ActiveEnding => _activeEnding;
        public bool IsEndingOverlayVisible => _endingOverlayVisible;
        public int CurrentRoleHolderCharIdx => _cachedRoleHolderIdx;
        public bool RoleHolderWasReplaced => _roleWasReplaced;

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
        }

        public void RefreshDynamicWorldState()
        {
            if (Bridge == null || !Bridge.IsInitialized) return;

            int activeNode = Bridge.ActiveNodeIndex;
            int prevLeader = Bridge.GetNode(activeNode).LeaderId;
            _cachedRoleHolderIdx = Bridge.GetRoleHolderCharIdx(activeNode);
            _cachedRoleNode = activeNode;
            _roleWasReplaced = (_cachedRoleHolderIdx >= 0 && prevLeader >= 0 && _cachedRoleHolderIdx != prevLeader);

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

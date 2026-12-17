using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace WorldFoundation
{
    public sealed class VillageSceneRouter:MonoBehaviour
    {
        public WorldFoundationRunner Runner;
        public VillageCamera CameraRig;
        public Camera ViewCamera;
        public VillageSceneDefinition[] Villages;
        public GameObject SinglePlayer;
        public int PlayerHomeVillageIndex = 0;
        Vector3 playerSavedPos = Vector3.zero;
        Quaternion playerSavedRot = Quaternion.identity;
        bool hasSavedPlayerPos;
        public GameObject[] OverviewObjects;
        public GameObject BackButton, VillageDetailPanel;
        public bool AutoEnterFirstVillage = true;
        public int CurrentVillage {get;private set;}=-1;
        public bool Busy {get;private set;}
        public double LastTransitionSeconds {get;private set;}
        public string Error {get;private set;}
        public VillageEnvironment Environment {get;private set;}
        int requested=-1;Scene loaded, foundation;
        void Awake()
        {
            foundation=gameObject.scene;
#if UNITY_EDITOR
            if (Villages == null || Villages.Length == 0)
            {
                var guids = UnityEditor.AssetDatabase.FindAssets("t:VillageSceneDefinition");
                var list = new System.Collections.Generic.List<VillageSceneDefinition>();
                foreach (var g in guids)
                {
                    var def = UnityEditor.AssetDatabase.LoadAssetAtPath<VillageSceneDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g));
                    if (def != null) list.Add(def);
                }
                Villages = list.ToArray();
            }
#endif
            ShowOverview(true);
            if (SinglePlayer != null) SinglePlayer.SetActive(false);
            CameraRig.Bind(null);
        }
        void Start()
        {
            if(AutoEnterFirstVillage && CurrentVillage < 0 && (Villages == null || Villages.Length > 0))
            {
                Enter(0);
            }
        }
        public void Enter(int index)
        {
            if(Runner.World==null||index<0||index>=Runner.World.Villages.Count)return;
            requested=index;Error=null;if(!Busy)StartCoroutine(Transition());
        }
        public void TravelThroughGateToVillage(int targetVillageIndex, Vector3 arrivalPos)
        {
            if(Runner.World==null||targetVillageIndex<0||targetVillageIndex>=Runner.World.Villages.Count)return;
            PlayerHomeVillageIndex = targetVillageIndex;
            playerSavedPos = arrivalPos;
            playerSavedRot = Quaternion.identity;
            hasSavedPlayerPos = true;
            Enter(targetVillageIndex);
        }
        public void Back(){requested=-1;Error=null;if(!Busy)StartCoroutine(Transition());}
        IEnumerator Transition()
        {
            Busy=true;Runner.TransitionInProgress=true;double started=Time.realtimeSinceStartupAsDouble;
            try
            {
            while(CurrentVillage!=requested)
            {
                CameraRig.Bind(null);Environment=null;CurrentVillage=-1;Runner.World.SelectVillage(-1);
                SceneManager.SetActiveScene(foundation);
                if(loaded.IsValid()&&loaded.isLoaded){var unload=SceneManager.UnloadSceneAsync(loaded);if(unload!=null)yield return unload;}
                loaded=default;CurrentVillage=-1;ShowOverview(true);
                if (SinglePlayer != null)
                {
                    if (CurrentVillage == PlayerHomeVillageIndex && SinglePlayer.activeSelf)
                    {
                        playerSavedPos = SinglePlayer.transform.position;
                        playerSavedRot = SinglePlayer.transform.rotation;
                        hasSavedPlayerPos = true;
                    }
                    SinglePlayer.SetActive(false);
                }
                // Do not force a global asset scan/GC on every trip back to the menu.
                if(requested<0)break;
                int target=requested;string id=Runner.World.Villages[target].Definition.Id;VillageSceneDefinition entry=null;
                foreach(var v in Villages??System.Array.Empty<VillageSceneDefinition>())if(v!=null&&v.VillageId==id){entry=v;break;}
#if UNITY_EDITOR
                if (entry == null)
                {
                    var guids = UnityEditor.AssetDatabase.FindAssets("t:VillageSceneDefinition");
                    foreach (var g in guids)
                    {
                        var candidate = UnityEditor.AssetDatabase.LoadAssetAtPath<VillageSceneDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g));
                        if (candidate != null && candidate.VillageId == id) { entry = candidate; break; }
                    }
                }
                if (entry != null && !string.IsNullOrEmpty(entry.Path) && !Application.CanStreamedLevelBeLoaded(entry.Path))
                {
                    var currentScenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
                    bool exists = false;
                    foreach (var s in currentScenes)
                    {
                        if (s.path == entry.Path) { exists = true; break; }
                    }
                    if (!exists)
                    {
                        currentScenes.Add(new UnityEditor.EditorBuildSettingsScene(entry.Path, true));
                        UnityEditor.EditorBuildSettings.scenes = currentScenes.ToArray();
                    }
                }
#endif
                if(entry==null||string.IsNullOrEmpty(entry.Path)||!Application.CanStreamedLevelBeLoaded(entry.Path))
                {
                    Error="Village scene is missing from the catalog or Build Settings.";
                    Debug.LogError($"[VillageSceneRouter] Unable to stream village scene for '{id}'. Entry: {(entry != null ? entry.name : "null")}, Path: '{(entry != null ? entry.Path : "")}', CanStreamedLevelBeLoaded: {(entry != null && !string.IsNullOrEmpty(entry.Path) ? Application.CanStreamedLevelBeLoaded(entry.Path) : false)}");
                    requested=-1;
                    break;
                }
                var op=SceneManager.LoadSceneAsync(entry.Path,LoadSceneMode.Additive);yield return op;
                loaded=SceneManager.GetSceneByPath(entry.Path);
                CurrentVillage=target;
                if(requested!=target)continue;
                foreach(var root in loaded.GetRootGameObjects())
                {var env=root.GetComponentInChildren<VillageEnvironment>(true);if(env!=null){Environment=env;break;}}
                if(Environment==null||Environment.Definition==null||Environment.Definition.VillageId!=id)
                {
                    Error="Village scene environment ID does not match the catalog.";
                    Debug.LogError($"[VillageSceneRouter] VillageEnvironment mismatch. Expected VillageId='{id}', but found Environment='{(Environment != null ? Environment.name : "null")}', DefinitionId='{(Environment?.Definition != null ? Environment.Definition.VillageId : "null")}'");
                    requested=-1;
                    continue;
                }
                SceneManager.SetActiveScene(loaded);
                Runner.World.SelectVillage(target);
                if(Runner.Survival!=null)
                {
                    while(requested==target&&Runner.Survival.VillagePendingTicks(id)>0)
                    {
                        if(Runner.Paused)
                        {
                            Runner.Survival.UpdateRealtime(Mathf.Max(10,Runner.MaxSurvivalTicksPerFrame),Mathf.Max(1,Runner.SimulationBudgetMilliseconds));
                        }
                        // Runner drains the fixed backlog within its normal per-frame CPU budget.
                        yield return null;
                    }
                }
                if(requested!=target)continue;
                CameraRig.Bind(Environment);
                if (SinglePlayer != null)
                {
                    if (target == PlayerHomeVillageIndex)
                    {
                        if (!hasSavedPlayerPos)
                        {
                            playerSavedPos = Vector3.zero;
                            playerSavedRot = Quaternion.identity;
                            hasSavedPlayerPos = true;
                        }
                        SinglePlayer.transform.SetPositionAndRotation(playerSavedPos, playerSavedRot);
                        SinglePlayer.SetActive(true);
                        CameraRig.SetTrackingTarget(SinglePlayer.transform);
                    }
                    else
                    {
                        SinglePlayer.SetActive(false);
                        CameraRig.SetTrackingTarget(null);
                    }
                }
                ShowOverview(false);
            }
            }
            finally{Busy=false;Runner.TransitionInProgress=false;LastTransitionSeconds=Time.realtimeSinceStartupAsDouble-started;}
        }
        void ShowOverview(bool value){foreach(var g in OverviewObjects)if(g!=null)g.SetActive(value);if(BackButton!=null)BackButton.SetActive(!value);if(VillageDetailPanel!=null)VillageDetailPanel.SetActive(!value);}
        void Update(){if(Environment!=null&&Runner.World!=null)Environment.Present(Runner.World,CurrentVillage,ViewCamera);}
    }
}





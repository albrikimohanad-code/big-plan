using UnityEngine;
using UnityEngine.UI;
namespace WorldFoundation
{
    public sealed class VillageEnvironment:MonoBehaviour
    {
        public VillageSceneDefinition Definition;
        [Header("Local geography / one Unity unit = one metre")]
        public Bounds PlayableBounds=new Bounds(Vector3.zero,new Vector3(200,30,200));
        public Transform CameraTarget;
        public Vector3 CameraAngles=new Vector3(55,0,0);
        [Min(10)] public float CameraDistance=95;
        [Range(15,100)] public float CameraFieldOfView=60;
        public Light Sun;
        [Header("Weather presentation (no independent simulation clock)")]
        public Color ClearSky=new Color(.38f,.61f,.72f);
        public Color OvercastSky=new Color(.26f,.31f,.36f);
        public Color NightSky=new Color(.025f,.04f,.075f);
        [Min(0)] public float DayLightIntensity=1.2f;
        [Min(0)] public float NightLightIntensity=.12f;
        [Min(.1f)] public float WeatherBlendSeconds=3;
        public ParticleSystem Rain, Snow;

        Color cachedAmbientLight;
        Color cachedFogColor;
        float cachedFogDensity = -1f;
        float cachedSunIntensity = -1f;
        Quaternion cachedSunRotation;
        float cachedRainRate = -1f;
        float cachedSnowRate = -1f;
        bool ambientModeInitialized;

        void Awake()
        {
            EnsureBootstrap();
        }

        void Start()
        {
            EnsureCohortSpawned();
        }

        void Update()
        {
            EnsureCohortSpawned();
            SynchronizeExpandedCohort();
            var cam = Camera.main;
            var runner = Object.FindAnyObjectByType<WorldFoundationRunner>();
            if (cam != null && runner?.World != null)
            {
                int vIdx = -1;
                if (Definition != null)
                {
                    for (int i = 0; i < runner.World.Villages.Count; i++)
                    {
                        if (runner.World.Villages[i].Definition.Id == Definition.VillageId)
                        {
                            vIdx = i;
                            break;
                        }
                    }
                }
                if (vIdx >= 0)
                {
                    if (runner.World.SelectedVillage != vIdx)
                    {
                        runner.World.SelectVillage(vIdx);
                    }
                    Present(runner.World, vIdx, cam);
                }
            }
        }

        public void EnsureBootstrap()
        {
            if (Definition == null)
            {
                string sName = gameObject.scene.name;
                if (!string.IsNullOrEmpty(sName))
                {
#if UNITY_EDITOR
                    Definition = UnityEditor.AssetDatabase.LoadAssetAtPath<VillageSceneDefinition>($"Assets/_Project/Foundation/Villages/{sName}.asset");
#else
                    Definition = Resources.Load<VillageSceneDefinition>(sName);
#endif
                }
            }

            var runner = Object.FindAnyObjectByType<WorldFoundationRunner>();
            if (runner == null)
            {
                var runnerGo = new GameObject("[AutoBootstrap_WorldRunner]");
                runner = runnerGo.AddComponent<WorldFoundationRunner>();
#if UNITY_EDITOR
                var def = UnityEditor.AssetDatabase.LoadAssetAtPath<WorldDefinition>("Assets/_Project/Foundation/WorldDefinition.asset");
                var exp = UnityEditor.AssetDatabase.LoadAssetAtPath<SurvivalExperiment>("Assets/_Project/Foundation/Population/SurvivalExperiment.asset");
#else
                var def = Resources.Load<WorldDefinition>("WorldDefinition");
                var exp = Resources.Load<SurvivalExperiment>("SurvivalExperiment");
#endif
                runner.Initialize(def, exp);
                if (runnerGo.GetComponent<SocialJournalHud>() == null)
                    runnerGo.AddComponent<SocialJournalHud>();
                if (runnerGo.GetComponent<FactionTerritoryView>() == null)
                    runnerGo.AddComponent<FactionTerritoryView>();
            }
            else if (runner.World == null)
            {
#if UNITY_EDITOR
                var def = UnityEditor.AssetDatabase.LoadAssetAtPath<WorldDefinition>("Assets/_Project/Foundation/WorldDefinition.asset");
                var exp = UnityEditor.AssetDatabase.LoadAssetAtPath<SurvivalExperiment>("Assets/_Project/Foundation/Population/SurvivalExperiment.asset");
#else
                var def = Resources.Load<WorldDefinition>("WorldDefinition");
                var exp = Resources.Load<SurvivalExperiment>("SurvivalExperiment");
#endif
                runner.Initialize(def, exp);
            }

            if (CameraTarget == null)
            {
                var target = transform.Find("Camera focus - edit this transform");
                if (target != null) CameraTarget = target;
            }

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                cam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
                camGo.AddComponent<AudioListener>();
                Vector3 targetPos = CameraTarget != null ? CameraTarget.position : transform.position;
                cam.transform.position = targetPos + Quaternion.Euler(CameraAngles) * Vector3.back * CameraDistance;
                cam.transform.rotation = Quaternion.Euler(CameraAngles);
                cam.fieldOfView = CameraFieldOfView;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = ClearSky;
            }

            if (Sun == null)
            {
                var sunTf = transform.Find("Sun");
                if (sunTf != null) Sun = sunTf.GetComponent<Light>();
            }

            EnsureCanvasAndEventSystem();
        }

        public static Canvas EnsureCanvasAndEventSystem()
        {
            var canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                var canvasGo = new GameObject("UI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
            }

            var eventSystem = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                var esGo = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            }

            var modal = Object.FindAnyObjectByType<CharacterSelectionModal>();
            if (modal == null && canvas != null)
            {
                var modalGo = new GameObject("CharacterSelectionModal", typeof(RectTransform));
                modalGo.transform.SetParent(canvas.transform, false);
                modal = modalGo.AddComponent<CharacterSelectionModal>();
                modal.EnsureUIHierarchy();
            }

            var squadHud = Object.FindAnyObjectByType<PlayerSquadHud>();
            if (squadHud == null && canvas != null)
            {
                var squadGo = new GameObject("PlayerSquadHud", typeof(RectTransform));
                squadGo.transform.SetParent(canvas.transform, false);
                squadHud = squadGo.AddComponent<PlayerSquadHud>();
                squadHud.EnsureSquadUI();
            }

            var travelersHud = Object.FindAnyObjectByType<WorldTravelersHud>();
            if (travelersHud == null && canvas != null)
            {
                var travGo = new GameObject("WorldTravelersHud", typeof(RectTransform));
                travGo.transform.SetParent(canvas.transform, false);
                travelersHud = travGo.AddComponent<WorldTravelersHud>();
                travelersHud.EnsureTravelersUI();
            }

            return canvas;
        }

        public void EnsureCohortSpawned()
        {
            var runner = Object.FindAnyObjectByType<WorldFoundationRunner>();
            if (runner == null || runner.Experiment == null || runner.Experiment.Habitats == null) return;

            string vid = Definition != null ? Definition.VillageId : "region_oak_village";
            var expHab = System.Array.Find(runner.Experiment.Habitats, h => h.VillageId == vid);
            if (expHab == null || expHab.Placements == null || expHab.Placements.Length == 0) return;

            var existingViews = GetComponentsInChildren<SurvivorView>(true);
            if (existingViews.Length >= expHab.Placements.Length) return;

            if (existingViews.Length > 0)
            {
                Transform oldRoot = transform.Find("[Survivors]");
                if (oldRoot != null) Destroy(oldRoot.gameObject);
            }

            Transform survivorsRoot = transform.Find("[Survivors]");
            if (survivorsRoot == null)
            {
                var sGo = new GameObject("[Survivors]");
                survivorsRoot = sGo.transform;
                survivorsRoot.SetParent(transform, false);
            }

            for (int p = 0; p < expHab.Placements.Length; p++)
            {
                var pl = expHab.Placements[p];
                var prof = runner.Experiment.Profiles != null ? System.Array.Find(runner.Experiment.Profiles, pr => pr != null && pr.Traits != null && pr.Traits.Id == pl.ProfileId) : null;
                if (prof == null) continue;

                float y = 0f;
                if (Physics.Raycast(new Vector3((float)pl.HomeX, 100f, (float)pl.HomeZ), Vector3.down, out RaycastHit hit, 200f))
                {
                    y = hit.point.y;
                }

                var sGo = new GameObject($"Survivor_{pl.ProfileId}");
                sGo.transform.SetParent(survivorsRoot, false);
                sGo.transform.position = new Vector3((float)pl.HomeX, y, (float)pl.HomeZ);

                var capCol = sGo.AddComponent<CapsuleCollider>();
                capCol.center = new Vector3(0, 1f, 0);
                capCol.height = 2f;
                capCol.radius = 0.5f;
                capCol.isTrigger = true;

                var bodyGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                bodyGo.name = "Body";
                bodyGo.transform.SetParent(sGo.transform, false);
                bodyGo.transform.localPosition = new Vector3(0, 1f, 0);
                bodyGo.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
                var childCol = bodyGo.GetComponent<Collider>();
                if (childCol != null) Destroy(childCol);

                var rend = bodyGo.GetComponent<Renderer>();
                if (rend != null)
                {
                    var mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_BaseColor", prof.Colour);
                    mpb.SetColor("_Color", prof.Colour);
                    rend.SetPropertyBlock(mpb);
                }

                var labelGo = new GameObject("Label");
                labelGo.transform.SetParent(sGo.transform, false);
                labelGo.transform.localPosition = new Vector3(0, 2.2f, 0);
                var tm = labelGo.AddComponent<TextMesh>();
                tm.fontSize = 24;
                tm.characterSize = 0.08f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = Color.white;
                tm.text = prof.Traits.DisplayName;

                var homeGo = new GameObject("Home");
                homeGo.transform.SetParent(sGo.transform, false);
                homeGo.transform.position = new Vector3((float)pl.HomeX, y, (float)pl.HomeZ);

                var waterGo = new GameObject("WaterAccess");
                waterGo.transform.SetParent(sGo.transform, false);
                waterGo.transform.position = new Vector3((float)pl.WaterX, y, (float)pl.WaterZ);

                var foodGo = new GameObject("FoodAccess");
                foodGo.transform.SetParent(sGo.transform, false);
                foodGo.transform.position = new Vector3((float)pl.FoodX, y, (float)pl.FoodZ);

                var view = sGo.AddComponent<SurvivorView>();
                view.ResidentSlot = p;
                view.Profile = prof;
                view.Village = Definition;
                view.Body = bodyGo.transform;
                view.BodyRenderer = rend;
                view.Label = tm;
                view.Home = homeGo.transform;
                view.WaterAccess = waterGo.transform;
                view.FoodAccess = foodGo.transform;
            }
        }

        public void SynchronizeExpandedCohort()
        {
            var runner = Object.FindAnyObjectByType<WorldFoundationRunner>();
            if (runner == null || runner.Survival == null || Definition == null) return;
            var hab = runner.Survival.FindHabitat(Definition.VillageId);
            if (hab == null || hab.Residents == null) return;

            Transform survivorsRoot = transform.Find("[Survivors]");
            if (survivorsRoot == null) return;

            var existingViews = GetComponentsInChildren<SurvivorView>(true);
            if (hab.Residents.Length <= existingViews.Length) return;

            for (int p = 0; p < hab.Residents.Length; p++)
            {
                var res = hab.Residents[p];
                if (res == null || res.Departed || !res.Alive) continue;

                bool found = false;
                for (int v = 0; v < existingViews.Length; v++)
                {
                    if (existingViews[v] != null && existingViews[v].ResidentSlot == p)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    SpawnDynamicSurvivorView(p, res, survivorsRoot, runner);
                }
            }
        }

        private void SpawnDynamicSurvivorView(int slot, SurvivorState res, Transform root, WorldFoundationRunner runner)
        {
            if (res == null || runner?.Experiment == null) return;
            var prof = runner.Experiment.Profiles != null 
                ? System.Array.Find(runner.Experiment.Profiles, pr => pr != null && pr.Traits != null && pr.Traits.Id == res.ProfileId) 
                : null;
            if (prof == null) return;

            float y = (float)res.Y;
            if (Physics.Raycast(new Vector3((float)res.X, 100f, (float)res.Z), Vector3.down, out RaycastHit hit, 200f))
            {
                y = hit.point.y;
            }

            var sGo = new GameObject($"Survivor_{res.ProfileId}");
            sGo.transform.SetParent(root, false);
            sGo.transform.position = new Vector3((float)res.X, y, (float)res.Z);

            var capCol = sGo.AddComponent<CapsuleCollider>();
            capCol.center = new Vector3(0, 1f, 0);
            capCol.height = 2f;
            capCol.radius = 0.5f;
            capCol.isTrigger = true;

            var bodyGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyGo.name = "Body";
            bodyGo.transform.SetParent(sGo.transform, false);
            bodyGo.transform.localPosition = new Vector3(0, 1f, 0);
            bodyGo.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            var childCol = bodyGo.GetComponent<Collider>();
            if (childCol != null) Destroy(childCol);

            var rend = bodyGo.GetComponent<Renderer>();
            if (rend != null)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", prof.Colour);
                mpb.SetColor("_Color", prof.Colour);
                rend.SetPropertyBlock(mpb);
            }

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(sGo.transform, false);
            labelGo.transform.localPosition = new Vector3(0, 2.2f, 0);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.fontSize = 24;
            tm.characterSize = 0.08f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            tm.text = prof.Traits.DisplayName;

            var view = sGo.AddComponent<SurvivorView>();
            view.ResidentSlot = slot;
            view.Profile = prof;
            view.Village = Definition;
            view.Body = bodyGo.transform;
            view.BodyRenderer = rend;
            view.Label = tm;
        }

        public void PurgeAllVisualEntities()
        {
            Transform survivorsRoot = transform.Find("[Survivors]");
            if (survivorsRoot != null)
            {
                DestroyImmediate(survivorsRoot.gameObject);
            }

            var views = FindObjectsByType<SurvivorView>(FindObjectsInactive.Include);
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null) DestroyImmediate(views[i].gameObject);
            }

            // Pre-authored dwellings and buildings by the Director are sacred and NEVER destroyed.

            var transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include);
            for (int i = 0; i < transforms.Length; i++)
            {
                var t = transforms[i];
                if (t == null) continue;
                string n = t.name;
                if (n.StartsWith("House - ") || n.StartsWith("Camp - ") || n.StartsWith("Bedroll") ||
                    n.StartsWith("Dwelling - ") || n == "CanvasTent" || n == "CampfireCircle" ||
                    n.StartsWith("Bazaar - ") || n.StartsWith("Warehouse - ") ||
                    n.StartsWith("Resource visual") || n.StartsWith("Resource label") ||
                    n.StartsWith("WaterSourceZone_") || n.StartsWith("AgriPlotZone_") || n.StartsWith("Fauna_") ||
                    n.StartsWith("Survivor_") || n == "VisionCone" || n == "SelectionRing" ||
                    n == "ToggleTerritoryZonesButton" || n == "TacticalAvatarBar" || n == "SkillHotbar" ||
                    n == "QuestTrackerPanel" || n == "InteractionBanner" || n == "CharacterSelectionModalPanel")
                {
                    DestroyImmediate(t.gameObject);
                }
            }

            var ftView = FindAnyObjectByType<FactionTerritoryView>();
            if (ftView != null)
            {
                ftView.PurgeAllDynamicZones();
            }
        }

        public void Present(WorldClockClimate world,int index,Camera camera)
        {
            var climate=world.Villages[index];var kind=climate.Weather;
            float h=(float)(world.Minutes%1440/60);
            float daylight=Mathf.Clamp01(Mathf.Sin((h-6)/24*Mathf.PI*2)*3);
            bool cloudy=kind==WeatherKind.Rain||kind==WeatherKind.Storm||kind==WeatherKind.Cloudy||kind==WeatherKind.Snow||kind==WeatherKind.Fog;
            Color sky=Color.Lerp(NightSky,cloudy?OvercastSky:ClearSky,daylight);
            float blend=1-Mathf.Exp(-Time.unscaledDeltaTime/Mathf.Max(.1f,WeatherBlendSeconds));
            Color targetBg=Color.Lerp(camera.backgroundColor,sky,blend);
            if(ColorSqrDiff(camera.backgroundColor, targetBg) > 0.00005f)
            {
                camera.backgroundColor=targetBg;
            }

            if(!ambientModeInitialized || RenderSettings.ambientMode != UnityEngine.Rendering.AmbientMode.Flat)
            {
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.fog=true;
                RenderSettings.fogMode=FogMode.ExponentialSquared;
                ambientModeInitialized=true;
            }

            Color targetAmbient=Color.Lerp(new Color(.13f,.16f,.23f),new Color(.63f,.65f,.67f),daylight);
            if(ColorSqrDiff(cachedAmbientLight, targetAmbient) > 0.0001f)
            {
                RenderSettings.ambientLight=targetAmbient;
                cachedAmbientLight=targetAmbient;
            }

            if(ColorSqrDiff(cachedFogColor, camera.backgroundColor) > 0.0001f)
            {
                RenderSettings.fogColor=camera.backgroundColor;
                cachedFogColor=camera.backgroundColor;
            }

            float targetFog=Mathf.Lerp(cachedFogDensity < 0 ? RenderSettings.fogDensity : cachedFogDensity,kind==WeatherKind.Fog?.018f:kind==WeatherKind.Storm?.006f:.0015f,blend);
            if(Mathf.Abs(cachedFogDensity - targetFog) > 0.00002f)
            {
                RenderSettings.fogDensity=targetFog;
                cachedFogDensity=targetFog;
            }

            if(Sun!=null)
            {
                Quaternion targetSunRot=Quaternion.Euler((h-6)*15,35,0);
                if(Quaternion.Angle(cachedSunRotation, targetSunRot) > 0.1f)
                {
                    Sun.transform.rotation=targetSunRot;
                    cachedSunRotation=targetSunRot;
                }

                float targetIntensity=Mathf.Lerp(NightLightIntensity,DayLightIntensity*(cloudy?.65f:1),daylight);
                if(Mathf.Abs(cachedSunIntensity - targetIntensity) > 0.005f)
                {
                    Sun.intensity=targetIntensity;
                    cachedSunIntensity=targetIntensity;
                }
            }

            SetPrecipitation(Rain,ref cachedRainRate,kind==WeatherKind.Rain||kind==WeatherKind.Storm,kind==WeatherKind.Storm?700:350);
            SetPrecipitation(Snow,ref cachedSnowRate,kind==WeatherKind.Snow,120);
        }

        static float ColorSqrDiff(Color a, Color b)
        {
            float dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
            return dr * dr + dg * dg + db * db;
        }

        static void SetPrecipitation(ParticleSystem system,ref float cachedRate,bool active,float rate)
        {
            if(system==null)return;
            float targetRate=active?rate:0f;
            if(Mathf.Abs(cachedRate - targetRate) > 0.05f)
            {
                var emission=system.emission;
                emission.rateOverTime=targetRate;
                cachedRate=targetRate;
                if(active && !system.isPlaying) system.Play();
                else if(!active && system.isPlaying) system.Stop();
            }
        }
        void OnDrawGizmosSelected(){Gizmos.color=Color.cyan;Gizmos.matrix=transform.localToWorldMatrix;Gizmos.DrawWireCube(PlayableBounds.center,PlayableBounds.size);}
    }
}

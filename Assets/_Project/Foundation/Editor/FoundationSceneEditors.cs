using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace WorldFoundation.Editor
{
    [InitializeOnLoad]
    public static class FoundationPlayEntry
    {
        const string ScenePath="Assets/_Project/Foundation/WorldFoundation.unity";
        static FoundationPlayEntry()
        {
            EditorApplication.delayCall += () =>
            {
                var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
                if (scene != null) EditorSceneManager.playModeStartScene = scene;
                SyncBuildScenes();
            };
            EditorApplication.playModeStateChanged += (state) =>
            {
                if (state == PlayModeStateChange.ExitingEditMode)
                {
                    SyncBuildScenes();
                }
            };
        }

        [MenuItem("World Foundation/Sync Build Scenes & Villages")]
        [InitializeOnLoadMethod]
        public static void SyncBuildScenes()
        {
            const string overviewPath = "Assets/_Project/Foundation/WorldFoundation.unity";
            var sceneList = new System.Collections.Generic.List<EditorBuildSettingsScene>();

            // Always add WorldFoundation as index 0
            sceneList.Add(new EditorBuildSettingsScene(overviewPath, true));

            var guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Foundation/Villages" });
            if (guids != null)
            {
                foreach (var guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(path) && path.EndsWith(".unity"))
                    {
                        sceneList.Add(new EditorBuildSettingsScene(path, true));
                    }
                }
            }

            EditorBuildSettings.scenes = sceneList.ToArray();
        }

        [MenuItem("World Foundation/Open World Overview")]
        static void Open(){if(EditorApplication.isPlaying)return;if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}

        [MenuItem("World Foundation/Purge Pre-Authored Dwellings & Obsolete Zones")]
        public static void PurgePreAuthoredDwellingsBatch()
        {
            var guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Foundation/Villages" });
            if (guids == null || guids.Length == 0)
            {
                Debug.Log("No village scenes found in Assets/_Project/Foundation/Villages.");
                return;
            }

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var roots = scene.GetRootGameObjects();
                int purgedCount = 0;
                foreach (var root in roots)
                {
                    var transforms = root.GetComponentsInChildren<Transform>(true);
                    for (int i = transforms.Length - 1; i >= 0; i--)
                    {
                        var t = transforms[i];
                        if (t == null) continue;
                        string n = t.name;
                        if (n.StartsWith("House - ") || n.StartsWith("Camp - ") || n.StartsWith("Bedroll") || n == "CanvasTent" || n == "CampfireCircle" || n.StartsWith("Bazaar - ") || n.StartsWith("Warehouse - "))
                        {
                            if (t.GetComponent<BuildingAuthoring>() == null)
                            {
                                Object.DestroyImmediate(t.gameObject);
                                purgedCount++;
                            }
                        }
                    }
                }
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"Purged {purgedCount} legacy dwellings from {path}");
            }
        }
    }
    [CustomEditor(typeof(VillageSceneDefinition))]
    public sealed class VillageSceneDefinitionEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();var asset=(VillageSceneDefinition)target;
            EditorGUILayout.HelpBox("Edit the village environment in its scene. Play starts the persistent world so time, UI and the scene router remain available.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlaying||asset.Scene==null))
                if(GUILayout.Button("Open village scene for editing")&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(asset.Path);
        }
    }
    [CustomEditor(typeof(WorldFoundationRunner))]
    public sealed class WorldFoundationRunnerEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();var r=(WorldFoundationRunner)target;if(r.World==null)return;
            EditorGUILayout.Space();EditorGUILayout.LabelField("Live Simulation LOD",EditorStyles.boldLabel);
            foreach(var v in r.World.Villages)EditorGUILayout.LabelField(v.Definition.MapLabel,$"{v.LOD} | {v.RefreshCount} updates | age {r.World.Minutes-v.LastRefreshMinutes:0.0}m");
            if(r.Survival!=null)
            {
                EditorGUILayout.Space();EditorGUILayout.LabelField("Population batches and fixed steps",EditorStyles.boldLabel);
                foreach(var v in r.World.Villages)
                {
                    var h=r.Survival.FindHabitat(v.Definition.Id);if(h==null)continue;int alive=0,working=0;
                    foreach(var s in h.Residents){if(s.Alive){alive++;if(s.Action==SurvivalAction.Working)working++;}}
                    var g=v.Definition.Geography;
                    EditorGUILayout.LabelField(v.Definition.MapLabel,$"{alive}/{h.Residents.Length} alive ({working} working) | Diff: W {g.WaterExtractionDifficulty:0.1}x, F {g.FoodForagingDifficulty:0.1}x | {h.Dispatches} batches");
                }
            }
        }
        public override bool RequiresConstantRepaint()=>EditorApplication.isPlaying;
    }
}


using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Core.Editor
{
    /// <summary>
    /// Ensures Play Mode always starts in Assets/_Project/Core/Scenes/Whitebox_Village01.unity
    /// and keeps EditorBuildSettings synced to Core scenes only.
    /// </summary>
    [InitializeOnLoad]
    public static class CorePlayEntry
    {
        public const string DefaultScenePath = "Assets/_Project/Core/Scenes/Whitebox_Village01.unity";
        public const string CoreScenesDir = "Assets/_Project/Core/Scenes";

        static CorePlayEntry()
        {
            EditorApplication.delayCall += Initialize;
        }

        private static void Initialize()
        {
            ApplyPlayModeStartScene();
            SyncBuildScenesIfNeeded();
        }

        [MenuItem("Tools/Core/Open Whitebox Village 01")]
        public static void OpenDefaultScene()
        {
            if (!File.Exists(DefaultScenePath))
            {
                Debug.LogError("[CorePlayEntry] Scene not found: " + DefaultScenePath);
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(DefaultScenePath, OpenSceneMode.Single);
                ApplyPlayModeStartScene();
            }
        }

        [MenuItem("Tools/Core/Sync Core Build Scenes")]
        public static void SyncBuildScenesMenu()
        {
            int count = SyncBuildScenesIfNeeded();
            ApplyPlayModeStartScene();
            Debug.Log("[CorePlayEntry] Synced Core build scenes. count=" + count + ", playModeStartScene=" + DefaultScenePath);
        }

        public static void ApplyPlayModeStartScene()
        {
            SceneAsset startScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DefaultScenePath);
            if (startScene != null && EditorSceneManager.playModeStartScene != startScene)
            {
                EditorSceneManager.playModeStartScene = startScene;
            }
        }

        public static int SyncBuildScenesIfNeeded()
        {
            if (!Directory.Exists(CoreScenesDir))
            {
                return 0;
            }

            string[] files = Directory.GetFiles(CoreScenesDir, "*.unity", SearchOption.AllDirectories);
            List<string> paths = new List<string>(files.Length);
            bool hasDefault = false;

            for (int i = 0; i < files.Length; i++)
            {
                string norm = files[i].Replace('\\', '/');
                if (string.Equals(norm, DefaultScenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    hasDefault = true;
                }
                else
                {
                    paths.Add(norm);
                }
            }

            paths.Sort(System.StringComparer.Ordinal);
            if (hasDefault)
            {
                paths.Insert(0, DefaultScenePath);
            }

            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            bool matches = current != null && current.Length == paths.Count;
            if (matches)
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    if (!current[i].enabled || !string.Equals(current[i].path, paths[i], System.StringComparison.OrdinalIgnoreCase))
                    {
                        matches = false;
                        break;
                    }
                }
            }

            if (!matches)
            {
                EditorBuildSettingsScene[] next = new EditorBuildSettingsScene[paths.Count];
                for (int i = 0; i < paths.Count; i++)
                {
                    next[i] = new EditorBuildSettingsScene(paths[i], true);
                }
                EditorBuildSettings.scenes = next;
            }

            return paths.Count;
        }
    }
}

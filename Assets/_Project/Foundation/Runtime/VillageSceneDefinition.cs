using UnityEngine;
namespace WorldFoundation
{
    [CreateAssetMenu(menuName="World Foundation/Village Scene")]
    public sealed class VillageSceneDefinition:ScriptableObject
    {
        [Tooltip("Stable ID matching a village in WorldDefinition. Renaming the village must not change this ID.")]
        public string VillageId;
#if UNITY_EDITOR
        public UnityEditor.SceneAsset Scene;
        void OnValidate(){ScenePath=Scene==null?"":UnityEditor.AssetDatabase.GetAssetPath(Scene);}
#endif
        [SerializeField,HideInInspector] string ScenePath;
        public string Path
        {
            get
            {
#if UNITY_EDITOR
                if (string.IsNullOrEmpty(ScenePath) && Scene != null)
                    return UnityEditor.AssetDatabase.GetAssetPath(Scene);
#endif
                return ScenePath;
            }
        }
    }
}

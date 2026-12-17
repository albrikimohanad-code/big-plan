using UnityEditor;
using UnityEngine;
namespace WorldFoundation.Editor
{
    [CustomEditor(typeof(WorldDefinition))]
    public sealed class WorldDefinitionEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Probability per weather interval. Each village must total 100%; 0% is excluded. Settings are captured when Play starts. IDs must remain stable.",MessageType.Info);
            DrawDefaultInspector();
            var world=((WorldDefinition)target).Settings;string error=world?.Validate();
            if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Error);
            if(world?.Villages==null)return;
            foreach(var v in world.Villages)
                if(v!=null&&(v.Weather==null||!v.Weather.Valid))EditorGUILayout.HelpBox(v.Name+": weather total must be 100% (current "+(v.Weather?.Total??0).ToString("0.###")+"%). No weather will be generated.",MessageType.Error);
        }
    }
}

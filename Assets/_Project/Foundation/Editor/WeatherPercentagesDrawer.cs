using UnityEditor;
using UnityEngine;
namespace WorldFoundation.Editor
{
    [CustomPropertyDrawer(typeof(WeatherPercentages))]
    public sealed class WeatherPercentagesDrawer:PropertyDrawer
    {
        static readonly string[] Names={"Sunny","Cloudy","Rain","Storm","Snow","Fog","Heatwave"};
        public override float GetPropertyHeight(SerializedProperty property,GUIContent label)=>property.isExpanded?(EditorGUIUtility.singleLineHeight+4)*9:EditorGUIUtility.singleLineHeight;
        public override void OnGUI(Rect rect,SerializedProperty property,GUIContent label)
        {
            EditorGUI.BeginProperty(rect,label,property);
            rect.height=EditorGUIUtility.singleLineHeight;
            property.isExpanded=EditorGUI.Foldout(rect,property.isExpanded,label,true);
            if(property.isExpanded)
            {
                EditorGUI.indentLevel++;float total=0;
                foreach(string name in Names){rect.y+=EditorGUIUtility.singleLineHeight+4;var p=property.FindPropertyRelative(name);EditorGUI.Slider(rect,p,0,100,new GUIContent(name+" %"));total+=p.floatValue;}
                rect.y+=EditorGUIUtility.singleLineHeight+4;EditorGUI.LabelField(rect,"Total",total.ToString("0.###")+"% / 100%"+(Mathf.Abs(total-100)<.001f?"":" - INVALID"));EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }
    }
}

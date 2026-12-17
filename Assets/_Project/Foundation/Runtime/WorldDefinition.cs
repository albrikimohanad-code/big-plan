using UnityEngine;
namespace WorldFoundation
{
    [CreateAssetMenu(menuName="World Foundation/World Definition")]
    public sealed class WorldDefinition:ScriptableObject
    {
        public WorldSettings Settings=new WorldSettings();
        void OnValidate(){if(Settings?.Villages==null)return;foreach(var v in Settings.Villages)if(v!=null&&string.IsNullOrWhiteSpace(v.Id))v.Id=System.Guid.NewGuid().ToString("N");}
    }
}

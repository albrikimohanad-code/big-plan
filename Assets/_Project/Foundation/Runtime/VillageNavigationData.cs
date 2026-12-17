using UnityEngine;
namespace WorldFoundation
{
    [CreateAssetMenu(menuName="World Foundation/Village Navigation Data")]
    public sealed class VillageNavigationData:ScriptableObject
    {
        public VillageSceneDefinition Village;
        public NavigationGrid Grid;
    }
}

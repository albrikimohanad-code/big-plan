using UnityEngine;

namespace WorldFoundation
{
    /// <summary>
    /// Lightweight metadata descriptor for a greybox prototype village zone.
    /// </summary>
    public sealed class ProtoVillageProfile : MonoBehaviour
    {
        public int VillageIndex;
        public string VillageName;
        public string BiomeType;
        public string EconomyFocus;
        public string FactionName;
        public float Prosperity = 0.5f;
        public float DefenseLevel = 0.5f;
        public int ResidentCount = 10;
    }
}

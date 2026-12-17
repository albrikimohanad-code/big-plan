using UnityEngine;
namespace WorldFoundation
{
    public sealed class SurvivalResourceView:MonoBehaviour
    {
        public VillageSceneDefinition Village;
        public bool IsWater;
        public TextMesh Label;
        WorldFoundationRunner runner;float next;
        void Start(){runner=Object.FindAnyObjectByType<WorldFoundationRunner>();}
        void Update()
        {
            if(Label==null)return;var cam=Camera.main;if(cam!=null)Label.transform.rotation=cam.transform.rotation;
            if(Time.unscaledTime<next||runner?.Survival==null)return;next=Time.unscaledTime+.5f;
            var h=runner.Survival.FindHabitat(Village.VillageId);if(h==null)return;
            Label.text=IsWater?$"SPRING | {h.Water:0.0} L shared":$"WILD FOOD | {h.Food:0.0} shared";
        }
    }
}

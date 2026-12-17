using UnityEngine;
namespace WorldFoundation
{
    public sealed class ResourceSiteAuthoring:MonoBehaviour
    {
        public VillageSceneDefinition Village;
        [Tooltip("Position is baked from this Transform. Stable ID must be unique inside the village.")]
        public ResourceSiteDefinition Definition=new ResourceSiteDefinition();
        public bool HideUntilDiscovered=true;
        public Renderer[] Visuals;
        public TextMesh Label;
        WorldFoundationRunner runner;int index=-1;float next;
        void Start(){runner=Object.FindAnyObjectByType<WorldFoundationRunner>();SetVisible(!HideUntilDiscovered);}
        void SetVisible(bool visible){if(Visuals!=null)foreach(var r in Visuals)if(r!=null)r.enabled=visible;if(Label!=null)Label.gameObject.SetActive(visible);}
        void Update()
        {
            if(Time.unscaledTime<next||runner?.Survival==null||Village==null)return;next=Time.unscaledTime+.4f;
            var h=runner.Survival.SocialState(Village.VillageId);if(h==null)return;
            if(index<0){for(int r=0;r<h.Stock.Length;r++)if(runner.Survival.ResourceDefinition(Village.VillageId,r).Id==Definition.Id){index=r;break;}}if(index<0)return;
            int known=0;foreach(var a in h.Agents)if(a.Knowledge[index].Evidence!=EvidenceKind.Unknown)known++;
            SetVisible(!HideUntilDiscovered||known>0);if(Label!=null){Label.text=$"{Definition.Kind} | {h.Stock[index]:0.1} / {Definition.Capacity:0}\nRenew: +{Definition.RenewalPerDay:0.1}/day\nKnown by {known}/{h.Agents.Length}";if(Camera.main!=null)Label.transform.rotation=Camera.main.transform.rotation;}
        }
        void OnDrawGizmosSelected(){Gizmos.color=Definition.Kind==ResourceKind.Water?Color.cyan:Color.green;Gizmos.DrawWireSphere(transform.position,(float)Definition.DetectionMetres);}
    }
}

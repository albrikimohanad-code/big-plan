using UnityEngine;
namespace WorldFoundation {
    public sealed class VillageNavigationAuthoring:MonoBehaviour
    {
        public VillageNavigationData Data;
        [Range(1,4)] public float CellSize=1;
        [Range(.1f,.45f)] public float ResidentRadius=.4f;
        [Tooltip("Bake using World Foundation > Bake Navigation and Placements after editing terrain, colliders or access points.")]
        public bool ShowGrid;
        void OnDrawGizmosSelected(){if(!ShowGrid||Data?.Grid==null)return;var g=Data.Grid;Gizmos.color=new Color(.1f,.8f,.6f,.5f);for(int i=0;i<g.Count;i++)if(g.ValidCell(i))Gizmos.DrawCube(new Vector3((float)g.X(i),g.Elevations[i]+.05f,(float)g.Z(i)),new Vector3((float)g.CellSize*.25f,.05f,(float)g.CellSize*.25f));}
    }
}


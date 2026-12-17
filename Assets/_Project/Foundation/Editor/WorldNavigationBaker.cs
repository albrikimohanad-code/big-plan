using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace WorldFoundation.Editor
{
    public static class WorldNavigationBaker
    {
        [MenuItem("World Foundation/Bake Navigation and Placements")]
        public static void BakeAll()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Bake navigation in Edit mode.");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var foundation=EditorSceneManager.OpenScene("Assets/_Project/Foundation/WorldFoundation.unity",OpenSceneMode.Single);
                var runner=UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();var router=runner.GetComponent<VillageSceneRouter>();
                var result=new List<VillageNavigationData>();foreach(var entry in router.Villages)
                {
                    var scene=EditorSceneManager.OpenScene(entry.Path,OpenSceneMode.Additive);try{result.Add(Bake(scene,entry,runner.Experiment));EditorSceneManager.SaveScene(scene);}finally{EditorSceneManager.CloseScene(scene,true);}
                }
                runner.Experiment.Navigation=result.ToArray();EditorUtility.SetDirty(runner.Experiment);AssetDatabase.SaveAssets();Debug.Log("Navigation and cohort placement bake completed for "+result.Count+" villages.");
            }
            finally{EditorSceneManager.RestoreSceneManagerSetup(setup);}
        }
        public static VillageNavigationData Bake(Scene scene,VillageSceneDefinition entry,SurvivalExperiment experiment)
        {
            VillageEnvironment env=null;foreach(var root in scene.GetRootGameObjects())if((env=root.GetComponentInChildren<VillageEnvironment>())!=null)break;
            if(env==null)throw new InvalidOperationException("Village environment missing.");
            var author=env.GetComponent<VillageNavigationAuthoring>();if(author==null)author=env.gameObject.AddComponent<VillageNavigationAuthoring>();
            var surface=env.GetComponent<NavMeshSurface>();if(surface==null)surface=env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects=CollectObjects.Children;surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.layerMask=1<<0;
            var previous=surface.navMeshData;surface.BuildNavMesh();if(surface.navMeshData==null)throw new InvalidOperationException("NavMesh bake failed.");
            const string folder="Assets/_Project/Foundation/Population/Navigation";if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/_Project/Foundation/Population","Navigation");
            string meshPath=folder+"/"+scene.name+".navmesh.asset";var existing=AssetDatabase.LoadAssetAtPath<NavMeshData>(meshPath);
            if(existing==null)AssetDatabase.CreateAsset(surface.navMeshData,meshPath);
            else{var fresh=surface.navMeshData;surface.RemoveData();EditorUtility.CopySerialized(fresh,existing);surface.navMeshData=existing;surface.AddData();UnityEngine.Object.DestroyImmediate(fresh);EditorUtility.SetDirty(existing);}
            var size=env.PlayableBounds.size;var min=env.transform.TransformPoint(env.PlayableBounds.min);double cell=author.CellSize;
            var g=new NavigationGrid{Width=(int)(size.x/cell)-1,Height=(int)(size.z/cell)-1,OriginX=min.x+cell,OriginZ=min.z+cell,CellSize=cell,AgentRadius=author.ResidentRadius};g.Edges=new byte[g.Count];g.Elevations=new float[g.Count];var valid=new bool[g.Count];var points=new Vector3[g.Count];
            var filter=new NavMeshQueryFilter{agentTypeID=surface.agentTypeID,areaMask=NavMesh.AllAreas};Physics.SyncTransforms();
            for(int i=0;i<g.Count;i++)
            {
                var p=new Vector3((float)g.X(i),100,(float)g.Z(i));if(!Physics.Raycast(p,Vector3.down,out RaycastHit ground,200,1<<0,QueryTriggerInteraction.Ignore)||ground.collider.gameObject.scene!=scene||Vector3.Angle(ground.normal,Vector3.up)>35)continue;
                if(!NavMesh.SamplePosition(ground.point,out NavMeshHit hit,.15f,filter)||Math.Abs(hit.position.x-p.x)>.1||Math.Abs(hit.position.z-p.z)>.1)continue;
                valid[i]=true;points[i]=hit.position;g.Elevations[i]=hit.position.y;
            }
            for(int i=0;i<g.Count;i++)if(valid[i])for(int d=0;d<8;d++)
            {
                int n=g.Neighbor(i,d);if(n<0||!valid[n])continue;if(d>=4&&(!valid[i+NavigationGrid.DX[d]]||!valid[i+NavigationGrid.DZ[d]*g.Width]))continue;
                if(!NavMesh.Raycast(points[i],points[n],out NavMeshHit hit,filter))g.Edges[i]|=(byte)(1<<d);
            }
            MakeReciprocal(g);string error=g.Validate();if(error!=null)throw new InvalidOperationException(error);
            var views=env.GetComponentsInChildren<SurvivorView>(true);var habitat=Array.Find(experiment.Habitats,h=>h.VillageId==entry.VillageId);
            if(habitat==null)throw new InvalidOperationException("Habitat definition missing for "+entry.VillageId);
            if(views.Length>0)
            {
                var placements=new SurvivorPlacement[views.Length];var ids=new HashSet<string>();
                for(int i=0;i<views.Length;i++)
                {
                    var v=views[i];if(v.Profile==null||!ids.Add(v.Profile.Traits.Id)||!Array.Exists(experiment.Profiles,p=>p==v.Profile))throw new InvalidOperationException("Cohort profile mismatch: "+(v.Profile!=null?v.Profile.Traits.Id:"null"));
                    Snap(v.Home,g);Snap(v.WaterAccess,g);Snap(v.FoodAccess,g);v.transform.position=v.Home.position;
                    placements[i]=new SurvivorPlacement{ProfileId=v.Profile.Traits.Id,HomeX=v.Home.position.x,HomeZ=v.Home.position.z,WaterX=v.WaterAccess.position.x,WaterZ=v.WaterAccess.position.z,FoodX=v.FoodAccess.position.x,FoodZ=v.FoodAccess.position.z,ShelterX=v.Home.position.x,ShelterZ=v.Home.position.z};
                }
                habitat.Placements=placements;
            }
            else
            {
                habitat.Placements=Array.Empty<SurvivorPlacement>();
            }
            string dataPath=folder+"/"+scene.name+".asset";var data=AssetDatabase.LoadAssetAtPath<VillageNavigationData>(dataPath);if(data==null){data=ScriptableObject.CreateInstance<VillageNavigationData>();AssetDatabase.CreateAsset(data,dataPath);}data.Village=entry;data.Grid=g;author.Data=data;EditorUtility.SetDirty(data);
            BakeResources(env,habitat,g);
            BakeBuildings(env,habitat,g);
            ValidateDwellingReachability(habitat,g);
            BakeVillageGates(env,habitat,g);
            ValidateVillageGates(habitat,g);
            EditorUtility.SetDirty(experiment);EditorSceneManager.MarkSceneDirty(scene);return data;
        }
        public static void ValidateDwellingReachability(HabitatDefinition habitat,NavigationGrid grid)
        {
            if(habitat==null||habitat.Placements==null||habitat.Placements.Length==0)return;
            if(habitat.Resources==null||habitat.Resources.Length==0)
            {
                Debug.LogWarning("[WorldNavigationBaker] Village "+habitat.VillageId+" has no resource sites defined.");
                return;
            }
            int[] components=ComputeComponents(grid);
            var foodComponents=new HashSet<int>();
            var waterComponents=new HashSet<int>();
            for(int r=0;r<habitat.Resources.Length;r++)
            {
                var res=habitat.Resources[r];
                int resCell=FindNearestWalkableCell(grid,res.X,res.Z,5.0);
                if(resCell>=0)
                {
                    int compId=components[resCell];
                    if(compId>0)
                    {
                        if(res.Kind==ResourceKind.Food)foodComponents.Add(compId);
                        else if(res.Kind==ResourceKind.Water)waterComponents.Add(compId);
                    }
                }
            }
            for(int i=0;i<habitat.Placements.Length;i++)
            {
                var p=habitat.Placements[i];
                int homeCell=FindNearestWalkableCell(grid,p.HomeX,p.HomeZ,5.0);
                if(homeCell<0)
                    throw new InvalidOperationException($"[WorldNavigationBaker] Placement {p.ProfileId} in village {habitat.VillageId} at ({p.HomeX:F1}, {p.HomeZ:F1}) has no walkable navigation cell within 5m.");
                int homeComp=components[homeCell];
                if(homeComp==0)
                    throw new InvalidOperationException($"[WorldNavigationBaker] Placement {p.ProfileId} in village {habitat.VillageId} at ({p.HomeX:F1}, {p.HomeZ:F1}) is on an unwalkable cell.");
                bool canReachFood=foodComponents.Contains(homeComp);
                bool canReachWater=waterComponents.Contains(homeComp);
                bool foodDefined = foodComponents.Count > 0;
                bool waterDefined = waterComponents.Count > 0;
                if((foodDefined && !canReachFood) || (waterDefined && !canReachWater))
                    Debug.LogWarning($"[WorldNavigationBaker] Reachability warning: Placement {p.ProfileId} in village {habitat.VillageId} at ({p.HomeX:F1}, {p.HomeZ:F1}) is on navigation component #{homeComp} and cannot reach basic resources (Food: {canReachFood}, Water: {canReachWater}).");
            }
        }
        public static void BakeVillageGates(VillageEnvironment env,HabitatDefinition habitat,NavigationGrid grid)
        {
            if(habitat==null||grid==null)return;
            Transform inGate=null,outGate=null;
            if(env!=null)
            {
                var allTransforms=env.GetComponentsInChildren<Transform>(true);
                foreach(var t in allTransforms)
                {
                    string name=t.gameObject.name.ToLowerInvariant();
                    if(inGate==null&&(name.Contains("entrance")||name.Contains("entry")||name.Contains("ingate")))
                        inGate=t;
                    else if(outGate==null&&(name.Contains("exit")||name.Contains("depart")||name.Contains("outgate")))
                        outGate=t;
                }
            }
            if(inGate!=null&&outGate!=null)
            {
                Snap(inGate,grid);
                Snap(outGate,grid);
                habitat.EntranceX=inGate.position.x;
                habitat.EntranceZ=inGate.position.z;
                habitat.ExitX=outGate.position.x;
                habitat.ExitZ=outGate.position.z;
            }
            else if(habitat.EntranceX==0&&habitat.EntranceZ==0&&habitat.ExitX==0&&habitat.ExitZ==0)
            {
                double targetExitX=40.0;
                double targetExitZ=0.0;
                double targetEntX=40.0;
                double targetEntZ=6.0;
                int exitCell=FindNearestWalkableCell(grid,targetExitX,targetExitZ,10.0);
                int entCell=FindNearestWalkableCell(grid,targetEntX,targetEntZ,10.0);
                if(exitCell>=0&&entCell>=0)
                {
                    habitat.ExitX=grid.X(exitCell);
                    habitat.ExitZ=grid.Z(exitCell);
                    habitat.EntranceX=grid.X(entCell);
                    habitat.EntranceZ=grid.Z(entCell);
                }
                else
                {
                    int bestOut=-1,bestIn=-1;
                    for(int c=0;c<grid.Count;c++)
                    {
                        if(!grid.ValidCell(c))continue;
                        if(bestOut<0)bestOut=c;
                        else
                        {
                            double ddx=grid.X(c)-grid.X(bestOut);
                            double ddz=grid.Z(c)-grid.Z(bestOut);
                            if(ddx*ddx+ddz*ddz>=16.0)
                            {
                                bestIn=c;
                                break;
                            }
                        }
                    }
                    if(bestOut>=0&&bestIn>=0)
                    {
                        habitat.ExitX=grid.X(bestOut);
                        habitat.ExitZ=grid.Z(bestOut);
                        habitat.EntranceX=grid.X(bestIn);
                        habitat.EntranceZ=grid.Z(bestIn);
                    }
                }
            }
        }
        public static void ValidateVillageGates(HabitatDefinition habitat,NavigationGrid grid)
        {
            if(habitat==null||grid==null)return;
            if(habitat.EntranceX==0&&habitat.EntranceZ==0&&habitat.ExitX==0&&habitat.ExitZ==0)
            {
                Debug.LogWarning("[WorldNavigationBaker] Village "+habitat.VillageId+" has unauthored gate coordinates (0, 0).");
                return;
            }
            double dx=habitat.EntranceX-habitat.ExitX;
            double dz=habitat.EntranceZ-habitat.ExitZ;
            double dist=Math.Sqrt(dx*dx+dz*dz);
            if(dist<4.0)
                throw new InvalidOperationException($"[WorldNavigationBaker] Village {habitat.VillageId} EntranceGate ({habitat.EntranceX:F1}, {habitat.EntranceZ:F1}) and ExitGate ({habitat.ExitX:F1}, {habitat.ExitZ:F1}) must be separated by at least 4.0m (current: {dist:F2}m) to prevent head-on collision deadlocks.");
            int inCell=FindNearestWalkableCell(grid,habitat.EntranceX,habitat.EntranceZ,5.0);
            int outCell=FindNearestWalkableCell(grid,habitat.ExitX,habitat.ExitZ,5.0);
            if(inCell<0||outCell<0)
                throw new InvalidOperationException($"[WorldNavigationBaker] Village {habitat.VillageId} gates must be placed within 5m of walkable ground (EntranceCell: {inCell}, ExitCell: {outCell}).");
            int[] components=ComputeComponents(grid);
            int inComp=components[inCell];
            int outComp=components[outCell];
            if(inComp==0||outComp==0||inComp!=outComp)
                throw new InvalidOperationException($"[WorldNavigationBaker] Village {habitat.VillageId} EntranceGate (component #{inComp}) and ExitGate (component #{outComp}) must be on the same walkable connected component.");
            if(habitat.Resources!=null&&habitat.Resources.Length>0)
            {
                bool canReachFood=false,canReachWater=false;
                for(int r=0;r<habitat.Resources.Length;r++)
                {
                    var res=habitat.Resources[r];
                    int resCell=FindNearestWalkableCell(grid,res.X,res.Z,5.0);
                    if(resCell>=0&&components[resCell]==inComp)
                    {
                        if(res.Kind==ResourceKind.Food)canReachFood=true;
                        else if(res.Kind==ResourceKind.Water)canReachWater=true;
                    }
                }
                bool foodDefined = false, waterDefined = false;
                for(int r=0;r<habitat.Resources.Length;r++)
                {
                    if(habitat.Resources[r].Kind==ResourceKind.Food)foodDefined=true;
                    else if(habitat.Resources[r].Kind==ResourceKind.Water)waterDefined=true;
                }
                if((foodDefined && !canReachFood) || (waterDefined && !canReachWater))
                    Debug.LogWarning($"[WorldNavigationBaker] Village {habitat.VillageId} gates on component #{inComp} cannot reach basic resources (Food: {canReachFood}, Water: {canReachWater}).");
            }
        }
        public static int[] ComputeComponents(NavigationGrid grid)
        {
            var components=new int[grid.Count];
            var queue=new int[grid.Count];
            int id=0;
            for(int c=0;c<grid.Count;c++)
            {
                if(grid.ValidCell(c)&&components[c]==0)
                {
                    id++;
                    int read=0,write=1;
                    queue[0]=c;
                    components[c]=id;
                    while(read<write)
                    {
                        int node=queue[read++];
                        for(int d=0;d<8;d++)
                        {
                            if((grid.Edges[node]&(1<<d))!=0)
                            {
                                int n=grid.Neighbor(node,d);
                                if(n>=0&&grid.ValidCell(n)&&components[n]==0)
                                {
                                    components[n]=id;
                                    queue[write++]=n;
                                }
                            }
                        }
                    }
                }
            }
            return components;
        }
        public static int FindNearestWalkableCell(NavigationGrid grid,double x,double z,double maxDistanceMetres=5.0)
        {
            int cell=grid.Cell(x,z);
            if(cell>=0&&grid.ValidCell(cell))return cell;
            int best=-1;
            double maxDistSq=maxDistanceMetres*maxDistanceMetres;
            double bestDist=double.PositiveInfinity;
            for(int i=0;i<grid.Count;i++)
            {
                if(!grid.ValidCell(i))continue;
                double dx=grid.X(i)-x,dz=grid.Z(i)-z,ds=dx*dx+dz*dz;
                if(ds<bestDist)
                {
                    bestDist=ds;
                    best=i;
                }
            }
            return(bestDist<=maxDistSq)?best:-1;
        }
        public static void BakeResources(VillageEnvironment env,HabitatDefinition habitat,NavigationGrid grid)
        {
            var sites=env.GetComponentsInChildren<ResourceSiteAuthoring>(true);if(sites.Length==0){habitat.Resources=Array.Empty<ResourceSiteDefinition>();return;}
            Array.Sort(sites,(a,b)=>StringComparer.Ordinal.Compare(a.Definition.Id,b.Definition.Id));
            var result=new ResourceSiteDefinition[sites.Length];var ids=new HashSet<string>();
            double foodCapacity=0,waterCapacity=0,initialFood=0,initialWater=0,foodRenewal=0,waterRenewal=0;
            for(int i=0;i<sites.Length;i++){
                var a=sites[i];if(a.Village!=env.Definition||string.IsNullOrWhiteSpace(a.Definition.Id)||!ids.Add(a.Definition.Id))throw new InvalidOperationException("Assign a unique resource ID and matching village.");
                Snap(a.transform,grid);var r=a.Definition.Copy();r.X=a.transform.position.x;r.Z=a.transform.position.z;a.Definition.X=r.X;a.Definition.Z=r.Z;result[i]=r;
                if(r.Kind==ResourceKind.Water){waterCapacity+=r.Capacity;initialWater+=r.Initial;waterRenewal+=r.RenewalPerDay;}
                else{foodCapacity+=r.Capacity;initialFood+=r.Initial;foodRenewal+=r.RenewalPerDay;}
                EditorUtility.SetDirty(a);
            }
            habitat.Resources=result;habitat.FoodCapacity=foodCapacity;habitat.WaterCapacity=waterCapacity;habitat.InitialFood=initialFood;habitat.InitialWater=initialWater;habitat.FoodRegrowthPerDay=foodRenewal;habitat.WaterRenewalPerDay=waterRenewal;
        }
        public static void BakeBuildings(VillageEnvironment env,HabitatDefinition habitat,NavigationGrid grid)
        {
            if(env==null||habitat==null)return;
            var buildings=env.GetComponentsInChildren<BuildingAuthoring>(true);
            int vacantHouses=0;
            int vacantCamps=0;
            for(int i=0;i<buildings.Length;i++)
            {
                var b=buildings[i];
                if(b==null)continue;
                switch(b.Kind)
                {
                    case BuildingKind.House:
                        vacantHouses++;
                        break;
                    case BuildingKind.Camp:
                        vacantCamps++;
                        break;
                    case BuildingKind.CommunalWarehouse:
                        habitat.HasPublicWarehouse=true;
                        habitat.WarehouseX=b.transform.position.x;
                        habitat.WarehouseZ=b.transform.position.z;
                        if(b.FoodStorageCapacity>0)habitat.WarehouseFoodCapacity=b.FoodStorageCapacity;
                        if(b.WaterStorageCapacity>0)habitat.WarehouseWaterCapacity=b.WaterStorageCapacity;
                        break;
                    case BuildingKind.MarketBazaar:
                        habitat.HasMarket=true;
                        habitat.MarketX=b.transform.position.x;
                        habitat.MarketZ=b.transform.position.z;
                        break;
                }
            }
            habitat.VacantHouses=vacantHouses;
            habitat.VacantCamps=vacantCamps;
        }
        public static int MakeReciprocal(NavigationGrid grid)
        {
            // This authoring tool models walking terrain, not one-way links. Border sampling can produce asymmetric raycast results; keep only connections verified in both directions.
            int removed=0;for(int c=0;c<grid.Count;c++)for(int d=0;d<8;d++)if((grid.Edges[c]&(1<<d))!=0){int next=grid.Neighbor(c,d);bool reverse=false;for(int r=0;r<8;r++)if((grid.Edges[next]&(1<<r))!=0&&grid.Neighbor(next,r)==c){reverse=true;break;}if(!reverse){grid.Edges[c]&=(byte)~(1<<d);removed++;}}return removed;
        }
        static void Snap(Transform point,NavigationGrid grid)
        {
            if(point==null)throw new InvalidOperationException("Missing access point.");int best=-1;double distance=double.PositiveInfinity;
            for(int i=0;i<grid.Count;i++)if(grid.ValidCell(i)){double dx=grid.X(i)-point.position.x,dz=grid.Z(i)-point.position.z,ds=dx*dx+dz*dz;if(ds<distance){distance=ds;best=i;}}
            if(best<0||distance>9)throw new InvalidOperationException("Access point is more than 3m from walkable ground; reposition it before baking.");
            point.position=new Vector3((float)grid.X(best),grid.Elevations[best],(float)grid.Z(best));
        }
    }
    [CustomEditor(typeof(VillageNavigationAuthoring))]
    public sealed class VillageNavigationAuthoringEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI(){DrawDefaultInspector();if(!EditorApplication.isPlaying&&GUILayout.Button("Bake all navigation and placements"))WorldNavigationBaker.BakeAll();}
    }
}

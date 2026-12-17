using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using WorldFoundation;
public static class VillageSceneAudit
{
 public static object Main()
 {
  var foundation=SceneManager.GetActiveScene();var router=UnityEngine.Object.FindAnyObjectByType<VillageSceneRouter>();int missing=0,colliders=0,terrains=0;bool names=true,physics=true;int actors=0;
  foreach(var entry in router.Villages)
  {
   var scene=EditorSceneManager.OpenScene(entry.Path,OpenSceneMode.Additive);
   try
   {
    var env=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<VillageEnvironment>(true)).Single();names&=env.Definition==entry;
    var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true));
    foreach(var t in all){missing+=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);if(t.name.StartsWith("Building_")||t.name.StartsWith("Character_"))actors++;}
    var c=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).ToArray();colliders+=c.Length;physics&=c.Length>=5&&c.All(x=>x.enabled&&!x.isTrigger);
    terrains+=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Terrain>(true)).Count();
   }finally{EditorSceneManager.CloseScene(scene,true);}
  }
  SceneManager.SetActiveScene(foundation);
  if(missing!=0||actors!=0||!names||!physics)throw new Exception("Scene audit failed");
  return new{missingScripts=missing,legacyActorsOrBuildings=actors,colliders,terrains,catalogIdsValid=names,enabledBuildScenes=EditorBuildSettings.scenes.Count(s=>s.enabled),playEntry=EditorSceneManager.playModeStartScene.name};
 }
}

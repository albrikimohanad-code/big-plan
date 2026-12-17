using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using WorldFoundation;
public static class SurvivalLiveChecks
{
 static int count;static void Check(bool v,string label){if(!v)throw new Exception(label);count++;}
 static async Task Ready(VillageSceneRouter r){for(int i=0;i<150&&r.Busy;i++)await Task.Delay(40);Check(!r.Busy&&r.Error==null,"router ready");}
 public static async Task<object> Main()
 {
  var r=UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();Check(r.World!=null&&r.Survival!=null,r.Error??"world/population missing");r.Speed=0;
  var sim=r.Survival;var router=r.GetComponent<VillageSceneRouter>();var hud=r.GetComponent<SurvivalComparisonHud>();
  Check(sim.Habitats.Count==10&&sim.Habitats.Sum(h=>h.Residents.Length)==500,"500 persistent residents");int frame=Time.frameCount;await Task.Delay(200);Check(Time.frameCount>frame,"player loop running");
  for(int i=0;i<10;i++)
  {
   router.Enter(i);await Ready(router);await Task.Delay(100);var views=UnityEngine.Object.FindObjectsByType<SurvivorView>();Check(views.Length==50,"exactly fifty visual actors "+i);Check(views.All(v=>v.State!=null&&v.State.VillageId==router.Environment.Definition.VillageId),"views bind correct village "+i);
  }
  router.Enter(0);await Ready(router);var originalWorld=r.World.CaptureSave();var originalPopulation=sim.CaptureSave();
  // Independent deterministic reference using the same authored cohort, starting at the original world time.
  var referenceWorld=new WorldClockClimate(r.Definition.Settings);var reference=r.Experiment.Create(referenceWorld);referenceWorld.RestoreSave(originalWorld);reference.RestoreSave(originalPopulation);
  long active=sim.Habitats[0].Dispatches,far=sim.Habitats[4].Dispatches;r.Speed=100;double before=r.World.Minutes;await Task.Delay(2000);r.Speed=0;double after=r.World.Minutes;Check(after>before+1,"requested 100x advances complete physiology within the configured frame budget");
  Check(sim.Habitats[0].Dispatches-active>sim.Habitats[4].Dispatches-far,"active and distant batch cadence differs");
  sim.Update(true);referenceWorld.RestoreMinutes(after);reference.Update(true);
  for(int i=0;i<10;i++)for(int p=0;p<sim.Habitats[i].Residents.Length;p++)
  {
   var a=sim.Habitats[i].Residents[p];var b=reference.Habitats[i].Residents[p];Check(a.Health==b.Health&&a.Food==b.Food&&a.Water==b.Water&&a.X==b.X&&a.Z==b.Z&&a.DeathMinute==b.DeathMinute,"live/reference equivalence "+i+"/"+p);
  }
  // Actual file persistence, preserving existing user save, backup and temp bytes.
  var persistence=r.GetComponent<FoundationPersistence>();string[] paths={persistence.SavePath,persistence.SavePath+".tmp",persistence.SavePath+".bak"};var bytes=paths.Select(p=>System.IO.File.Exists(p)?System.IO.File.ReadAllBytes(p):null).ToArray();
  string snapshot=JsonUtility.ToJson(sim.CaptureSave());double savedMinute=r.World.Minutes;
  try
  {
   persistence.SaveWorld();Check(persistence.Status=="World saved.","combined save succeeds");r.World.Advance(123.5);sim.Update(true);persistence.LoadWorld();Check(persistence.Status=="World restored."&&r.World.Minutes==savedMinute&&JsonUtility.ToJson(sim.CaptureSave())==snapshot,"combined file load restores all population state");
   var invalid=JsonUtility.FromJson<PopulationWorldSave>(System.IO.File.ReadAllText(persistence.SavePath));invalid.Population.Habitats[0].Residents[0].Health=-2;System.IO.File.WriteAllText(persistence.SavePath,JsonUtility.ToJson(invalid));persistence.LoadWorld();Check(persistence.Status.StartsWith("Load rejected:")&&r.World.Minutes==savedMinute&&JsonUtility.ToJson(sim.CaptureSave())==snapshot,"corrupt population rejected atomically");
  }finally{for(int i=0;i<paths.Length;i++){if(bytes[i]==null){if(System.IO.File.Exists(paths[i]))System.IO.File.Delete(paths[i]);}else System.IO.File.WriteAllBytes(paths[i],bytes[i]);}}
  hud.Toggle();hud.SelectProfile(6);await Task.Delay(500);Check(hud.Cells.Length==80&&hud.Cells.All(c=>!string.IsNullOrEmpty(c.text)),"comparison has all eighty populated cells");
  int deaths=sim.Habitats.Sum(h=>h.Residents.Count(s=>!s.Alive));
  return new {passed=count,frames=Time.frameCount-frame,minutesAdvanced=after-before,activeDispatches=sim.Habitats[0].Dispatches-active,distantDispatches=sim.Habitats[4].Dispatches-far,deaths,earliest=sim.EarliestDeath()?.DeathCause.ToString(),consoleReviewRequired=true};
 }
}


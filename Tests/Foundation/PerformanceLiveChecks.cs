using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using WorldFoundation;
public static class FinalPerformanceProbe {
 public static async Task<object> Main(){
 var r=UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();var router=UnityEngine.Object.FindAnyObjectByType<VillageSceneRouter>();
 while(router.Busy)await Task.Delay(10);r.Speed=100;await Task.Delay(1500);
 int start=Time.frameCount,last=start,samples=0;double before=r.World.Minutes,maxLag=0,maxSim=0;var durations=new List<double>();var watch=System.Diagnostics.Stopwatch.StartNew();
 while(watch.Elapsed.TotalSeconds<6){await Task.Delay(1);if(Time.frameCount==last)continue;last=Time.frameCount;samples++;durations.Add(Time.unscaledDeltaTime*1000);maxSim=Math.Max(maxSim,r.Survival.LastRealtimeMilliseconds);foreach(var h in r.Survival.Habitats)maxLag=Math.Max(maxLag,r.Survival.VillagePendingTicks(h.VillageId));}
 double advance=r.World.Minutes-before;r.Speed=0;durations.Sort();
 var loads=new List<double>();for(int i=1;i<10;i++){watch.Restart();router.Enter(i);while(router.Busy&&watch.Elapsed.TotalSeconds<10)await Task.Delay(1);if(router.Busy||router.Error!=null||router.CurrentVillage!=i)throw new Exception("Transition failed "+i+":"+router.Error);loads.Add(watch.Elapsed.TotalSeconds);}
 router.Enter(0);router.Enter(4);router.Back();watch.Restart();while(router.Busy&&watch.Elapsed.TotalSeconds<10)await Task.Delay(1);bool cancelled=router.CurrentVillage==-1&&!router.Busy;
 router.Enter(0);watch.Restart();while(router.Busy&&watch.Elapsed.TotalSeconds<10)await Task.Delay(1);
 var views=UnityEngine.Object.FindObjectsByType<SurvivorView>();var positions=new double[views.Length];for(int i=0;i<views.Length;i++)positions[i]=views[i].State.Y;await Task.Delay(100);bool readOnly=true;for(int i=0;i<views.Length;i++)if(positions[i]!=views[i].State.Y)readOnly=false;
 return new {frames=last-start,samples,medianFrameMs=durations[durations.Count/2],p95FrameMs=durations[(int)(durations.Count*.95)],maxFrameMs=durations[durations.Count-1],maxSimulationMs=maxSim,maxLagTicks=maxLag,gameMinutesAdvanced=advance,loadSeconds=loads,rapidCancellation=cancelled,viewDoesNotMutateHeight=readOnly,visibleCharacters=views.Length,scenes=UnityEngine.SceneManagement.SceneManager.sceneCount,router.Error};
 }
}

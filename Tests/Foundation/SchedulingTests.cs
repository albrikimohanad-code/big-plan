using System;
using System.Text.Json;
using WorldFoundation;
class SchedulingTests {
 static int checks;static void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;Console.WriteLine("PASS "+text);}
 static WorldSettings Config(){var w=new WorldSettings();for(int i=0;i<10;i++)w.Villages.Add(new VillageDefinition{Id="v"+i});return w;}
 static HabitatDefinition[] Habitats(){var h=new HabitatDefinition[10];for(int i=0;i<h.Length;i++)h[i]=new HabitatDefinition{VillageId="v"+i,Navigation=NavigationGrid.Open(16,16,1,-8,-8),Placements=new[]{new SurvivorPlacement{ProfileId="p",HomeX=0,WaterX=1,FoodX=2}}};return h;}
 static SurvivalSimulation Sim(WorldClockClimate w)=>new SurvivalSimulation(w,new SurvivalRules(),new[]{new SurvivorTraits{Id="p"}},Habitats());
 static string Data(SurvivorState s)=>JsonSerializer.Serialize(s,new JsonSerializerOptions{IncludeFields=true});
 static void Main(){
 var a=new WorldClockClimate(Config());var b=new WorldClockClimate(Config());var sim=Sim(a);var reference=Sim(b);a.SelectVillage(0);
 for(int frame=0;frame<2000;frame++){
  double advance=Math.Max(0,sim.OldestCompletedMinute+2*sim.StepMinutes-a.Minutes);a.Advance(Math.Min(.1,advance));sim.UpdateRealtime(3,1000);
  foreach(var h in sim.Habitats)if(sim.VillagePendingTicks(h.VillageId)>2)throw new Exception("unbounded debt");
 }
 Check(a.Minutes>sim.StartMinutes+1,"clock progresses under heavy tick budget without accumulating village debt");
 Check(sim.Habitats[9].CompletedTicks>0,"last background village is not starved by active village");
 b.Advance(a.Minutes-reference.StartMinutes);reference.Update(true);sim.Update(true);
 for(int i=0;i<10;i++)Check(Data(sim.Habitats[i].Residents[0])==Data(reference.Habitats[i].Residents[0]),"budgeted simulation equals exact reference "+i);
 a.Advance(1);long before=sim.Habitats[0].CompletedTicks;sim.UpdateRealtime(1,1000);long total=0;foreach(var h in sim.Habitats)total+=h.CompletedTicks-before;Check(total==1,"one-tick budget is respected");
 var trail=new MotionTrail();trail.Add(0,0,0,0);trail.Add(1,1,1,0);trail.Add(2,1,2,1);trail.Sample(.5,out double x,out double y,out double z);Check(x==.5&&y==.5&&z==0,"motion follows first leg with interpolated height");trail.Sample(1.5,out x,out y,out z);Check(x==1&&y==1.5&&z==.5,"motion follows second leg instead of cutting corner");trail.Add(0,4,5,6);trail.Sample(0,out x,out y,out z);Check(x==4&&y==5&&z==6,"rewind clears stale presentation history");
 for(int i=0;i<1000;i++)trail.Add(i,i,0,0);trail.Sample(999,out x,out y,out z);Check(x==999,"bounded history retains latest sample");
 long bytes=GC.GetAllocatedBytesForCurrentThread();for(int i=1000;i<2000;i++){trail.Add(i,i,0,0);trail.Sample(i-.5,out x,out y,out z);}Check(GC.GetAllocatedBytesForCurrentThread()==bytes,"warmed presentation interpolation allocates zero bytes");
 Console.WriteLine(checks+" scheduling and presentation checks passed.");
 }
}


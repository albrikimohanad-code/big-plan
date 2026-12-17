using System;
using WorldFoundation;
class SurvivalTests
{
 static int count;static void Check(bool value,string message){if(!value)throw new Exception(message);count++;Console.WriteLine("PASS "+message);}
 static WorldSettings WorldConfig(double temperature=22,int villages=2){var c=new WorldSettings();for(int i=0;i<villages;i++)c.Villages.Add(new VillageDefinition{Id="v"+i,MeanTemperature=(float)temperature,DailyTemperatureSwing=0,Weather=new WeatherPercentages{Sunny=100,Cloudy=0,Rain=0,Storm=0,Fog=0}});return c;}
 static SurvivorTraits[] Profiles()=>new[]{new SurvivorTraits{Id="p0",DisplayName="Balanced"},new SurvivorTraits{Id="p1",DisplayName="Protected",ColdTolerance=90,Insulation=1.5}};
 static HabitatDefinition[] Habitats(int n=2){var h=new HabitatDefinition[n];for(int i=0;i<n;i++)h[i]=new HabitatDefinition{VillageId="v"+i,Navigation=NavigationGrid.Open(64,64),Placements=new[]{new SurvivorPlacement{ProfileId="p0",HomeX=-3,WaterX=-3,WaterZ=18,FoodX=-3,FoodZ=-18},new SurvivorPlacement{ProfileId="p1",HomeX=3,WaterX=3,WaterZ=18,FoodX=3,FoodZ=-18}}};return h;}
 static void Equal(SurvivorState a,SurvivorState b,string label){Check(a.Health==b.Health&&a.Hunger==b.Hunger&&a.Thirst==b.Thirst&&a.BodyTemperature==b.BodyTemperature&&a.X==b.X&&a.Z==b.Z&&a.Food==b.Food&&a.Water==b.Water&&a.DeathMinute==b.DeathMinute,label);}
 static void Main()
 {
  var config=WorldConfig(-12);var wa=new WorldClockClimate(config);var wb=new WorldClockClimate(config);var a=new SurvivalSimulation(wa,new SurvivalRules(),Profiles(),Habitats());var b=new SurvivalSimulation(wb,new SurvivalRules(),Profiles(),Habitats());wa.SelectVillage(0);
  for(int t=0;t<1440;t++){wa.Advance(1);a.Update();}wb.Advance(1440);b.Update(true);a.Update(true);
  for(int i=0;i<2;i++)for(int p=0;p<2;p++)Equal(a.Habitats[i].Residents[p],b.Habitats[i].Residents[p],"LOD and frame partition equivalence "+i+"/"+p);
  Check(a.Habitats[0].Dispatches>a.Habitats[1].Dispatches,"LOD batches work without skipping physiology ticks");
  Check(!a.Habitats[0].Residents[0].Alive&&a.Habitats[0].Residents[0].DeathCause==MortalityCause.ColdExposure,"cold causes an explained death");Check(a.Habitats[0].Residents[1].Alive||a.Habitats[0].Residents[1].DeathMinute>a.Habitats[0].Residents[0].DeathMinute,"insulation and cold tolerance improve survival");
  Equal(a.Habitats[0].Residents[0],a.Habitats[1].Residents[0],"identical climate and cohort produce identical results across villages");
  var dead=a.Habitats[0].Residents[0].Copy();wa.Advance(1440);a.Update(true);Equal(dead,a.Habitats[0].Residents[0],"dead actors stop acting and consuming");
  wa=new WorldClockClimate(WorldConfig());a=new SurvivalSimulation(wa,new SurvivalRules(),Profiles(),Habitats());wa.Advance(1440);a.Update(true);Check(a.Habitats[0].Residents[0].Alive&&a.Habitats[0].Residents[0].Health>95,"temperate supplied population survives");
  var resources=Habitats();foreach(var h in resources){h.InitialWater=0;h.WaterRenewalPerDay=0;h.InitialFood=0;h.FoodRegrowthPerDay=0;}
  var traits=Profiles();foreach(var p in traits){p.InitialFood=0;p.InitialWater=0;}
  wa=new WorldClockClimate(WorldConfig());a=new SurvivalSimulation(wa,new SurvivalRules(),traits,resources);wa.Advance(7*1440);a.Update(true);Check(a.EarliestDeath()!=null&&a.EarliestDeath().DeathCause==MortalityCause.Dehydration,"empty supplies cause dehydration, not invented food or water");
  wa=new WorldClockClimate(WorldConfig(60));a=new SurvivalSimulation(wa,new SurvivalRules(),Profiles(),Habitats());wa.Advance(1440);a.Update(true);Check(a.EarliestDeath()?.DeathCause==MortalityCause.HeatExposure,"extreme heat produces heat injury and death");
  wa=new WorldClockClimate(WorldConfig());a=new SurvivalSimulation(wa,new SurvivalRules(),Profiles(),Habitats());wa.Advance(123.47);a.Update(true);var ws=wa.CaptureSave();var ss=a.CaptureSave();wa.Advance(1440);a.Update(true);var expected=a.Habitats[0].Residents[0].Copy();wa.RestoreSave(ws);a.RestoreSave(ss);wa.Advance(1440);a.Update(true);Equal(expected,a.Habitats[0].Residents[0],"fractional-tick save/load continuation is identical");
  bool reject=false;ss.Habitats[0].Residents[0].Health=double.NaN;try{a.ValidateSave(ss,ss.WorldMinutes);}catch(ArgumentException){reject=true;}Check(reject,"invalid snapshot rejected before mutation");
  wa=new WorldClockClimate(WorldConfig());a=new SurvivalSimulation(wa,new SurvivalRules(),Profiles(),Habitats());wa.Advance(10);a.Update(true);long bytes=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++){wa.Advance(.25);a.Update();}Check(GC.GetAllocatedBytesForCurrentThread()-bytes==0,"1000 survival updates allocate zero bytes");
  var bad=Profiles();bad[0].Insulation=double.NaN;reject=false;try{new SurvivalSimulation(wa,new SurvivalRules(),bad,Habitats());}catch(ArgumentException){reject=true;}Check(reject,"nonfinite traits rejected");
  Console.WriteLine(count+" survival tests passed.");
 }
}


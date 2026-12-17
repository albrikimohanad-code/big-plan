using System;
using WorldFoundation;
class VillageTests
{
 static int count;static void Check(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
 static WorldSettings Config(){var c=new WorldSettings();for(int i=0;i<10;i++)c.Villages.Add(new VillageDefinition{Id="v"+i,Geography=new VillageGeography{MapXKm=i*12}});return c;}
 static void Main()
 {
  var c=Config();var a=new WorldClockClimate(c);a.SelectVillage(0);Check(a.Villages[0].LOD==SimulationLOD.Active&&a.Villages[1].LOD==SimulationLOD.Nearby&&a.Villages[9].LOD==SimulationLOD.Distant,"LOD uses distance and selected village");
  for(int i=0;i<1200;i++)a.Advance(.1);Check(a.Villages[0].RefreshCount>a.Villages[1].RefreshCount*50&&a.Villages[1].RefreshCount>a.Villages[9].RefreshCount,"actual LOD work reduction");
  double time=a.Minutes;a.SelectVillage(9);var direct=new WorldClockClimate(c);direct.RestoreMinutes(time);Check(a.Villages[9].Temperature==direct.Villages[9].Temperature&&a.Villages[9].Weather==direct.Villages[9].Weather,"promotion catches up exactly");
  a.SelectVillage(-1);Check(a.Villages[9].LOD==SimulationLOD.Distant,"overview demotes all villages");
  a=new WorldClockClimate(c);var b=new WorldClockClimate(c);int ah=0,bh=0,ad=0,bd=0,aw=0,bw=0;a.HourPassed+=_=>ah++;a.DayPassed+=_=>ad++;a.WeatherChanged+=_=>aw++;b.HourPassed+=_=>bh++;b.DayPassed+=_=>bd++;b.WeatherChanged+=_=>bw++;
  a.Advance(50000);for(int i=0;i<50000;i++)b.Advance(1);Check(ah==bh&&ad==bd&&aw==bw&&ah>800&&ad>30&&aw>0,"100x catch-up emits every hour day and weather event");
  a.SelectVillage(3);b.SelectVillage(3);Check(a.Villages[3].Temperature==b.Villages[3].Temperature,"partition-independent climate after promotion");
  var save=a.CaptureSave();a.Advance(123456);a.RestoreSave(save);Check(a.Minutes==save.Minutes,"save restores authoritative clock");a.Advance(999);b.Advance(999);a.SelectVillage(8);b.SelectVillage(8);Check(a.Villages[8].Weather==b.Villages[8].Weather&&a.Villages[8].Temperature==b.Villages[8].Temperature,"save continuation deterministic");
  bool rejected=false;save.Version=999;try{a.RestoreSave(save);}catch(ArgumentException){rejected=true;}Check(rejected,"unknown save schema rejected");save.Version=1;
  double before=a.Minutes;save.Minutes=double.NaN;rejected=false;try{a.RestoreSave(save);}catch(ArgumentOutOfRangeException){rejected=true;}Check(rejected&&a.Minutes==before,"corrupt save does not partially mutate clock");
  save=a.CaptureSave();c.Villages[0].Weather.Sunny=25;rejected=false;try{new WorldClockClimate(c).RestoreSave(save);}catch(ArgumentException){rejected=true;}Check(rejected,"changed configuration rejected");
  c=Config();a=new WorldClockClimate(c);save=a.CaptureSave();c.Villages.Reverse();b=new WorldClockClimate(c);b.RestoreSave(save);Check(a.ConfigurationHash()==b.ConfigurationHash(),"stable IDs survive reordered Inspector list");
  c=Config();c.Villages[0].Geography.RoadConnections.Add("unknown");Check(c.Validate()!=null,"unknown road endpoint rejected");c.Villages[0].Geography.RoadConnections[0]="v1";Check(c.Validate()!=null,"one-way road configuration rejected");c.Villages[1].Geography.RoadConnections.Add("v0");Check(c.Validate()==null,"reciprocal road valid");
  a=new WorldClockClimate(Config());a.RestoreMinutes(0);double spring=a.Villages[0].Temperature;a.RestoreMinutes(30*1440);var v=a.Villages[0];double summerExpected=v.Definition.MeanTemperature+v.Definition.DailyTemperatureSwing*Math.Sin(-.375*Math.PI*2)+8;Check(Math.Abs(v.Temperature-summerExpected)<=12,"season contributes temperature offset");
  a.SelectVillage(0);for(int i=0;i<100;i++)a.Advance(.1);long bytes=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++)a.Advance(.1);Check(GC.GetAllocatedBytesForCurrentThread()-bytes==0,"10000 mixed LOD updates allocate zero bytes");
  Console.WriteLine(count+" village-system tests passed.");
 }
}

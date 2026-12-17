using System;
using WorldFoundation;
class FoundationTests{
 static int count;static void Check(bool value,string label){if(!value)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
 static WorldSettings Config(){var c=new WorldSettings();for(int i=0;i<10;i++)c.Villages.Add(new VillageDefinition{Id="village_"+i,Name="Village "+i});return c;}
 static void Main(){
 var config=Config();var a=new WorldClockClimate(config);Check(a.Villages.Count==10&&a.Day==1&&a.Hour==6,"ten empty villages and authored initial time");a.Advance(1080);Check(a.Day==2&&a.Hour==0,"midnight advances calendar day");double frozen=a.Minutes;a.Advance(999,0);Check(a.Minutes==frozen,"pause freezes time and climate");
 a=new WorldClockClimate(config);var b=new WorldClockClimate(config);a.Advance(120,100);for(int i=0;i<1200;i++)b.Advance(.1,100);Check(Math.Abs(a.Minutes-b.Minutes)<.000001,"frame partition does not alter time");for(int i=0;i<10;i++)Check(a.Villages[i].Weather==b.Villages[i].Weather,"same weather after catch-up for village "+i);
 var onlyRain=new WeatherPercentages{Sunny=0,Cloudy=0,Rain=100,Storm=0,Snow=0,Fog=0,Heatwave=0};bool allRain=true,zeroNever=true;var counts=new int[7];for(int i=0;i<100000;i++){if(WorldClockClimate.Choose(7,"isolated",i,onlyRain)!=WeatherKind.Rain)allRain=false;var kind=WorldClockClimate.Choose(7,"isolated",i,new WeatherPercentages());counts[(int)kind]++;if(kind==WeatherKind.Snow||kind==WeatherKind.Heatwave)zeroNever=false;}Check(allRain,"100 percent climate always selected");Check(zeroNever,"zero percent climates excluded in 100000 periods");Check(Math.Abs(counts[0]/1000.0-45)<1&&Math.Abs(counts[2]/1000.0-20)<1,"distribution approximates configured percentages");
 var bad=new WeatherPercentages{Sunny=0,Cloudy=0,Rain=0,Storm=0,Snow=0,Fog=0,Heatwave=0};Check(WorldClockClimate.Choose(1,"v",1,bad)==WeatherKind.Unconfigured,"all zero is explicit invalid state, no fallback weather");bad.Sunny=90;Check(!bad.Valid,"non-100 total rejected");bad.Sunny=float.NaN;Check(!bad.Valid,"NaN percentages rejected");
 a=new WorldClockClimate(config);config.Villages.Reverse();b=new WorldClockClimate(config);for(int i=0;i<10;i++)Check(a.Villages[i].Weather==b.Villages[9-i].Weather,"village order independence "+i);
 var old=a.Villages[0].Weather;config.Villages[9].Weather=onlyRain;a.Advance(0);Check(a.Villages[0].Weather==old,"running rules isolated from asset edits");a.RestoreMinutes(30*1440);Check(a.Season==1&&a.Day==31,"season boundary");a.RestoreMinutes(120*1440);Check(a.Year==2&&a.Season==0,"year boundary");
 config=Config();config.Villages[1].Id=config.Villages[0].Id;Check(config.Validate()!=null,"duplicate identity rejected");
 bool threw=false;try{a.Advance(-1);}catch(ArgumentOutOfRangeException){threw=true;}Check(threw,"negative elapsed time rejected");
 config=Config();a=new WorldClockClimate(config);for(int i=0;i<10;i++)a.Advance(.1);long bytes=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++)a.Advance(.1);Check(GC.GetAllocatedBytesForCurrentThread()-bytes==0,"1000 warmed kernel updates allocate zero bytes");Console.WriteLine(count+" foundation tests passed.");
 }
}

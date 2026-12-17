using System;
using System.Collections.Generic;
namespace WorldFoundation
{
    public enum WeatherKind { Unconfigured=-1, Sunny, Cloudy, Rain, Storm, Snow, Fog, Heatwave }
    [Serializable] public sealed class WeatherPercentages
    {
        public float Sunny=45, Cloudy=25, Rain=20, Storm=5, Snow=0, Fog=5, Heatwave=0;
        public float Get(int index){switch(index){case 0:return Sunny;case 1:return Cloudy;case 2:return Rain;case 3:return Storm;case 4:return Snow;case 5:return Fog;case 6:return Heatwave;default:return 0;}}
        public double Total {get{double n=0;for(int i=0;i<7;i++)n+=Get(i);return n;}}
        public bool Valid {get{for(int i=0;i<7;i++){float p=Get(i);if(float.IsNaN(p)||float.IsInfinity(p)||p<0||p>100)return false;}return Math.Abs(Total-100)<.001;}}
    }
    [Serializable] public sealed class VillageDefinition
    {
        public string Id, Name, MapLabel;
        public float MeanTemperature=22, DailyTemperatureSwing=6;
        public WeatherPercentages Weather=new WeatherPercentages();
        public VillageGeography Geography=new VillageGeography();
    }
    [Serializable] public sealed class WorldSettings
    {
        public int Seed=2048, DaysPerSeason=30;
        public long StartDay=1;
        public double StartHour=6, GameMinutesPerSecond=1;
        public int WeatherIntervalMinutes=180;
        public List<VillageDefinition> Villages=new List<VillageDefinition>();
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public string Validate()
        {
            if(StartDay<1||StartDay>1000000||StartHour<0||StartHour>=24||double.IsNaN(StartHour)||double.IsInfinity(StartHour))return "Start day/hour is invalid.";
            if(GameMinutesPerSecond<=0||double.IsNaN(GameMinutesPerSecond)||double.IsInfinity(GameMinutesPerSecond))return "GameMinutesPerSecond must be finite and positive.";
            if(DaysPerSeason<1||WeatherIntervalMinutes<1)return "Season and weather intervals must be positive.";
            if(Villages==null)return "Villages list cannot be null.";
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var v in Villages)
            {
                if(v==null||string.IsNullOrWhiteSpace(v.Id)||!ids.Add(v.Id))return "Village IDs must be present and unique.";
                if(float.IsNaN(v.MeanTemperature)||float.IsInfinity(v.MeanTemperature)||float.IsNaN(v.DailyTemperatureSwing)||float.IsInfinity(v.DailyTemperatureSwing)||v.DailyTemperatureSwing<0)return "Temperature settings must be finite; swing must not be negative.";
            }
            foreach(var v in Villages)
            {
                var g=v.Geography;if(g==null)return "Village geography is required.";
                if(!Finite(g.MapXKm)||!Finite(g.MapYKm)||!Finite(g.ElevationMeters))return "Geography must contain finite numbers.";
                for(int i=0;i<4;i++)if(double.IsNaN(g.Offset(i))||double.IsInfinity(g.Offset(i)))return "Season offsets must be finite.";
                if(g.RoadConnections==null)return "Road connections must be a list.";
                var roads=new HashSet<string>(StringComparer.Ordinal);
                foreach(var id in g.RoadConnections)
                {
                    if(id==v.Id||!ids.Contains(id)||!roads.Add(id))return "Road endpoints must be unique, existing other villages.";
                    var other=Villages.Find(item=>item.Id==id);
                    if(other.Geography?.RoadConnections==null||!other.Geography.RoadConnections.Contains(v.Id))return "Road connections must be reciprocal.";
                }
            }
            return null;
        }
    }
    public sealed class VillageClimate
    {
        public readonly VillageDefinition Definition;
        public WeatherKind Weather {get;internal set;}=WeatherKind.Unconfigured;
        public double Temperature {get;internal set;}
        public SimulationLOD LOD {get;internal set;}=SimulationLOD.Distant;
        public double LastRefreshMinutes {get;internal set;}
        public long RefreshCount {get;internal set;}
        public VillageClimate(VillageDefinition definition){Definition=definition;}
    }
    // No Unity references, actors, economy, navigation, global random state or wall-clock time.
    public sealed partial class WorldClockClimate
    {
        readonly WorldSettings settings;
        readonly List<VillageClimate> villages;
        public IReadOnlyList<VillageClimate> Villages=>villages;
        public double Minutes {get;private set;}
        public long Day=>(long)Math.Floor(Minutes/1440)+1;
        public int Hour=>(int)(Minutes%1440)/60;
        public int Minute=>(int)(Minutes%60);
        public long Year=>(Day-1)/(settings.DaysPerSeason*4L)+1;
        public int Season=>(int)(((Day-1)/settings.DaysPerSeason)%4);
        public bool IsDaylight=>Hour>=6&&Hour<18;
        public long WeatherPeriod=>(long)Math.Floor(Minutes/settings.WeatherIntervalMinutes);
        public WorldClockClimate(WorldSettings definition)
        {
            if(definition==null)throw new ArgumentNullException(nameof(definition));
            var issue=definition.Validate();if(issue!=null)throw new ArgumentException(issue);
            // A runtime snapshot prevents Inspector asset edits from silently changing a running world's rules.
            settings=new WorldSettings{Seed=definition.Seed,DaysPerSeason=definition.DaysPerSeason,StartDay=definition.StartDay,StartHour=definition.StartHour,
                GameMinutesPerSecond=definition.GameMinutesPerSecond,WeatherIntervalMinutes=definition.WeatherIntervalMinutes};
            villages=new List<VillageClimate>(definition.Villages.Count);
            foreach(var source in definition.Villages)
            {
                var p=source.Weather;
                var v=new VillageDefinition{Id=source.Id,Name=source.Name,MapLabel=source.MapLabel,MeanTemperature=source.MeanTemperature,DailyTemperatureSwing=source.DailyTemperatureSwing,
                    Geography=source.Geography?.Copy()??new VillageGeography(), Weather=p==null?null:new WeatherPercentages{Sunny=p.Sunny,Cloudy=p.Cloudy,Rain=p.Rain,Storm=p.Storm,Snow=p.Snow,Fog=p.Fog,Heatwave=p.Heatwave}};
                settings.Villages.Add(v);villages.Add(new VillageClimate(v));
            }
            Minutes=(settings.StartDay-1)*1440d+settings.StartHour*60;Refresh();
        }
        public void Advance(double realSeconds,double speed=1)
        {
            if(double.IsNaN(realSeconds)||double.IsInfinity(realSeconds)||realSeconds<0||double.IsNaN(speed)||double.IsInfinity(speed)||speed<0)throw new ArgumentOutOfRangeException();
            double target=Minutes+realSeconds*speed*settings.GameMinutesPerSecond;
            AdvanceTo(target);
        }
        public void RestoreMinutes(double value)
        {
            if(double.IsNaN(value)||double.IsInfinity(value)||value<0||value>1440000000d)throw new ArgumentOutOfRangeException(nameof(value));
            Minutes=value;Refresh();
        }
        void Refresh(){foreach(var state in villages)RefreshState(state);}
        public static WeatherKind Choose(int seed,string id,long period,WeatherPercentages chances)
        {
            if(chances==null||!chances.Valid||string.IsNullOrEmpty(id))return WeatherKind.Unconfigured;
            // SplitMix64 finalizer over a stable FNV identity: independent of iteration order and Unity Random.
            ulong x=14695981039346656037UL;unchecked{foreach(char c in id)x=(x^c)*1099511628211UL;
                x^=(ulong)(uint)seed*0x9E3779B97F4A7C15UL;x^=(ulong)period*0xBF58476D1CE4E5B9UL;
                x=(x^(x>>30))*0xBF58476D1CE4E5B9UL;x=(x^(x>>27))*0x94D049BB133111EBUL;x^=x>>31;}
            double value=(x>>11)*(1.0/9007199254740992.0)*chances.Total;
            double cumulative=0;WeatherKind last=WeatherKind.Unconfigured;
            for(int i=0;i<7;i++){double p=chances.Get(i);if(p<=0)continue;last=(WeatherKind)i;cumulative+=p;if(value<cumulative)return last;}
            return last;
        }
    }
}



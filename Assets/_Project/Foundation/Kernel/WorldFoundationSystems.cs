using System;
using System.Collections.Generic;
namespace WorldFoundation
{
    public enum SimulationLOD { Active, Nearby, Distant }
    public enum Biome { Temperate, Arid, Alpine, Wetland, Coastal }
    [Serializable] public sealed class VillageGeography
    {
        public Biome Biome;
        public float MapXKm, MapYKm, ElevationMeters;
        public bool HasFreshWater=true;
        public float SpringTemperatureOffset=0, SummerTemperatureOffset=8, AutumnTemperatureOffset=-2, WinterTemperatureOffset=-10;
        public List<string> RoadConnections=new List<string>();
        public VillageGeography Copy()=>new VillageGeography {Biome=Biome,MapXKm=MapXKm,MapYKm=MapYKm,ElevationMeters=ElevationMeters,HasFreshWater=HasFreshWater,
            SpringTemperatureOffset=SpringTemperatureOffset,SummerTemperatureOffset=SummerTemperatureOffset,AutumnTemperatureOffset=AutumnTemperatureOffset,WinterTemperatureOffset=WinterTemperatureOffset,RoadConnections=new List<string>(RoadConnections??new List<string>())};
        public double Offset(int season)=>season==0?SpringTemperatureOffset:season==1?SummerTemperatureOffset:season==2?AutumnTemperatureOffset:WinterTemperatureOffset;
        public double WaterExtractionDifficulty
        {
            get
            {
                double diff=Biome switch{Biome.Arid=>2.5,Biome.Alpine=>2.0,Biome.Coastal=>1.8,Biome.Wetland=>1.1,_=>1.0};
                if(!HasFreshWater)diff*=1.5;
                if(ElevationMeters>500)diff+=(ElevationMeters-500)/2500.0;
                return Math.Max(0.5,diff);
            }
        }
        public double FoodForagingDifficulty
        {
            get
            {
                double diff=Biome switch{Biome.Alpine=>2.5,Biome.Arid=>2.0,Biome.Wetland=>1.2,Biome.Coastal=>1.3,_=>1.0};
                if(ElevationMeters>0)diff+=ElevationMeters/2000.0;
                return Math.Max(0.5,diff);
            }
        }
        public double ResourceDifficulty(ResourceKind kind)=>kind==ResourceKind.Water?WaterExtractionDifficulty:FoodForagingDifficulty;
    }
    [Serializable] public sealed class FoundationSave
    {
        public int Version=1;
        public int Seed;
        public string ConfigurationHash;
        public double Minutes;
        public string[] VillageIds;
    }
    public readonly struct WeatherChange
    {
        public readonly string VillageId;
        public readonly double Minutes;
        public readonly WeatherKind Previous, Current;
        public WeatherChange(string id,double minutes,WeatherKind previous,WeatherKind current){VillageId=id;Minutes=minutes;Previous=previous;Current=current;}
    }
    public sealed partial class WorldClockClimate
    {
        public event Action<long> HourPassed;
        public event Action<long> DayPassed;
        public event Action<WeatherChange> WeatherChanged;
        public event Action WorldRestored;
        public int SelectedVillage {get;private set;}=-1;
        public double NearbyRadiusKm=18;
        public double NearbyIntervalMinutes=15, DistantIntervalMinutes=60;
        public void SelectVillage(int index)
        {
            if(index< -1||index>=villages.Count)throw new ArgumentOutOfRangeException(nameof(index));
            SelectedVillage=index;
            for(int i=0;i<villages.Count;i++)
            {
                var s=villages[i];var g=s.Definition.Geography;
                double distance=double.PositiveInfinity;
                if(index>=0){var a=villages[index].Definition.Geography;distance=Math.Sqrt(Math.Pow(g.MapXKm-a.MapXKm,2)+Math.Pow(g.MapYKm-a.MapYKm,2));}
                s.LOD=i==index?SimulationLOD.Active:distance<=NearbyRadiusKm?SimulationLOD.Nearby:SimulationLOD.Distant;
                RefreshState(s);
            }
        }
        void AdvanceTo(double target)
        {
            ValidateTime(target);if(target==Minutes)return;
            // Boundary events must not disappear at 100x or when a visual scene is unloaded.
            double cursor=Minutes;
            while(cursor<target)
            {
                double hour=(Math.Floor(cursor/60)+1)*60;
                double weather=(Math.Floor(cursor/settings.WeatherIntervalMinutes)+1)*settings.WeatherIntervalMinutes;
                double boundary=Math.Min(target,Math.Min(hour,weather));
                Minutes=boundary;
                if(boundary==weather)foreach(var s in villages)
                {
                    var before=s.Weather;RefreshState(s);
                    if(before!=s.Weather)WeatherChanged?.Invoke(new WeatherChange(s.Definition.Id,Minutes,before,s.Weather));
                }
                if(boundary==hour){HourPassed?.Invoke((long)(boundary/60));if(boundary%1440==0)DayPassed?.Invoke(Day);}
                cursor=boundary;
            }
            Minutes=target;
            foreach(var s in villages)
            {
                double interval=s.LOD==SimulationLOD.Active?0:s.LOD==SimulationLOD.Nearby?NearbyIntervalMinutes:DistantIntervalMinutes;
                if(Minutes-s.LastRefreshMinutes>=interval)RefreshState(s);
            }
        }
        static void ValidateTime(double value){if(double.IsNaN(value)||double.IsInfinity(value)||value<0||value>1440000000d)throw new ArgumentOutOfRangeException(nameof(value));}
        void RefreshState(VillageClimate state)
        {
            EvaluateClimate(state.Definition,Minutes,out WeatherKind weather,out double temperature);
            state.Weather=weather;state.Temperature=temperature;state.LastRefreshMinutes=Minutes;state.RefreshCount++;
        }
        public void SampleClimate(int villageIndex,double minute,out WeatherKind weather,out double temperature)
        {
            ValidateTime(minute);EvaluateClimate(villages[villageIndex].Definition,minute,out weather,out temperature);
        }
        void EvaluateClimate(VillageDefinition definition,double minute,out WeatherKind weather,out double temperature)
        {
            weather=Choose(settings.Seed,definition.Id,(long)Math.Floor(minute/settings.WeatherIntervalMinutes),definition.Weather);
            double adjustment=weather==WeatherKind.Snow?-12:weather==WeatherKind.Heatwave?12:weather==WeatherKind.Rain?-4:weather==WeatherKind.Storm?-6:weather==WeatherKind.Cloudy?-2:0;
            double daily=Math.Sin((minute%1440/1440d-.375)*Math.PI*2);
            int season=(int)((Math.Floor(minute/1440)/settings.DaysPerSeason)%4);
            temperature=definition.MeanTemperature+definition.DailyTemperatureSwing*daily+adjustment+definition.Geography.Offset(season);
        }
        // Stable, versioned fingerprint of all simulation rules. Ordering of villages is irrelevant.
        public string ConfigurationHash()
        {
            var b=new System.Text.StringBuilder();
            b.Append(settings.Seed).Append('|').Append(settings.DaysPerSeason).Append('|').Append(settings.WeatherIntervalMinutes).Append('|');
            AppendNumber(b,settings.GameMinutesPerSecond);
            var sorted=new List<VillageDefinition>(settings.Villages);sorted.Sort((a,c)=>StringComparer.Ordinal.Compare(a.Id,c.Id));
            foreach(var v in sorted)
            {
                b.Append(v.Id.Length).Append(':').Append(v.Id);AppendNumber(b,v.MeanTemperature);AppendNumber(b,v.DailyTemperatureSwing);
                for(int n=0;n<7;n++)AppendNumber(b,v.Weather?.Get(n)??-1);
                var g=v.Geography;b.Append((int)g.Biome).Append(g.HasFreshWater?'Y':'N');
                AppendNumber(b,g.MapXKm);AppendNumber(b,g.MapYKm);AppendNumber(b,g.ElevationMeters);
                for(int n=0;n<4;n++)AppendNumber(b,g.Offset(n));
                var roads=new List<string>(g.RoadConnections);roads.Sort(StringComparer.Ordinal);foreach(var r in roads)b.Append(r.Length).Append(':').Append(r);
            }
            ulong hash=14695981039346656037UL;unchecked{foreach(char c in b.ToString())hash=(hash^c)*1099511628211UL;}
            return hash.ToString("X16");
        }
        static void AppendNumber(System.Text.StringBuilder b,double n)=>b.Append('|').Append(n.ToString("R",System.Globalization.CultureInfo.InvariantCulture)).Append('|');
        public FoundationSave CaptureSave()
        {
            var ids=new string[villages.Count];for(int i=0;i<ids.Length;i++)ids[i]=villages[i].Definition.Id;
            return new FoundationSave {Seed=settings.Seed,ConfigurationHash=ConfigurationHash(),Minutes=Minutes,VillageIds=ids};
        }
        public void ValidateSave(FoundationSave save)
        {
            if(save==null||save.Version!=1||save.Seed!=settings.Seed||save.ConfigurationHash!=ConfigurationHash()||save.VillageIds==null||save.VillageIds.Length!=villages.Count)throw new ArgumentException("Save version or world configuration does not match.");
            var ids=new HashSet<string>(save.VillageIds,StringComparer.Ordinal);
            if(ids.Count!=villages.Count)throw new ArgumentException("Duplicate village ID in save.");
            foreach(var s in villages)if(!ids.Contains(s.Definition.Id))throw new ArgumentException("Unknown village ID in save.");
            ValidateTime(save.Minutes);
        }
        public void RestoreSave(FoundationSave save)
        {
            ValidateSave(save);RestoreMinutes(save.Minutes);WorldRestored?.Invoke();
        }
    }
}




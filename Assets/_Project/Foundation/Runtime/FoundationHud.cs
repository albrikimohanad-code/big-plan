using UnityEngine;
using UnityEngine.UI;
namespace WorldFoundation
{
    public sealed class FoundationHud:MonoBehaviour
    {
        public WorldFoundationRunner Runner;
        public VillageSceneRouter Router;
        public FoundationPersistence Persistence;
        public Text ClockText,SelectedText,HintText,DetailText;
        public Text[] VillageTexts;
        public Button[] VillageButtons;
        float nextRefresh;
        static readonly string[] Seasons={"SPRING","SUMMER","AUTUMN","WINTER"};
        static readonly string[] WeatherNames={"SUNNY","CLOUDY","RAIN","STORM","SNOW","FOG","HEATWAVE"};
        static readonly string[] LodNames={"ACTIVE","NEARBY","DISTANT"};
        long lastDay=-1;
        int lastHour=-1,lastMinute=-1;
        float lastSpeed=-1f;double lastEffSpeed=-1;
        public void SelectVillage(int index){Router.Enter(index);nextRefresh=0;}
        public void SetSpeed(float value){Runner.Speed=value;nextRefresh=0;}
        void Update()
        {
            if(Time.unscaledTime<nextRefresh)return;nextRefresh=Time.unscaledTime+.3f;
            var w=Runner.World;if(w==null){HintText.text=Runner.Error??"Loading world...";return;}
            if(w.Day!=lastDay||w.Hour!=lastHour||w.Minute!=lastMinute||Mathf.Abs(lastSpeed-Runner.Speed)>1e-3f||System.Math.Abs(lastEffSpeed-Runner.EffectiveSpeed)>0.05)
            {
                lastDay=w.Day;lastHour=w.Hour;lastMinute=w.Minute;lastSpeed=Runner.Speed;lastEffSpeed=Runner.EffectiveSpeed;
                ClockText.text=$"DAY {w.Day:000}   {w.Hour:00}:{w.Minute:00}   |   YEAR {w.Year} / {Seasons[w.Season]}   |   {(w.IsDaylight?"DAYLIGHT":"NIGHT")}   |   {Runner.Speed:0.#}x target / {Runner.EffectiveSpeed:0.#}x actual";
            }
            int selected=Router.CurrentVillage;
            if(selected>=0&&Router.Environment!=null)
            {
                var v=w.Villages[selected];var g=v.Definition.Geography;
                SelectedText.text=$"{v.Definition.MapLabel}   /   {WeatherName(v.Weather)}   /   {v.Temperature:0.0} C   /   LOD {LodName(v.LOD)}";
                DetailText.text=$"{g.Biome}  |  elev {g.ElevationMeters:0}m  |  diff: W {g.WaterExtractionDifficulty:0.1}x / F {g.FoodForagingDifficulty:0.1}x  |  {(g.HasFreshWater?"fresh water":"no fresh water")}  |  roads {g.RoadConnections.Count}\nLocal ground: {Router.Environment.PlayableBounds.size.x:0} x {Router.Environment.PlayableBounds.size.z:0} m  |  WASD / arrows: pan   Mouse wheel: zoom\n{PopulationLine(v.Definition.Id)}";
            }
            else{SelectedText.text="WORLD OVERVIEW  /  SELECT A VILLAGE TO ENTER";DetailText.text="";}
            bool invalid=false;
            if(selected<0)
            {
                for(int i=0;i<VillageTexts.Length;i++)
                {
                    if(i>=w.Villages.Count){VillageButtons[i].gameObject.SetActive(false);continue;}
                    if(!VillageButtons[i].gameObject.activeSelf) VillageButtons[i].gameObject.SetActive(true);
                    var v=w.Villages[i];bool bad=v.Weather==WeatherKind.Unconfigured;invalid|=bad;
                    string vText=$"{v.Definition.MapLabel}\n{WeatherName(v.Weather)} / {v.Temperature:0.0} C\nLOD: {LodName(v.LOD)} / age {w.Minutes-v.LastRefreshMinutes:0}m\n{PopulationLine(v.Definition.Id)}\nENTER VILLAGE  >";
                    if(VillageTexts[i].text!=vText)VillageTexts[i].text=vText;
                    VillageButtons[i].image.color=bad?new Color(.4f,.12f,.13f):new Color(.10f,.17f,.21f);
                }
            }
            string message=Router.Error??(Router.Busy?"Loading village...":invalid?"CONFIGURATION ERROR: weather percentages must total 100%.":Persistence.Status);
            HintText.text=$"{message}\nWorld events: {Runner.HoursObserved} hours / {Runner.DaysObserved} days / {Runner.WeatherChangesObserved} weather changes. 0% weather is always excluded.";
        }
        string PopulationLine(string id)
        {
            var h=Runner.Survival?.FindHabitat(id);if(h==null)return "No residents / no buildings";
            var social=Runner.Survival?.SocialState(id);
            int alive=0,buried=0,unburied=0,working=0,sleeping=0,patrolling=0,market=0,revolting=0,migrating=0,contracts=0;
            DayPhase phase=DayPhase.NightSleep;
            for(int i=0;i<h.Residents.Length;i++)
            {
                var actor=h.Residents[i];
                if(actor.Alive)
                {
                    alive++;
                    phase=actor.CurrentPhase;
                    if(actor.Action==SurvivalAction.Revolting)revolting++;
                    else if(actor.Action==SurvivalAction.Migrating||(social!=null&&i<social.Agents.Length&&social.Agents[i].Migrating))migrating++;
                    else if(actor.Action==SurvivalAction.Working)working++;
                    else if(actor.Action==SurvivalAction.Sleeping)sleeping++;
                    else if(actor.Action==SurvivalAction.Patrolling)patrolling++;
                    else if(actor.Action==SurvivalAction.Trading||actor.Action==SurvivalAction.ToMarket)market++;
                    if(social!=null&&i<social.Agents.Length&&social.Agents[i].ContractKind!=LaborContractKind.None)contracts++;
                }
                else if(actor.Buried)buried++;
                else unburied++;
            }
            string mort=(buried>0||unburied>0)?$" (Buried: {buried}, Unburied: {unburied})":"";
            string revoltAlert=h.RevoltActive||revolting>0?$" | [REVOLT: {revolting}]":"";
            string migAlert=migrating>0?$" | {migrating} migrating":"";
            string circStr=sleeping>0?$" | {sleeping} sleep":patrolling>0?$" | {patrolling} patrol":market>0?$" | {market} market":working>0?$" | {working} work":"";
            string contractStr=contracts>0?$" | {contracts} contracts":"";
            string whLock=h.WarehouseLocked?" [LOCKED]":"";
            string whStr=h.HasPublicWarehouse?$" | Wh{whLock}: {h.WarehouseFoodStored:0}F/{h.WarehouseWaterStored:0}W":h.WarehousePooledSurplus>0?$" | Wh: Pool {h.WarehousePooledSurplus:0.1}/20":"";
            return $"[{phase}] Alive {alive}/{h.Residents.Length}{mort}{revoltAlert}{migAlert}{circStr}{contractStr} | food {h.Food:0} | water {h.Water:0}L{whStr}";
        }
        static string WeatherName(WeatherKind kind){int k=(int)kind;return k>=0&&k<WeatherNames.Length?WeatherNames[k]:"CHECK PERCENTAGES";}
        static string LodName(SimulationLOD lod){int l=(int)lod;return l>=0&&l<LodNames.Length?LodNames[l]:"ACTIVE";}
    }
}




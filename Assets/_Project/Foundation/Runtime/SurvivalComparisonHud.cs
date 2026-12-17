using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
namespace WorldFoundation
{
    public sealed class SurvivalComparisonHud:MonoBehaviour
    {
        public WorldFoundationRunner Runner;
        public GameObject Panel;
        public Text[] Cells;
        public Text Summary;
        int selected;float next;string message="";
        public void Toggle(){Panel.SetActive(!Panel.activeSelf);if(Panel.activeSelf)Synchronize();}
        public void SelectProfile(int index){selected=index;next=0;}
        public void Synchronize(){Runner.Survival?.Update(false,300);message="Villages synchronized smoothly.";next=0;}
        static string Csv(string value)=>"\""+(value??"").Replace("\"","\"\"")+"\"";
        public void Export()
        {
            if(Runner.Survival==null)return;
            try
            {
                Runner.Survival.Update(true);var b=new StringBuilder("Village,Profile,Health,BodyC,Hunger,Thirst,Food,Water,Alive,DeathMinute,Cause,ColdDamage,HeatDamage,ThirstDamage,HungerDamage\n");
                foreach(var h in Runner.Survival.Habitats)foreach(var s in h.Residents)b.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2:F3},{3:F3},{4:F3},{5:F3},{6:F3},{7:F3},{8},{9:F3},{10},{11:F3},{12:F3},{13:F3},{14:F3}\n",Csv(s.VillageId),Csv(s.ProfileId),s.Health,s.BodyTemperature,s.Hunger,s.Thirst,s.Food,s.Water,s.Alive,s.DeathMinute,s.DeathCause,s.ColdDamage,s.HeatDamage,s.ThirstDamage,s.HungerDamage);
                string path=Path.Combine(Application.persistentDataPath,"survival-comparison.csv");File.WriteAllText(path,b.ToString());message="Exported: "+path;
            }catch(Exception e){message=e.Message;}
            next=0;
        }
        static readonly string[] LodNames={"Active","Nearby","Distant"};
        static void SetText(Text t,string val){if(t!=null&&t.text!=val)t.text=val;}
        void Update()
        {
            if(Panel==null||!Panel.activeSelf||Runner.Survival==null||Time.unscaledTime<next)return;next=Time.unscaledTime+.4f;
            var sim=Runner.Survival;
            if(sim.Profiles==null||sim.Profiles.Count==0)return;
            selected=Mathf.Clamp(selected,0,sim.Profiles.Count-1);var profile=sim.Profiles[selected];int row=0;
            string residentHomeVillage = null;
            int residentCountAcrossHabitats = 0;
            foreach(var h in sim.Habitats)
            {
                SurvivorState s = null;
                for (int p = 0; p < h.Residents.Length; p++)
                {
                    if (h.Residents[p].ProfileId == profile.Id) { s = h.Residents[p]; break; }
                }
                VillageClimate village=null;foreach(var v in Runner.World.Villages)if(v.Definition.Id==h.VillageId){village=v;break;}
                string vLabel = village != null && village.Definition != null ? village.Definition.MapLabel : h.VillageId;
                double age=Runner.World.Minutes-(sim.StartMinutes+h.CompletedTicks*sim.StepMinutes);
                int n=row++*8;
                if (n + 7 >= Cells.Length) continue;

                if (s != null)
                {
                    residentCountAcrossHabitats++;
                    if (residentHomeVillage == null) residentHomeVillage = vLabel;
                    SetText(Cells[n], vLabel);
                    SetText(Cells[n+1], village != null && (int)village.LOD < LodNames.Length ? LodNames[(int)village.LOD] : (village != null ? village.LOD.ToString() : "-"));
                    SetText(Cells[n+2], s.Health.ToString("0.0"));
                    SetText(Cells[n+3], s.BodyTemperature.ToString("0.0"));
                    SetText(Cells[n+4], $"{s.Hunger:0} / {s.Thirst:0}");
                    SetText(Cells[n+5], $"{s.Food:0.0} / {s.Water:0.0}");
                    SetText(Cells[n+6], s.Alive ? s.Action.ToString() : $"{s.DeathCause} D{(long)(s.DeathMinute/1440)+1} {((int)s.DeathMinute%1440/60):00}:{((int)s.DeathMinute%60):00}");
                    SetText(Cells[n+7], $"{age:0.0}m");
                    for(int c=0;c<8;c++)Cells[n+c].color=s.Alive?Color.white:new Color(1,.55f,.48f);
                }
                else
                {
                    SetText(Cells[n], vLabel);
                    SetText(Cells[n+1], "-");
                    SetText(Cells[n+2], "-");
                    SetText(Cells[n+3], "-");
                    SetText(Cells[n+4], "-");
                    SetText(Cells[n+5], "-");
                    SetText(Cells[n+6], "Not Present");
                    SetText(Cells[n+7], "-");
                    for(int c=0;c<8;c++)Cells[n+c].color=new Color(0.6f, 0.6f, 0.6f, 0.4f);
                }
            }
            var first=sim.EarliestDeath();
            string firstVillage="",firstProfile="";
            if(first!=null)
            {
                foreach(var v in Runner.World.Villages)if(v.Definition.Id==first.VillageId)firstVillage=v.Definition.MapLabel;
                int fIdx = sim.ProfileIndex(first.ProfileId);
                firstProfile = fIdx >= 0 ? sim.Profiles[fIdx].DisplayName : first.ProfileId;
            }
            string scopeStr = residentCountAcrossHabitats > 1 
                ? $"{profile.DisplayName} ({profile.Id}) | Template across {residentCountAcrossHabitats} villages"
                : $"{profile.DisplayName} ({profile.Id}) | Resident of {residentHomeVillage ?? "Unknown"}";
            SetText(Summary,$"{scopeStr}\n"+(first==null?"No deaths recorded.":$"Earliest recorded death: {firstProfile} in {firstVillage} | {first.DeathCause} | world minute {first.DeathMinute:0.00}")+"\n"+message);
        }
    }
}

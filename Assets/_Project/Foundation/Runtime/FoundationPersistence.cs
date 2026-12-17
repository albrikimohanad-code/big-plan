using System;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;
namespace WorldFoundation
{
    [Serializable] public sealed class PopulationWorldSave
    {
        public int Version=5;
        public FoundationSave World;
        public SurvivalSnapshot Population;
    }
    public sealed class FoundationPersistence:MonoBehaviour
    {
        public WorldFoundationRunner Runner;
        public string Status {get;private set;}="";
        public string SavePath=>Path.Combine(Application.persistentDataPath,Runner!=null&&Runner.Survival!=null?"world-population-v5.json":"world-foundation-v1.json");
        public void SaveWorld()
        {
            try
            {
                if(Runner.World==null)throw new InvalidOperationException("World is not ready.");
                string json;
                if(Runner.Survival!=null){var population=Runner.Survival.CaptureSave();json=JsonConvert.SerializeObject(new PopulationWorldSave{World=Runner.World.CaptureSave(),Population=population},Formatting.Indented);}
                else json=JsonConvert.SerializeObject(Runner.World.CaptureSave(),Formatting.Indented);
                string temp=SavePath+".tmp";File.WriteAllText(temp,json);
                if(File.Exists(SavePath))File.Replace(temp,SavePath,SavePath+".bak");else File.Move(temp,SavePath);
                Status="World saved.";
            }catch(Exception e){Status="Save failed: "+e.Message;}
        }
        public void LoadWorld()
        {
            try
            {
                string json=File.ReadAllText(SavePath);
                if(Runner.Survival!=null)
                {
                    var save=JsonConvert.DeserializeObject<PopulationWorldSave>(json);if(save==null||save.Version!=5)throw new ArgumentException("Unsupported population save version.");
                    // Validate both halves before mutating either one.
                    Runner.World.ValidateSave(save.World);Runner.Survival.ValidateSave(save.Population,save.World.Minutes);
                    Runner.World.RestoreSave(save.World);Runner.Survival.RestoreSave(save.Population);
                }
                else Runner.World.RestoreSave(JsonConvert.DeserializeObject<FoundationSave>(json));
                Status="World restored.";
            }
            catch(Exception e){Status="Load rejected: "+e.Message;}
        }
    }
}



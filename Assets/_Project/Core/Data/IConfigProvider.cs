using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Core.Data
{
    public interface IConfigProvider
    {
        bool IsReady { get; }
        Task WarmupAsync();
        SimConfigAsset SimConfig { get; }
        VillageWhiteboxAsset Village { get; }
        SkillCatalogAsset Skills { get; }
        GreyboxMaterialPalette Materials { get; }
        bool TryLoadJson<T>(string key, out T result) where T : class;
    }

    public sealed class DirectConfigProvider : IConfigProvider
    {
        private readonly SimConfigAsset _simConfig;
        private readonly VillageWhiteboxAsset _village;
        private readonly SkillCatalogAsset _skills;
        private readonly GreyboxMaterialPalette _materials;
        private readonly Dictionary<string, TextAsset> _jsonByKey;

        public DirectConfigProvider(
            SimConfigAsset simConfig,
            VillageWhiteboxAsset village,
            SkillCatalogAsset skills,
            GreyboxMaterialPalette materials,
            TextAsset[] jsonAssets)
        {
            _simConfig = simConfig;
            _village = village;
            _skills = skills;
            _materials = materials;
            _jsonByKey = new Dictionary<string, TextAsset>();

            if (jsonAssets != null)
            {
                for (int i = 0; i < jsonAssets.Length; i++)
                {
                    TextAsset asset = jsonAssets[i];
                    if (asset != null && !string.IsNullOrEmpty(asset.name))
                    {
                        _jsonByKey[asset.name] = asset;
                    }
                }
            }
        }

        public bool IsReady
        {
            get { return true; }
        }

        public Task WarmupAsync()
        {
            return Task.CompletedTask;
        }

        public SimConfigAsset SimConfig
        {
            get { return _simConfig; }
        }

        public VillageWhiteboxAsset Village
        {
            get { return _village; }
        }

        public SkillCatalogAsset Skills
        {
            get { return _skills; }
        }

        public GreyboxMaterialPalette Materials
        {
            get { return _materials; }
        }

        public bool TryLoadJson<T>(string key, out T result) where T : class
        {
            result = null;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            TextAsset asset;
            if (!_jsonByKey.TryGetValue(key, out asset) || asset == null)
            {
                return false;
            }

            result = JsonUtility.FromJson<T>(asset.text);
            return result != null;
        }
    }
}

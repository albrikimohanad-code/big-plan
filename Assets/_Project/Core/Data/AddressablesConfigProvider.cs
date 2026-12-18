// Phase 4 adapter for com.unity.addressables.
// Keep CORE_ADDRESSABLES undefined in Phase 3 so Core.Data has zero Addressables package dependency.
// Define CORE_ADDRESSABLES after installing com.unity.addressables to activate async group loading.
#if CORE_ADDRESSABLES
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Core.Data
{
    public sealed class AddressablesConfigProvider : IConfigProvider
    {
        private readonly string _simConfigKey;
        private readonly string _villageKey;
        private readonly string _skillsKey;
        private readonly string _materialsKey;
        private readonly string[] _jsonKeys;

        private SimConfigAsset _simConfig;
        private VillageWhiteboxAsset _village;
        private SkillCatalogAsset _skills;
        private GreyboxMaterialPalette _materials;
        private readonly Dictionary<string, TextAsset> _jsonByKey = new Dictionary<string, TextAsset>();
        private bool _isReady;

        public AddressablesConfigProvider(
            string simConfigKey,
            string villageKey,
            string skillsKey,
            string materialsKey,
            string[] jsonKeys = null)
        {
            _simConfigKey = simConfigKey;
            _villageKey = villageKey;
            _skillsKey = skillsKey;
            _materialsKey = materialsKey;
            _jsonKeys = jsonKeys;
        }

        public bool IsReady
        {
            get { return _isReady; }
        }

        public SimConfigAsset SimConfig { get { return _simConfig; } }
        public VillageWhiteboxAsset Village { get { return _village; } }
        public SkillCatalogAsset Skills { get { return _skills; } }
        public GreyboxMaterialPalette Materials { get { return _materials; } }

        public async Task WarmupAsync()
        {
            if (_isReady)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_simConfigKey))
            {
                AsyncOperationHandle<SimConfigAsset> h = Addressables.LoadAssetAsync<SimConfigAsset>(_simConfigKey);
                _simConfig = await h.Task;
            }
            if (!string.IsNullOrEmpty(_villageKey))
            {
                AsyncOperationHandle<VillageWhiteboxAsset> h = Addressables.LoadAssetAsync<VillageWhiteboxAsset>(_villageKey);
                _village = await h.Task;
            }
            if (!string.IsNullOrEmpty(_skillsKey))
            {
                AsyncOperationHandle<SkillCatalogAsset> h = Addressables.LoadAssetAsync<SkillCatalogAsset>(_skillsKey);
                _skills = await h.Task;
            }
            if (!string.IsNullOrEmpty(_materialsKey))
            {
                AsyncOperationHandle<GreyboxMaterialPalette> h = Addressables.LoadAssetAsync<GreyboxMaterialPalette>(_materialsKey);
                _materials = await h.Task;
            }
            if (_jsonKeys != null)
            {
                for (int i = 0; i < _jsonKeys.Length; i++)
                {
                    string key = _jsonKeys[i];
                    if (string.IsNullOrEmpty(key))
                    {
                        continue;
                    }
                    AsyncOperationHandle<TextAsset> h = Addressables.LoadAssetAsync<TextAsset>(key);
                    TextAsset asset = await h.Task;
                    if (asset != null)
                    {
                        _jsonByKey[key] = asset;
                    }
                }
            }

            _isReady = true;
        }

        public bool TryLoadJson<T>(string key, out T result) where T : class
        {
            result = null;
            TextAsset asset;
            if (string.IsNullOrEmpty(key) || !_jsonByKey.TryGetValue(key, out asset) || asset == null)
            {
                return false;
            }
            result = JsonUtility.FromJson<T>(asset.text);
            return result != null;
        }
    }
}
#endif

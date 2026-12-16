using System;
using System.Collections.Generic;
using UnityEngine;

using EchoEdge.Domain.OriginCore;

namespace EchoEdge.Infra.OriginCore
{
    /// <summary>
    /// モジュールのマスターデータ一覧（ScriptableObject）。
    /// Create > EchoEdge > OriginCore > Module Master Data で作り、<see cref="ModuleDefinitionAsset"/> を登録する。
    /// </summary>
    [CreateAssetMenu(fileName = "ModuleMasterData", menuName = "EchoEdge/OriginCore/Module Master Data")]
    public sealed class ModuleMasterDataAsset : ScriptableObject, IModuleMasterRepository
    {
        [SerializeField] private ModuleDefinitionAsset[] _modules = Array.Empty<ModuleDefinitionAsset>();

        private Dictionary<string, ModuleDefinition> _byId;
        private List<ModuleDefinition> _all;

        public IReadOnlyList<ModuleDefinition> All
        {
            get
            {
                Build();
                return _all;
            }
        }

        public bool TryGet(string moduleId, out ModuleDefinition definition)
        {
            Build();
            definition = null;
            return moduleId != null && _byId.TryGetValue(moduleId, out definition);
        }

        /// <summary>モジュールIDからアイコンを引く（表示用）</summary>
        public Sprite GetIcon(string moduleId)
        {
            foreach (var asset in _modules)
                if (asset != null && asset.Id == moduleId) return asset.Icon;
            return null;
        }

        private void OnValidate()
        {
            // インスペクターで編集したら作り直す
            _byId = null;
            _all = null;
        }

        private void Build()
        {
            if (_byId != null) return;
            _byId = new Dictionary<string, ModuleDefinition>();
            _all = new List<ModuleDefinition>();
            foreach (var asset in _modules)
            {
                if (asset == null) continue;
                try
                {
                    var definition = asset.ToDefinition();
                    if (!_byId.TryAdd(definition.Id, definition))
                    {
                        Debug.LogError($"[源核] モジュールID {definition.Id} が重複しています（{asset.name}）。", asset);
                        continue;
                    }
                    _all.Add(definition);
                }
                catch (ArgumentException e)
                {
                    Debug.LogError($"[源核] {asset.name} のマスターデータが不正です: {e.Message}", asset);
                }
            }
        }
    }
}

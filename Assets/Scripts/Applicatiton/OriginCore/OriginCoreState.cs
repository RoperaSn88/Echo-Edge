using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

using EchoEdge.Domain.OriginCore;

namespace EchoEdge.App.OriginCore
{
    /// <summary>
    /// プレイヤーの源核の状態（所持モジュール＋源核の配置）。
    /// 読み込み・保存、報酬の付与、効果の合計を受け持つ。
    /// </summary>
    public sealed class OriginCoreState
    {
        private readonly IModuleMasterRepository _master;
        private readonly IOriginCoreRepository _repository;
        private readonly List<OwnedModule> _modules = new List<OwnedModule>();
        private int _nextInstanceId = 1;

        public OriginCoreBoard Board { get; }

        /// <summary>隣接による増幅のルール。未定の間は増幅なし。</summary>
        public IAdjacencyBonusRule AdjacencyRule { get; set; }

        /// <summary>所持モジュール（入手順）</summary>
        public IReadOnlyList<OwnedModule> Modules => _modules;

        /// <summary>まだ見ていない新しいモジュールがあるか</summary>
        public bool HasNewModules => _modules.Any(m => m.IsNew);

        /// <summary>所持モジュールが増えた・NEW が消えたときに呼ばれる（配置の変化は Board.Changed）</summary>
        public event Action ModulesChanged;

        public OriginCoreState(
            IModuleMasterRepository master,
            IOriginCoreRepository repository,
            IAdjacencyBonusRule adjacencyRule = null,
            int width = OriginCoreBoard.DefaultWidth,
            int height = OriginCoreBoard.DefaultHeight)
        {
            _master = master ?? throw new ArgumentNullException(nameof(master));
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            AdjacencyRule = adjacencyRule ?? NoAdjacencyBonusRule.Instance;
            Board = new OriginCoreBoard(width, height);
        }

        /// <summary>
        /// セーブデータを読み込む。マスターデータに無いモジュールや、置けなくなった配置は捨てる。
        /// </summary>
        public void Load()
        {
            var snapshot = _repository.Load() ?? new OriginCoreSnapshot();
            _modules.Clear();
            Board.Clear();

            foreach (var module in snapshot.Modules)
            {
                if (!_master.TryGet(module.DefinitionId, out _))
                {
                    Debug.LogWarning($"[源核] マスターデータに無いモジュール {module.DefinitionId} を読み飛ばしました。");
                    continue;
                }
                _modules.Add(module);
            }

            int maxId = _modules.Count == 0 ? 0 : _modules.Max(m => m.InstanceId);
            _nextInstanceId = Math.Max(snapshot.NextInstanceId, maxId + 1);

            foreach (var placement in snapshot.Placements)
            {
                var definition = FindDefinition(placement.InstanceId);
                if (definition == null) continue;
                var result = Board.TryPlace(definition, placement);
                if (result != PlacementResult.Ok)
                    Debug.LogWarning($"[源核] {definition} の配置を復元できませんでした（{result}）。");
            }
            ModulesChanged?.Invoke();
        }

        /// <summary>現在の状態を保存する</summary>
        public void Save()
        {
            var snapshot = new OriginCoreSnapshot { NextInstanceId = _nextInstanceId };
            snapshot.Modules.AddRange(_modules);
            snapshot.Placements.AddRange(Board.PlacedModules.Select(p => p.Placement));
            _repository.Save(snapshot);
        }

        /// <summary>
        /// モジュールを入手する（クリア報酬・サブクエスト報酬）。NEW 付きで所持一覧に加えて保存する。
        /// </summary>
        /// <returns>入手したモジュール</returns>
        public IReadOnlyList<OwnedModule> Grant(IEnumerable<string> moduleIds)
        {
            var granted = new List<OwnedModule>();
            foreach (var id in moduleIds ?? Enumerable.Empty<string>())
            {
                if (!_master.TryGet(id, out _))
                {
                    Debug.LogWarning($"[源核] マスターデータに無いモジュール {id} は入手できません。");
                    continue;
                }
                var module = new OwnedModule(_nextInstanceId++, id, isNew: true);
                _modules.Add(module);
                granted.Add(module);
            }
            if (granted.Count > 0)
            {
                Save();
                ModulesChanged?.Invoke();
            }
            return granted;
        }

        public OwnedModule FindModule(int instanceId) => _modules.FirstOrDefault(m => m.InstanceId == instanceId);

        /// <summary>個体IDからマスターデータを引く。見つからなければ null。</summary>
        public ModuleDefinition FindDefinition(int instanceId)
        {
            var module = FindModule(instanceId);
            if (module == null) return null;
            return _master.TryGet(module.DefinitionId, out var definition) ? definition : null;
        }

        /// <summary>NEW 表示を消す</summary>
        public void ClearNew(int instanceId)
        {
            var module = FindModule(instanceId);
            if (module == null || !module.IsNew) return;
            module.ClearNew();
            ModulesChanged?.Invoke();
        }

        /// <summary>すべての NEW 表示を消す（源核の画面を閉じたとき）</summary>
        public void ClearAllNew()
        {
            bool changed = false;
            foreach (var module in _modules.Where(x => x.IsNew))
            {
                module.ClearNew();
                changed = true;
            }
            if (changed) ModulesChanged?.Invoke();
        }

        /// <summary>
        /// 同じ種類の「1つまで」のモジュールが既に置かれているため、置けないか（一覧で暗く表示する）
        /// </summary>
        public bool IsBlockedByUniqueLimit(int instanceId)
        {
            var definition = FindDefinition(instanceId);
            return definition != null && !Board.IsPlaced(instanceId) && Board.HasUniqueKindPlaced(definition, instanceId);
        }

        /// <summary>源核に置いているモジュールの効果の合計</summary>
        public OriginCoreBonus CalculateBonus() => OriginCoreBonus.Calculate(Board, AdjacencyRule);
    }
}

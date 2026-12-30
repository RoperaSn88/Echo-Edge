using System;

using EchoEdge.Domain.OriginCore;

namespace EchoEdge.App.OriginCore
{
    /// <summary>
    /// シーンをまたいで源核の状態を持つ入口。
    /// 起動時に <see cref="Initialize"/> を呼んでから使うこと。
    /// </summary>
    public static class OriginCoreManager
    {
        private static OriginCoreState _state;
        private static IModuleMasterRepository _master;
        private static IOriginCoreRepository _repository;
        private static IAdjacencyBonusRule _adjacencyRule;

        public static bool IsInitialized => _state != null;

        /// <summary>源核の状態。未初期化なら例外。</summary>
        public static OriginCoreState State =>
            _state ?? throw new InvalidOperationException($"{nameof(OriginCoreManager)}.{nameof(Initialize)} が呼ばれていません。");

        /// <summary>
        /// マスターデータとセーブ先を渡して初期化し、セーブデータを読み込む。
        /// 既に初期化済みなら読み直す（設定リセット後など）。
        /// </summary>
        public static void Initialize(IModuleMasterRepository master, IOriginCoreRepository repository, IAdjacencyBonusRule adjacencyRule = null)
        {
            _master = master;
            _repository = repository;
            _adjacencyRule = adjacencyRule;
            _state = new OriginCoreState(master, repository, adjacencyRule);
            _state.Load();
        }

        /// <summary>
        /// メモリ上の状態をセーブデータから読み直す。設定リセットから呼ぶ。未初期化なら何もしない。
        /// </summary>
        public static void ResetToDefault()
        {
            if (_master == null || _repository == null) return;
            _state = new OriginCoreState(_master, _repository, _adjacencyRule);
            _state.Load();
        }

        /// <summary>
        /// ステージクリア後に「続ける」を選んだとき、次のステージの前に源核の画面を出すか。
        /// 新しいモジュールがあり、次のステージがあるときだけ出す（ボスの後は出さない）。
        /// </summary>
        public static bool ShouldOpenScreenAfterStageClear(bool hasNextStage)
        {
            return hasNextStage && IsInitialized && _state.HasNewModules;
        }

        /// <summary>源核の効果の合計（未初期化なら効果なし）</summary>
        public static OriginCoreBonus CurrentBonus => IsInitialized ? _state.CalculateBonus() : OriginCoreBonus.Empty;
    }
}

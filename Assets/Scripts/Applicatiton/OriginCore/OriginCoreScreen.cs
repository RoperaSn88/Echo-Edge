using System;
using System.Collections.Generic;
using System.Linq;

using EchoEdge.Domain.OriginCore;

namespace EchoEdge.App.OriginCore
{
    /// <summary>
    /// 源核の画面をどこから開いたか
    /// </summary>
    public enum OriginCoreScreenMode
    {
        /// <summary>ステージクリア後に「続ける」から。「決定」で次のステージを始める。</summary>
        AfterStageClear = 0,
        /// <summary>準備段階の「強化」から。「決定」で準備画面に戻る。</summary>
        FromEnhancement = 1,
    }

    /// <summary>
    /// 掴んでいるモジュールを置こうとしたときの見た目の情報
    /// </summary>
    public readonly struct PlacementPreview
    {
        /// <summary>置こうとしているマス（源核の外のマスも含む）</summary>
        public IReadOnlyList<CoreCell> Cells { get; }
        public PlacementResult Result { get; }
        public bool CanPlace => Result == PlacementResult.Ok;

        public PlacementPreview(IReadOnlyList<CoreCell> cells, PlacementResult result)
        {
            Cells = cells;
            Result = result;
        }
    }

    /// <summary>
    /// 源核の画面の操作（アプリケーション層）。見た目は持たず、Presenter から呼ぶ。
    /// ・左クリック: <see cref="Grab"/>（一覧 / 源核上のモジュール）、掴んだまま源核上で <see cref="TryPlaceHeld"/>
    /// ・ホイール: <see cref="RotateHeld"/>
    /// ・右クリック: 掴んでいれば <see cref="ReturnHeld"/>、源核上なら <see cref="RemoveAt"/>
    /// ・「すべて外す」: <see cref="RemoveAll"/>、「決定」: <see cref="Confirm"/>
    /// 配置は変わるたびに自動で保存する。
    /// </summary>
    public sealed class OriginCoreScreen
    {
        private readonly OriginCoreState _state;

        public OriginCoreScreenMode Mode { get; }

        /// <summary>画面を開いた時点の効果（「現在 → 配置後」の「現在」）</summary>
        public OriginCoreBonus BonusAtOpen { get; }

        /// <summary>掴んでいるモジュールの個体ID（掴んでいなければ null）</summary>
        public int? HeldInstanceId { get; private set; }

        /// <summary>掴んでいるモジュールの向き</summary>
        public ModuleRotation HeldRotation { get; private set; }

        public bool IsHolding => HeldInstanceId.HasValue;

        public OriginCoreBoard Board => _state.Board;
        public IReadOnlyList<OwnedModule> Modules => _state.Modules;

        /// <summary>
        /// 所持一覧の表示順。NEW を先頭にし、それ以外は入手順。
        /// </summary>
        public IEnumerable<OwnedModule> ModulesForList =>
            _state.Modules.Where(m => m.IsNew).Concat(_state.Modules.Where(m => !m.IsNew));

        /// <summary>掴む・回す・置く・外すなど、画面の状態が変わったときに呼ばれる</summary>
        public event Action Changed;

        /// <summary>「決定」が押されたときに呼ばれる。モードに応じて次のステージ開始や準備画面へ戻る処理をつなぐ。</summary>
        public event Action<OriginCoreScreenMode> Confirmed;

        public OriginCoreScreen(OriginCoreState state, OriginCoreScreenMode mode)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            Mode = mode;
            BonusAtOpen = _state.CalculateBonus();
        }

        public ModuleDefinition GetDefinition(int instanceId) => _state.FindDefinition(instanceId);

        /// <summary>一覧のこのモジュールが源核に置かれているか（「配置中」表示）</summary>
        public bool IsPlaced(int instanceId) => _state.Board.IsPlaced(instanceId);

        /// <summary>同じ種類の「1つまで」が既に置かれていて置けないか（一覧で暗く表示）</summary>
        public bool IsBlocked(int instanceId) => _state.IsBlockedByUniqueLimit(instanceId);

        /// <summary>
        /// モジュールを掴む。源核に置かれていたものは外して掴む（向きは置いていたときのまま）。
        /// 既に別のモジュールを掴んでいたら、それは一覧に戻す。
        /// </summary>
        public bool Grab(int instanceId)
        {
            var definition = _state.FindDefinition(instanceId);
            if (definition == null) return false;

            var rotation = ModuleRotation.Deg0;
            if (_state.Board.TryGetPlaced(instanceId, out var placed))
            {
                rotation = placed.Placement.Rotation;
                _state.Board.Remove(instanceId);
                _state.Save();
            }

            HeldInstanceId = instanceId;
            HeldRotation = rotation;
            Changed?.Invoke();
            return true;
        }

        /// <summary>源核上のマスにあるモジュールを掴み直す</summary>
        public bool GrabAt(CoreCell cell)
        {
            return _state.Board.TryGetAt(cell, out var placed) && Grab(placed.InstanceId);
        }

        /// <summary>掴んでいるモジュールを90°回す</summary>
        public void RotateHeld(bool clockwise = true)
        {
            if (!IsHolding) return;
            HeldRotation = clockwise ? HeldRotation.Clockwise() : HeldRotation.CounterClockwise();
            Changed?.Invoke();
        }

        /// <summary>
        /// カーソルのあるマスに掴んでいるモジュールを置いたときのマスと、置けるかどうか。
        /// 掴んでいなければ null。
        /// </summary>
        public PlacementPreview? GetPreview(CoreCell cursor)
        {
            if (!TryGetHeldPlacement(cursor, out var definition, out var placement)) return null;
            var cells = definition.Shape.GetOccupiedCells(placement.Origin, placement.Rotation).ToArray();
            return new PlacementPreview(cells, _state.Board.CanPlace(definition, placement));
        }

        /// <summary>
        /// 掴んでいるモジュールをカーソルのマスに置く。置けたら掴みを解除し NEW を消して保存する。
        /// </summary>
        public PlacementResult TryPlaceHeld(CoreCell cursor)
        {
            if (!TryGetHeldPlacement(cursor, out var definition, out var placement)) return PlacementResult.OutOfBounds;

            var result = _state.Board.TryPlace(definition, placement);
            if (result != PlacementResult.Ok) return result;

            _state.ClearNew(placement.InstanceId);
            _state.Save();
            HeldInstanceId = null;
            HeldRotation = ModuleRotation.Deg0;
            Changed?.Invoke();
            return result;
        }

        /// <summary>
        /// カーソルのマスに置いたと仮定した効果の合計（「配置後」の表示用）。
        /// 掴んでいない・置けない場合は今の配置の効果を返す。
        /// </summary>
        public OriginCoreBonus CalculatePreviewBonus(CoreCell? cursor)
        {
            if (cursor.HasValue && TryGetHeldPlacement(cursor.Value, out var definition, out var placement)
                && _state.Board.CanPlace(definition, placement) == PlacementResult.Ok)
            {
                var board = CloneBoard();
                board.TryPlace(definition, placement);
                return OriginCoreBonus.Calculate(board, _state.AdjacencyRule);
            }
            return _state.CalculateBonus();
        }

        /// <summary>今の配置の効果の合計</summary>
        public OriginCoreBonus CalculateCurrentBonus() => _state.CalculateBonus();

        /// <summary>掴んでいるモジュールを一覧に戻す（源核には置かない）</summary>
        public void ReturnHeld()
        {
            if (!IsHolding) return;
            HeldInstanceId = null;
            HeldRotation = ModuleRotation.Deg0;
            Changed?.Invoke();
        }

        /// <summary>源核上のマスにあるモジュールを外して一覧に戻す</summary>
        public bool RemoveAt(CoreCell cell)
        {
            if (!_state.Board.TryGetAt(cell, out var placed)) return false;
            _state.Board.Remove(placed.InstanceId);
            _state.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>「すべて外す」</summary>
        public void RemoveAll()
        {
            HeldInstanceId = null;
            _state.Board.Clear();
            _state.Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// 「決定」。掴んでいるモジュールは一覧に戻し、NEW を消して保存してから <see cref="Confirmed"/> を呼ぶ。
        /// </summary>
        public void Confirm()
        {
            HeldInstanceId = null;
            HeldRotation = ModuleRotation.Deg0;
            _state.ClearAllNew();
            _state.Save();
            Changed?.Invoke();
            Confirmed?.Invoke(Mode);
        }

        private bool TryGetHeldPlacement(CoreCell cursor, out ModuleDefinition definition, out ModulePlacement placement)
        {
            definition = null;
            placement = default;
            if (!HeldInstanceId.HasValue) return false;
            definition = _state.FindDefinition(HeldInstanceId.Value);
            if (definition == null) return false;
            var origin = cursor - definition.Shape.GetPivot(HeldRotation);
            placement = new ModulePlacement(HeldInstanceId.Value, origin, HeldRotation);
            return true;
        }

        private OriginCoreBoard CloneBoard()
        {
            var board = new OriginCoreBoard(_state.Board.Width, _state.Board.Height);
            foreach (var placed in _state.Board.PlacedModules) board.TryPlace(placed.Definition, placed.Placement);
            return board;
        }
    }
}

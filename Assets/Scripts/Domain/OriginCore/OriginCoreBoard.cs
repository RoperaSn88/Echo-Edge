using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// 源核に置かれているモジュール1個（定義・位置・占めるマス）
    /// </summary>
    public sealed class PlacedModule
    {
        public ModuleDefinition Definition { get; }
        public ModulePlacement Placement { get; }
        public IReadOnlyList<CoreCell> Cells { get; }
        public int InstanceId => Placement.InstanceId;

        public PlacedModule(ModuleDefinition definition, ModulePlacement placement)
        {
            Definition = definition;
            Placement = placement;
            Cells = definition.Shape.GetOccupiedCells(placement.Origin, placement.Rotation).ToArray();
        }
    }

    /// <summary>
    /// 源核（OriginCore）。モジュールを嵌める n×m の基盤で、配置のルールを持つ。
    /// ・はみ出し・重なりは置けない
    /// ・特殊系（<see cref="ModuleDefinition.IsUnique"/>）は同じ種類を1つまで
    /// ・回転は90°刻み、裏返しはできない
    /// </summary>
    public sealed class OriginCoreBoard
    {
        /// <summary>源核の横のマス数（Notion 2. モジュール: 5×8）</summary>
        public const int DefaultWidth = 8;

        /// <summary>源核の縦のマス数</summary>
        public const int DefaultHeight = 5;

        private readonly int?[,] _grid;
        private readonly Dictionary<int, PlacedModule> _placed = new Dictionary<int, PlacedModule>();

        public int Width { get; }
        public int Height { get; }
        public int TotalCellCount => Width * Height;

        /// <summary>置かれているモジュール</summary>
        public IEnumerable<PlacedModule> PlacedModules => _placed.Values;

        /// <summary>モジュールで埋まっているマスの数</summary>
        public int UsedCellCount => _placed.Values.Sum(p => p.Cells.Count);

        /// <summary>配置が変わったときに呼ばれる</summary>
        public event Action Changed;

        public OriginCoreBoard(int width = DefaultWidth, int height = DefaultHeight)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            Width = width;
            Height = height;
            _grid = new int?[width, height];
        }

        public bool IsInside(CoreCell cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

        public bool IsPlaced(int instanceId) => _placed.ContainsKey(instanceId);

        public bool TryGetPlaced(int instanceId, out PlacedModule placed) => _placed.TryGetValue(instanceId, out placed);

        /// <summary>指定したマスに置かれているモジュールを取得する</summary>
        public bool TryGetAt(CoreCell cell, out PlacedModule placed)
        {
            placed = null;
            if (!IsInside(cell)) return false;
            var id = _grid[cell.X, cell.Y];
            return id.HasValue && _placed.TryGetValue(id.Value, out placed);
        }

        /// <summary>
        /// 同じ種類の「1つまで」のモジュールが既に置かれているか（自分自身は除く）
        /// </summary>
        public bool HasUniqueKindPlaced(ModuleDefinition definition, int exceptInstanceId = -1)
        {
            if (!definition.IsUnique) return false;
            return _placed.Values.Any(p => p.InstanceId != exceptInstanceId && p.Definition.Kind == definition.Kind);
        }

        /// <summary>
        /// モジュールを置けるか判定する。同じ個体が既に置かれている場合は、その個体のマスは空きとして扱う（置き直し）。
        /// </summary>
        public PlacementResult CanPlace(ModuleDefinition definition, ModulePlacement placement)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            foreach (var cell in definition.Shape.GetOccupiedCells(placement.Origin, placement.Rotation))
            {
                if (!IsInside(cell)) return PlacementResult.OutOfBounds;
                var id = _grid[cell.X, cell.Y];
                if (id.HasValue && id.Value != placement.InstanceId) return PlacementResult.Overlap;
            }
            if (HasUniqueKindPlaced(definition, placement.InstanceId)) return PlacementResult.UniqueLimit;
            return PlacementResult.Ok;
        }

        /// <summary>
        /// モジュールを置く。置けない場合は何もせず理由を返す。既に置かれている個体なら移動になる。
        /// </summary>
        public PlacementResult TryPlace(ModuleDefinition definition, ModulePlacement placement)
        {
            var result = CanPlace(definition, placement);
            if (result != PlacementResult.Ok) return result;

            RemoveInternal(placement.InstanceId);
            var placed = new PlacedModule(definition, placement);
            foreach (var cell in placed.Cells) _grid[cell.X, cell.Y] = placement.InstanceId;
            _placed[placement.InstanceId] = placed;
            Changed?.Invoke();
            return PlacementResult.Ok;
        }

        /// <summary>モジュールを外す。外したら true。</summary>
        public bool Remove(int instanceId)
        {
            if (!RemoveInternal(instanceId)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>すべてのモジュールを外す</summary>
        public void Clear()
        {
            if (_placed.Count == 0) return;
            _placed.Clear();
            Array.Clear(_grid, 0, _grid.Length);
            Changed?.Invoke();
        }

        /// <summary>
        /// 指定したモジュールと辺で接している、別の個体のモジュール
        /// </summary>
        public IEnumerable<PlacedModule> GetNeighbors(int instanceId)
        {
            if (!_placed.TryGetValue(instanceId, out var self)) yield break;
            var found = new HashSet<int>();
            foreach (var cell in self.Cells)
            {
                foreach (var d in CoreCell.FourDirections)
                {
                    if (TryGetAt(cell + d, out var other) && other.InstanceId != instanceId && found.Add(other.InstanceId))
                        yield return other;
                }
            }
        }

        /// <summary>
        /// 同じ種類の別のモジュール同士が接している辺（つなぎ目を光らせる表示用）。
        /// 特殊系は増幅の対象外なので含めない。
        /// </summary>
        public IEnumerable<(CoreCell a, CoreCell b)> GetSameKindEdges()
        {
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                var a = new CoreCell(x, y);
                if (!TryGetAt(a, out var pa) || pa.Definition.IsUnique) continue;
                // 右と下だけ見れば各辺を1回ずつ数えられる
                foreach (var b in new[] { new CoreCell(x + 1, y), new CoreCell(x, y + 1) })
                {
                    if (TryGetAt(b, out var pb) && pb.InstanceId != pa.InstanceId && pb.Definition.Kind == pa.Definition.Kind)
                        yield return (a, b);
                }
            }
        }

        private bool RemoveInternal(int instanceId)
        {
            if (!_placed.TryGetValue(instanceId, out var placed)) return false;
            foreach (var cell in placed.Cells) _grid[cell.X, cell.Y] = null;
            _placed.Remove(instanceId);
            return true;
        }
    }
}

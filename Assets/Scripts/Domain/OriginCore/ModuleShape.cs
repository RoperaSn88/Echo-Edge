using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// モジュールの形（テトリスのミノのような、上下左右に連結したマスの集合）。
    /// 生成時に左上が (0, 0) になるよう正規化し、4方向の回転結果を前計算しておく。
    /// </summary>
    public sealed class ModuleShape
    {
        /// <summary>1つのモジュールが持てる最小マス数</summary>
        public const int MinCellCount = 1;

        /// <summary>1つのモジュールが持てる最大マス数（Notion 2. モジュール「1〜8マス」）</summary>
        public const int MaxCellCount = 8;

        private readonly IReadOnlyList<CoreCell>[] _rotatedCells = new IReadOnlyList<CoreCell>[4];
        private readonly CoreCell[] _pivots = new CoreCell[4];

        /// <summary>回転していない状態のマス（正規化済み）</summary>
        public IReadOnlyList<CoreCell> Cells => _rotatedCells[0];

        /// <summary>マスの数</summary>
        public int CellCount => _rotatedCells[0].Count;

        public ModuleShape(IEnumerable<CoreCell> cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            var list = cells.ToList();
            if (list.Count < MinCellCount || list.Count > MaxCellCount)
                throw new ArgumentException($"モジュールのマス数は {MinCellCount}〜{MaxCellCount} でなければなりません（{list.Count}）。", nameof(cells));
            if (list.Distinct().Count() != list.Count)
                throw new ArgumentException("モジュールのマスが重複しています。", nameof(cells));
            if (!IsConnected(list))
                throw new ArgumentException("モジュールのマスは上下左右で連結していなければなりません。", nameof(cells));

            var current = Normalize(list);
            for (int i = 0; i < 4; i++)
            {
                _rotatedCells[i] = current;
                _pivots[i] = FindPivot(current);
                // 画面座標（Y下向き）で時計回りに90°: (x, y) -> (-y, x)
                current = Normalize(current.Select(c => new CoreCell(-c.Y, c.X)).ToList());
            }
        }

        /// <summary>指定した向きでのマス（左上が (0, 0)）</summary>
        public IReadOnlyList<CoreCell> GetCells(ModuleRotation rotation) => _rotatedCells[(int)rotation];

        /// <summary>
        /// 指定した向きでの「掴む位置」のマス。カーソルの下にこのマスが来るように置く。
        /// 形の中心に一番近いマスを選ぶので、回転してもカーソルから大きくずれない。
        /// </summary>
        public CoreCell GetPivot(ModuleRotation rotation) => _pivots[(int)rotation];

        /// <summary>
        /// 指定した原点・向きで置いたときに占めるマス
        /// </summary>
        public IEnumerable<CoreCell> GetOccupiedCells(CoreCell origin, ModuleRotation rotation)
        {
            foreach (var cell in GetCells(rotation)) yield return origin + cell;
        }

        private static IReadOnlyList<CoreCell> Normalize(IReadOnlyCollection<CoreCell> cells)
        {
            int minX = cells.Min(c => c.X);
            int minY = cells.Min(c => c.Y);
            return cells
                .Select(c => new CoreCell(c.X - minX, c.Y - minY))
                .OrderBy(c => c.Y).ThenBy(c => c.X)
                .ToArray();
        }

        private static CoreCell FindPivot(IReadOnlyList<CoreCell> cells)
        {
            double cx = cells.Average(c => c.X);
            double cy = cells.Average(c => c.Y);
            var best = cells[0];
            double bestDistance = double.MaxValue;
            foreach (var c in cells)
            {
                double d = (c.X - cx) * (c.X - cx) + (c.Y - cy) * (c.Y - cy);
                if (d < bestDistance - 1e-9)
                {
                    best = c;
                    bestDistance = d;
                }
            }
            return best;
        }

        private static bool IsConnected(IReadOnlyList<CoreCell> cells)
        {
            var set = new HashSet<CoreCell>(cells);
            var visited = new HashSet<CoreCell> { cells[0] };
            var stack = new Stack<CoreCell>();
            stack.Push(cells[0]);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                foreach (var d in CoreCell.FourDirections)
                {
                    var n = c + d;
                    if (set.Contains(n) && visited.Add(n)) stack.Push(n);
                }
            }
            return visited.Count == set.Count;
        }
    }
}

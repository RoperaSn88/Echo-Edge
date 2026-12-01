using System;
using System.Collections.Generic;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// チップを置くマスを決める。
    /// 置けるのは「横位置が 0 でない」「壁・敵がいない」マスだけで、その中からランダムに 1〜3 マス選ぶ。
    /// 置けるマスが足りなければ置ける分だけ、1つも無ければ置かない。
    /// </summary>
    public static class ChipPlacementPlanner
    {
        /// <summary>
        /// 1回に置く最小数
        /// </summary>
        public const int MinCount = 1;

        /// <summary>
        /// 1回に置く最大数
        /// </summary>
        public const int MaxCount = 3;

        /// <summary>
        /// チップを置くマスを選ぶ
        /// </summary>
        /// <param name="height">盤面の縦マス数</param>
        /// <param name="width">盤面の横マス数</param>
        /// <param name="isOccupied">壁・敵がいるマスなら true を返す</param>
        /// <param name="random">0 以上 maxExclusive 未満の整数を返す乱数（テスト用に差し替えられる）</param>
        public static List<(int h, int w)> Plan(int height, int width, Func<int, int, bool> isOccupied, Func<int, int> random)
        {
            var candidates = new List<(int h, int w)>();
            for (var h = 0; h < height; h++)
            {
                // 横位置 0 の列には置かない
                for (var w = 1; w < width; w++)
                {
                    if (!isOccupied(h, w)) candidates.Add((h, w));
                }
            }

            var result = new List<(int h, int w)>();
            if (candidates.Count == 0) return result;

            var count = MinCount + random(MaxCount - MinCount + 1);
            count = Math.Min(count, candidates.Count);

            for (var i = 0; i < count; i++)
            {
                var index = random(candidates.Count);
                result.Add(candidates[index]);
                candidates.RemoveAt(index);
            }
            return result;
        }
    }
}

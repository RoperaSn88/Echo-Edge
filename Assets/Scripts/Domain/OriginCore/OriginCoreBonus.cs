using System;
using System.Collections.Generic;

namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// 隣接による増幅のルール。具体的な方法は未定のため差し替えられるようにしている
    /// （Notion 2. モジュール「隣接による増幅」の案A〜C）。
    /// </summary>
    public interface IAdjacencyBonusRule
    {
        /// <summary>
        /// 置かれているモジュールの効果に掛ける倍率（1 = 増幅なし）。
        /// 特殊系（IsUnique）は呼び出し側で対象外にするので考えなくてよい。
        /// </summary>
        float GetMultiplier(PlacedModule module, OriginCoreBoard board);
    }

    /// <summary>増幅しないルール（未定の間の既定）</summary>
    public sealed class NoAdjacencyBonusRule : IAdjacencyBonusRule
    {
        public static readonly NoAdjacencyBonusRule Instance = new NoAdjacencyBonusRule();
        public float GetMultiplier(PlacedModule module, OriginCoreBoard board) => 1f;
    }

    /// <summary>
    /// 源核に置かれているモジュールの効果の合計
    /// </summary>
    public sealed class OriginCoreBonus
    {
        public static readonly OriginCoreBonus Empty = new OriginCoreBonus(new Dictionary<ModuleStatKind, int>());

        private readonly IReadOnlyDictionary<ModuleStatKind, int> _values;

        public OriginCoreBonus(IReadOnlyDictionary<ModuleStatKind, int> values)
        {
            _values = values;
        }

        /// <summary>指定したステータスの上昇量（無ければ0）</summary>
        public int Get(ModuleStatKind kind) => _values.TryGetValue(kind, out var v) ? v : 0;

        public IEnumerable<KeyValuePair<ModuleStatKind, int>> Values => _values;

        /// <summary>
        /// 源核の配置から効果の合計を計算する
        /// </summary>
        public static OriginCoreBonus Calculate(OriginCoreBoard board, IAdjacencyBonusRule rule = null)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            rule ??= NoAdjacencyBonusRule.Instance;

            var sums = new Dictionary<ModuleStatKind, double>();
            foreach (var placed in board.PlacedModules)
            {
                double multiplier = placed.Definition.IsUnique ? 1.0 : rule.GetMultiplier(placed, board);
                foreach (var effect in placed.Definition.Effects)
                {
                    sums.TryGetValue(effect.Kind, out var current);
                    sums[effect.Kind] = current + effect.Value * multiplier;
                }
            }

            var result = new Dictionary<ModuleStatKind, int>();
            foreach (var pair in sums)
                result[pair.Key] = (int)Math.Round(pair.Value, MidpointRounding.AwayFromZero);
            return new OriginCoreBonus(result);
        }
    }
}

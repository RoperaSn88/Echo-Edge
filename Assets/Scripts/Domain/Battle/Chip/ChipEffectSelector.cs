using System;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// チップの種類から効果を作る
    /// </summary>
    public static class ChipEffectSelector
    {
        public static IChipEffect Create(ChipKinds kind)
        {
            return kind switch
            {
                ChipKinds.AttackUp => new AttackUpChipEffect(),
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未対応のチップです"),
            };
        }
    }
}

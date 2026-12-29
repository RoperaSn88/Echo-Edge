namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// トラップの種類。ステージ CSV の「Trap, 縦, 横, 種類」の4列目に名前で書く。
    /// 新しいトラップは末尾に追加する（<see cref="TrapEffectSelector"/> にも効果を追加すること）。
    /// </summary>
    public enum TrapKinds : byte
    {
        Invalid,

        /// <summary>
        /// レーザー。触れた対象に、対象の最大HPの20%のダメージを与える
        /// </summary>
        Laser,
    }
}

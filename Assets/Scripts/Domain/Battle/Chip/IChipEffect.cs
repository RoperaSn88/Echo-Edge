namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// チップの効果。種類ごとに実装する（トラップの効果と同じ考え方）。
    /// 効果は取った瞬間から、その一閃が終わるまで有効。一閃の終了時の解除は <see cref="EchoEdge.App.Battle.BattleManager"/> などの
    /// 一閃ごとの値をリセットすることで行う。
    /// </summary>
    public interface IChipEffect
    {
        /// <summary>
        /// 取得時のトーストに出す文字列（例: 「攻撃力 +3」）
        /// </summary>
        string ToastText { get; }

        /// <summary>
        /// 効果を反映する。取った瞬間に1回呼ばれる
        /// </summary>
        void Apply();
    }
}

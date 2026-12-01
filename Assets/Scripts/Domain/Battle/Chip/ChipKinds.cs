namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// チップの種類。新しい種類は末尾に追加する（インスペクターでは数値で保存されるため）
    /// </summary>
    public enum ChipKinds
    {
        /// <summary>
        /// 攻撃力増加（その一閃の間、攻撃力 +3）
        /// </summary>
        AttackUp = 0,
    }
}

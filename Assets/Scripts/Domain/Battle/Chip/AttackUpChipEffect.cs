using EchoEdge.App.Battle;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// 攻撃力増加チップ。その一閃の間、プレイヤーの攻撃力を +3 する（複数取れば重なる）
    /// </summary>
    public class AttackUpChipEffect : IChipEffect
    {
        /// <summary>
        /// 1個あたりの攻撃力の加算値
        /// </summary>
        public const int AttackBonus = 3;

        public string ToastText => $"攻撃力 +{AttackBonus}";

        public void Apply()
        {
            BattleManager.AddChipAttackBonus(AttackBonus);
        }
    }
}

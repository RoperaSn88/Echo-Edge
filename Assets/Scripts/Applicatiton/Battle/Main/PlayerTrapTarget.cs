using Cysharp.Threading.Tasks;

using EchoEdge.Domain.Battle;

namespace EchoEdge.App.Battle
{
    /// <summary>
    /// トラップの効果を受けるプレイヤー（<see cref="ITrapTarget"/> のプレイヤー版）。
    /// プレイヤーのステータスは <see cref="BattleManager.PlayerStatus"/> にあるので、そこへ処理を渡す。
    /// </summary>
    public sealed class PlayerTrapTarget : ITrapTarget
    {
        public static readonly PlayerTrapTarget Instance = new();

        private PlayerTrapTarget()
        {
        }

        public int MaxHP => BattleManager.PlayerStatus?.MaxHP ?? 0;

        public UniTask<(int damage, bool isDeath)> TakeTrapDamage(int amount)
        {
            return BattleManager.PlayerTrapDamage(amount);
        }
    }
}

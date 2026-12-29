using Cysharp.Threading.Tasks;
using UnityEngine;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// レーザーの効果。触れた対象に、対象の最大HPの <see cref="MaxHpDamageRate"/>（20%）のダメージを与える。
    /// 割合ダメージなので防御力では軽減しない。端数は切り捨て、最低1ダメージ。
    /// </summary>
    public class LaserTrapEffect : ITrapEffect
    {
        /// <summary>
        /// 最大HPに対するダメージの割合
        /// </summary>
        public const float MaxHpDamageRate = 0.2f;

        public async UniTask Activate(ITrapTarget target)
        {
            if (target == null || target.MaxHP <= 0) return;

            var damage = Mathf.Max(1, Mathf.FloorToInt(target.MaxHP * MaxHpDamageRate));
            await target.TakeTrapDamage(damage);
        }
    }
}

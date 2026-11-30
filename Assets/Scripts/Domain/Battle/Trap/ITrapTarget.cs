using Cysharp.Threading.Tasks;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// トラップの効果を受ける対象（プレイヤー・敵）。
    /// トラップの効果（<see cref="ITrapEffect"/>）は、対象がプレイヤーか敵かを気にせずこの窓口だけを使う。
    /// 新しい効果で必要な操作が増えたら、ここに足してプレイヤー（<c>PlayerTrapTarget</c>）と敵（<see cref="BaseUnit"/>）に実装する。
    /// </summary>
    public interface ITrapTarget
    {
        /// <summary>
        /// 最大HP
        /// </summary>
        int MaxHP { get; }

        /// <summary>
        /// トラップによるダメージを受ける。防御力では軽減しない（無敵状態なら受けない）。
        /// HP・ダメージテキストなどの表示もここで反映する。
        /// </summary>
        /// <param name="amount">ダメージ量</param>
        /// <returns>(実際に受けたダメージ量, 死亡したか)</returns>
        UniTask<(int damage, bool isDeath)> TakeTrapDamage(int amount);
    }
}

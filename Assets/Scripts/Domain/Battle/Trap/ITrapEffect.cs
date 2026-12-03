using Cysharp.Threading.Tasks;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// トラップの効果だけを表すインターフェース（敵の <see cref="IUnitAction"/> のトラップ版）。
    /// いつ発動するか（プレイヤーが一閃で触れた・敵が移動で踏んだ）や見た目は <see cref="Trap"/> と View 側が受け持ち、
    /// ここでは「発動したら対象に何をするか」だけを書く。種類ごとの実装は <see cref="TrapEffectSelector"/> で選ぶ。
    /// </summary>
    public interface ITrapEffect
    {
        /// <summary>
        /// トラップの効果を対象に発動する
        /// </summary>
        /// <param name="target">トラップに触れた対象（プレイヤー・敵）</param>
        UniTask Activate(ITrapTarget target);
    }
}

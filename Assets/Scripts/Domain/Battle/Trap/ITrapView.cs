using Cysharp.Threading.Tasks;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// トラップの見た目（<see cref="Trap"/> に紐づく View）
    /// </summary>
    public interface ITrapView
    {
        /// <summary>
        /// 発動したときの演出（パーティクル・SE・ヒットストップなど）を再生する。効果の発動と同時に呼ばれ、演出の終わりは待たない
        /// </summary>
        void PlayActivate();
    }
}

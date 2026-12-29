using Cysharp.Threading.Tasks;

namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// ステージに置いたトラップ1つの本体。置いたマス・種類・効果（<see cref="ITrapEffect"/>）を持ち、
    /// プレイヤーや敵が触れたときに <see cref="Activate"/> で効果を発動する。
    /// 発動のきっかけ（プレイヤーは一閃中にコライダーに触れたとき、敵は移動でマスに入ったとき）は呼ぶ側が判定する。
    /// トラップは使っても消えず、何度でも発動する（同じ一閃・同じ敵の1回の移動の中では1回だけ。呼ぶ側で管理する）。
    /// </summary>
    public class Trap
    {
        /// <summary>
        /// トラップの種類
        /// </summary>
        public TrapKinds Kind { get; }

        /// <summary>
        /// 置いたマス（縦）
        /// </summary>
        public int Height { get; }

        /// <summary>
        /// 置いたマス（横）
        /// </summary>
        public int Width { get; }

        private readonly ITrapEffect _effect;
        private ITrapView _view;

        public Trap(TrapKinds kind, int h, int w)
            : this(kind, h, w, TrapEffectSelector.SelectEffect(kind))
        {
        }

        /// <summary>
        /// 効果を直接渡して作る（テストや、種類に無い効果を試すとき用）
        /// </summary>
        public Trap(TrapKinds kind, int h, int w, ITrapEffect effect)
        {
            Kind = kind;
            Height = h;
            Width = w;
            _effect = effect;
        }

        /// <summary>
        /// 表示用の View を紐づける
        /// </summary>
        public void SetView(ITrapView view)
        {
            _view = view;
        }

        /// <summary>
        /// 対象にトラップの効果を発動する。発動の演出も同時に始める
        /// </summary>
        /// <param name="target">トラップに触れた対象（プレイヤー・敵）</param>
        public async UniTask Activate(ITrapTarget target)
        {
            if (target == null || _effect == null) return;

            _view?.PlayActivate();
            await _effect.Activate(target);
        }
    }
}

using UnityEngine;

using EchoEdge.Domain.Battle;
using EchoEdge.Infra.Audio;

namespace EchoEdge.Presenter.Battle
{
    /// <summary>
    /// トラップ1マス分の見た目と当たり判定（<see cref="Trap"/> の View）。
    /// プレイヤーは一閃中に <see cref="_colliders"/> に触れると発動する（判定は PlayerController の OnTriggerEnter）。
    /// 敵はコライダーを使わず、移動でこのマスに入ったときに発動する（判定は BaseUnit の移動処理）。
    /// トラップの種類ごとにプレハブを作り、<see cref="TrapManager"/> に割り当てる。
    /// </summary>
    public class TrapView : MonoBehaviour, ITrapView
    {
        /// <summary>
        /// 壁判定・ポインター判定のレイキャストに当たらないようにするレイヤー（Ignore Raycast）
        /// </summary>
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("プレイヤーが触れたかを判定するコライダー。実行時に Is Trigger をオン・レイヤーを Ignore Raycast にする")]
        [SerializeField]
        private Collider[] _colliders;

        [Tooltip("発動したときに再生するパーティクル（子に置く）。未設定なら出さない")]
        [SerializeField]
        private ParticleSystem _activateParticle;

        [Tooltip("発動したときに鳴らす SE。未設定なら鳴らさない")]
        [SerializeField]
        private AudioClip _activateSe;

        /// <summary>
        /// このトラップの本体
        /// </summary>
        public Trap Trap { get; private set; }

        /// <summary>
        /// マスの中心のワールド座標（y は床の高さ）
        /// </summary>
        public Vector3 CellCenter { get; private set; }

        /// <summary>
        /// 本体を紐づけて指定マスに置く。コライダーをトリガー・Ignore Raycast レイヤーにする
        /// </summary>
        public void Setup(Trap trap, Vector3 cellCenter)
        {
            Trap = trap;
            trap.SetView(this);
            CellCenter = cellCenter;
            transform.position = cellCenter;

            if (_colliders == null) return;
            foreach (var col in _colliders)
            {
                if (col == null) continue;
                col.isTrigger = true;
                col.gameObject.layer = IgnoreRaycastLayer;
            }
        }

        /// <summary>
        /// 指定のコライダーがこのトラップの当たり判定かどうか
        /// </summary>
        public bool OwnsCollider(Collider other)
        {
            if (other == null || _colliders == null) return false;
            foreach (var col in _colliders)
            {
                if (col == other) return true;
            }
            return false;
        }

        /// <inheritdoc/>
        public void PlayActivate()
        {
            if (_activateParticle != null)
            {
                _activateParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _activateParticle.Play(true);
            }

            if (_activateSe != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySe(_activateSe);
            }
        }
    }
}

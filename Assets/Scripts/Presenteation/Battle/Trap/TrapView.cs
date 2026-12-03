using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.VFX;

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

        [Tooltip("発動したときに再生する VFX（Visual Effect。子に置く）。未設定なら出さない。" +
                 "置いた直後に再生されないよう、Visual Effect の Initial Event Name は空にしておく")]
        [SerializeField]
        private VisualEffect _activateVfx;

        [Tooltip("発動したときに VFX に送るイベント名（VFX Graph の Spawn に繋いだイベント。既定は OnPlay）")]
        [SerializeField]
        private string _activateVfxEventName = "OnPlay";

        [Tooltip("発動したときに鳴らす SE。未設定なら鳴らさない")]
        [SerializeField]
        private AudioClip _activateSe;

        [Tooltip("発動したときのヒットストップの長さ（実時間の秒）。0 でヒットストップしない")]
        [SerializeField, Min(0f)]
        private float _hitStopDuration = 0.15f;

        [Tooltip("ヒットストップ中の TimeScale（小さいほど止まって見える）")]
        [SerializeField, Range(0.001f, 1f)]
        private float _hitStopTimeScale = 0.05f;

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
            if (_activateVfx != null)
            {
                if (!_activateVfx.gameObject.activeSelf) _activateVfx.gameObject.SetActive(true);
                if (string.IsNullOrEmpty(_activateVfxEventName)) _activateVfx.Play();
                else _activateVfx.SendEvent(_activateVfxEventName);
            }

            if (_activateSe != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySe(_activateSe);
            }

            HitStopAsync().Forget();
        }

        /// <summary>
        /// 発動したときのヒットストップ。一閃中のプレイヤーもその場で一瞬止まる。
        /// ポーズ中・ほかのヒットストップ中（TimeScale が 1 未満）は行わない。
        /// 戻すときは、自分が設定した TimeScale のままのときだけ 1 に戻す
        /// （途中で敵の被弾演出・ポーズ・プレイヤー死亡演出が TimeScale を変えていたら、そちらに任せる）。
        /// </summary>
        private async UniTaskVoid HitStopAsync()
        {
            if (_hitStopDuration <= 0f || Time.timeScale < 1f) return;

            Time.timeScale = _hitStopTimeScale;
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(_hitStopDuration), ignoreTimeScale: true);
            }
            finally
            {
                if (Mathf.Approximately(Time.timeScale, _hitStopTimeScale)) Time.timeScale = 1.0f;
            }
        }
    }
}

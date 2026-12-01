using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

using EchoEdge.Domain.Battle;
using EchoEdge.Infra.Audio;

namespace EchoEdge.Presenter.Battle
{
    /// <summary>
    /// チップ1個分の見た目と当たり判定。
    /// プレイヤーが一閃（反射の剣）の移動中に <see cref="_colliders"/> に触れると取得される（判定は PlayerController の OnTriggerEnter）。
    /// 取得したらすぐ当たり判定を消し、取得演出が終わってから消える。
    /// チップの種類ごとにプレハブを作り、<see cref="ChipManager"/> に割り当てる。
    /// </summary>
    public class ChipView : MonoBehaviour
    {
        /// <summary>
        /// 壁判定・ポインター判定のレイキャストに当たらないようにするレイヤー（Ignore Raycast）
        /// </summary>
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("プレイヤーが触れたかを判定するコライダー。実行時に Is Trigger をオン・レイヤーを Ignore Raycast にする")]
        [SerializeField]
        private Collider[] _colliders;

        [Tooltip("取得演出で縮めて消す見た目（モデル）のルート。未設定ならこのオブジェクト自身")]
        [SerializeField]
        private Transform _visualRoot;

        [Tooltip("取得したときに再生するパーティクル（子に置く）。未設定なら出さない")]
        [SerializeField]
        private ParticleSystem _acquireParticle;

        [Tooltip("取得したときに鳴らす SE。未設定なら鳴らさない")]
        [SerializeField]
        private AudioClip _acquireSe;

        [Tooltip("取得演出の長さ（秒）。この間に見た目を膨らませてから縮めて消す。パーティクルがこれより長ければ、終わるまで待ってから消す")]
        [SerializeField, Min(0f)]
        private float _acquireDuration = 0.35f;

        [Tooltip("取得演出で最初に膨らませる倍率")]
        [SerializeField, Min(1f)]
        private float _acquirePunchScale = 1.4f;

        /// <summary>
        /// チップの種類
        /// </summary>
        public ChipKinds Kind { get; private set; }

        /// <summary>
        /// チップの効果
        /// </summary>
        public IChipEffect Effect { get; private set; }

        /// <summary>
        /// 置かれているマス
        /// </summary>
        public (int h, int w) Cell { get; private set; }

        /// <summary>
        /// 取得済みか（取得演出中も true）
        /// </summary>
        public bool IsAcquired { get; private set; }

        /// <summary>
        /// 種類と効果を紐づけて指定マスに置く。コライダーをトリガー・Ignore Raycast レイヤーにする
        /// </summary>
        public void Setup(ChipKinds kind, IChipEffect effect, int h, int w, Vector3 cellCenter)
        {
            Kind = kind;
            Effect = effect;
            Cell = (h, w);
            IsAcquired = false;
            transform.position = cellCenter;

            if (_colliders == null) return;
            foreach (var col in _colliders)
            {
                if (col == null) continue;
                col.isTrigger = true;
                col.enabled = true;
                col.gameObject.layer = IgnoreRaycastLayer;
            }
        }

        /// <summary>
        /// 指定のコライダーがこのチップの当たり判定かどうか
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

        /// <summary>
        /// 取得する。当たり判定をすぐ消して効果を反映し、取得演出が終わったら消える。
        /// すでに取得済みなら何もせず false を返す。
        /// </summary>
        public bool TryAcquire()
        {
            if (IsAcquired) return false;
            IsAcquired = true;

            SetCollidersEnabled(false);
            Effect?.Apply();

            if (_acquireSe != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySe(_acquireSe);
            }

            PlayAcquireAndDestroyAsync().Forget();
            return true;
        }

        private void SetCollidersEnabled(bool isEnabled)
        {
            if (_colliders == null) return;
            foreach (var col in _colliders)
            {
                if (col != null) col.enabled = isEnabled;
            }
        }

        /// <summary>
        /// 取得演出（見た目を膨らませてから縮める＋パーティクル）を再生し、終わったら自分を消す
        /// </summary>
        private async UniTaskVoid PlayAcquireAndDestroyAsync()
        {
            var token = this.GetCancellationTokenOnDestroy();
            var visual = _visualRoot != null ? _visualRoot : transform;
            var baseScale = visual.localScale;

            var waitSeconds = _acquireDuration;
            if (_acquireParticle != null)
            {
                _acquireParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _acquireParticle.Play(true);
                var main = _acquireParticle.main;
                waitSeconds = Mathf.Max(waitSeconds, main.duration + main.startLifetime.constantMax);
            }

            if (_acquireDuration > 0f)
            {
                DOTween.Sequence()
                    .Append(visual.DOScale(baseScale * _acquirePunchScale, _acquireDuration * 0.4f).SetEase(Ease.OutQuad))
                    .Append(visual.DOScale(Vector3.zero, _acquireDuration * 0.6f).SetEase(Ease.InBack))
                    .SetLink(gameObject);
            }
            else
            {
                visual.localScale = Vector3.zero;
            }

            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(waitSeconds), cancellationToken: token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            ChipManager.Instance?.Remove(this);
            if (this != null) Destroy(gameObject);
        }
    }
}

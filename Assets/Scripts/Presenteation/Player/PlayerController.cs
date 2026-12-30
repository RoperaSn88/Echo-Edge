using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

using EchoEdge.App.Battle;
using EchoEdge.Domain.Battle;
using EchoEdge.Presenter.Battle;
using EchoEdge.Presenter.UI;

namespace EchoEdge.Presenter.Player
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(BattleStatus))]
    public class PlayerController: MonoBehaviour
    {
        public static PlayerController Instance;

        private BattleStatus _status;

        /// <summary>
        /// プレイヤーステータスへのアクセス。
        /// </summary>
        public BattleStatus Status => _status;

        [SerializeField]
        private Transform _playerTransform;
        public Transform PlayerTransform => _playerTransform;

        [SerializeField]
        private Rigidbody _rb;

        [SerializeField]
        private LayerMask _layerMask;

        /// <summary>
        /// 攻撃固有の実装(<see cref="IPlayerAttackAction"/>)から参照する、壁判定用のレイヤーマスク。
        /// </summary>
        internal LayerMask LayerMask => _layerMask;

        /// <summary>
        /// Update内でのデバッグ描画用のray。実行中の攻撃(<see cref="IPlayerAttackAction"/>)が
        /// <see cref="SetDebugRay"/>で更新する。
        /// </summary>
        private Ray _ray;

        /// <summary>
        /// Update内でのデバッグ描画用の方向。実行中の攻撃が<see cref="SetDebugDirection"/>で更新する。
        /// </summary>
        private Vector3 _direction;

        /// <summary>
        /// 残像オブジェクトプール
        /// </summary>
        [SerializeField]
        private AfterimagePool _afterimagePool;

        /// <summary>
        /// 残像を出現させる移動距離の間隔
        /// </summary>
        [SerializeField, Tooltip("残像を出現させる移動距離の間隔")]
        private float _afterimageInterval = 1f;

        [SerializeField, Tooltip("ヤケクソの線マテリアル")]
        private Material _lineMaterial;

        public Material LineMaterial => _lineMaterial;

        /// <summary>
        /// 最後に残像を出現させた位置
        /// </summary>
        private Vector3 _lastAfterimagePosition;

        /// <summary>
        /// 現在実行中の攻撃が、めちゃくちゃ早い一閃(Flash)かどうか。
        /// </summary>
        private bool _isFlashAttack;

        /// <summary>
        /// 現在の攻撃が、めちゃくちゃ早い一閃(Flash)かどうか。攻撃固有の実装から参照する。
        /// </summary>
        public bool IsFlashAttack => _isFlashAttack;

        private PlayerAttackKinds _attackKind = PlayerAttackKinds.Reflect;

        public PlayerAttackKinds AttackKind => _attackKind;

        /// <summary>
        /// 現在実行中(または直近に実行した)攻撃。OnTriggerEnter発生時のダメージ判定の委譲先として使う。
        /// </summary>
        private IPlayerAttackAction _currentAttackAction;

        /// <summary>
        /// プレイヤーが攻撃判定を持てるかどうか。ExecuteAttack実行中のみtrueにする。
        /// 攻撃後に敵が移動してプレイヤーのコライダーに触れた場合など、
        /// AttackPhase外でのOnTriggerEnter/OnCollisionEnterによるダメージを防ぐ。
        /// </summary>
        private bool _canAttack;

        public bool CanAttack => _canAttack;

        /// <summary>
        /// 一閃開始直後の待機中かどうか。待機中は敵に触れてもダメージを与えず、<see cref="_pendingTriggers"/> に溜めておく。
        /// 待機中にダメージ処理が走ると、追尾カメラへの切り替え中にヒット演出のカメラが動いてアングルが崩れるため。
        /// </summary>
        private bool _isWaitingMoveStart;

        /// <summary>
        /// 一閃開始の待機中に触れた(重なっている)敵のコライダー。移動開始時にまとめてダメージ判定する。
        /// </summary>
        private readonly List<Collider> _pendingTriggers = new();

        /// <summary>
        /// この一閃で発動したトラップ。同じ一閃の中では、同じトラップは1回だけ発動する（反射して2回通っても1回）
        /// </summary>
        private readonly HashSet<Trap> _activatedTraps = new();

        public void Start()
        {
            Instance = this;
            _ray = new Ray();
        }

        public void SetAttackKind(PlayerAttackKinds kind)
        {
            _attackKind = kind;
        }

        public void SetFlashAttack(bool isFlash)
        {
            _isFlashAttack = isFlash;
        }

        /// <summary>
        /// 攻撃の実行エントリーポイント。
        /// PlayerControllerが保持する攻撃パラメータ(<see cref="AttackKind"/>と<see cref="_isFlashAttack"/>)の
        /// 組み合わせによって、適切な<see cref="IPlayerAttackAction"/>実装に処理を委譲する。
        /// 攻撃の種類ごとの実装は、攻撃種類ごとに用意された<see cref="IPlayerAttackAction"/>実装クラスを参照。
        /// </summary>
        /// <param name="targetPos">ポインターの先の位置</param>
        public async UniTask ExecuteAttack(Vector3 targetPos)
        {
            _currentAttackAction = ResolveAttackAction();
            _canAttack = true;
            _isWaitingMoveStart = true;
            _pendingTriggers.Clear();
            _activatedTraps.Clear();
            BattleManager.ResetChipAttackBonus();

            try
            {
                await _currentAttackAction.ExecuteAsync(targetPos);
            }
            finally
            {
                _canAttack = false;
                _isWaitingMoveStart = false;
                _pendingTriggers.Clear();
                EndChipEffects();
            }
        }

        /// <summary>
        /// 攻撃を終えて元の位置へ戻る前に呼ぶ。以降はこの攻撃が終わるまで敵へのダメージ判定を行わない。
        /// </summary>
        internal void EndAttackHit()
        {
            _canAttack = false;
            _isWaitingMoveStart = false;
            _pendingTriggers.Clear();
            EndChipEffects();
        }

        /// <summary>
        /// チップの効果（その一閃の間だけ）を外し、取得トーストを消す
        /// </summary>
        private static void EndChipEffects()
        {
            BattleManager.ResetChipAttackBonus();
            ChipToastPresenter.Instance?.Hide();
        }

        /// <summary>
        /// チップを取得できる一閃か。今は反射の剣（めちゃくちゃ早い一閃を除く）だけ
        /// </summary>
        private bool CanAcquireChip => _attackKind == PlayerAttackKinds.Reflect && !_isFlashAttack;

        /// <summary>
        /// 触れたコライダーがチップなら取得して true を返す（チップ以外なら false）。
        /// チップを取得できない一閃でも、チップのコライダーなら true を返して攻撃の判定には渡さない。
        /// </summary>
        private bool TryHandleChip(Collider other)
        {
            if (!ChipManager.TryGetChip(other, out var chip)) return false;

            if (CanAcquireChip && chip.TryAcquire())
            {
                ChipToastPresenter.Instance?.Show(chip.Effect?.ToastText);
            }
            return true;
        }

        /// <summary>
        /// 一閃開始の待機が終わり、移動を始めるときに呼ぶ。ここから敵へのダメージ判定を有効にする。
        /// 待機中から重なっていた敵は OnTriggerEnter が再発生しないので、ここでまとめて判定する。
        /// 2回目以降の呼び出し(反射ごとの移動開始)では何もしない。
        /// </summary>
        internal void BeginAttackHit()
        {
            if (!_isWaitingMoveStart) return;
            _isWaitingMoveStart = false;

            if (!_canAttack || _pendingTriggers.Count == 0) return;

            // 判定中に撃破などでコライダーが無効化されることがあるので、コピーしてから処理する
            var pending = _pendingTriggers.ToArray();
            _pendingTriggers.Clear();
            foreach (var other in pending)
            {
                if (other == null || !other.enabled || !other.gameObject.activeInHierarchy) continue;
                HandleAttackTrigger(other);
                
                if (TryHandleChip(other)) continue;
                _currentAttackAction?.OnTriggerEnter(other);
            }
        }

        private IPlayerAttackAction ResolveAttackAction()
        {
            return (_attackKind, _isFlashAttack) switch
            {
                (PlayerAttackKinds.Reflect, false) => ReflectAttackAction.Instance,
                (PlayerAttackKinds.Reflect, true) => ReflectFlashAttackAction.Instance,
                (PlayerAttackKinds.Pierce, false) => PierceAttackAction.Instance,
                (PlayerAttackKinds.Pierce, true) => PierceFlashAttackAction.Instance,
                (PlayerAttackKinds.Bomb, false) => BombAttackAction.Instance,
                (PlayerAttackKinds.Bomb, true) => BombFlashAttackAction.Instance,
                // 曲線攻撃は通常・一閃とも同じクラス。一閃版は CurveAttackAction 内で移動速度だけ上げる。
                (PlayerAttackKinds.Curve, false) => CurveAttackAction.Instance,
                (PlayerAttackKinds.Curve, true) => CurveAttackAction.Instance,
                _ => throw new InvalidOperationException(
                    $"未対応の攻撃の組み合わせです。AttackKind: {_attackKind}, IsFlashAttack: {_isFlashAttack}")
            };
        }

    #if UNITY_EDITOR
        void Update()
        {
            Debug.DrawLine(_ray.origin, _ray.origin + _direction * 100, Color.yellow);
        }
    #endif

        /// <summary>
        /// デバッグ描画用のrayを更新する。<see cref="IPlayerAttackAction"/>実装から呼ばれる。
        /// </summary>
        internal void SetDebugRay(Vector3 origin, Vector3 direction)
        {
            #if unity_editor
            _ray.origin = origin;
            _ray.direction = direction;
            _direction = direction;
            #endif
        }

        /// <summary>
        /// デバッグ描画用の方向のみを更新する。<see cref="IPlayerAttackAction"/>実装から呼ばれる。
        /// </summary>
        internal void SetDebugDirection(Vector3 direction)
        {
            _direction = direction;
        }

        /// <summary>
        /// 残像の出現判定の基準位置を、現在位置にリセットする。トゥイーン移動を開始する直前に呼ぶ。
        /// </summary>
        internal void ResetAfterimageAnchor()
        {
            _lastAfterimagePosition = transform.position;
        }

        /// <summary>
        /// Rigidbodyのvelocityを使ったトゥイーンで、指定位置まで移動する。
        /// DOMove(Transformの直接書き換え)だと、フレームレートが低い端末では1フレームの移動量が大きくなり
        /// 敵のすり抜け(OnTriggerEnterが発生しない)が起きるため、物理ステップ(FixedUpdate)ごとに
        /// 「次のステップで到達すべき位置」へ向かうvelocityを設定し、物理エンジンに移動させる。
        /// 移動中は<see cref="SpawnAfterimageIfNeeded"/>で残像を出す。
        /// </summary>
        /// <param name="endPos">移動先</param>
        /// <param name="duration">移動時間(秒)</param>
        internal async UniTask MoveByVelocityAsync(Vector3 endPos, float duration)
        {
            // シーン上ではRigidbodyの位置が全軸固定されているため、移動中のみXZ平面の移動を許可する。
            var originalConstraints = _rb.constraints;
            var originalDetectionMode = _rb.collisionDetectionMode;
            _rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // 直前にtransform.positionで瞬間移動している場合(貫通時など)に備え、Rigidbodyの位置を同期しておく。
            Vector3 startPos = transform.position;
            _rb.position = startPos;
            endPos.y = startPos.y;
            Vector3 tweenPos = startPos;

            ResetAfterimageAnchor();

            try
            {
                await DOTween.To(
                        () => tweenPos,
                        pos =>
                        {
                            tweenPos = pos;
                            // 次の物理ステップでトゥイーン上の位置へ到達するvelocityを設定する。
                            _rb.linearVelocity = (tweenPos - _rb.position) / Time.fixedDeltaTime;
                        },
                        endPos,
                        duration)
                    .SetEase(Ease.Linear)
                    .SetUpdate(UpdateType.Fixed)
                    .OnUpdate(SpawnAfterimageIfNeeded)
                    .ToUniTask(cancellationToken: this.GetCancellationTokenOnDestroy());

                // 最後に設定したvelocityでの移動を1ステップ分反映させてから停止する。
                await UniTask.WaitForFixedUpdate(this.GetCancellationTokenOnDestroy());
            }
            finally
            {
                if (_rb != null)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.constraints = originalConstraints;
                    _rb.collisionDetectionMode = originalDetectionMode;
                }
            }
        }

        /// <summary>
        /// 一定距離移動した場合に残像を出現させる。DOTweenのOnUpdateコールバックから呼ばれる。
        /// </summary>
        internal void SpawnAfterimageIfNeeded()
        {
            if (_afterimagePool == null) return;
            if (Vector3.Distance(transform.position, _lastAfterimagePosition) >= _afterimageInterval)
            {
                _lastAfterimagePosition = transform.position;
                SpawnAfterimage(transform.position, transform.rotation).Forget();
            }
        }

        /// <summary>
        /// 残像をオブジェクトプールから取り出し、指定した位置・回転で出現させる。
        /// </summary>
        private async UniTaskVoid SpawnAfterimage(Vector3 position, Quaternion rotation)
        {
            var pooledObject = await _afterimagePool.GetPooledObject();
            if (pooledObject is AfterimageObject afterimage)
            {
                afterimage.AfterimageAppear(
                    PlayerView.Instance.CurrentSprite,
                    position,
                    rotation
                ).Forget();
            }
        }

        /// <summary>
        /// ダメージ処理。実行中の攻撃固有の判定に委譲する。
        /// </summary>
        /// <param name="other">相手の当たり判定</param>
        private void OnTriggerEnter(Collider other)
        {
            if (!_canAttack) return;
            if (_isWaitingMoveStart)
            {
                // 移動開始まではダメージを与えず、移動開始時に判定する
                // （チップは待機中に触れても取得しないが、移動開始時に重なっていれば取得する）
                if (!_pendingTriggers.Contains(other)) _pendingTriggers.Add(other);
                return;
            }
            
            if (TryHandleChip(other)) return;
            
            HandleAttackTrigger(other);
        }

        /// <summary>
        /// 一閃中に触れたコライダーの処理。トラップならトラップを発動し、それ以外は実行中の攻撃の判定に委譲する。
        /// </summary>
        private void HandleAttackTrigger(Collider other)
        {
            if (TrapManager.TryGetTrap(other, out var trap))
            {
                if (_activatedTraps.Add(trap))
                {
                    // 一閃は止めずに進み続ける（ダメージ表示などは並行して行う）
                    trap.Activate(PlayerTrapTarget.Instance).Forget();
                }
                return;
            }
            
            _currentAttackAction?.OnTriggerEnter(other);
        }

        /// <summary>
        /// 一閃開始の待機中に離れた敵は、移動開始時の判定対象から外す。
        /// </summary>
        private void OnTriggerExit(Collider other)
        {
            if (_isWaitingMoveStart) _pendingTriggers.Remove(other);
        }

        /// <summary>
        /// 壁の処理
        /// </summary>
        /// <param name="collision"></param>
        void OnCollisionEnter(Collision collision)
        {
            if (!_canAttack || _isWaitingMoveStart) return;
            _currentAttackAction?.OnCollisionEnter(collision);
        }
    }
}

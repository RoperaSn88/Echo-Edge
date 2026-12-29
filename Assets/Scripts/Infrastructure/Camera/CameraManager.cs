using AndanteTribe.Utils.Unity;
using Unity.Cinemachine;
using UnityEngine;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using System;
using UnityEngine.InputSystem.Composites;

using EchoEdge.App.Battle;
using EchoEdge.Presenter.Battle;

namespace EchoEdge.Infra.Camera
{
    public class CameraManager : MonoBehaviour
    {
        /// <summary>
        /// インスタンス
        /// </summary>
        public static CameraManager Instance;

        /// <summary>
        /// ステージ全体を見渡すカメラの場所
        /// </summary>
        [SerializeField]
        private Transform _defaultCameraPos;

        /// <summary>
        /// 対象のオブジェクト
        /// </summary>
        [SerializeField]
        private Vector3 _target;
        public Vector3 Target => _target;

        /// <summary>
        /// カメラのCinemachine
        /// </summary>
        [SerializeField]
        private CinemachineCamera _cinemachineCamera;

        private CinemachineThirdPersonFollow _cinemachineThirdPersonFollow;

        /// <summary>
        /// vcam の Lens.ModeOverride を実際のカメラへ反映させるための Brain 参照
        /// </summary>
        private CinemachineBrain _cinemachineBrain;

        /// <summary>
        /// 真上視点の照準ビュー(直交投影＋敵スプライトの寝かせ)が適用中かどうか。
        /// <see cref="EnterTopDownAimView"/> / <see cref="ExitTopDownAimView"/> だけが更新する。
        /// </summary>
        private bool _topDownAimViewActive;

        /// <summary>
        /// カメラが移動中のフラグ
        /// </summary>
        [SerializeField]
        private bool _cameraMoving;

        /// <summary>
        /// キャンセルトーケンソースのフィールド
        /// </summary>
        private CancellationTokenSource _cts;

        /// <summary>
        /// ステージ全体を映すときのカメラの位置（今の横マス数に合わせた値）
        /// </summary>
        private Vector3 _baseCameraPos;

        /// <summary>
        /// 横16マスのときの <see cref="_baseCameraPos"/>（シーンに置いた位置）
        /// </summary>
        private Vector3 _defaultCameraBasePos;

        /// <summary>
        /// 横16マスのときの OrthographicSize（シーンの vcam の値）
        /// </summary>
        private float _defaultOrthographicSize;

        /// <summary>
        /// ステージ全体を映すときのカメラの距離（今の横マス数に合わせた値）
        /// </summary>
        private float _baseCameraDistance = DefaultCameraDistance;

        /// <summary>
        /// 今の盤面の横マス数
        /// </summary>
        private int _stageWidth = MapManager.DefaultMapWidth;

        /// <summary>
        /// 距離と OrthographicSize の計算に使った画面のアスペクト比
        /// </summary>
        private float _appliedAspect;

        private UnityEngine.Camera _mainCamera;

        /// <summary>
        /// 追尾対象のTransform
        /// </summary>
        private Transform _trackingTarget;

        /// <summary>
        /// 追尾中のフラグ
        /// </summary>
        private bool _isTracking;

        private MousePosition _mousePosition;

        /// <summary>
        /// 複数の対象を同時に映すときに使うターゲットグループ
        /// </summary>
        [SerializeField]
        private CinemachineTargetGroup _targetGroup;

        /// <summary>
        /// ターゲットグループの中心を追尾中のフラグ
        /// </summary>
        private bool _isGroupFraming;

        /// <summary>
        /// 通常状態のカメラの角度
        /// </summary>
        private const float DefaultCameraAngle = 10;

        /// <summary>
        /// 上のときのzのオフセット
        /// </summary>
        private const float TopCameraOffset = 0.5f;

        /// <summary>
        /// 通常時のzのオフセット
        /// </summary>
        private readonly Vector3 DefaultCameraOffset = new Vector3(0,1f,1f);

        /// <summary>
        /// プレイヤー攻撃中（プレイヤー追尾中）のカメラのオフセット
        /// </summary>
        private readonly Vector3 AttackTrackingCameraOffset = new Vector3(0, 0f, 1f);

        private readonly Vector3 ZoomCameraOffset = new Vector3(0,0, 1f);

        private readonly Vector3 PlayerZoomOffset = new Vector3(0f,-0.5f, 1f);

        /// <summary>
        /// 真上から見たときのカメラの角度
        /// </summary>
        private const float TopCameraAngle = 90;

        /// <summary>
        /// 真上から見たときのスプライトの角度
        /// </summary>
        private const float TopSpriteAngle = 90;

        /// <summary>
        /// 通常時のカメラの距離（横16マスのとき）
        /// </summary>
        private const float DefaultCameraDistance = 13;

        /// <summary>
        /// 上のカメラの距離
        /// </summary>
        private const float TopCameraDistance = 9;

        /// <summary>
        /// ズーム時のカメラの距離
        /// </summary>
        private const float ZoomCameraDistance = 5;

        /// <summary>
        /// プレイヤー攻撃中（プレイヤー追尾中）のカメラの距離
        /// </summary>
        private const float AttackTrackingCameraDistance = 7;

        private const float PlayerWeaponCameraDistance = 2f;

        /// <summary>
        /// ゲームクリア時のカメラの距離
        /// </summary>
        private const float GameClearCameraDistance = 2f;

        /// <summary>
        /// ゲームクリア時のカメラのy軸角度
        /// </summary>
        private const float GameClearCameraYAngle = -30f;

        /// <summary>
        /// ゲームクリア時のカメラオフセット
        /// </summary>
        private readonly Vector3 GameClearCameraOffset = new Vector3(0f, -0.5f, 1f);

        /// <summary>
        /// 非同期処理の待機時間
        /// </summary>
        private const float TokenTime = 0.25f;

        private const float PlayerWeaponTokenTime = 0.4f;

        /// <summary>
        /// ターゲットグループに追加する対象1つあたりの半径
        /// </summary>
        private const float GroupMemberRadius = 1f;

        /// <summary>
        /// ターゲットグループを映すときの画面端の余白（倍率）
        /// </summary>
        private const float GroupFramingPadding = 1.2f;



        void Start()
        {
            Instance = this;
            Initialize();
            _mousePosition = new MousePosition();
            _mousePosition.Enable();
        }

        void LateUpdate()
        {
            // ウィンドウサイズが変わったら、盤面全体が映るように計算し直す
            if (!_cameraMoving && !Mathf.Approximately(GetAspect(), _appliedAspect))
            {
                RefreshStageFraming();
            }

            if (_isTracking && _trackingTarget != null)
            {
                _defaultCameraPos.position = _trackingTarget.position;
            }
            else if (_isGroupFraming && _targetGroup != null && !_targetGroup.IsEmpty)
            {
                // 対象が動いても（踏み込みなど）全員が映るよう、グループの中心を追い続ける
                _defaultCameraPos.position = _targetGroup.transform.position;
            }
        }

        /// <summary>
        /// 現在のマウスの位置を取得する
        /// </summary>
        /// <returns>マウスの位置</returns>
        public Vector2 GetMousePosition()
        {
            return _mousePosition.Mouse.MousePos.ReadValue<Vector2>();
        }

        /// <summary>
        /// 初期化
        /// </summary>
        public void Initialize()
        {
            _baseCameraPos = _defaultCameraPos.position;
            _defaultCameraBasePos = _baseCameraPos;
            _defaultOrthographicSize = _cinemachineCamera.Lens.OrthographicSize;
            _cinemachineThirdPersonFollow = _cinemachineCamera.GetComponent<CinemachineThirdPersonFollow>();
        }

        /// <summary>
        /// 盤面の横マス数に合わせて、ステージ全体を映すときの位置・距離・OrthographicSize を変える。
        /// 移動中・追尾中などは戻る先だけを変える（<see cref="ActResetCameraTarget"/> などで新しい位置へ戻る）。
        /// </summary>
        /// <param name="width">盤面の横マス数</param>
        public void ApplyStageWidth(int width)
        {
            _stageWidth = width;
            RefreshStageFraming();
        }

        /// <summary>
        /// 今の横マス数とアスペクト比から、ステージ全体を映すときの位置・距離・OrthographicSize を計算し直す。
        /// </summary>
        private void RefreshStageFraming()
        {
            var isAtBase = !_cameraMoving && !_isTracking && !_isGroupFraming && _defaultCameraPos.position == _baseCameraPos;
            var isAtBaseDistance = isAtBase && Mathf.Approximately(_cinemachineThirdPersonFollow.CameraDistance, _baseCameraDistance);

            _appliedAspect = GetAspect();
            var extraWidth = _stageWidth - MapManager.DefaultMapWidth;

            // 盤面は左端固定で右に伸びるので、中心は増えた分の半分だけ右へ動く
            _baseCameraPos = _defaultCameraBasePos + Vector3.right * (extraWidth * 0.5f);

            // 横に映る範囲を増えたマスの分だけ広げ、左右の余白を16マスのときと同じにする。
            // 縦の9マスは変わらないので、16マスより狭いときは縮めない（上下が切れるため）
            var extraVisibleWidth = Mathf.Max(0, extraWidth);
            var halfFov = _cinemachineCamera.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad;
            _baseCameraDistance = DefaultCameraDistance + extraVisibleWidth / (2f * Mathf.Tan(halfFov) * _appliedAspect);
            _cinemachineCamera.Lens.OrthographicSize = _defaultOrthographicSize + extraVisibleWidth / (2f * _appliedAspect);

            if (isAtBase) _defaultCameraPos.position = _baseCameraPos;
            if (isAtBaseDistance) _cinemachineThirdPersonFollow.CameraDistance = _baseCameraDistance;
        }

        private float GetAspect()
        {
            if (_mainCamera == null) _mainCamera = UnityEngine.Camera.main;
            return _mainCamera != null ? _mainCamera.aspect : _cinemachineCamera.Lens.Aspect;
        }

        /// <summary>
        /// 指定したオブジェクトへの追尾を開始する。
        /// </summary>
        /// <param name="target">追尾する対象のTransform</param>
        public void StartTracking(Transform target)
        {
            _trackingTarget = target;
            _isTracking = true;
        }

        /// <summary>
        /// 追尾を終了し、カメラを初期位置に戻す。
        /// </summary>
        public void StopTracking()
        {
            _trackingTarget = null;
            _isTracking = false;
            ActResetCameraTarget().Forget();
        }

        /// <summary>
        /// カメラを対象のゲームオブジェクトにズームさせ始める。
        /// </summary>
        public async UniTask ActSetCameraTarget(Vector3 target)
        {
            StopGroupFraming();

            // カメラが動いている最中ならばキャンセル
            if (_cameraMoving)
            {
                Debug.Log("キャンセルだ");
                _cts.Cancel();
            }

            // CancekkationTokenSourceを初期化
            _cts = new CancellationTokenSource();
            _target = target;

            try
            {
                await SetCameraTarget(_cts.Token);
            }
            catch(OperationCanceledException)
            {
                Debug.Log("キャンセル");
            }
        }

        /// <summary>
        /// カメラを対象のゲームオブジェクトにズームする。
        /// </summary>
        /// <param name="ct"></param>
        /// <returns></returns>
        private async UniTask SetCameraTarget(CancellationToken ct)
        {
            _cameraMoving = true;

            var cameraTween = DOTween.To(()=>_cinemachineThirdPersonFollow.CameraDistance,
                d => _cinemachineThirdPersonFollow.CameraDistance = d, 
                ZoomCameraDistance, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            var positionTween = DOTween.To(()=>_defaultCameraPos.position,
                pos => _defaultCameraPos.position = pos, 
                _target, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            var offsetTween = DOTween.To(()=>_cinemachineThirdPersonFollow.ShoulderOffset,
                pos => _cinemachineThirdPersonFollow.ShoulderOffset = pos, 
                ZoomCameraOffset, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            try
            {
                await UniTask.WhenAll(
                    cameraTween.ToUniTask(cancellationToken: ct),
                    offsetTween.ToUniTask(cancellationToken: ct),
                    positionTween.ToUniTask(cancellationToken: ct)
                );
                _cameraMoving = false;
            }
            catch(Exception)
            {
                cameraTween.Complete();
                positionTween.Complete();
                offsetTween.Complete();
                _cameraMoving = false;
            }
        }

        /// <summary>
        /// 渡した対象をターゲットグループに追加し、全員が同時に映るようにカメラを動かし始める。
        /// 以降はグループの中心を追尾し続け、<see cref="StopGroupFraming"/> か他のカメラ操作で解除される。
        /// </summary>
        /// <param name="targets">同時に映したい対象（例: 攻撃する敵とプレイヤー）</param>
        public UniTask ActSetCameraTargets(ReadOnlySpan<Transform> targets)
        {
            if (_targetGroup == null)
            {
                // 未割り当てでも、寄せる位置と距離は計算できるので一度だけ寄せる（追尾はしない）
                Debug.LogWarning("CameraManager に CinemachineTargetGroup が割り当てられていません。");
            }

            StopGroupFraming();

            var hasTarget = false;
            var bounds = new Bounds();
            foreach (var target in targets)
            {
                if (target == null) continue;

                if (_targetGroup != null)
                {
                    _targetGroup.AddMember(target, 1f, GroupMemberRadius);
                }

                var memberBounds = new Bounds(target.position, Vector3.one * (GroupMemberRadius * 2f));
                if (hasTarget)
                {
                    bounds.Encapsulate(memberBounds);
                }
                else
                {
                    bounds = memberBounds;
                    hasTarget = true;
                }
            }

            if (!hasTarget) return UniTask.CompletedTask;

            // Span は async メソッドへ持ち込めないので、必要な値だけ計算してから渡す
            return ActSetCameraTargetsInternal(bounds.center, CalculateFramingDistance(bounds.extents.magnitude));
        }

        /// <summary>
        /// ターゲットグループの追尾を止め、グループを空に戻す。
        /// カメラの位置は動かさないので、元に戻すときは <see cref="ActResetCameraTarget"/> などを使う。
        /// </summary>
        public void StopGroupFraming()
        {
            _isGroupFraming = false;

            if (_targetGroup == null) return;
            _targetGroup.Targets.Clear();
        }

        /// <summary>
        /// 半径 <paramref name="radius"/> の球が画面に収まるカメラの距離を求める。
        /// </summary>
        private float CalculateFramingDistance(float radius)
        {
            var lens = _cinemachineCamera.Lens;
            var halfVertical = lens.FieldOfView * 0.5f * Mathf.Deg2Rad;
            var halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * lens.Aspect);
            var halfFov = Mathf.Min(halfVertical, halfHorizontal);

            var distance = radius * GroupFramingPadding / Mathf.Sin(halfFov);
            return Mathf.Clamp(distance, ZoomCameraDistance, _baseCameraDistance);
        }

        private async UniTask ActSetCameraTargetsInternal(Vector3 center, float distance)
        {
            // カメラが動いている最中ならばキャンセル
            if (_cameraMoving)
            {
                Debug.Log("キャンセルだ");
                _cts.Cancel();
            }

            // CancekkationTokenSourceを初期化
            _cts = new CancellationTokenSource();
            _target = center;

            try
            {
                await SetCameraTargets(distance, _cts.Token);
            }
            catch(OperationCanceledException)
            {
                Debug.Log("キャンセル");
            }
        }

        /// <summary>
        /// カメラをターゲットグループ全体が映る位置へ動かす。
        /// </summary>
        private async UniTask SetCameraTargets(float distance, CancellationToken ct)
        {
            _cameraMoving = true;

            var cameraTween = DOTween.To(()=>_cinemachineThirdPersonFollow.CameraDistance,
                d => _cinemachineThirdPersonFollow.CameraDistance = d, 
                distance, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            var positionTween = DOTween.To(()=>_defaultCameraPos.position,
                pos => _defaultCameraPos.position = pos, 
                _target, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            var offsetTween = DOTween.To(()=>_cinemachineThirdPersonFollow.ShoulderOffset,
                pos => _cinemachineThirdPersonFollow.ShoulderOffset = pos, 
                ZoomCameraOffset, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            try
            {
                await UniTask.WhenAll(
                    cameraTween.ToUniTask(cancellationToken: ct),
                    offsetTween.ToUniTask(cancellationToken: ct),
                    positionTween.ToUniTask(cancellationToken: ct)
                );
                _cameraMoving = false;

                // 寄り終わったら、以降はグループの中心を追尾する
                _isGroupFraming = true;
            }
            catch(Exception)
            {
                cameraTween.Complete();
                positionTween.Complete();
                offsetTween.Complete();
                _cameraMoving = false;
            }
        }

        /// <summary>
        /// カメラをもとの位置に戻し始める。
        /// </summary>
        [Button("リセット")]
        public async UniTask ActResetCameraTarget()
        {
            await ActResetCameraTargetInternal(false);
        }

        /// <summary>
        /// カメラを1回転しながらもとの位置に戻し始める。
        /// </summary>
        public async UniTask ActResetCameraTargetWithRotate()
        {
            await ActResetCameraTargetInternal(true);
        }

        private async UniTask ActResetCameraTargetInternal(bool withRotate)
        {
            StopGroupFraming();

            // カメラが動いている最中ならばキャンセル
            if (_cameraMoving)
            {
                Debug.Log("キャンセルだ");
                _cts.Cancel();
            }

            // CancekkationTokenSourceを初期化
            _cts = new CancellationTokenSource();

            try
            {
                await ResetCameraTarget(_cts.Token, withRotate);
            }
            catch(OperationCanceledException)
            {
                Debug.Log("キャンセル");
            }
        }

        /// <summary>
        /// カメラをもとの位置に戻す。
        /// </summary>
        /// <param name="ct"></param>
        /// <returns></returns>
        private async UniTask ResetCameraTarget(CancellationToken ct, bool withRotate)
        {
            _cameraMoving = true;

            var cameraTween = DOTween.To(()=>_cinemachineThirdPersonFollow.CameraDistance,
                d => _cinemachineThirdPersonFollow.CameraDistance = d, 
                _baseCameraDistance, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            var positionTween = DOTween.To(()=>_defaultCameraPos.position,
                pos => _defaultCameraPos.position = pos, 
                _baseCameraPos, 
                TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            var offsetTween = DOTween.To(()=>_cinemachineThirdPersonFollow.ShoulderOffset,
                    pos => _cinemachineThirdPersonFollow.ShoulderOffset = pos, 
                    DefaultCameraOffset, 
                    TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            Tween rotationTween = null;
            if (withRotate)
            {
                rotationTween = DOTween.To(()=>_defaultCameraPos.rotation.eulerAngles,
                    pos => _defaultCameraPos.rotation = Quaternion.Euler(pos), 
                    new Vector3(DefaultCameraAngle,360,0), 
                    TokenTime)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true);
            }

            try
            {
                if (rotationTween != null)
                {
                    await UniTask.WhenAll(
                        cameraTween.ToUniTask(cancellationToken: ct),
                        positionTween.ToUniTask(cancellationToken: ct),
                        offsetTween.ToUniTask(cancellationToken: ct),
                        rotationTween.ToUniTask(cancellationToken: ct)
                    );
                }
                else
                {
                    await UniTask.WhenAll(
                        cameraTween.ToUniTask(cancellationToken: ct),
                        positionTween.ToUniTask(cancellationToken: ct),
                        offsetTween.ToUniTask(cancellationToken: ct)
                    );
                }
                _cameraMoving = false;
            }
            catch(Exception)
            {
                cameraTween.Complete();
                positionTween.Complete();
                offsetTween.Complete();
                rotationTween?.Complete();
                _cameraMoving = false;
            }
        }

        /// <summary>
        ///  カメラを上に移動させ始める。
        /// </summary>
        public async void ActMoveCameraToTopAngle()
        {
            StopGroupFraming();

            // カメラが動いている最中ならばキャンセル
            if (_cameraMoving)
            {
                Debug.Log("キャンセルだ");
                _cts.Cancel();
            }

            // CancekkationTokenSourceを初期化
            _cts = new CancellationTokenSource();

            try
            {
                await MoveCameraToTopAngle(_cts.Token);
            }
            catch(OperationCanceledException)
            {
                Debug.Log("キャンセル");
            }
        }

        /// <summary>
        /// カメラを上に移動させる。
        /// </summary>
        /// <param name="ct"></param>
        /// <returns></returns>
        private async UniTask MoveCameraToTopAngle(CancellationToken ct)
        {
            _cameraMoving = true;

            var cameraTween = DOTween.To(()=>_cinemachineThirdPersonFollow.CameraDistance,
                d => _cinemachineThirdPersonFollow.CameraDistance = d, 
                TopCameraDistance, 
                TokenTime)
                .SetEase(Ease.OutQuad);

            var positionTween = DOTween.To(()=>_defaultCameraPos.rotation.eulerAngles.x,
                pos => _defaultCameraPos.rotation = Quaternion.Euler(pos,0,0), 
                TopCameraAngle, 
                TokenTime)
                .SetEase(Ease.OutQuad);

            var offsetTween = DOTween.To(()=>_cinemachineThirdPersonFollow.ShoulderOffset.z,
                pos =>_cinemachineThirdPersonFollow.ShoulderOffset = new Vector3(0,0,pos), 
                TopCameraOffset, 
                TokenTime)
                .SetEase(Ease.OutQuad);

            // トゥイーンが半分経過したところで、真上視点の照準ビュー（直交投影＋敵スプライトの寝かせ）へ入る
            EnterTopDownAimViewAtMidpoint(ct).Forget();

            try
            {
                await UniTask.WhenAll(
                    cameraTween.ToUniTask(cancellationToken: ct),
                    positionTween.ToUniTask(cancellationToken: ct),
                    offsetTween.ToUniTask(cancellationToken: ct)
                );
                _cameraMoving = false;
            }
            catch(Exception)
            {
                cameraTween.Complete();
                positionTween.Complete();
                offsetTween.Complete();
                _cameraMoving = false;
            }
        }

        /// <summary>
        /// カメラを上から元の位置に戻し始める
        /// </summary>
        public UniTask ActMoveCameraToDefault()
        {
            return ActMoveCameraToDefaultInternal(_baseCameraDistance, DefaultCameraOffset);
        }

        /// <summary>
        /// プレイヤー攻撃（追尾）用に、カメラを上から元の角度へ戻しつつ
        /// 通常より近い距離（<see cref="AttackTrackingCameraDistance"/>）・低いオフセット（<see cref="AttackTrackingCameraOffset"/>）へ寄せ始める。
        /// </summary>
        public UniTask ActMoveCameraToAttackTracking()
        {
            return ActMoveCameraToDefaultInternal(AttackTrackingCameraDistance, AttackTrackingCameraOffset);
        }

        private async UniTask ActMoveCameraToDefaultInternal(float distance, Vector3 offset)
        {
            StopGroupFraming();

            // カメラが動いている最中ならばキャンセル
            if (_cameraMoving)
            {
                Debug.Log("キャンセルだ");
                _cts.Cancel();
            }

            // CancekkationTokenSourceを初期化
            _cts = new CancellationTokenSource();

            try
            {
                await MoveCameraToDefault(_cts.Token, distance, offset);
            }
            catch(OperationCanceledException)
            {
                Debug.Log("キャンセル");
            }
        }

        /// <summary>
        /// 真上視点への遷移トゥイーンが半分経過したところで <see cref="EnterTopDownAimView"/> を呼ぶ。
        /// 遷移が別のカメラ操作で中断された場合（ct キャンセル）は何もしない。
        /// </summary>
        private async UniTask EnterTopDownAimViewAtMidpoint(CancellationToken ct)
        {
            if (await DelayTweenMidpoint(ct))
            {
                EnterTopDownAimView();
            }
        }

        /// <summary>
        /// カメラ遷移トゥイーンの半分の時間だけ待つ。キャンセルされたら false を返す。
        /// </summary>
        private static async UniTask<bool> DelayTweenMidpoint(CancellationToken ct)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(TokenTime * 0.5f), cancellationToken: ct);
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        /// <summary>
        /// 真上視点の照準ビュー（カメラを直交投影にし、敵スプライトを寝かせて見やすくする）へ入る。
        /// 適用済みなら何もしない。
        /// </summary>
        private void EnterTopDownAimView()
        {
            if (_topDownAimViewActive) return;
            _topDownAimViewActive = true;

            var brain = ResolveBrain();
            if (brain != null)
            {
                // これを有効にしないと vcam 側の Lens.ModeOverride が実カメラへ反映されない
                brain.LensModeOverride.Enabled = true;
            }
            _cinemachineCamera.Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;

            if (UnitSpawner.Instance != null)
            {
                UnitSpawner.Instance.SetUnitsTopDownSpritePose(true);
            }
        }

        /// <summary>
        /// 真上視点の照準ビューから抜け、透視投影・敵スプライトの向きを元へ戻す。
        /// 適用されていなければ何もしない。ActMoveCameraToDefault 以外の経路で
        /// 真上視点フェーズを抜けたときの後始末にも使う。
        /// </summary>
        private void ExitTopDownAimView()
        {
            if (!_topDownAimViewActive) return;
            _topDownAimViewActive = false;

            _cinemachineCamera.Lens.ModeOverride = LensSettings.OverrideModes.Perspective;

            if (UnitSpawner.Instance != null)
            {
                UnitSpawner.Instance.SetUnitsTopDownSpritePose(false);
            }
        }

        /// <summary>
        /// 現在アクティブな CinemachineBrain を取得する（取得できるまで遅延解決する）。
        /// </summary>
        private CinemachineBrain ResolveBrain()
        {
            if (_cinemachineBrain == null && CinemachineBrain.ActiveBrainCount > 0)
            {
                _cinemachineBrain = CinemachineBrain.GetActiveBrain(0);
            }

            return _cinemachineBrain;
        }

        private async UniTask MoveCameraToDefault(CancellationToken ct, float distance, Vector3 offset)
        {
            _cameraMoving = true;
            
            // トゥイーンが半分経過したところで、真上視点の照準ビューから抜ける（透視投影＋敵スプライトの復帰）
            ExitTopDownAimView();

            var cameraTween = DOTween.To(()=>_cinemachineThirdPersonFollow.CameraDistance,
                d => _cinemachineThirdPersonFollow.CameraDistance = d, 
                distance, 
                TokenTime)
                .SetEase(Ease.OutQuad);

            var positionTween = DOTween.To(()=>_defaultCameraPos.position,
                    pos => _defaultCameraPos.position = pos, 
                    _baseCameraPos, 
                    TokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            var offsetTween = DOTween.To(()=>_cinemachineThirdPersonFollow.ShoulderOffset,
                pos => _cinemachineThirdPersonFollow.ShoulderOffset = pos,
                offset,
                TokenTime)
                .SetEase(Ease.OutQuad);

            var rotationTween = DOTween.To(()=>_defaultCameraPos.rotation.eulerAngles,
                pos => _defaultCameraPos.rotation = Quaternion.Euler(pos),
                new Vector3(DefaultCameraAngle,0,0),
                TokenTime)
                .SetEase(Ease.OutQuad);

            try
            {
                await UniTask.WhenAll(
                    cameraTween.ToUniTask(cancellationToken: ct),
                    positionTween.ToUniTask(cancellationToken: ct),
                    offsetTween.ToUniTask(cancellationToken: ct),
                    rotationTween.ToUniTask(cancellationToken: ct)
                );
                _cameraMoving = false;
            }
            catch(Exception)
            {
                cameraTween.Complete();
                positionTween.Complete();
                offsetTween.Complete();
                _cameraMoving = false;
            }
        }

        /// <summary>
        /// カメラを対象のゲームオブジェクトにズームさせ始める。
        /// </summary>
        public async UniTask ActPlayerWeaponZoom(Vector3 target)
        {
            // このズームは真上視点フェーズ（装備品フェーズ右クリック）から直接遷移してくるため、
            // ActMoveCameraToDefault を経由しない。ここで照準ビューを畳んでおく。
            ExitTopDownAimView();
            StopGroupFraming();

            // カメラが動いている最中ならばキャンセル
            if (_cameraMoving)
            {
                Debug.Log("キャンセルだ");
                _cts.Cancel();
            }

            // CancekkationTokenSourceを初期化
            _cts = new CancellationTokenSource();
            _target = target;

            try
            {
                await PlayerWeaponZoom(_cts.Token);
            }
            catch(OperationCanceledException)
            {
                Debug.Log("キャンセル");
            }
        }

        /// <summary>
        /// カメラを対象のゲームオブジェクトにズームする。
        /// </summary>
        /// <param name="ct"></param>
        /// <returns></returns>
        private async UniTask PlayerWeaponZoom(CancellationToken ct)
        {
            _cameraMoving = true;

            var cameraTween = DOTween.To(()=>_cinemachineThirdPersonFollow.CameraDistance,
                d => _cinemachineThirdPersonFollow.CameraDistance = d, 
                PlayerWeaponCameraDistance, 
                PlayerWeaponTokenTime)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);

            var positionTween = DOTween.To(()=>_defaultCameraPos.position,
                pos => _defaultCameraPos.position = pos, 
                _target + new Vector3(0.5f,0,0), 
                PlayerWeaponTokenTime)
                .SetEase(Ease.OutQuint)
                .SetUpdate(true);

            var offsetTween = DOTween.To(()=>_cinemachineThirdPersonFollow.ShoulderOffset,
                pos => _cinemachineThirdPersonFollow.ShoulderOffset = pos, 
                PlayerZoomOffset, 
                PlayerWeaponTokenTime)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);

            var rotationTween = DOTween.To(()=>_defaultCameraPos.rotation.eulerAngles,
                pos => _defaultCameraPos.rotation = Quaternion.Euler(pos), 
                new Vector3(DefaultCameraAngle,-40,0), 
                PlayerWeaponTokenTime)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true);

            try
            {
                await UniTask.WhenAll(
                    cameraTween
                        .SetEase(Ease.OutCubic)
                        .ToUniTask(cancellationToken: ct),
                    offsetTween
                        .SetEase(Ease.OutQuint)
                        .ToUniTask(cancellationToken: ct),
                    positionTween
                        .SetEase(Ease.OutQuad)
                        .ToUniTask(cancellationToken: ct),
                    rotationTween
                        .SetEase(Ease.OutQuad)
                        .ToUniTask(cancellationToken: ct)
                );
                _cameraMoving = false;
            }
            catch(Exception)
            {
                cameraTween.Complete();
                positionTween.Complete();
                offsetTween.Complete();
                rotationTween.Complete();
                _cameraMoving = false;
            }
        }

        /// <summary>
        /// ゲームクリア時にカメラをプレイヤーへ瞬時に大きくズームし、y軸を傾ける。
        /// </summary>
        /// <param name="playerPos">プレイヤーのワールド座標</param>
        public void SetGameClearCamera(Vector3 playerPos)
        {
            // クリアになった攻撃のズームを戻す途中の Tween が、クリア用のズームを上書きしないよう止める。
            // 以降の一時ズームの解除（同時に当たった他の敵の攻撃終了など）も無視し、クリア演出中はズームを維持する。
            _isGameClearCamera = true;
            _temporaryZoomSequence?.Kill();
            _temporaryZoomSequence = null;
            _temporaryZoomCount = 0;

            StopGroupFraming();
            _defaultCameraPos.position = playerPos;
            _cinemachineThirdPersonFollow.CameraDistance = GameClearCameraDistance;
            _cinemachineThirdPersonFollow.ShoulderOffset = GameClearCameraOffset;
            var angles = _defaultCameraPos.rotation.eulerAngles;
            _defaultCameraPos.rotation = Quaternion.Euler(angles.x, GameClearCameraYAngle, angles.z);
        }

        /// <summary>
        /// 追加反射の分度器QTE中のカメラの距離
        /// </summary>
        private const float ReflectGaugeCameraDistance = 5f;

        /// <summary>
        /// 一時ズーム (敵への攻撃・分度器QTE) にかける時間
        /// </summary>
        private const float TemporaryZoomTime = 0.2f;

        private Sequence _temporaryZoomSequence;
        private float _temporaryZoomDistanceBefore;
        private Vector3 _temporaryZoomOffsetBefore;
        private Vector3 _temporaryZoomPositionBefore;

        /// <summary>
        /// 一時ズーム中の数。複数の敵に同時に当たったときに、最後の1つが終わってから戻すために数える
        /// </summary>
        private int _temporaryZoomCount;

        /// <summary>
        /// ゲームクリアのカメラにした後か。true の間は一時ズーム（敵への攻撃・分度器QTE）で
        /// カメラを動かさない。MainGame シーンを読み込み直すと CameraManager ごと作り直されて false に戻る。
        /// </summary>
        private bool _isGameClearCamera;

        /// <summary>
        /// 追加反射の分度器QTE開始時に、カメラをプレイヤーへ近づける。
        /// 終わったら <see cref="ActReflectGaugeZoomOut"/> で戻す。
        /// </summary>
        /// <param name="playerPos">プレイヤーのワールド座標</param>
        public UniTask ActReflectGaugeZoomIn(Vector3 playerPos)
        {
            return ActTemporaryZoomIn(playerPos, ReflectGaugeCameraDistance);
        }

        /// <summary>
        /// 分度器QTEのズームを、ズーム前の状態へ戻す。
        /// </summary>
        public UniTask ActReflectGaugeZoomOut()
        {
            return ActTemporaryZoomOut();
        }

        /// <summary>
        /// プレイヤーの攻撃が敵に当たったときに、カメラを敵へ近づける。
        /// 攻撃が終わったら <see cref="ActAttackHitZoomOut"/> で戻す。
        /// </summary>
        /// <param name="targetPos">敵のワールド座標</param>
        public UniTask ActAttackHitZoomIn(Vector3 targetPos)
        {
            return ActTemporaryZoomIn(targetPos, ZoomCameraDistance);
        }

        /// <summary>
        /// 敵への攻撃のズームを、ズーム前の状態へ戻す。
        /// </summary>
        public UniTask ActAttackHitZoomOut()
        {
            return ActTemporaryZoomOut();
        }

        /// <summary>
        /// ズーム前の距離・オフセット・位置を覚えてから、対象へ近づける。
        /// 追尾中は位置は追尾に任せ、距離とオフセットだけを変える。
        /// </summary>
        private UniTask ActTemporaryZoomIn(Vector3 target, float distance)
        {
            if (_isGameClearCamera) return UniTask.CompletedTask;

            // 他のカメラ移動 (攻撃開始時に通常視点へ戻すなど) の途中なら、完了させてから覚える
            if (_cameraMoving)
            {
                _cts?.Cancel();
            }
            StopGroupFraming();

            // 戻している途中で次のズームが始まった場合は、最初に覚えた値を使い続ける
            var restoring = _temporaryZoomSequence != null && _temporaryZoomSequence.IsActive();
            if (_temporaryZoomCount == 0 && !restoring)
            {
                _temporaryZoomDistanceBefore = _cinemachineThirdPersonFollow.CameraDistance;
                _temporaryZoomOffsetBefore = _cinemachineThirdPersonFollow.ShoulderOffset;
                _temporaryZoomPositionBefore = _defaultCameraPos.position;
            }
            _temporaryZoomCount++;

            _temporaryZoomSequence?.Kill();
            _temporaryZoomSequence = CreateTemporaryZoomSequence(distance, ZoomCameraOffset, target);
            return _temporaryZoomSequence.ToUniTask();
        }

        /// <summary>
        /// 一時ズームがすべて終わったら、ズーム前の距離・オフセット・位置へ戻す。
        /// </summary>
        private UniTask ActTemporaryZoomOut()
        {
            // ゲームクリア後はズームを解除しない
            if (_isGameClearCamera) return UniTask.CompletedTask;

            if (_temporaryZoomCount <= 0) return UniTask.CompletedTask;
            _temporaryZoomCount--;
            if (_temporaryZoomCount > 0) return UniTask.CompletedTask;

            _temporaryZoomSequence?.Kill();
            _temporaryZoomSequence = CreateTemporaryZoomSequence(
                _temporaryZoomDistanceBefore, _temporaryZoomOffsetBefore, _temporaryZoomPositionBefore);
            return _temporaryZoomSequence.ToUniTask();
        }

        private Sequence CreateTemporaryZoomSequence(float distance, Vector3 offset, Vector3 position)
        {
            var sequence = DOTween.Sequence()
                .Join(DOTween.To(() => _cinemachineThirdPersonFollow.CameraDistance,
                    d => _cinemachineThirdPersonFollow.CameraDistance = d,
                    distance, TemporaryZoomTime))
                .Join(DOTween.To(() => _cinemachineThirdPersonFollow.ShoulderOffset,
                    o => _cinemachineThirdPersonFollow.ShoulderOffset = o,
                    offset, TemporaryZoomTime));

            if (!_isTracking)
            {
                sequence.Join(DOTween.To(() => _defaultCameraPos.position,
                    pos => _defaultCameraPos.position = pos,
                    position, TemporaryZoomTime));
            }

            return sequence.SetEase(Ease.OutQuad).SetUpdate(true);
        }

        /// <summary>
        /// カメラの揺れを開始する。
        /// </summary>
        public void StartCameraShake()
        {
            if (_cameraMoving)
            {
                Debug.Log("キャンセルだ");
                _cts.Cancel();
            }
            _cts = new CancellationTokenSource();
            CameraShake(_cts.Token).Forget();
        }

        /// <summary>
        /// カメラの揺れを停止する。
        /// </summary>
        public void StopCameraShake()
        {
            _cts?.Cancel();
        }

        private async UniTask CameraShake(CancellationToken ct)
        {
            try
            {
                await _defaultCameraPos.DOShakePosition(0.5f, 1f, 10, 90f, false, true)
                    .SetUpdate(true)
                    .ToUniTask(cancellationToken: ct);
            }
            catch (OperationCanceledException)
            {
                Debug.Log("キャンセル");
            }
        }
    }
}

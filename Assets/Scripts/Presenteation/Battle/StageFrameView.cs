using UnityEngine;

using EchoEdge.App.Battle;
using EchoEdge.Infra.Camera;

namespace EchoEdge.Presenter.Battle
{
    /// <summary>
    /// 盤面の横マス数に合わせて、右端の壁とカメラを動かす。盤面は左端固定で右に伸びる。
    /// MainGame シーンに1つ置いて、右端の壁を割り当てる。
    /// </summary>
    public class StageFrameView : MonoBehaviour
    {
        public static StageFrameView Instance { get; private set; }

        [Tooltip("右端の壁。横16マスのときの位置に置いておく（そこからの差分だけ動かす）")]
        [SerializeField]
        private Transform _rightWall;

        /// <summary>
        /// 右端の壁の、横16マスのときの位置
        /// </summary>
        private Vector3 _rightWallBasePosition;

        private void Awake()
        {
            Instance = this;
            if (_rightWall != null) _rightWallBasePosition = _rightWall.position;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 右端の壁とカメラを横マス数に合わせる（ウェーブの読み込みごとに呼ぶ）
        /// </summary>
        /// <param name="width">盤面の横マス数</param>
        public void Apply(int width)
        {
            MoveRightWall(width);

            if (CameraManager.Instance != null) CameraManager.Instance.ApplyStageWidth(width);
        }

        private void MoveRightWall(int width)
        {
            if (_rightWall == null)
            {
                Debug.LogWarning("StageFrameView の Right Wall が未設定のため、右端の壁を動かせません");
                return;
            }

            // 毎回「基準＋差分」で置き、ウェーブごとに幅が変わってもずれが積み重ならないようにする（1マス = 1unit）
            var offset = width - MapManager.DefaultMapWidth;
            _rightWall.position = _rightWallBasePosition + Vector3.right * offset;

            // 同じフレームの予測線などのレイキャストにも、動かした壁を反映する
            Physics.SyncTransforms();
        }
    }
}

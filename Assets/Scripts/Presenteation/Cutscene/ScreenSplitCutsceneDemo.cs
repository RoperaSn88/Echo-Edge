using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace EchoEdge.Presenter.Cutscene
{
    /// <summary>
    /// camera シーンで <see cref="ScreenSplitCutscene"/> を確かめるための再生役。
    /// シーン開始から少し待って初めのカットを再生し、間を置いて外にいくカットを再生する。
    /// </summary>
    public class ScreenSplitCutsceneDemo : MonoBehaviour
    {
        /// <summary>
        /// シーン開始から再生までの待ち時間（秒）
        /// </summary>
        private const float StartDelay = 1f;

        /// <summary>
        /// 初めのカットから外にいくカットまでの間（秒）
        /// </summary>
        private const float PauseBeforeMoving = 0.35f;

        /// <summary>
        /// UI を追加する Overlay の Canvas があるシーン（camera シーン単体ではロードされていないので専用の Canvas になる）
        /// </summary>
        private const CutsceneCanvasScene CanvasScene = CutsceneCanvasScene.MainGame;

        private async UniTaskVoid Start()
        {
            var ct = destroyCancellationToken;

            await UniTask.Delay(TimeSpan.FromSeconds(StartDelay), cancellationToken: ct);

            var handle = await ScreenSplitCutscene.FirstCutAction(CanvasScene, ct);
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(PauseBeforeMoving), cancellationToken: ct);
            }
            catch
            {
                handle?.Dispose();
                throw;
            }

            await ScreenSplitCutscene.CutMovingAction(handle, ct);
        }
    }
}

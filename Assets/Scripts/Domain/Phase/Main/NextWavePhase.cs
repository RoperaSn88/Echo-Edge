using Cysharp.Threading.Tasks;
using UnityEngine;

using EchoEdge.App.Battle;
using EchoEdge.Domain.UI;
using EchoEdge.Infra.Camera;
using EchoEdge.Presenter.Battle;
using EchoEdge.Presenter.UI;

namespace EchoEdge.Domain.Phase
{
    public class NextWavePhase: IPhase
    {
        private static NextWavePhase _instance;
        public static NextWavePhase Instance => _instance ??= new NextWavePhase();

        public async UniTask<IPhase> WaitPhase()
        {
            // プレイヤーのターンが終わったので、防御による反射回数の増加を元に戻し、バフのターンを進める
            BattleManager.ClearReflectBonus();
            BattleManager.TickPlayerBuffs();
            
            // カメラの戻り先は次のウェーブの横マス数で変わるため、盤面の作り直しを始めてから戻す
            var buildStage = MapManager.Instance.BuildStageFromCsv();
            CameraManager.Instance.ActResetCameraTarget().Forget();
            
            // 前のウェーブのチップは持ち越さない
            ChipManager.ClearAllIfExists();

            await UniTask.WhenAll(
                NextWaveView.Instance.ShowNextWave(),
                buildStage
            );

            GameClearManager.SetStageClearCondition(false);

            // 通常ウェーブとボスウェーブが切り替わる場合はBGMを変える
            await BattleBgmController.ChangeWaveBgmAsync();

            await UniTask.Delay(1000);

            await NextWaveView.Instance.HideNextWave();
            
            await TurnChangeView.Instance.ShowTurnChange(TurnChangeKinds.PlayerTurn);

            return PlayerPhase.Instance;
        }
    }
}

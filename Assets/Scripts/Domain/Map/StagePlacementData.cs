using EchoEdge.Domain.Battle;

namespace EchoEdge.Domain.Map
{
    /// <summary>
    /// ステージ構築用 CSV の 1 行分データ
    /// </summary>
    [System.Serializable]
    public class StagePlacementData
    {
        /// <summary>
        /// 壁かユニットか
        /// </summary>
        public StageObjectKind objectKind;

        /// <summary>
        /// 配置箇所（縦）
        /// </summary>
        public int height;

        /// <summary>
        /// 配置箇所（横）
        /// </summary>
        public int width;

        /// <summary>
        /// ユニット種別（壁の場合は Invalid）
        /// </summary>
        public EnemyKinds enemyKind;

        /// <summary>
        /// レベル（ステージごとの難易度調整用。0 以下は等倍。壁の場合は未使用）
        /// </summary>
        public int level;

        /// <summary>
        /// 斜面の向き（<see cref="StageObjectKind.SlopeWall"/> のときだけ使う）
        /// </summary>
        public EnergyWallDirection slopeDirection;

        /// <summary>
        /// ワープホールのペア番号（<see cref="StageObjectKind.WarpHole"/> のときだけ使う）。同じ番号の2つが対になる
        /// </summary>
        public int pairId;

        /// <summary>
        /// トラップの種類（<see cref="StageObjectKind.Trap"/> のときだけ使う）
        /// </summary>
        public TrapKinds trapKind;

        /// <summary>
        /// エネミーフェーズに先頭から順に行う行動（ユニットのときだけ使う）。
        /// 空なら最初から、使い切った後は通常（ランダム）の行動をする。
        /// </summary>
        public System.Collections.Generic.List<EnemyActionKinds> actions = new();
    }
}

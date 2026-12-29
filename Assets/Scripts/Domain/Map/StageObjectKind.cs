namespace EchoEdge.Domain.Map
{
    public enum StageObjectKind : byte
    {
        Invalid,
        Wall,
        Unit,

        /// <summary>
        /// 斜面の壁（三角柱）。CSV では「SlopeWall, 縦, 横, 角度」で、角度は 45 / 135 / -135 / -45 のいずれか
        /// </summary>
        SlopeWall,

        /// <summary>
        /// 床ギミックのワープホール。CSV では「WarpHole, 縦, 横, ペア番号」で、同じペア番号の2つが対になる
        /// </summary>
        WarpHole,

        /// <summary>
        /// 床ギミックのリエイムパッド。CSV では「ReAimPad, 縦, 横」。一閃が触れると、そこから向きを選び直せる
        /// </summary>
        ReAimPad,

        /// <summary>
        /// トラップ。CSV では「Trap, 縦, 横, 種類」で、種類は <see cref="EchoEdge.Domain.Battle.TrapKinds"/> の名前（Laser など）。
        /// プレイヤーが一閃中に触れる・敵が移動でマスに入ると発動する
        /// </summary>
        Trap,
    }

    public static class StageObjectKindExtensions
    {
        /// <summary>
        /// 床ギミック（マスは占有せず、敵は通過できる）かどうか
        /// </summary>
        public static bool IsFloorGimmick(this StageObjectKind kind)
        {
            return kind is StageObjectKind.WarpHole or StageObjectKind.ReAimPad;
        }
    }
}

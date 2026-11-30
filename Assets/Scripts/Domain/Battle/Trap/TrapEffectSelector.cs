namespace EchoEdge.Domain.Battle
{
    /// <summary>
    /// トラップの種類から効果のクラスを選ぶ（<see cref="UnitActionSelector"/> のトラップ版）
    /// </summary>
    public static class TrapEffectSelector
    {
        /// <summary>
        /// 入力されたトラップの種類から効果を返す
        /// </summary>
        /// <exception cref="System.ArgumentException">未対応の種類</exception>
        public static ITrapEffect SelectEffect(TrapKinds kind)
        {
            switch (kind)
            {
                case TrapKinds.Laser:
                    return new LaserTrapEffect();

                default:
                    throw new System.ArgumentException($"Invalid TrapKind: {kind}");
            }
        }
    }
}

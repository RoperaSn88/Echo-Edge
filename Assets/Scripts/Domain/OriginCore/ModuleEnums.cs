namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// モジュールの大きさ。大きいほど効果が強力。
    /// 大きさごとのマス数はまだ決まっていない（Notion 2. モジュール）。
    /// </summary>
    public enum ModuleSize
    {
        Small = 0,
        Medium = 1,
        Large = 2,
    }

    /// <summary>
    /// モジュールの系統。表示する色を決める。
    /// 攻撃=赤、HP=緑、反射=明るいベースカラー、エナジー=ベースカラー、回復=白、防御=紫。
    /// </summary>
    public enum ModuleCategory
    {
        Attack = 0,
        HP = 1,
        Reflect = 2,
        Energy = 3,
        Heal = 4,
        Defend = 5,
    }

    /// <summary>
    /// モジュールの効果で上がるステータスの種類。
    /// モジュールの種類はまだ決まっていないため、仮の項目を含む。
    /// マスターデータに数値で保存されるので、新しい値は末尾に追加すること。
    /// </summary>
    public enum ModuleStatKind
    {
        /// <summary>最大HP（加算）</summary>
        MaxHP = 0,
        /// <summary>攻撃力（加算）</summary>
        Attack = 1,
        /// <summary>反射回数（加算）</summary>
        ReflectCount = 2,
        /// <summary>回復の使用回数（加算）</summary>
        HealCount = 3,
        /// <summary>エナジーゲージの獲得量（% 加算）</summary>
        EnergyGainPercent = 4,
        /// <summary>戦闘開始時のエナジー（加算）</summary>
        StartEnergy = 5,
        /// <summary>防御行動の被ダメージ軽減（% 加算）</summary>
        DefendReductionPercent = 6,
    }

    /// <summary>
    /// 源核にモジュールを置けるかどうかの判定結果
    /// </summary>
    public enum PlacementResult
    {
        /// <summary>置ける</summary>
        Ok = 0,
        /// <summary>源核からはみ出す</summary>
        OutOfBounds = 1,
        /// <summary>他のモジュールと重なる</summary>
        Overlap = 2,
        /// <summary>同じ種類の「1つまで」のモジュールが既に置かれている</summary>
        UniqueLimit = 3,
    }
}

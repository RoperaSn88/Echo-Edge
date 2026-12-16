namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// プレイヤーが所持しているモジュール1個。同じモジュールを複数持てるため個体IDで区別する。
    /// 一度入手したモジュールは無くならない。
    /// </summary>
    public sealed class OwnedModule
    {
        /// <summary>個体ID（所持モジュールの中で一意）</summary>
        public int InstanceId { get; }

        /// <summary>モジュールID（<see cref="ModuleDefinition.Id"/>）</summary>
        public string DefinitionId { get; }

        /// <summary>新しく入手して、まだ源核に置いていない・画面を閉じていない（「NEW」表示）</summary>
        public bool IsNew { get; private set; }

        public OwnedModule(int instanceId, string definitionId, bool isNew)
        {
            InstanceId = instanceId;
            DefinitionId = definitionId;
            IsNew = isNew;
        }

        public void ClearNew() => IsNew = false;
    }

    /// <summary>
    /// 源核に置いたモジュールの位置と向き
    /// </summary>
    public readonly struct ModulePlacement
    {
        /// <summary>置いたモジュールの個体ID</summary>
        public int InstanceId { get; }

        /// <summary>形の左上 (0, 0) を置いた源核のマス</summary>
        public CoreCell Origin { get; }

        public ModuleRotation Rotation { get; }

        public ModulePlacement(int instanceId, CoreCell origin, ModuleRotation rotation)
        {
            InstanceId = instanceId;
            Origin = origin;
            Rotation = rotation;
        }
    }
}

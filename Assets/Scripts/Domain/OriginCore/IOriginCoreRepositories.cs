using System.Collections.Generic;

namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// モジュールのマスターデータを取得する
    /// </summary>
    public interface IModuleMasterRepository
    {
        bool TryGet(string moduleId, out ModuleDefinition definition);
        IReadOnlyList<ModuleDefinition> All { get; }
    }

    /// <summary>
    /// 所持モジュールと源核の配置のセーブデータ
    /// </summary>
    public sealed class OriginCoreSnapshot
    {
        public List<OwnedModule> Modules { get; } = new List<OwnedModule>();
        public List<ModulePlacement> Placements { get; } = new List<ModulePlacement>();

        /// <summary>次に入手したモジュールに振る個体ID</summary>
        public int NextInstanceId { get; set; } = 1;
    }

    /// <summary>
    /// 所持モジュールと源核の配置を保存・読み込みする
    /// </summary>
    public interface IOriginCoreRepository
    {
        OriginCoreSnapshot Load();
        void Save(OriginCoreSnapshot snapshot);
    }
}

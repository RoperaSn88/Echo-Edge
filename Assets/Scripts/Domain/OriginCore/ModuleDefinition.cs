using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// モジュールの効果1つ分（どのステータスをどれだけ上げるか）
    /// </summary>
    public readonly struct ModuleEffect
    {
        public ModuleStatKind Kind { get; }
        public int Value { get; }

        public ModuleEffect(ModuleStatKind kind, int value)
        {
            Kind = kind;
            Value = value;
        }

        public override string ToString() => $"{Kind} {Value:+#;-#;0}";
    }

    /// <summary>
    /// モジュールのマスターデータ（種類ごとに1つ）。所持している個体は <see cref="OwnedModule"/>。
    /// </summary>
    public sealed class ModuleDefinition
    {
        /// <summary>モジュールID（マスターデータ・セーブデータで使う）</summary>
        public string Id { get; }

        /// <summary>表示名</summary>
        public string Name { get; }

        /// <summary>
        /// 種類。隣接による増幅と「1つまで」の判定に使う。
        /// 同じ種類の大・中・小は同じ値にする（例: 攻撃モジュールの小・中・大は "Attack"）。
        /// </summary>
        public string Kind { get; }

        public ModuleCategory Category { get; }
        public ModuleSize Size { get; }
        public ModuleShape Shape { get; }
        public IReadOnlyList<ModuleEffect> Effects { get; }

        /// <summary>
        /// 同じ種類を源核に1つまでしか置けないか（特殊系）。
        /// 特殊系は隣接による増幅の対象外。
        /// </summary>
        public bool IsUnique { get; }

        public ModuleDefinition(
            string id,
            string name,
            string kind,
            ModuleCategory category,
            ModuleSize size,
            ModuleShape shape,
            IEnumerable<ModuleEffect> effects,
            bool isUnique)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("モジュールIDが空です。", nameof(id));
            Id = id;
            Name = name ?? id;
            Kind = string.IsNullOrEmpty(kind) ? id : kind;
            Category = category;
            Size = size;
            Shape = shape ?? throw new ArgumentNullException(nameof(shape));
            Effects = (effects ?? Enumerable.Empty<ModuleEffect>()).ToArray();
            IsUnique = isUnique;
        }

        public override string ToString() => $"{Name}({Id}, {Size}, {Shape.CellCount}マス)";
    }
}

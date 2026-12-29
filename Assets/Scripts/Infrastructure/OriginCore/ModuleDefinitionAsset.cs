using System;
using System.Linq;
using UnityEngine;

using EchoEdge.Domain.OriginCore;

namespace EchoEdge.Infra.OriginCore
{
    /// <summary>
    /// モジュール1種類分のマスターデータ（ScriptableObject）。
    /// Create > EchoEdge > OriginCore > Module Definition で作る。
    /// </summary>
    [CreateAssetMenu(fileName = "ModuleDefinition", menuName = "EchoEdge/OriginCore/Module Definition")]
    public sealed class ModuleDefinitionAsset : ScriptableObject
    {
        [Serializable]
        public struct EffectEntry
        {
            public ModuleStatKind kind;
            public int value;
        }

        [SerializeField, Tooltip("モジュールID。セーブデータに保存されるので、一度決めたら変えないこと")]
        private string _id;

        [SerializeField] private string _displayName;

        [SerializeField, Tooltip("種類。隣接による増幅と「1つまで」の判定に使う。同じ種類の大・中・小は同じ値にする")]
        private string _kind;

        [SerializeField] private ModuleCategory _category;
        [SerializeField] private ModuleSize _size;

        [SerializeField, Tooltip("形のマス（X=右、Y=下）。1〜8マスで上下左右に連結していること")]
        private Vector2Int[] _cells = { Vector2Int.zero };

        [SerializeField] private EffectEntry[] _effects = Array.Empty<EffectEntry>();

        [SerializeField, Tooltip("同じ種類を源核に1つまでしか置けない（特殊系）。隣接による増幅の対象外")]
        private bool _isUnique;

        [SerializeField] private Sprite _icon;

        public string Id => _id;
        public Sprite Icon => _icon;

        /// <summary>ドメインのモジュール定義に変換する。形が不正なら例外。</summary>
        public ModuleDefinition ToDefinition()
        {
            var shape = new ModuleShape(_cells.Select(c => new CoreCell(c.x, c.y)));
            var effects = _effects.Select(e => new ModuleEffect(e.kind, e.value));
            return new ModuleDefinition(_id, _displayName, _kind, _category, _size, shape, effects, _isUnique);
        }
    }
}

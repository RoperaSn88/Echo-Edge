using System;
using System.Collections.Generic;
using UnityEngine;

using EchoEdge.Domain.Battle;
using EchoEdge.Domain.Map;

namespace EchoEdge.Presenter.Battle
{
    /// <summary>
    /// トラップをステージ CSV の配置どおりに置き、マスやコライダーからトラップを探す。
    /// MainGame シーンに1つ置いて、トラップの種類ごとのプレハブを割り当てる。
    /// </summary>
    public class TrapManager : MonoBehaviour
    {
        /// <summary>
        /// トラップの種類とプレハブの組
        /// </summary>
        [Serializable]
        private class TrapPrefabEntry
        {
            public TrapKinds kind;

            [Tooltip("ルートに TrapView を付けたプレハブ。ピボットをマスの中心・床の高さに合わせる")]
            public TrapView prefab;
        }

        public static TrapManager Instance { get; private set; }

        [Tooltip("トラップの種類ごとのプレハブ")]
        [SerializeField]
        private TrapPrefabEntry[] _prefabs = Array.Empty<TrapPrefabEntry>();

        [Tooltip("床からの高さ。床と重なってチラつく場合は少し上げる")]
        [SerializeField]
        private float _heightOffset = 0.01f;

        private readonly List<TrapView> _views = new();
        private readonly Dictionary<(int h, int w), Trap> _traps = new();

        /// <summary>
        /// 置いてあるトラップ
        /// </summary>
        public IReadOnlyCollection<Trap> Traps => _traps.Values;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 置いてあるトラップを片付けてから、配置データどおりに置き直す（ウェーブの読み込みごとに呼ぶ）
        /// </summary>
        /// <param name="placements">トラップの配置</param>
        /// <param name="basePos">盤面の基準位置（<c>MapManager.GetBasePos</c>）。マス (h, w) の中心は basePos + (w, 0, h)</param>
        public void Build(IEnumerable<StagePlacementData> placements, Vector3 basePos)
        {
            Clear();

            foreach (var placement in placements)
            {
                if (placement.objectKind != StageObjectKind.Trap) continue;

                var cell = (placement.height, placement.width);
                if (_traps.ContainsKey(cell)) continue;

                var trap = new Trap(placement.trapKind, placement.height, placement.width);
                _traps[cell] = trap;

                var prefab = FindPrefab(placement.trapKind);
                if (prefab == null)
                {
                    // 見た目が無くても敵の移動では発動する（プレイヤーはコライダーが無いので発動しない）
                    Debug.LogWarning($"TrapManager に {placement.trapKind} のプレハブが未設定のため、({placement.height},{placement.width}) のトラップの見た目と当たり判定を置けません");
                    continue;
                }

                var center = basePos + new Vector3(placement.width, _heightOffset, placement.height);
                var view = Instantiate(prefab, transform);
                view.name = $"Trap_{placement.trapKind}_({placement.height},{placement.width})";
                view.Setup(trap, center);
                _views.Add(view);
            }
        }

        /// <summary>
        /// 置いてあるトラップをすべて消す
        /// </summary>
        public void Clear()
        {
            foreach (var view in _views)
            {
                if (view != null) Destroy(view.gameObject);
            }
            _views.Clear();
            _traps.Clear();
        }

        private TrapView FindPrefab(TrapKinds kind)
        {
            foreach (var entry in _prefabs)
            {
                if (entry != null && entry.kind == kind && entry.prefab != null) return entry.prefab;
            }
            return null;
        }

        /// <summary>
        /// 指定マスにあるトラップを探す
        /// </summary>
        public static bool TryGetTrapAt(int h, int w, out Trap trap)
        {
            trap = null;
            return Instance != null && Instance._traps.TryGetValue((h, w), out trap);
        }

        /// <summary>
        /// コライダーがトラップの当たり判定なら、そのトラップを返す
        /// </summary>
        public static bool TryGetTrap(Collider other, out Trap trap)
        {
            trap = null;
            if (Instance == null || other == null) return false;

            var view = other.GetComponentInParent<TrapView>();
            if (view == null || view.Trap == null || !view.OwnsCollider(other)) return false;

            trap = view.Trap;
            return true;
        }
    }
}

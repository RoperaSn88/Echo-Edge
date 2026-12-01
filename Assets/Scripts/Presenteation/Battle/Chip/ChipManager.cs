using System;
using System.Collections.Generic;
using UnityEngine;

using EchoEdge.App.Battle;
using EchoEdge.Domain.Battle;

namespace EchoEdge.Presenter.Battle
{
    /// <summary>
    /// チップの設置・取得・片付けを管理する。MainGame シーンに1つ置いて、チップの種類ごとのプレハブを割り当てる。
    /// ・エネミーフェーズの終了時に <see cref="PlaceRandomIfExists"/> で 1〜3 個をランダムに置く。
    /// ・プレイヤーフェーズの終了時（エネミーフェーズ開始時）と、次のウェーブへ進むときに <see cref="ClearAllIfExists"/> で残りを消す。
    /// 仕様は Notion「1.3.4. チップ」。
    /// </summary>
    public class ChipManager : MonoBehaviour
    {
        /// <summary>
        /// チップの種類とプレハブの組
        /// </summary>
        [Serializable]
        private class ChipPrefabEntry
        {
            public ChipKinds kind;

            [Tooltip("ルートに ChipView を付けたプレハブ。ピボットをマスの中心・床の高さに合わせる")]
            public ChipView prefab;
        }

        public static ChipManager Instance { get; private set; }

        [Tooltip("チップの種類ごとのプレハブ。設置時はこの中からランダムに選ぶ")]
        [SerializeField]
        private ChipPrefabEntry[] _prefabs = Array.Empty<ChipPrefabEntry>();

        [Tooltip("床からの高さ。床と重なってチラつく場合や、プレイヤーの当たり判定の高さに合わせたい場合に調整する")]
        [SerializeField]
        private float _heightOffset = 0.01f;

        private readonly List<ChipView> _chips = new();

        /// <summary>
        /// 置いてあるチップ（取得演出中のものも含む）
        /// </summary>
        public IReadOnlyList<ChipView> Chips => _chips;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// シーンに ChipManager があれば、チップをランダムに置く
        /// </summary>
        public static void PlaceRandomIfExists()
        {
            if (Instance != null) Instance.PlaceRandom();
        }

        /// <summary>
        /// シーンに ChipManager があれば、置いてあるチップをすべて消す
        /// </summary>
        public static void ClearAllIfExists()
        {
            if (Instance != null) Instance.ClearAll();
        }

        /// <summary>
        /// 壁・敵のいないマス（横位置 0 の列を除く）から 1〜3 マスを選んでチップを置く。種類はランダム。
        /// 床ギミックやトラップのマスにも重ねて置ける。
        /// </summary>
        public void PlaceRandom()
        {
            var map = MapManager.Instance;
            if (map == null) return;

            var available = new List<ChipPrefabEntry>();
            foreach (var entry in _prefabs)
            {
                if (entry != null && entry.prefab != null) available.Add(entry);
            }
            if (available.Count == 0)
            {
                Debug.LogWarning("ChipManager にチップのプレハブが設定されていないため、チップを置けません");
                return;
            }

            var cells = ChipPlacementPlanner.Plan(
                map.Height,
                map.Width,
                (h, w) => map.GetUnitAt(h, w) != null || IsChipAt(h, w),
                max => UnityEngine.Random.Range(0, max));

            var basePos = map.GetBasePos();
            foreach (var (h, w) in cells)
            {
                var entry = available[UnityEngine.Random.Range(0, available.Count)];
                var center = basePos + new Vector3(w, _heightOffset, h);
                var view = Instantiate(entry.prefab, transform);
                view.name = $"Chip_{entry.kind}_({h},{w})";
                view.Setup(entry.kind, ChipEffectSelector.Create(entry.kind), h, w, center);
                _chips.Add(view);
            }
        }

        /// <summary>
        /// 置いてあるチップをすべて消す（取得演出中のものも消す）
        /// </summary>
        public void ClearAll()
        {
            foreach (var chip in _chips)
            {
                if (chip != null) Destroy(chip.gameObject);
            }
            _chips.Clear();
        }

        /// <summary>
        /// 取得演出が終わったチップを一覧から外す（ChipView から呼ぶ）
        /// </summary>
        internal void Remove(ChipView chip)
        {
            _chips.Remove(chip);
        }

        private bool IsChipAt(int h, int w)
        {
            foreach (var chip in _chips)
            {
                if (chip != null && !chip.IsAcquired && chip.Cell == (h, w)) return true;
            }
            return false;
        }

        /// <summary>
        /// コライダーがチップの当たり判定なら、そのチップを返す
        /// </summary>
        public static bool TryGetChip(Collider other, out ChipView chip)
        {
            chip = null;
            if (Instance == null || other == null) return false;

            var view = other.GetComponentInParent<ChipView>();
            if (view == null || !view.OwnsCollider(other)) return false;

            chip = view;
            return true;
        }
    }
}

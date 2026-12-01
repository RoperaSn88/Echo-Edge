using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EchoEdge.Presenter.UI
{
    /// <summary>
    /// チップを取ったときのトースト表示（画面左中央）。
    /// 新しいテキストを一番上に出し、それまでのテキストは1行ずつ下へずらす。
    /// 表示枠の高さは文字サイズの 2.5 倍で、3つ目のテキストは上半分だけ見える（それより下は消す）。
    /// 一閃が終わったら <see cref="Hide"/> でまとめて消す。
    /// </summary>
    public class ChipToastPresenter : MonoBehaviour
    {
        public static ChipToastPresenter Instance { get; private set; }

        [Tooltip("トーストを並べる枠。左中央に置く。実行時に高さを「文字サイズ × 表示枠の高さ倍率」にし、はみ出た部分を RectMask2D で隠す")]
        [SerializeField]
        private RectTransform _container;

        [Tooltip("1件分のテキストのプレハブ。フォント・文字サイズ・色はここで決める")]
        [SerializeField]
        private TextMeshProUGUI _textPrefab;

        [Tooltip("表示枠の高さ（文字サイズの何倍か）。2.5 なら3つ目のテキストが上半分だけ見える")]
        [SerializeField, Min(1f)]
        private float _visibleHeightRate = 2.5f;

        [Tooltip("1件あたりの行の高さ（文字サイズの何倍か）")]
        [SerializeField, Min(0.1f)]
        private float _lineHeightRate = 1f;

        [Tooltip("新しいテキストが出る・古いテキストが下がるアニメーションの長さ（秒）")]
        [SerializeField, Min(0f)]
        private float _slideDuration = 0.2f;

        [Tooltip("一閃の終了時に消えるまでのフェードの長さ（秒）")]
        [SerializeField, Min(0f)]
        private float _hideDuration = 0.3f;

        private readonly List<TextMeshProUGUI> _items = new();

        private float LineHeight => _textPrefab != null ? _textPrefab.fontSize * _lineHeightRate : 0f;

        private void Awake()
        {
            Instance = this;

            if (_container == null) _container = transform as RectTransform;
            if (_container != null && _textPrefab != null)
            {
                if (_container.GetComponent<RectMask2D>() == null) _container.gameObject.AddComponent<RectMask2D>();
                var size = _container.sizeDelta;
                size.y = _textPrefab.fontSize * _visibleHeightRate;
                _container.sizeDelta = size;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// トーストを1件出す
        /// </summary>
        public void Show(string text)
        {
            if (_container == null || _textPrefab == null) return;

            var lineHeight = LineHeight;
            // 下へずらしたあと完全に見えなくなるテキストは消す
            var maxVisibleItems = Mathf.CeilToInt(_visibleHeightRate * _textPrefab.fontSize / lineHeight);

            for (var i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                if (item == null)
                {
                    _items.RemoveAt(i);
                    continue;
                }

                var newIndex = i + 1;
                var rect = item.rectTransform;
                rect.DOKill();
                if (newIndex >= maxVisibleItems)
                {
                    _items.RemoveAt(i);
                    Destroy(item.gameObject);
                    continue;
                }
                rect.DOAnchorPosY(-lineHeight * newIndex, _slideDuration).SetEase(Ease.OutQuad).SetLink(item.gameObject);
            }

            var newItem = Instantiate(_textPrefab, _container);
            newItem.gameObject.SetActive(true);
            newItem.text = text;
            var newRect = newItem.rectTransform;
            // 枠の上端に合わせて左上基準で並べる
            newRect.anchorMin = new Vector2(0f, 1f);
            newRect.anchorMax = new Vector2(1f, 1f);
            newRect.pivot = new Vector2(0f, 1f);
            newRect.sizeDelta = new Vector2(0f, lineHeight);
            // 枠の上の外から降りてくる
            newRect.anchoredPosition = new Vector2(0f, lineHeight);
            newRect.DOAnchorPosY(0f, _slideDuration).SetEase(Ease.OutQuad).SetLink(newItem.gameObject);
            newItem.alpha = 0f;
            DOTween.To(() => newItem.alpha, a => newItem.alpha = a, 1f, _slideDuration).SetLink(newItem.gameObject);

            _items.Insert(0, newItem);
        }

        /// <summary>
        /// 出ているトーストをフェードして消す（一閃の終了時に呼ぶ）
        /// </summary>
        public void Hide()
        {
            foreach (var item in _items)
            {
                if (item == null) continue;
                var target = item;
                target.rectTransform.DOKill();
                DOTween.To(() => target.alpha, a => target.alpha = a, 0f, _hideDuration)
                    .SetLink(target.gameObject)
                    .OnComplete(() => { if (target != null) Destroy(target.gameObject); });
            }
            _items.Clear();
        }
    }
}

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using EchoEdge.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace EchoEdge.Presenter.Cutscene
{
    /// <summary>
    /// 画面が 1 本の線で切れて 2 つに分かれ、切れ目に沿って互いに逆方向へずれていくカットシーン。
    /// 2 段階に分けて呼ぶ。
    /// <list type="number">
    /// <item><see cref="FirstCutAction"/>：切れ目の線が走り、画面が切れて少し開く。戻り値の <see cref="SplitHandle"/> を受け取る</item>
    /// <item><see cref="CutMovingAction"/>：その <see cref="SplitHandle"/> を渡すと、2 つに分かれた画面が外へずれていき、終わったら元の画面に戻す</item>
    /// </list>
    /// 切れ始めた瞬間の画面をスクリーンショットとして撮り、切れ目の上側・下側それぞれを Mask で切り抜いて動かす。
    /// 分かれた画面は撮った瞬間のまま止まっていて、カメラはそのまま画面へ描き続ける。
    /// 表示用の UI は、<see cref="SceneCanvasRegistry"/> で指定シーンに紐づいた Overlay の Canvas の子に作る
    /// （そのシーンがロードされていない・Overlay の Canvas が無いときは専用の Canvas を作る）。
    /// </summary>
    public static class ScreenSplitCutscene
    {
        /// <summary>
        /// 切れ目の角度（度）。0 で水平、正で右上がり、負で右下がり
        /// </summary>
        private const float CutAngle = 0f;

        /// <summary>
        /// 切れ目の線の色。Color は const にできないので static readonly
        /// </summary>
        private static readonly Color CutLineColor = EchoEdgeConstants.BlueColor();

        /// <summary>
        /// 切れ目の線の太さ（Canvas の単位）
        /// </summary>
        private const float CutLineThickness = 6f;

        /// <summary>
        /// 切れ目の線が端から端まで走る時間（秒）
        /// </summary>
        private const float CutDuration = 0.5f;

        /// <summary>
        /// 切れたあと切れ目の線が消えるまでの時間（秒）
        /// </summary>
        private const float CutLineFadeDuration = 0.25f;

        /// <summary>
        /// 切れたあと切れ目と直角の向きに開く量（片側、Canvas の単位）
        /// </summary>
        private const float OpenGap = 2f;

        /// <summary>
        /// 開く時間（秒）
        /// </summary>
        private const float OpenDuration = 0.6f;
        
        private const float WaitDuration = 0.3f;
        
        private const float MoveDuration = 1.5f;

        /// <summary>
        /// 切れて開くときに、切れ目に沿ってずらしておく量（ずれる距離全体に対する割合）
        /// </summary>
        private const float CutFirstGapRate = 0.03f;

        /// <summary>
        /// ずれる距離（画面の対角線の長さに対する割合。1 で画面外まで抜ける）
        /// </summary>
        private const float SlideDistanceRate = 1f;

        /// <summary>
        /// ずれるときのイージング（じわっと動き出して加速する）
        /// </summary>
        private const Ease SlideEase = Ease.InQuad;

        /// <summary>
        /// 他の UI より手前に出すための並び順
        /// </summary>
        private const int CanvasSortingOrder = 1000;

        /// <summary>
        /// 初めのカット。切れ目の線が端から端へ走り、画面が切れて少し開く。
        /// 戻り値の <see cref="SplitHandle"/> を <see cref="CutMovingAction"/> に渡すと続きを再生する。
        /// <see cref="CutMovingAction"/> を呼ばずにやめるときは <see cref="SplitHandle.Dispose"/> で元の画面に戻す。
        /// 画面を撮るためにフレームの終わりまで待つので、呼んだ次の瞬間ではなく、そのフレームの描画が終わってから始まる。
        /// </summary>
        /// <param name="canvasScene">UI を追加する Overlay の Canvas があるシーン</param>
        /// <param name="onScreenshotShown">撮った画面を貼り付けた直後に呼ぶ処理（裏の画面を暗転させるなど）。null なら何もしない</param>
        public static async UniTask<SplitHandle> FirstCutAction(CutsceneCanvasScene canvasScene, CancellationToken ct,
            Action onScreenshotShown = null)
        {
            if (!SceneCanvasRegistry.TryGetCanvas(canvasScene, out var parentCanvas))
            {
                Debug.LogWarning($"[ScreenSplitCutscene] シーン {canvasScene} に Overlay の Canvas が無い（未ロードを含む）ので専用の Canvas に表示します");
            }

            // 画面の描画（UI を含む）が終わってから撮る。フレームの途中で撮ると黒や前のフレームになる
            await Awaitable.EndOfFrameAsync(ct);
            var screenshot = CaptureScreenAsSrgbTexture();

            var handle = Setup(screenshot, parentCanvas);

            try
            {
                // 撮った画面が手前を覆ったので、裏の画面を変えても見た目は変わらない
                onScreenshotShown?.Invoke();

                var link = handle.Root.gameObject;

                // 1. 切れ目の線が端から端へ走る
                await handle.CutLine.DOScaleX(1f, CutDuration)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(link)
                    .ToUniTask(cancellationToken: ct);
            }
            catch
            {
                // キャンセル・例外のときは元の画面に戻してから投げ直す
                handle.Dispose();
                throw;
            }

            return handle;
        }

        /// <summary>
        /// 外にいくカット。<see cref="FirstCutAction"/> で切れた画面の上側・下側が、切れ目に沿って互いに逆方向へずれていく。
        /// 終わったら（キャンセル時も）元の画面に戻す。handle が null のときは何もしない。
        /// </summary>
        /// <param name="splitHandle"><see cref="FirstCutAction"/> の戻り値</param>
        public static async UniTask CutMovingAction(SplitHandle splitHandle, CancellationToken ct)
        {
            if (splitHandle == null) return;

            try
            {
                var link = splitHandle.Root.gameObject;
                
                var OpenEase = Ease.OutCubic;
                
                // 2. 線が消えながら、切れ目から少し開く
                var firstGap = splitHandle.Slide * CutFirstGapRate;
                await UniTask.WhenAll(
                    splitHandle.Upper.DOAnchorPos(splitHandle.AcrossCut * OpenGap + firstGap, OpenDuration)
                        .SetEase(OpenEase).SetLink(link).SetUpdate(true)
                        .ToUniTask(cancellationToken: ct),
                    splitHandle.Lower.DOAnchorPos(-splitHandle.AcrossCut * OpenGap - firstGap, OpenDuration)
                        .SetEase(OpenEase).SetLink(link).SetUpdate(true)
                        .ToUniTask(cancellationToken: ct),
                    splitHandle.CutLineImage.DOFade(0f, CutLineFadeDuration).SetLink(link).SetUpdate(true)
                        .ToUniTask(cancellationToken: ct)
                );
                
                await UniTask.Delay(TimeSpan.FromSeconds(WaitDuration), ignoreTimeScale: true, cancellationToken: ct);

                // 3. 上側と下側が切れ目に沿って互いに逆方向へずれていく
                await UniTask.WhenAll(
                    splitHandle.Upper.DOAnchorPos(splitHandle.Upper.anchoredPosition + splitHandle.Slide, MoveDuration)
                        .SetEase(SlideEase).SetLink(link).SetUpdate(true)
                        .ToUniTask(cancellationToken: ct),
                    splitHandle.Lower.DOAnchorPos(splitHandle.Lower.anchoredPosition - splitHandle.Slide, MoveDuration)
                        .SetEase(SlideEase).SetLink(link).SetUpdate(true)
                        .ToUniTask(cancellationToken: ct),
                    splitHandle.RootImage.DOFade(0f, MoveDuration).SetEase(SlideEase).SetLink(link).SetUpdate(true)
                        .ToUniTask(cancellationToken: ct)
                );
                
                await UniTask.Delay(TimeSpan.FromSeconds(2.0f), ignoreTimeScale: true, cancellationToken: ct);
            }
            finally
            {
                splitHandle.Dispose();
            }
        }

        /// <summary>
        /// 撮った画面を切れ目の上側・下側に分けて表示する UI を作る。
        /// </summary>
        /// <param name="screenshot">切れ始めた瞬間の画面</param>
        /// <param name="parentCanvas">UI を追加する Overlay の Canvas。null なら専用の Canvas を作る</param>
        private static SplitHandle Setup(Texture2D screenshot, Canvas parentCanvas)
        {
            RectTransform root;
            if (parentCanvas != null)
            {
                // 既存の Canvas の子にする。入れ子の Canvas で並び順を上書きし、同じ Canvas の他の UI より手前に出す
                root = CreateChild<RectTransform>("ScreenSplit", parentCanvas.transform);
                Stretch(root);
                root.SetAsLastSibling();
                var nestedCanvas = root.gameObject.AddComponent<Canvas>();
                nestedCanvas.overrideSorting = true;
                nestedCanvas.sortingOrder = CanvasSortingOrder;
            }
            else
            {
                // CanvasScaler を付けないので Canvas の 1 単位 = 1 px
                var canvasObject = new GameObject("ScreenSplitCanvas", typeof(RectTransform));
                var canvas = canvasObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = CanvasSortingOrder;
                root = (RectTransform)canvasObject.transform;
            }

            // 画面サイズを Canvas の単位で求める（既存の Canvas は CanvasScaler で 1 単位 ≠ 1 px のことがある）
            float scaleFactor = parentCanvas != null ? parentCanvas.scaleFactor : 1f;
            float width = Screen.width / scaleFactor;
            float height = Screen.height / scaleFactor;
            // 切れ目がどの角度でも画面全体を覆える長さ
            float diagonal = Mathf.Sqrt(width * width + height * height);

            // 分かれた後ろに見える黒い背景。カメラは画面へ描き続けているので、これをフェードさせると後ろの今の画面が見えてくる
            var background = CreateChild<Image>("Background", root);
            Stretch(background.rectTransform);
            background.color = Color.black;

            var upper = CreatePiece("Upper", root, new Vector2(0.5f, 0f), diagonal, width, height, screenshot);
            var lower = CreatePiece("Lower", root, new Vector2(0.5f, 1f), diagonal, width, height, screenshot);

            float radian = CutAngle * Mathf.Deg2Rad;
            // 切れ目に沿う向き（右方向）と、切れ目と直角の向き（上側へ）
            var alongCut = new Vector2(0, 1);
            var acrossCut = new Vector2(-alongCut.y, alongCut.x);

            // 切れ目の線。左端を支点にして切れ目の向きへ伸ばす
            var cutLine = CreateChild<Image>("CutLine", root);
            var cutLineRect = cutLine.rectTransform;
            cutLineRect.anchorMin = cutLineRect.anchorMax = new Vector2(0.5f, 0.5f);
            cutLineRect.pivot = new Vector2(0f, 0.5f);
            cutLineRect.sizeDelta = new Vector2(diagonal, CutLineThickness);
            cutLineRect.localRotation = Quaternion.Euler(0f, 0f, CutAngle);
            cutLineRect.anchoredPosition = -alongCut * (diagonal * 0.5f);
            cutLineRect.localScale = new Vector3(0f, 1f, 1f);
            cutLine.color = CutLineColor;

            return new SplitHandle(screenshot, root, background, upper, lower,
                cutLineRect, cutLine, acrossCut, alongCut * (diagonal * SlideDistanceRate));
        }

        /// <summary>
        /// 切れ目の片側を作る。
        /// 切れ目の角度に傾けた大きな四角を Mask にし、その中に撮った画面を画面と同じ向き・位置で置く。
        /// Mask の辺が切れ目に一致するよう、pivot を切れ目側の辺の中央にして画面中央に置く。
        /// </summary>
        /// <param name="cutSidePivot">切れ目側の辺の中央（上側なら下辺 (0.5, 0)、下側なら上辺 (0.5, 1)）</param>
        private static RectTransform CreatePiece(string name, RectTransform parent, Vector2 cutSidePivot,
            float diagonal, float width, float height, Texture2D screenshot)
        {
            var maskImage = CreateChild<Image>(name, parent);
            var maskRect = maskImage.rectTransform;
            maskRect.anchorMin = maskRect.anchorMax = new Vector2(0.5f, 0.5f);
            maskRect.pivot = cutSidePivot;
            maskRect.sizeDelta = new Vector2(diagonal, diagonal);
            maskRect.anchoredPosition = Vector2.zero;
            maskRect.localRotation = Quaternion.Euler(0f, 0f, CutAngle);
            maskImage.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            // 傾きを打ち消して、画面と同じ向き・位置に映像を置く（Mask の pivot = 画面中央）
            var view = CreateChild<RawImage>("View", maskRect);
            var viewRect = view.rectTransform;
            viewRect.anchorMin = viewRect.anchorMax = cutSidePivot;
            viewRect.pivot = new Vector2(0.5f, 0.5f);
            viewRect.sizeDelta = new Vector2(width, height);
            viewRect.anchoredPosition = Vector2.zero;
            viewRect.localRotation = Quaternion.Euler(0f, 0f, -CutAngle);
            view.texture = screenshot;

            return maskRect;
        }

        /// <summary>
        /// 画面を撮り、sRGB のテクスチャとして返す。
        /// 撮った画素はポストプロセス・ガンマ補正まで済んだ「画面に出ている色」だが、
        /// ScreenCapture.CaptureScreenshotAsTexture のテクスチャは Linear 色空間のプロジェクトだと
        /// リニアとして扱われ、UI で表示するときにもう一度ガンマ補正がかかって白っぽく（白飛びして）見える。
        /// 同じ画素を sRGB のテクスチャへ写し、表示時に正しく戻るようにする。
        /// </summary>
        private static Texture2D CaptureScreenAsSrgbTexture()
        {
            var captured = ScreenCapture.CaptureScreenshotAsTexture();
            var screenshot = new Texture2D(captured.width, captured.height, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "ScreenSplitCutscene",
                wrapMode = TextureWrapMode.Clamp,
            };
            screenshot.SetPixels32(captured.GetPixels32());
            screenshot.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            UnityEngine.Object.Destroy(captured);
            return screenshot;
        }

        private static T CreateChild<T>(string name, Transform parent) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return typeof(T) == typeof(RectTransform) ? go.GetComponent<T>() : go.AddComponent<T>();
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// <see cref="FirstCutAction"/> から <see cref="CutMovingAction"/> へ、分割中の画面を受け渡すためのもの。
        /// <see cref="Dispose"/> で作った UI と撮った画面のテクスチャを捨てる（何度呼んでもよい）。
        /// </summary>
        public sealed class SplitHandle : IDisposable
        {
            /// <summary>
            /// 切れ始めた瞬間の画面
            /// </summary>
            internal readonly Texture2D Screenshot;
            /// <summary>
            /// 作った UI の親（拡大・回転させるもの）
            /// </summary>
            internal readonly RectTransform Root;
            internal readonly RectTransform Upper;
            internal readonly RectTransform Lower;
            internal readonly RectTransform CutLine;
            internal readonly Image CutLineImage;
            internal readonly Image RootImage;
            /// <summary>
            /// 切れ目と直角の向き（上側へ）
            /// </summary>
            internal readonly Vector2 AcrossCut;
            /// <summary>
            /// 切れ目に沿ってずれる量（Canvas の単位）。上側は +、下側は − へずれる
            /// </summary>
            internal readonly Vector2 Slide;

            internal SplitHandle(Texture2D screenshot, RectTransform root, Image rootImage, RectTransform upper, RectTransform lower,
                RectTransform cutLine, Image cutLineImage, Vector2 acrossCut, Vector2 slide)
            {
                Screenshot = screenshot;
                Root = root;
                RootImage = rootImage;
                Upper = upper;
                Lower = lower;
                CutLine = cutLine;
                CutLineImage = cutLineImage;
                AcrossCut = acrossCut;
                Slide = slide;
            }

            public void Dispose()
            {
                if (Root != null)
                {
                    UnityEngine.Object.Destroy(Root.gameObject);
                }

                if (Screenshot != null)
                {
                    UnityEngine.Object.Destroy(Screenshot);
                }
            }
        }
    }
}

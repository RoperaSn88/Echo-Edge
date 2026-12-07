using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// EchoEdge.Presenter.Scene 名前空間と名前がぶつかるので別名で使う
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace EchoEdge.Presenter.Cutscene
{
    /// <summary>
    /// <see cref="CutsceneCanvasScene"/> と、そのシーンにある Screen Space - Overlay の Canvas を紐づける。
    /// <see cref="TryGetCanvas"/> を呼ぶと、紐づいていなければそのシーンから探して覚えておく（自動で紐づく）。
    /// 同じシーンに Overlay の Canvas が複数あって特定のものを使いたいときは <see cref="Register"/> で明示的に紐づける。
    /// シーンがアンロードされたら、そのシーンの紐づけは外す。
    /// </summary>
    public static class SceneCanvasRegistry
    {
        /// <summary>
        /// シーンと Canvas の紐づけ。Canvas が破棄されると Unity の null 判定で null になる
        /// </summary>
        private static readonly Dictionary<CutsceneCanvasScene, Canvas> Canvases = new();

        /// <summary>
        /// 再生開始時に紐づけを空にし、シーンのアンロードを監視する。
        /// Domain Reload を切っていても前回の再生の紐づけが残らないようにする。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Initialize()
        {
            Canvases.Clear();
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        /// <summary>
        /// シーンに Canvas を明示的に紐づける（すでに紐づいていれば置き換える）。
        /// </summary>
        public static void Register(CutsceneCanvasScene scene, Canvas canvas)
        {
            if (canvas == null)
            {
                Unregister(scene);
                return;
            }

            Canvases[scene] = canvas;
        }

        /// <summary>
        /// シーンの紐づけを外す。紐づいている Canvas が指定されていれば、それと一致するときだけ外す。
        /// </summary>
        public static void Unregister(CutsceneCanvasScene scene, Canvas canvas = null)
        {
            if (canvas != null && Canvases.TryGetValue(scene, out var registered) && registered != canvas) return;

            Canvases.Remove(scene);
        }

        /// <summary>
        /// シーンに紐づいた Overlay の Canvas を取り出す。
        /// 紐づいていない（または破棄された）ときはシーンから探して紐づける。
        /// シーンがロードされていない・Overlay の Canvas が無いときは false。
        /// </summary>
        public static bool TryGetCanvas(CutsceneCanvasScene scene, out Canvas canvas)
        {
            if (Canvases.TryGetValue(scene, out canvas) && canvas != null) return true;

            canvas = FindOverlayCanvas(scene);
            if (canvas == null)
            {
                Canvases.Remove(scene);
                return false;
            }

            Canvases[scene] = canvas;
            return true;
        }

        /// <summary>
        /// シーンのルート Canvas のうち Screen Space - Overlay のものを探す。見つからなければ null。
        /// </summary>
        private static Canvas FindOverlayCanvas(CutsceneCanvasScene scene)
        {
            UnityScene unityScene = SceneManager.GetSceneByName(scene.ToString());
            if (!unityScene.IsValid() || !unityScene.isLoaded) return null;

            foreach (var rootObject in unityScene.GetRootGameObjects())
            {
                foreach (var canvas in rootObject.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay) return canvas;
                }
            }

            return null;
        }

        private static void OnSceneUnloaded(UnityScene unloadedScene)
        {
            if (System.Enum.TryParse(unloadedScene.name, out CutsceneCanvasScene scene))
            {
                Canvases.Remove(scene);
            }
        }
    }
}

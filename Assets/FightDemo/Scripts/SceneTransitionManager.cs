using System.Collections;
using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed class SceneTransitionManager : MonoBehaviour
    {
        public const string Battle = "Art2_FightScene";
        public const string Bar = "BarScene";
        static SceneTransitionManager active;
        public static bool Busy => active != null;
        Image curtain;

        public static bool Travel(string destination, FmodBeatClock source)
        {
            if (Busy) return false;
            if (!Application.CanStreamedLevelBeLoaded(destination))
            {
                Debug.LogError($"Scene unavailable in build settings: {destination}");
                return false;
            }
            var canvas = new GameObject("Scene Fade", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            DontDestroyOnLoad(canvas.gameObject);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            active = canvas.gameObject.AddComponent<SceneTransitionManager>();
            var rect = FightMenuUi.Rect("Curtain", canvas.transform, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            active.curtain = rect.gameObject.AddComponent<Image>();
            active.curtain.color = Color.clear;
            active.StartCoroutine(active.Switch(destination, source));
            return true;
        }

        IEnumerator Switch(string destination, FmodBeatClock source)
        {
            yield return Fade(0, 1);
            if (source) source.StopMusic();
            PlayerPrefs.Save();
            // Keep the outgoing menu paused until the new scene can take over.
            var load = SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
            load.allowSceneActivation = false;
            while (load.progress < .9f) yield return null;
            Time.timeScale = 1;
            load.allowSceneActivation = true;
            yield return load;
            yield return Fade(1, 0);
            Destroy(gameObject);
        }

        IEnumerator Fade(float from, float to)
        {
            const float duration = .22f;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                curtain.color = new Color(0, 0, 0, Mathf.SmoothStep(from, to, t / duration));
                yield return null;
            }
            curtain.color = new Color(0, 0, 0, to);
        }
    }
}

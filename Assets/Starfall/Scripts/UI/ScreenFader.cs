using System;
using System.Collections;
using Starfall.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Starfall.UI
{
    /// <summary>
    /// Full-screen black overlay: fades in when a scene starts and fades picture and sound out
    /// before loading the next one. Use ScreenFader.LoadScene instead of SceneManager.LoadScene.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        private const float DEFAULT_FADE_IN = 1.5f;
        private const float DEFAULT_FADE_OUT = 1.2f;

        [SerializeField] private float fadeInDuration = DEFAULT_FADE_IN;
        [SerializeField] private float fadeOutDuration = DEFAULT_FADE_OUT;

        private static ScreenFader instance;
        private CanvasGroup group;
        private bool isLoading;

        /// <summary>True while a scene change is fading out.</summary>
        public static bool IsLoading => instance != null && instance.isLoading;

        private void Awake()
        {
            instance = this;
            group = GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.blocksRaycasts = true;
            AudioListener.volume = 0f;
        }

        private void Start()
        {
            StartCoroutine(Fade(1f, 0f, fadeInDuration));
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Fades out (if a fader exists in the scene) and loads the scene.</summary>
        public static void LoadScene(string sceneName)
        {
            if (instance == null)
            {
                SceneManager.LoadScene(sceneName);
                return;
            }
            if (!instance.isLoading) instance.StartCoroutine(instance.FadeOutAndLoad(sceneName));
        }

        /// <summary>
        /// Fades to black, runs atBlack (e.g. a teleport), holds, then fades back in. Without a fader in the
        /// scene atBlack runs at once. Ignored while a scene change is fading out.
        /// </summary>
        public static void FadeThrough(Action atBlack, float fadeOut = 0.45f, float hold = 0.35f, float fadeIn = 0.7f)
        {
            if (instance == null)
            {
                atBlack?.Invoke();
                return;
            }
            if (!instance.isLoading) instance.StartCoroutine(instance.FadeThroughRoutine(atBlack, fadeOut, hold, fadeIn));
        }

        /// <summary>Fades the picture (and sound) to black and leaves it there, e.g. before a scene change.</summary>
        public static Coroutine FadeToBlack(float duration)
        {
            if (instance == null) return null;
            return instance.StartCoroutine(instance.Fade(instance.group.alpha, 1f, duration));
        }

        private IEnumerator FadeThroughRoutine(Action atBlack, float fadeOut, float hold, float fadeIn)
        {
            yield return Fade(group.alpha, 1f, fadeOut);
            atBlack?.Invoke();
            for (float t = 0f; t < hold; t += Time.unscaledDeltaTime) yield return null;
            if (!isLoading) yield return Fade(1f, 0f, fadeIn);
        }

        private IEnumerator FadeOutAndLoad(string sceneName)
        {
            isLoading = true;
            group.blocksRaycasts = true;
            yield return Fade(group.alpha, 1f, fadeOutDuration);
            SceneManager.LoadScene(sceneName);
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetAmount(Mathf.SmoothStep(from, to, t / duration));
                yield return null;
            }
            SetAmount(to);
            group.blocksRaycasts = to > 0.5f;
        }

        private void SetAmount(float blackness)
        {
            group.alpha = blackness;
            AudioListener.volume = GameSettings.MasterVolume * (1f - blackness);
        }
    }
}

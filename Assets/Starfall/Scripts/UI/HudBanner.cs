using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Starfall.UI
{
    /// <summary>
    /// The notification banner at the top of the screen (wave warnings, item pickups, objectives).
    /// Messages are queued: a waiting message cuts the current one short, but never before MIN_TIME.
    /// Call HudBanner.Show from anywhere; it lives in the shared HUD prefab.
    /// </summary>
    public class HudBanner : MonoBehaviour
    {
        private const float SHOW_TIME = 2.4f;
        private const float MIN_TIME = 1.1f;
        private const float FADE_TIME = 0.3f;
        private const int MAX_QUEUE = 4;

        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text text;
        [SerializeField] private AudioSource audioSource;

        private static HudBanner instance;
        private readonly Queue<(string message, AudioClip sound)> queue = new Queue<(string, AudioClip)>();
        private Coroutine routine;

        private void Awake()
        {
            instance = this;
            group.alpha = 0f;
        }

        private void OnDisable()
        {
            // Disabling stops the coroutine; forget it so the banner works again once re-enabled.
            routine = null;
            queue.Clear();
            group.alpha = 0f;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Queues a message (rich text; use a second line with &lt;size=60%&gt; for details).</summary>
        public static void Show(string message, AudioClip sound = null)
        {
            if (instance == null)
            {
                Debug.Log($"[Banner] {message}");
                return;
            }
            instance.Enqueue(message, sound);
        }

        private void Enqueue(string message, AudioClip sound)
        {
            if (queue.Count >= MAX_QUEUE) queue.Dequeue();   // drop the oldest rather than lag behind
            queue.Enqueue((message, sound));
            // A hidden HUD (e.g. during a cinematic) cannot run coroutines: drop the message instead of erroring.
            if (!isActiveAndEnabled)
            {
                queue.Clear();
                return;
            }
            if (routine == null) routine = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            while (queue.Count > 0)
            {
                var (message, sound) = queue.Dequeue();
                text.text = message;
                // The source's volume already follows the SFX setting (SfxVolumeApplier).
                if (sound != null && audioSource != null) audioSource.PlayOneShot(sound);
                yield return Fade(1f);

                for (float t = 0f; t < SHOW_TIME; t += Time.deltaTime)
                {
                    if (queue.Count > 0 && t >= MIN_TIME) break;
                    yield return null;
                }
                yield return Fade(0f);
            }
            routine = null;
        }

        private IEnumerator Fade(float target)
        {
            while (!Mathf.Approximately(group.alpha, target))
            {
                group.alpha = Mathf.MoveTowards(group.alpha, target, Time.deltaTime / FADE_TIME);
                yield return null;
            }
        }
    }
}

using TMPro;
using UnityEngine;

namespace Starfall.Cinematics
{
    /// <summary>
    /// Screen overlay for cutscenes: letterbox bars that slide in, a skip hint and a title card that fades in
    /// (title, subtitle). Runs on unscaled time.
    /// </summary>
    public class CinematicOverlay : MonoBehaviour
    {
        private const float BAR_TIME = 0.8f;
        private const float TITLE_FADE = 1.2f;

        [SerializeField] private RectTransform topBar;
        [SerializeField] private RectTransform bottomBar;
        [Tooltip("Bar height as a fraction of the screen height.")]
        [SerializeField] private float barHeight = 0.12f;
        [SerializeField] private CanvasGroup skipHint;
        [SerializeField] private CanvasGroup titleCard;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI subtitleText;

        private float bars;
        private float barsTarget;
        private float title;
        private float titleTarget;
        private float hint;
        private float hintTarget;

        private void Awake()
        {
            Apply();
        }

        public void ShowBars(bool showSkipHint)
        {
            barsTarget = 1f;
            hintTarget = showSkipHint ? 1f : 0f;
        }

        public void ShowTitle()
        {
            titleTarget = 1f;
            hintTarget = 0f;
        }

        public bool TitleVisible => title > 0.95f;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bars = Mathf.MoveTowards(bars, barsTarget, dt / BAR_TIME);
            title = Mathf.MoveTowards(title, titleTarget, dt / TITLE_FADE);
            hint = Mathf.MoveTowards(hint, hintTarget, dt / 0.5f);
            Apply();
        }

        private void Apply()
        {
            float eased = Mathf.SmoothStep(0f, 1f, bars);
            SetBar(topBar, eased, top: true);
            SetBar(bottomBar, eased, top: false);
            if (skipHint != null) skipHint.alpha = hint * 0.7f;
            if (titleCard != null)
            {
                titleCard.alpha = Mathf.SmoothStep(0f, 1f, title);
                // The title settles in from slightly larger, the subtitle follows a beat later.
                titleText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.08f, 1f, Mathf.SmoothStep(0f, 1f, title));
                subtitleText.alpha = Mathf.Clamp01(title * 2f - 0.8f);
            }
        }

        private void SetBar(RectTransform bar, float amount, bool top)
        {
            if (bar == null) return;
            float h = barHeight * amount;
            bar.anchorMin = new Vector2(0f, top ? 1f - h : 0f);
            bar.anchorMax = new Vector2(1f, top ? 1f : h);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
        }
    }
}

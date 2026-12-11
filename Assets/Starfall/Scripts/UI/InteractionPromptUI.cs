using TMPro;
using UnityEngine;

namespace Starfall.UI
{
    /// <summary>
    /// The small "[E] Repair panel" hint near the center of the screen. A blocked hint
    /// ("Requires Hammer") is drawn in the warning color.
    /// </summary>
    public class InteractionPromptUI : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Color blockedColor = new Color(1f, 0.62f, 0.1f);

        private Color normalColor;

        private void Awake()
        {
            if (label != null) normalColor = label.color;
            Hide();
        }

        public void Show(string text) => Show(text, normalColor);

        public void ShowBlocked(string text) => Show(text, blockedColor);

        private void Show(string text, Color color)
        {
            if (label != null)
            {
                if (label.text != text) label.text = text;
                label.color = color;
            }
            if (root != null && !root.activeSelf) root.SetActive(true);
        }

        public void Hide()
        {
            if (root != null && root.activeSelf) root.SetActive(false);
        }
    }
}

using System.Collections;
using Starfall.Combat;
using Starfall.Interaction;
using Starfall.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Starfall.Devices
{
    /// <summary>
    /// A wall button pressed with the interact key. It can start disabled (e.g. until a room is cleared);
    /// meanwhile the prompt shows why. Pressing visibly pushes the cap in, turns the status light green,
    /// clicks and fires OnPressed once.
    /// </summary>
    public class PressButton : MonoBehaviour, IInteractable, IBlockedInteractable
    {
        private const float PRESS_TIME = 0.12f;

        [SerializeField] private string label = "Press button";
        [SerializeField] private bool startsEnabled;
        [Tooltip("Prompt while disabled, e.g. \"Locked: hostiles present\".")]
        [SerializeField] private string lockedPrompt = "Locked";
        [SerializeField, TextArea(1, 2)] private string lockedBanner;
        [SerializeField] private Transform cap;
        [SerializeField] private Vector3 pressOffset = new Vector3(0f, 0f, -0.04f);
        [SerializeField] private Light statusLight;
        [SerializeField] private Renderer statusRenderer;
        [SerializeField] private Color lockedColor = new Color(1f, 0.15f, 0.08f);
        [SerializeField] private Color readyColor = new Color(1f, 0.62f, 0.1f);
        [SerializeField] private Color doneColor = new Color(0.3f, 1f, 0.5f);
        [SerializeField] private AudioSource audioSource;

        public UnityEvent OnPressed = new UnityEvent();

        public bool IsEnabled { get; private set; }
        public bool IsPressed { get; private set; }

        public string Prompt => label;
        public bool CanInteract => IsEnabled && !IsPressed;
        public string BlockedPrompt => !IsEnabled && !IsPressed ? lockedPrompt : null;

        private Vector3 capRest;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            if (cap != null) capRest = cap.localPosition;
            block = new MaterialPropertyBlock();
            IsEnabled = startsEnabled;
            ShowState();
        }

        public void Enable()
        {
            IsEnabled = true;
            ShowState();
        }

        public void Interact()
        {
            if (!CanInteract) return;
            IsPressed = true;
            if (audioSource != null) audioSource.PlayOneShot(ProceduralSfx.ButtonClick);
            StartCoroutine(PressMotion());
            ShowState();
            OnPressed.Invoke();
        }

        public void InteractBlocked()
        {
            if (!string.IsNullOrEmpty(lockedBanner)) HudBanner.Show(lockedBanner, ProceduralSfx.Denied);
        }

        private IEnumerator PressMotion()
        {
            if (cap == null) yield break;
            for (float t = 0f; t < 1f; t += Time.deltaTime / PRESS_TIME)
            {
                cap.localPosition = capRest + pressOffset * Mathf.Sin(t * Mathf.PI * 0.5f);
                yield return null;
            }
            yield return new WaitForSeconds(0.15f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / (PRESS_TIME * 2f))
            {
                cap.localPosition = capRest + pressOffset * (1f - t);
                yield return null;
            }
            cap.localPosition = capRest;
        }

        private void ShowState()
        {
            var color = IsPressed ? doneColor : IsEnabled ? readyColor : lockedColor;
            if (statusLight != null) statusLight.color = color;
            if (statusRenderer != null)
            {
                block.SetColor("_BaseColor", color);
                block.SetColor("_EmissionColor", color * 3f);
                statusRenderer.SetPropertyBlock(block);
            }
        }
    }
}

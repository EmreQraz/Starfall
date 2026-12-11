using Starfall.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Starfall.Interaction
{
    /// <summary>
    /// Raycasts from the camera, shows the prompt of the interactable in view and
    /// calls Interact() when the interact key is pressed. An interactable that is blocked
    /// (IBlockedInteractable, e.g. a device missing its tool) shows its reason instead, and the key
    /// only gives feedback. Put it on the PlayerCapsule.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        private const float DEFAULT_RANGE = 2.5f;

        [SerializeField] private Transform viewOrigin;
        [SerializeField] private float range = DEFAULT_RANGE;
        [SerializeField] private LayerMask interactableLayers = ~0;
        [SerializeField] private InteractionPromptUI promptUI;

        [SerializeField]
        private InputAction interactAction = new InputAction(
            "Interact", InputActionType.Button, "<Keyboard>/e");

        private IInteractable current;
        private IBlockedInteractable blocked;

        private void Awake()
        {
            if (viewOrigin == null && Camera.main != null) viewOrigin = Camera.main.transform;
            if (promptUI == null) promptUI = FindAnyObjectByType<InteractionPromptUI>();
            if (interactAction.bindings.Count == 0) interactAction.AddBinding("<Keyboard>/e");
        }

        private void OnEnable()
        {
            interactAction.Enable();
        }

        private void OnDisable()
        {
            interactAction.Disable();
            SetCurrent(null, null);
        }

        private void Update()
        {
            FindTarget(out var usable, out var blockedTarget);
            SetCurrent(usable, blockedTarget);

            if (!interactAction.WasPressedThisFrame()) return;
            if (current != null) current.Interact();
            else if (blocked != null) blocked.InteractBlocked();
        }

        private void FindTarget(out IInteractable usable, out IBlockedInteractable blockedTarget)
        {
            usable = null;
            blockedTarget = null;
            if (viewOrigin == null) return;

            var ray = new Ray(viewOrigin.position, viewOrigin.forward);
            if (!Physics.Raycast(ray, out var hit, range, interactableLayers, QueryTriggerInteraction.Ignore)) return;

            var interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable == null) return;
            if (interactable.CanInteract)
            {
                usable = interactable;
            }
            else if (interactable is IBlockedInteractable b && !string.IsNullOrEmpty(b.BlockedPrompt))
            {
                blockedTarget = b;
            }
        }

        private void SetCurrent(IInteractable target, IBlockedInteractable blockedTarget)
        {
            current = target;
            blocked = blockedTarget;
            if (promptUI == null) return;

            if (current != null)
            {
                string key = interactAction.GetBindingDisplayString();
                promptUI.Show($"[{key}] {current.Prompt}");
            }
            else if (blocked != null)
            {
                promptUI.ShowBlocked(blocked.BlockedPrompt);
            }
            else
            {
                promptUI.Hide();
            }
        }
    }
}

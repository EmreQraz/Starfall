using Starfall.Devices;
using StarterAssets;
using UnityEngine;

namespace Starfall.Level
{
    /// <summary>
    /// Carries the player's CharacterController along with a MovingPlatform it stands on. Runs after the
    /// platforms moved and before FirstPersonController reads input, so the player keeps their footing.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(CharacterController))]
    public class PlatformRider : MonoBehaviour
    {
        private const float PROBE_START = 0.4f;
        private const float PROBE_DISTANCE = 0.65f;
        private const float PROBE_RADIUS = 0.3f;

        private CharacterController controller;
        private FirstPersonController fpc;

        public MovingPlatform Current { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            fpc = GetComponent<FirstPersonController>();
        }

        private void Update()
        {
            Current = null;
            if (!controller.enabled || (fpc != null && !fpc.Grounded)) return;

            var origin = transform.position + Vector3.up * PROBE_START;
            if (!Physics.SphereCast(origin, PROBE_RADIUS, Vector3.down, out var hit, PROBE_DISTANCE, ~0, QueryTriggerInteraction.Ignore)) return;
            Current = hit.collider.GetComponentInParent<MovingPlatform>();
            if (Current != null && Current.Delta != Vector3.zero) controller.Move(Current.Delta);
        }
    }
}

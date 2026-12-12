using UnityEngine;

namespace Starfall.Level
{
    /// <summary>
    /// Pushes the player's CharacterController (knockback from steam, blasts). The velocity fades out quickly;
    /// a CharacterController has no physics, so this moves it directly after FirstPersonController.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(CharacterController))]
    public class PlayerImpulse : MonoBehaviour
    {
        [SerializeField] private float damping = 3.5f;

        private CharacterController controller;
        private Vector3 velocity;

        private void Awake() => controller = GetComponent<CharacterController>();

        public void Push(Vector3 impulse) => velocity += impulse;

        private void OnEnable() => PlayerRespawn.Respawned += Clear;

        private void OnDisable() => PlayerRespawn.Respawned -= Clear;

        private void Clear() => velocity = Vector3.zero;

        private void Update()
        {
            if (velocity.sqrMagnitude < 0.0004f)
            {
                velocity = Vector3.zero;
                return;
            }
            if (controller.enabled) controller.Move(velocity * Time.deltaTime);
            velocity *= Mathf.Exp(-damping * Time.deltaTime);
        }
    }
}

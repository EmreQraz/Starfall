using System;
using Starfall.Combat;
using Starfall.Interaction;
using Starfall.UI;
using StarterAssets;
using UnityEngine;

namespace Starfall.Level
{
    /// <summary>
    /// Checkpoint respawns for levels that should not restart from scratch. Put it on the PlayerCapsule:
    /// PlayerDeath then calls RespawnAfterDeath() instead of reloading the scene, so repaired devices and
    /// collected items stay. ReturnToCheckpoint() is the no-damage version (e.g. falling into a pit).
    /// Both fade to black, move the player to the current checkpoint and fade back in.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerRespawn : MonoBehaviour
    {
        [Tooltip("Where the player comes back until a Checkpoint sets another point.")]
        [SerializeField] private Transform startPoint;

        /// <summary>Fired at black screen, after the player was moved. Rooms reset their encounters here.</summary>
        public static event Action Respawned;

        private CharacterController characterController;
        private FirstPersonController controller;
        private PlayerControlLock playerLock;
        private Health health;
        private Transform checkpoint;
        private bool isBusy;

        public Transform Checkpoint => checkpoint;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            controller = GetComponent<FirstPersonController>();
            playerLock = GetComponent<PlayerControlLock>();
            health = GetComponent<Health>();
            checkpoint = startPoint;
        }

        public void SetCheckpoint(Transform point)
        {
            if (point != null) checkpoint = point;
        }

        /// <summary>After death: back to the checkpoint with full health and the controls unlocked.</summary>
        public void RespawnAfterDeath()
        {
            if (isBusy) return;
            isBusy = true;
            ScreenFader.FadeThrough(() =>
            {
                MoveToCheckpoint();
                if (health != null) health.Revive();
                Respawned?.Invoke();
                if (playerLock != null) playerLock.Unlock();
                isBusy = false;
            }, fadeOut: 0.6f, hold: 0.6f, fadeIn: 0.9f);
        }

        /// <summary>Back to the checkpoint without losing health (falls). The controls freeze during the fade.</summary>
        public void ReturnToCheckpoint()
        {
            if (isBusy || (health != null && health.IsDead)) return;
            isBusy = true;
            if (controller != null) controller.enabled = false;
            ScreenFader.FadeThrough(() =>
            {
                MoveToCheckpoint();
                bool locked = playerLock != null && playerLock.IsLocked;
                if (controller != null && !locked) controller.enabled = true;
                isBusy = false;
            }, fadeOut: 0.3f, hold: 0.25f, fadeIn: 0.5f);
        }

        private void MoveToCheckpoint()
        {
            if (checkpoint == null)
            {
                Debug.LogWarning("PlayerRespawn has no checkpoint; the player stays where they are.", this);
                return;
            }
            // A CharacterController overrides transform changes while it is enabled.
            characterController.enabled = false;
            transform.SetPositionAndRotation(checkpoint.position, Quaternion.Euler(0f, checkpoint.eulerAngles.y, 0f));
            characterController.enabled = true;
        }
    }
}

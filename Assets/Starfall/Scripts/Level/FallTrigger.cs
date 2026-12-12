using UnityEngine;

namespace Starfall.Level
{
    /// <summary>
    /// Trigger volume at the bottom of a pit: the player is faded back to the last checkpoint without
    /// losing health (see PlayerRespawn.ReturnToCheckpoint).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FallTrigger : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            var respawn = other.GetComponentInParent<PlayerRespawn>();
            if (respawn != null) respawn.ReturnToCheckpoint();
        }
    }
}

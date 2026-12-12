using UnityEngine;

namespace Starfall.Level
{
    /// <summary>
    /// Trigger volume that makes its spawn point the player's respawn point (see PlayerRespawn).
    /// The spawn point's Y rotation is the direction the player faces after respawning.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Defaults to this transform.")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private string playerTag = "Player";

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            var respawn = other.GetComponentInParent<PlayerRespawn>();
            if (respawn != null) respawn.SetCheckpoint(spawnPoint != null ? spawnPoint : transform);
        }
    }
}

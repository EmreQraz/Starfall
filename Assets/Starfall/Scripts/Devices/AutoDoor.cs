using UnityEngine;

namespace Starfall.Devices
{
    /// <summary>
    /// Opens a Door while the player is inside this trigger volume and closes it shortly after they leave.
    /// Lock() closes the door and keeps it shut (e.g. a room sealing during a fight); Unlock() restores it.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class AutoDoor : MonoBehaviour
    {
        [SerializeField] private Door door;
        [SerializeField] private float closeDelay = 1f;
        [SerializeField] private bool startsLocked;
        [SerializeField] private string playerTag = "Player";

        private int insideCount;
        private float closeAt = -1f;

        public bool IsLocked { get; private set; }
        public Door Door => door;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void Awake()
        {
            IsLocked = startsLocked;
        }

        public void Lock()
        {
            IsLocked = true;
            closeAt = -1f;
            if (door != null) door.Close();
        }

        public void Unlock()
        {
            IsLocked = false;
            if (insideCount > 0 && door != null) door.Open();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            insideCount++;
            closeAt = -1f;
            if (!IsLocked && door != null) door.Open();
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            insideCount = Mathf.Max(0, insideCount - 1);
            if (insideCount == 0) closeAt = Time.time + closeDelay;
        }

        private void Update()
        {
            if (closeAt < 0f || Time.time < closeAt) return;
            closeAt = -1f;
            if (insideCount == 0 && door != null) door.Close();
        }
    }
}

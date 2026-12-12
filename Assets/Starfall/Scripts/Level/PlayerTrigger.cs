using UnityEngine;
using UnityEngine.Events;

namespace Starfall.Level
{
    /// <summary>Fires OnEntered the first time the player walks into this trigger.</summary>
    [RequireComponent(typeof(Collider))]
    public class PlayerTrigger : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";

        public UnityEvent OnEntered = new UnityEvent();

        public bool HasFired { get; private set; }

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (HasFired || !other.CompareTag(playerTag)) return;
            HasFired = true;
            OnEntered.Invoke();
        }
    }
}

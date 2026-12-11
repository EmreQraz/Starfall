using Starfall.Combat;
using Starfall.Interaction;
using Starfall.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Starfall.Items
{
    /// <summary>
    /// An item lying in the world that the player picks up with the interact key. While at rest it hovers,
    /// bobs, turns and pulses its glow so it reads as "take me". It can start hidden and be thrown out of a
    /// locker or hatch with Drop(); with hoverAfterLanding it then lifts off the floor and starts hovering.
    /// Picking it up adds the item to the PlayerInventory, plays a chime and shows a notification.
    /// Needs a non-trigger collider; a Rigidbody is only needed for Drop().
    /// </summary>
    public class ItemPickup : MonoBehaviour, IInteractable
    {
        private const float MIN_CLANK_SPEED = 0.6f;
        private const float SETTLE_SPEED = 0.15f;      // below this the dropped item counts as landed
        private const float SETTLE_TIME = 0.35f;
        private const float RISE_TIME = 0.8f;
        private const float GLOW_PULSE = 0.3f;

        [SerializeField] protected ItemData item;

        [Header("Drop (optional)")]
        [Tooltip("Local space: velocity given by Drop().")]
        [SerializeField] protected Vector3 dropVelocity = new Vector3(0f, 1f, 1.6f);
        [SerializeField] protected Vector3 dropSpin = new Vector3(3f, 5f, 0f);
        [Tooltip("After a Drop() the item lifts off the floor and hovers instead of lying there.")]
        [SerializeField] private bool hoverAfterLanding;

        [Header("Idle motion")]
        [Tooltip("Hover, bob and turn while at rest. The whole pickup rises (so the collider follows); 'visual' (or the first child) turns.")]
        [SerializeField] private bool idleMotion = true;
        [SerializeField] private Transform visual;
        [SerializeField] private float hoverHeight = 0.35f;
        [SerializeField] private float bobHeight = 0.06f;
        [SerializeField] private float bobSpeed = 1.7f;
        [SerializeField] private float spinSpeed = 50f;
        [SerializeField] private Light glow;

        [SerializeField] protected AudioSource audioSource;

        public UnityEvent OnPickedUp = new UnityEvent();

        protected Rigidbody body;
        private bool isDropped;
        private bool isHovering;
        private float hoverBlend;
        private float settledFor;
        private float glowIntensity;
        private Vector3 hoverOrigin;

        public virtual string Prompt => $"Pick up {DisplayName}";
        public virtual bool CanInteract => isActiveAndEnabled;
        public ItemData Item => item;
        protected virtual string DisplayName => item != null ? item.DisplayName.ToLowerInvariant() : name;

        protected virtual void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
            if (glow == null) glow = GetComponentInChildren<Light>();
            if (glow != null) glowIntensity = glow.intensity;

            // Placed in the world (not thrown by Drop, which runs before this Awake): hover from the start.
            // The builder places such pickups at their hover height.
            if (!isDropped && idleMotion && (body == null || body.isKinematic)) StartHover(instant: true);
        }

        private void StartHover(bool instant)
        {
            isHovering = true;
            hoverBlend = instant ? 1f : 0f;
            hoverOrigin = transform.position - (instant ? Vector3.up * hoverHeight : Vector3.zero);
        }

        /// <summary>Shows the pickup and throws it out (needs a Rigidbody, kinematic until now).</summary>
        public void Drop()
        {
            if (isDropped) return;
            isDropped = true;
            isHovering = false;
            hoverBlend = 0f;
            gameObject.SetActive(true);
            if (body == null)
            {
                Debug.LogWarning($"{name} has no Rigidbody; Drop() only shows it.", this);
                if (idleMotion) StartHover(instant: false);
                return;
            }
            body.isKinematic = false;
            body.linearVelocity = transform.TransformDirection(dropVelocity);
            body.angularVelocity = dropSpin;
        }

        protected virtual void Update()
        {
            if (isDropped && !isHovering && hoverAfterLanding && idleMotion) WaitForLanding();
            if (isHovering) AnimateHover();
            if (glow != null)
            {
                glow.intensity = glowIntensity * (1f + GLOW_PULSE * Mathf.Sin(Time.time * bobSpeed * 2f));
            }
        }

        private void WaitForLanding()
        {
            if (body == null || body.isKinematic) return;
            settledFor = body.linearVelocity.magnitude < SETTLE_SPEED ? settledFor + Time.deltaTime : 0f;
            if (settledFor < SETTLE_TIME) return;

            // Landed: freeze physics, stand upright (keeping the heading) and rise into a hover.
            body.isKinematic = true;
            var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            StartHover(instant: false);
        }

        private void AnimateHover()
        {
            hoverBlend = Mathf.MoveTowards(hoverBlend, 1f, Time.deltaTime / RISE_TIME);
            float eased = Mathf.SmoothStep(0f, 1f, hoverBlend);
            float bob = Mathf.Sin(Time.time * bobSpeed * Mathf.PI) * bobHeight * eased;
            transform.position = hoverOrigin + Vector3.up * (hoverHeight * eased + bob);
            if (visual != null) visual.Rotate(Vector3.up, spinSpeed * eased * Time.deltaTime, Space.World);
        }

        public void Interact()
        {
            if (!CanInteract) return;

            if (item != null)
            {
                var inventory = PlayerInventory.FindPlayer();
                if (inventory != null) inventory.Add(item);
                else Debug.LogWarning("No PlayerInventory on the player; the item is lost.", this);

                string hint = string.IsNullOrEmpty(item.PickupHint) ? "" : $"\n<size=60%>{item.PickupHint}</size>";
                HudBanner.Show($"ACQUIRED: {item.DisplayName.ToUpperInvariant()}{hint}", ProceduralSfx.ItemPickup);
            }

            OnPicked();
            OnPickedUp.Invoke();
            Destroy(gameObject);
        }

        /// <summary>Extra work for subclasses, run before OnPickedUp.</summary>
        protected virtual void OnPicked() { }

        private void OnCollisionEnter(Collision collision)
        {
            if (audioSource == null || collision.relativeVelocity.magnitude < MIN_CLANK_SPEED) return;
            audioSource.pitch = Random.Range(0.9f, 1.15f);
            audioSource.PlayOneShot(ProceduralSfx.Clank, Mathf.Clamp01(collision.relativeVelocity.magnitude / 4f));
        }
    }
}

using Starfall.Combat;
using Starfall.Level;
using UnityEngine;

namespace Starfall.Devices
{
    /// <summary>
    /// A steam vent that fires on a fixed cycle: idle, a 0.5 s warning (rising hiss, the grate glows orange,
    /// a few wisps), then a burst of steam. A player inside the burst volume (this object's BoxCollider) is hit
    /// once per burst: damage, a knockback and a camera shake. Shutdown() stops it for good.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class SteamVent : MonoBehaviour
    {
        private const string EMISSION = "_EmissionColor";

        [Header("Timing (seconds)")]
        [SerializeField] private float idleTime = 2f;
        [SerializeField] private float warningTime = 0.5f;
        [SerializeField] private float burstTime = 1f;
        [Tooltip("0..1: offset in the cycle, so vents in a row can take turns.")]
        [SerializeField, Range(0f, 1f)] private float phase;

        [Header("Hit")]
        [SerializeField] private float damage = 15f;
        [Tooltip("World-space push in m/s applied to the player on a hit.")]
        [SerializeField] private Vector3 knockback = new Vector3(0f, 2f, 6f);
        [SerializeField] private float shakeAmplitude = 0.07f;
        [SerializeField] private string playerTag = "Player";

        [Header("Visuals and sound")]
        [SerializeField] private ParticleSystem steam;
        [SerializeField] private ParticleSystem wisps;
        [SerializeField] private Light warningLight;
        [SerializeField] private Renderer grate;
        [SerializeField] private Color warningColor = new Color(1f, 0.45f, 0.1f);
        [SerializeField] private float warningIntensity = 3f;
        [SerializeField] private AudioSource audioSource;

        public enum State { Idle, Warning, Burst, Off }

        public State Current { get; private set; } = State.Idle;
        public float CycleTime => idleTime + warningTime + burstTime;

        private BoxCollider volume;
        private MaterialPropertyBlock block;
        private float clock;
        private bool hitThisBurst;
        private Transform player;

        private void Awake()
        {
            volume = GetComponent<BoxCollider>();
            volume.isTrigger = true;
            block = new MaterialPropertyBlock();
            clock = phase * CycleTime;
            var go = GameObject.FindWithTag(playerTag);
            if (go != null) player = go.transform;
            SetGlow(0f);
        }

        public void Shutdown()
        {
            Current = State.Off;
            if (steam != null) steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (wisps != null) wisps.Stop();
            SetGlow(0f);
            enabled = false;
        }

        private void Update()
        {
            clock = (clock + Time.deltaTime) % CycleTime;
            var next = clock < idleTime ? State.Idle : clock < idleTime + warningTime ? State.Warning : State.Burst;
            if (next != Current) Enter(next);

            switch (Current)
            {
                case State.Warning:
                    SetGlow(Mathf.SmoothStep(0f, 1f, (clock - idleTime) / warningTime));
                    break;
                case State.Burst:
                    float k = (clock - idleTime - warningTime) / burstTime;
                    SetGlow(1f - k * 0.7f);
                    if (!hitThisBurst && k < 0.9f) CheckHit();
                    break;
            }
        }

        private void Enter(State state)
        {
            Current = state;
            switch (state)
            {
                case State.Idle:
                    SetGlow(0f);
                    if (steam != null) steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    break;
                case State.Warning:
                    if (wisps != null) wisps.Play();
                    if (audioSource != null) audioSource.PlayOneShot(ProceduralSfx.SteamWarning, 0.7f);
                    break;
                case State.Burst:
                    hitThisBurst = false;
                    if (wisps != null) wisps.Stop();
                    if (steam != null) steam.Play();
                    if (audioSource != null)
                    {
                        audioSource.pitch = Random.Range(0.92f, 1.08f);
                        audioSource.PlayOneShot(ProceduralSfx.SteamBurst);
                    }
                    if (player != null && (player.position - transform.position).sqrMagnitude < 25f) CameraFeedback.Shake(0.015f, 0.3f);
                    break;
            }
        }

        private void CheckHit()
        {
            if (player == null) return;
            var center = transform.TransformPoint(volume.center);
            var halfExtents = Vector3.Scale(volume.size, transform.lossyScale) * 0.5f;
            foreach (var hit in Physics.OverlapBox(center, halfExtents, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.CompareTag(playerTag)) continue;
                hitThisBurst = true;
                var health = hit.GetComponentInParent<Health>();
                if (health != null) health.TakeDamage(damage, center);
                var impulse = hit.GetComponentInParent<PlayerImpulse>();
                if (impulse != null) impulse.Push(knockback);
                CameraFeedback.Shake(shakeAmplitude, 0.45f);
                return;
            }
        }

        private void SetGlow(float amount)
        {
            if (warningLight != null)
            {
                warningLight.intensity = warningIntensity * amount;
                warningLight.enabled = amount > 0.01f;
            }
            if (grate != null)
            {
                block.SetColor(EMISSION, Color.Lerp(warningColor * 0.15f, warningColor * 4f, amount));
                grate.SetPropertyBlock(block);
            }
        }
    }
}

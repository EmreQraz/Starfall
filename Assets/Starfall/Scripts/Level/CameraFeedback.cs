using StarterAssets;
using UnityEngine;

namespace Starfall.Level
{
    /// <summary>
    /// Small camera reactions on the player: a dip on landing (stronger after a longer fall) and a shake that
    /// any system can trigger with CameraFeedback.Shake (steam hits, the engine starting). Works on the
    /// first-person camera target, after FirstPersonController has set its pitch.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CameraFeedback : MonoBehaviour
    {
        [SerializeField] private Transform cameraTarget;
        [Tooltip("Fall speeds below this (m/s) give no dip; a normal jump lands at about 6 m/s.")]
        [SerializeField] private float minLandingSpeed = 3.5f;
        [SerializeField] private float dipPerSpeed = 0.022f;
        [SerializeField] private float maxDip = 0.16f;
        [SerializeField] private float dipRecovery = 9f;

        private static CameraFeedback instance;

        private FirstPersonController fpc;
        private CharacterController controller;
        private Vector3 restPosition;
        private bool wasGrounded = true;
        private float fallSpeed;
        private float dip;
        private float dipVelocity;
        private float shakeAmplitude;
        private float shakeTime;
        private float shakeDuration;
        private float seed;
        private Quaternion appliedRoll = Quaternion.identity;   // FirstPersonController only rewrites the pitch on mouse input

        /// <summary>Shakes the player camera; amplitude in metres (0.03 light .. 0.12 heavy).</summary>
        public static void Shake(float amplitude, float duration)
        {
            if (instance == null) return;
            if (amplitude >= instance.shakeAmplitude * (instance.shakeTime / Mathf.Max(0.01f, instance.shakeDuration)))
            {
                instance.shakeAmplitude = amplitude;
                instance.shakeDuration = duration;
                instance.shakeTime = duration;
            }
        }

        private void Awake()
        {
            instance = this;
            fpc = GetComponent<FirstPersonController>();
            controller = GetComponent<CharacterController>();
            if (cameraTarget == null && fpc != null) cameraTarget = fpc.CinemachineCameraTarget.transform;
            restPosition = cameraTarget.localPosition;
            seed = Random.value * 100f;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool grounded = fpc == null || fpc.Grounded;
            if (!grounded && controller != null && controller.enabled) fallSpeed = Mathf.Max(fallSpeed, -controller.velocity.y);
            if (grounded && !wasGrounded)
            {
                if (fallSpeed > minLandingSpeed) dipVelocity = -Mathf.Min(maxDip, (fallSpeed - minLandingSpeed + 1f) * dipPerSpeed) * dipRecovery;
                fallSpeed = 0f;
            }
            if (grounded) fallSpeed = 0f;
            wasGrounded = grounded;

            // Critically damped spring back to rest.
            float accel = -dipRecovery * dipRecovery * dip - 2f * dipRecovery * dipVelocity;
            dipVelocity += accel * dt;
            dip += dipVelocity * dt;

            Vector3 offset = Vector3.up * dip;
            var roll = Quaternion.identity;
            if (shakeTime > 0f)
            {
                shakeTime -= dt;
                float strength = shakeAmplitude * Mathf.Clamp01(shakeTime / shakeDuration);
                float t = Time.time * 28f + seed;
                offset += new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * (2f * strength);
                roll = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, t) - 0.5f) * strength * 40f);
            }
            // Remove last frame's roll before applying this frame's, so it never accumulates.
            cameraTarget.localRotation = cameraTarget.localRotation * Quaternion.Inverse(appliedRoll) * roll;
            appliedRoll = roll;
            cameraTarget.localPosition = restPosition + offset;
        }
    }
}

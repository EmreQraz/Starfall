using UnityEngine;

namespace Starfall.Devices
{
    /// <summary>
    /// Moves back and forth between two world points with eased motion and a pause at each end. Runs before
    /// the player (execution order) and exposes the displacement of this frame, so PlatformRider can carry a
    /// CharacterController standing on it.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MovingPlatform : MonoBehaviour
    {
        [SerializeField] private Vector3 pointA;
        [SerializeField] private Vector3 pointB;
        [Tooltip("Seconds for one trip from A to B.")]
        [SerializeField] private float travelTime = 2.6f;
        [SerializeField] private float pauseTime = 1.1f;
        [Tooltip("0..1: where in the cycle the platform starts, to offset several platforms.")]
        [SerializeField, Range(0f, 1f)] private float startPhase;

        /// <summary>World-space displacement applied in the current frame.</summary>
        public Vector3 Delta { get; private set; }

        private float clock;

        public void Configure(Vector3 a, Vector3 b, float travel, float pause)
        {
            pointA = a;
            pointB = b;
            travelTime = travel;
            pauseTime = pause;
        }

        private void Start()
        {
            clock = startPhase * CycleTime;
            transform.position = Evaluate(clock);
        }

        private float CycleTime => 2f * (travelTime + pauseTime);

        private void Update()
        {
            clock = (clock + Time.deltaTime) % CycleTime;
            var next = Evaluate(clock);
            Delta = next - transform.position;
            transform.position = next;
        }

        private Vector3 Evaluate(float t)
        {
            // pause at A, travel A->B, pause at B, travel B->A
            float k;
            if (t < pauseTime) k = 0f;
            else if (t < pauseTime + travelTime) k = (t - pauseTime) / travelTime;
            else if (t < 2f * pauseTime + travelTime) k = 1f;
            else k = 1f - (t - 2f * pauseTime - travelTime) / travelTime;
            return Vector3.Lerp(pointA, pointB, Mathf.SmoothStep(0f, 1f, k));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(pointA, pointB);
            Gizmos.DrawWireSphere(pointA, 0.2f);
            Gizmos.DrawWireSphere(pointB, 0.2f);
        }
    }
}

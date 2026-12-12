using Starfall.Combat;
using Starfall.Devices;
using Starfall.Interaction;
using Starfall.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace Starfall.Cinematics
{
    /// <summary>
    /// The Level 2 ending: the PlayableDirector's Timeline drives the Cinemachine shots and the sound; this
    /// component starts it, hides the gameplay (controls, HUD, blaster, pause menu), fires the story beats
    /// at fixed times and flies the shuttle along its path from the director's time, so skipping stays in sync.
    /// Esc skips to the title card; Esc again (or the end of the timeline) returns to the main menu.
    /// Beats: 0 s camera glides to the pilot seat, 3.5 s hangar doors open, 7 s launch, 10.5 s space,
    /// 13.5 s MISSION SUCCESS, 18 s fade to the main menu.
    /// </summary>
    public class LaunchCinematic : MonoBehaviour
    {
        [Header("Timing (seconds on the timeline)")]
        [SerializeField] private float doorsTime = 3.5f;
        [SerializeField] private float liftOffTime = 7f;
        [SerializeField] private float burnTime = 8f;
        [SerializeField] private float spaceTime = 10.5f;
        [SerializeField] private float titleTime = 13.5f;
        [SerializeField] private float endTime = 18f;

        [Header("Scene")]
        [SerializeField] private PlayableDirector director;
        [SerializeField] private CinematicOverlay overlay;
        [SerializeField] private GameObject cameraRig;
        [SerializeField] private Door hangarDoors;
        [SerializeField] private Transform shuttle;
        [SerializeField] private GameObject engineFlames;
        [SerializeField] private GameObject starStreaks;
        [SerializeField] private GameObject exteriorLight;
        [SerializeField] private GameObject hud;
        [SerializeField] private string endScene = "MainMenu";

        [Header("Flight path")]
        [Tooltip("Where the shuttle rests in the launch bay (its origin is on the ground).")]
        [SerializeField] private Vector3 restPosition = new Vector3(15f, -4f, 62f);
        [SerializeField] private float hoverHeight = 1.6f;
        [Tooltip("Distance covered in the launch bay burn, out through the hangar doors.")]
        [SerializeField] private float burnDistance = 62f;
        [Tooltip("World point the shuttle turns towards in space (the destination planet).")]
        [SerializeField] private Vector3 destination = new Vector3(2600f, -1500f, 3000f);
        [SerializeField] private float spaceAcceleration = 60f;

        public bool IsPlaying { get; private set; }
        public float Time01 => director != null ? (float)(director.time / endTime) : 0f;

        private bool doorsOpened;
        private bool titleShown;
        private bool leaving;
        private Vector3 spaceStart;
        private Vector3 spaceVelocity;

        private void Awake()
        {
            if (cameraRig != null) cameraRig.SetActive(false);
            SetShuttleVisible(false);
            if (starStreaks != null) starStreaks.SetActive(false);
            if (exteriorLight != null) exteriorLight.SetActive(false);
        }

        private void OnDestroy()
        {
            if (IsPlaying) PauseMenu.Blocked = false;
        }

        public void Play()
        {
            if (IsPlaying) return;
            IsPlaying = true;
            PauseMenu.Blocked = true;

            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                var playerLock = player.GetComponentInParent<PlayerControlLock>();
                if (playerLock != null) playerLock.Lock();
            }
            Cursor.lockState = CursorLockMode.Locked;   // Lock() frees the cursor for menus; a cutscene keeps it hidden
            Cursor.visible = false;
            foreach (var weapon in FindObjectsByType<Weapon>()) weapon.gameObject.SetActive(false);
            if (hud != null) hud.SetActive(false);

            if (cameraRig != null) cameraRig.SetActive(true);
            overlay.ShowBars(showSkipHint: true);
            director.time = 0;
            director.Play();
        }

        private void Update()
        {
            if (!IsPlaying) return;
            float t = (float)director.time;
            FlyShuttle(t);   // in Update, so the Cinemachine cameras following it see this frame's position
            if (leaving) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (t < titleTime) Skip();
                else End();
                return;
            }

            if (!doorsOpened && t >= doorsTime)
            {
                doorsOpened = true;
                if (hangarDoors != null) hangarDoors.Open();
            }
            if (!titleShown && t >= titleTime)
            {
                titleShown = true;
                overlay.ShowTitle();
            }
            if (t >= endTime - 0.05f) End();
        }

        /// <summary>Jump to the title card; the timeline keeps playing from there (camera in space, sting).</summary>
        public void Skip()
        {
            director.time = titleTime;
            director.Evaluate();
            if (!doorsOpened && hangarDoors != null) hangarDoors.Open();
            doorsOpened = true;
        }

        private void End()
        {
            if (leaving) return;
            leaving = true;
            ScreenFader.LoadScene(endScene);
        }

        /// <summary>Shuttle position and heading as a function of the timeline time.</summary>
        private void FlyShuttle(float t)
        {
            if (shuttle == null) return;
            bool visible = t >= liftOffTime;
            SetShuttleVisible(visible);
            if (!visible) return;

            if (engineFlames != null) engineFlames.SetActive(t >= burnTime - 0.3f);
            if (exteriorLight != null) exteriorLight.SetActive(true);
            if (starStreaks != null) starStreaks.SetActive(t >= spaceTime);

            Vector3 position;
            Vector3 forward;
            if (t < burnTime)
            {
                // Lift off: rise and settle, nose slightly up.
                float k = Mathf.SmoothStep(0f, 1f, (t - liftOffTime) / (burnTime - liftOffTime));
                position = restPosition + Vector3.up * (hoverHeight * k + Mathf.Sin(t * 9f) * 0.02f * k);
                forward = Quaternion.Euler(-3f * k, 0f, 0f) * Vector3.forward;
                shuttle.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
                return;
            }

            float burnDuration = spaceTime - burnTime;
            var exit = restPosition + Vector3.up * (hoverHeight + 4f) + Vector3.forward * burnDistance;
            if (t < spaceTime)
            {
                // Burn: accelerate from rest straight out through the hangar doors (distance = d * k^1.6).
                float k = (t - burnTime) / burnDuration;
                var start = restPosition + Vector3.up * hoverHeight;
                position = Vector3.LerpUnclamped(start, exit, Mathf.Pow(k, 1.6f));
                forward = Vector3.forward;
                shuttle.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
                spaceStart = exit;
                spaceVelocity = Vector3.forward * (1.6f * burnDistance / burnDuration);   // derivative at k = 1
                return;
            }

            // Space: keep accelerating while turning towards the destination, banking into the turn.
            float s = t - spaceTime;
            var toward = (destination - spaceStart).normalized;
            float turn = Mathf.SmoothStep(0f, 1f, s / 2.5f);
            var direction = Vector3.Slerp(Vector3.forward, toward, turn).normalized;
            float speed0 = spaceVelocity.magnitude;
            // Integrate along the blended direction (closed form is close enough for a 7 s shot).
            position = spaceStart + Vector3.Slerp(Vector3.forward, toward, Mathf.SmoothStep(0f, 1f, s / 4f))
                       * (speed0 * s + 0.5f * spaceAcceleration * s * s);
            float bank = Mathf.Sin(Mathf.Clamp01(s / 2.5f) * Mathf.PI) * -25f;
            shuttle.SetPositionAndRotation(position, Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, bank));
        }

        private void SetShuttleVisible(bool visible)
        {
            if (shuttle != null && shuttle.gameObject.activeSelf != visible) shuttle.gameObject.SetActive(visible);
        }
    }
}

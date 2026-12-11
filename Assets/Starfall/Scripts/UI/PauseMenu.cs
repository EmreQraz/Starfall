using Starfall.Combat;
using Starfall.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Starfall.UI
{
    /// <summary>
    /// In-game pause menu (Esc): Resume, Settings and Main Menu. Freezes time, pauses sound effects
    /// (music keeps playing) and locks the player. It does not open while the question panel is open,
    /// while the player is dead or locked, during a scene change, or while Blocked is set (cinematics).
    /// Lives in the shared HUD prefab.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private GameObject buttonsRoot;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private SettingsPanel settingsPanel;
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private string playerTag = "Player";

        [SerializeField]
        private InputAction pauseAction = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");

        /// <summary>Set by cutscenes to keep the menu closed. Cleared when the scene unloads.</summary>
        public static bool Blocked { get; set; }

        public static bool IsPaused { get; private set; }

        private PlayerControlLock playerLock;
        private QuestionPanel questionPanel;
        private Health playerHealth;
        private bool isLeaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Blocked = false;
            IsPaused = false;
        }

        private void Awake()
        {
            var player = GameObject.FindWithTag(playerTag);
            if (player != null)
            {
                playerLock = player.GetComponentInParent<PlayerControlLock>();
                playerHealth = player.GetComponentInParent<Health>();
            }
            questionPanel = FindAnyObjectByType<QuestionPanel>();

            resumeButton.onClick.AddListener(Resume);
            settingsButton.onClick.AddListener(OpenSettings);
            mainMenuButton.onClick.AddListener(GoToMainMenu);
            settingsPanel.Closed += () => buttonsRoot.SetActive(true);
            root.SetActive(false);
        }

        private void OnEnable() => pauseAction.Enable();

        private void OnDisable() => pauseAction.Disable();

        private void OnDestroy()
        {
            // Never leave the next scene frozen or muted.
            if (IsPaused)
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
                IsPaused = false;
            }
            Blocked = false;
        }

        private void Update()
        {
            if (!pauseAction.WasPressedThisFrame() || isLeaving) return;

            if (IsPaused)
            {
                if (settingsPanel.IsOpen) settingsPanel.Close();
                else Resume();
            }
            else if (CanPause)
            {
                Pause();
            }
        }

        /// <summary>The player is free to move (no panel, not dead, no cutscene, no scene change).</summary>
        private bool CanPause =>
            !Blocked
            && !ScreenFader.IsLoading
            && playerLock != null && !playerLock.IsLocked
            && (playerHealth == null || !playerHealth.IsDead)
            && (questionPanel == null || (!questionPanel.IsOpen && questionPanel.ClosedFrame != Time.frameCount));

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            playerLock.Lock();
            buttonsRoot.SetActive(true);
            root.SetActive(true);
        }

        public void Resume()
        {
            if (!IsPaused || isLeaving) return;
            if (settingsPanel.IsOpen) settingsPanel.Close();
            root.SetActive(false);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            IsPaused = false;
            playerLock.Unlock();
        }

        private void OpenSettings()
        {
            buttonsRoot.SetActive(false);
            settingsPanel.Open();
        }

        private void GoToMainMenu()
        {
            if (isLeaving) return;
            isLeaving = true;
            resumeButton.interactable = settingsButton.interactable = mainMenuButton.interactable = false;
            // Stay frozen during the fade (it runs on unscaled time); OnDestroy restores time and sound
            // when this scene unloads.
            ScreenFader.LoadScene(mainMenuScene);
        }
    }
}

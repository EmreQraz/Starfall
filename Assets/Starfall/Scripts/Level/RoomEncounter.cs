using System.Collections;
using Starfall.Combat;
using Starfall.Devices;
using Starfall.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Starfall.Level
{
    /// <summary>
    /// A fight that starts when the player walks into this trigger: the room door seals behind them (AutoDoor
    /// lock), an alarm sounds and the WaveSpawner starts. When every wave is cleared OnCleared fires (e.g. to
    /// enable a button). If the player dies before Finish() is called, the encounter resets: the enemies are
    /// removed, the door unlocks and walking in again restarts the fight.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class RoomEncounter : MonoBehaviour
    {
        [SerializeField] private WaveSpawner spawner;
        [SerializeField] private AutoDoor sealedDoor;
        [SerializeField, TextArea(1, 3)] private string startBanner = "<color=#FF5C5C>QUARANTINE LOCKDOWN</color>\n<size=60%>Infected crew detected</size>";
        [Tooltip("Plays the lockdown klaxon a few times when the fight starts.")]
        [SerializeField] private SfxEmitter alarm;
        [SerializeField] private int alarmRepeats = 3;
        [Tooltip("Active only while the fight runs (e.g. red rotating lights).")]
        [SerializeField] private GameObject[] lockdownObjects = new GameObject[0];
        [SerializeField] private string playerTag = "Player";

        public UnityEvent OnStarted = new UnityEvent();
        public UnityEvent OnCleared = new UnityEvent();

        public bool IsRunning { get; private set; }
        public bool IsCleared { get; private set; }
        public bool IsFinished { get; private set; }

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnEnable()
        {
            PlayerRespawn.Respawned += HandleRespawned;
            if (spawner != null) spawner.AllWavesCleared += HandleCleared;
        }

        private void OnDisable()
        {
            PlayerRespawn.Respawned -= HandleRespawned;
            if (spawner != null) spawner.AllWavesCleared -= HandleCleared;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsRunning || IsCleared || !other.CompareTag(playerTag)) return;
            IsRunning = true;
            if (sealedDoor != null) sealedDoor.Lock();
            SetLockdown(true);
            if (alarm != null) StartCoroutine(SoundAlarm());
            if (!string.IsNullOrEmpty(startBanner)) HudBanner.Show(startBanner);
            if (spawner != null) spawner.StartWaves();
            OnStarted.Invoke();
        }

        private void HandleCleared()
        {
            if (!IsRunning) return;
            IsRunning = false;
            IsCleared = true;
            SetLockdown(false);
            OnCleared.Invoke();
        }

        /// <summary>The room's goal is done (e.g. the release button was pressed): open up for good.</summary>
        public void Finish()
        {
            IsFinished = true;
            if (sealedDoor != null) sealedDoor.Unlock();
        }

        private void HandleRespawned()
        {
            if (!IsRunning) return;
            IsRunning = false;
            StopAllCoroutines();
            if (spawner != null) spawner.ResetWaves();
            SetLockdown(false);
            if (sealedDoor != null) sealedDoor.Unlock();
        }

        private IEnumerator SoundAlarm()
        {
            for (int i = 0; i < alarmRepeats && IsRunning; i++)
            {
                alarm.Play();
                yield return new WaitForSeconds(ProceduralSfx.Alarm.length + 0.25f);
            }
        }

        private void SetLockdown(bool isOn)
        {
            foreach (var go in lockdownObjects)
            {
                if (go != null) go.SetActive(isOn);
            }
        }
    }
}

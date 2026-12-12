using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace Starfall.Combat
{
    /// <summary>
    /// Spawns waves of enemies at the spawn points once StartWaves() is called (e.g. from the weapon
    /// locker's OnRepaired). The next wave starts when every enemy of the current one is dead.
    /// A ParticleSystem / SfxEmitter under a spawn point plays when an enemy appears there (e.g. a hatch
    /// bursting open). ResetWaves() removes the living enemies so the encounter can start over.
    /// </summary>
    public class WaveSpawner : MonoBehaviour
    {
        private const float NAVMESH_SNAP_DISTANCE = 3f;
        private const float SPAWN_JITTER = 1.2f;

        [SerializeField] private AlienEnemy alienPrefab;
        [SerializeField] private Transform[] spawnPoints = Array.Empty<Transform>();
        [SerializeField] private int[] waveSizes = { 3, 5, 7 };
        [SerializeField] private float firstWaveDelay = 2.5f;
        [SerializeField] private float timeBetweenWaves = 4f;
        [SerializeField] private float spawnInterval = 0.9f;
        [Tooltip("Health restored to the player after each cleared wave.")]
        [SerializeField] private float healOnWaveCleared = 30f;
        [SerializeField] private string playerTag = "Player";
        [Tooltip("Second line of the AREA SECURE banner when every wave is cleared.")]
        [SerializeField] private string clearedMessage = "The exit door is open";

        public UnityEvent OnAllWavesCleared = new UnityEvent();

        /// <summary>(wave number starting at 1, wave count)</summary>
        public event Action<int, int> WaveStarted;
        public event Action<int, int> WaveCleared;
        public event Action AllWavesCleared;

        public bool HasStarted { get; private set; }
        public bool IsCleared { get; private set; }
        public int AliveCount { get; private set; }
        public int WaveCount => waveSizes.Length;
        public string ClearedMessage => clearedMessage;

        private Health player;
        private readonly List<AlienEnemy> alive = new List<AlienEnemy>();
        private Coroutine routine;

        private void Awake()
        {
            var playerGo = GameObject.FindWithTag(playerTag);
            if (playerGo != null) player = playerGo.GetComponentInParent<Health>();
            if (alienPrefab == null) Debug.LogError("WaveSpawner has no alien prefab.", this);
            if (spawnPoints.Length == 0) Debug.LogError("WaveSpawner has no spawn points.", this);
        }

        public void StartWaves()
        {
            if (HasStarted || alienPrefab == null || spawnPoints.Length == 0) return;
            HasStarted = true;
            routine = StartCoroutine(RunWaves());
        }

        /// <summary>Stops the waves and removes every living enemy; StartWaves() can run again.</summary>
        public void ResetWaves()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            foreach (var enemy in alive.ToArray())
            {
                if (enemy != null) Destroy(enemy.gameObject);
            }
            alive.Clear();
            AliveCount = 0;
            HasStarted = false;
            IsCleared = false;
        }

        private bool PlayerIsDead => player != null && player.IsDead;

        private IEnumerator RunWaves()
        {
            yield return new WaitForSeconds(firstWaveDelay);

            for (int wave = 0; wave < waveSizes.Length; wave++)
            {
                WaveStarted?.Invoke(wave + 1, waveSizes.Length);
                for (int i = 0; i < waveSizes[wave]; i++)
                {
                    if (PlayerIsDead) yield break;
                    Spawn(spawnPoints[i % spawnPoints.Length]);
                    yield return new WaitForSeconds(spawnInterval);
                }

                yield return new WaitUntil(() => AliveCount == 0 || PlayerIsDead);
                if (PlayerIsDead) yield break;

                if (player != null) player.Heal(healOnWaveCleared);
                WaveCleared?.Invoke(wave + 1, waveSizes.Length);
                if (wave < waveSizes.Length - 1) yield return new WaitForSeconds(timeBetweenWaves);
            }

            IsCleared = true;
            AllWavesCleared?.Invoke();
            OnAllWavesCleared.Invoke();
        }

        private void Spawn(Transform point)
        {
            var jitter = UnityEngine.Random.insideUnitCircle * SPAWN_JITTER;
            var position = point.position + new Vector3(jitter.x, 0f, jitter.y);
            if (NavMesh.SamplePosition(position, out var navHit, NAVMESH_SNAP_DISTANCE, NavMesh.AllAreas))
            {
                position = navHit.position;
            }
            else
            {
                Debug.LogWarning($"Spawn point '{point.name}' is not near the NavMesh.", point);
            }

            var enemy = Instantiate(alienPrefab, position, point.rotation);
            AliveCount++;
            alive.Add(enemy);
            enemy.GetComponent<Health>().Died += () =>
            {
                AliveCount--;
                alive.Remove(enemy);
            };

            var burst = point.GetComponentInChildren<ParticleSystem>();
            if (burst != null) burst.Play();
            var sound = point.GetComponentInChildren<Devices.SfxEmitter>();
            if (sound != null) sound.Play();
        }
    }
}

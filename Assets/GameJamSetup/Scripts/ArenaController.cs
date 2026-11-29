
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ArenaController : MonoBehaviour
{
    private enum ArenaState
    {
        Waiting,
        ClosingGates,
        Countdown,
        Fighting,
        OpeningGates,
        Cleared
    }

    [Header("Player")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("Drag the player's movement component here.")]
    [SerializeField] private Behaviour playerMovement;

    [Header("Gates")]
    [SerializeField] private List<ArenaGate> gates =
        new List<ArenaGate>();

    [Header("Wave Setup")]
    [SerializeField] private List<ArenaWave> waves =
        new List<ArenaWave>();

    [Header("Persistence")]
    [Tooltip("Unique save key for this arena. Once completed, its waves will not run again.")]
    [SerializeField] private string completionSaveKey;

    [Header("Timing")]
    [SerializeField, Min(0f)]
    private float delayBeforeFirstWave = 5f;

    [SerializeField, Min(0f)]
    private float delayBetweenEnemySpawns = 2f;

    [SerializeField, Min(0f)]
    private float delayBetweenWaves = 1.5f;

    private ArenaState state = ArenaState.Waiting;
    private readonly HashSet<ArenaEnemy> activeEnemies =
        new HashSet<ArenaEnemy>();

    private int livingEnemies;
    private int successfullySpawnedThisWave;
    private bool currentWaveHasInvalidConfiguration;
    private bool encounterStarted;
    private bool movementWasEnabled;
    private bool movementLocked;
    private HeroKnight stagedHero;

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(completionSaveKey))
            completionSaveKey = WorldSaveKey.For(transform, "arena-cleared");

        if (GameSession.HasCompletedEvent(completionSaveKey))
        {
            encounterStarted = true;
            state = ArenaState.Cleared;
        }
    }

    private void Start()
    {
        if (state != ArenaState.Cleared) return;
        foreach (ArenaGate gate in gates)
            if (gate != null) gate.OpenGate();
    }

    public void TryStartArena(Collider2D other)
    {
        if (encounterStarted || state != ArenaState.Waiting)
            return;

        if (other == null || !other.CompareTag(playerTag))
            return;

        // Reusable arena prefabs cannot reference a scene's player. Resolve only
        // the player that entered this trigger, preserving explicit assignments.
        if (playerMovement == null)
        {
            playerMovement = other.GetComponentInParent<HeroKnight>();
            if (playerMovement == null && other.attachedRigidbody != null)
                playerMovement = other.attachedRigidbody.GetComponentInChildren<HeroKnight>();
        }

        encounterStarted = true;
        StartCoroutine(RunArena());
    }

    private IEnumerator RunArena()
    {
        if (waves == null || waves.Count == 0)
        {
            Debug.LogError(
                $"Arena '{name}' has no configured waves and cannot start.",
                this
            );
            yield break;
        }

        LockPlayer();

        state = ArenaState.ClosingGates;
        GameSession.Instance?.BeginArenaMusic(this);

        foreach (ArenaGate gate in gates)
        {
            if (gate != null)
                gate.CloseGate();
        }

        // Wait for the slowest gate to finish closing.
        yield return new WaitForSeconds(GetGateDuration());

        // Gate movement is finished, so restore control for the countdown.
        if (Camera.main != null) Camera.main.GetComponent<CameraFollow>()?.ShakeCamera();
        UnlockPlayer();

        // Give the player five seconds before the first enemy.
        state = ArenaState.Countdown;
        yield return new WaitForSeconds(delayBeforeFirstWave);

        for (int waveIndex = 0; waveIndex < waves.Count; waveIndex++)
        {
            ArenaWave wave = waves[waveIndex];

            if (wave == null)
            {
                Debug.LogError(
                    $"Arena '{name}' cannot continue because wave {waveIndex + 1} is null. Gates will remain closed.",
                    this
                );
                UnlockPlayer();
                yield break;
            }

            state = ArenaState.Fighting;

            Debug.Log(
                $"Arena '{name}': Starting wave " +
                $"{waveIndex + 1}/{waves.Count}: {wave.waveName}",
                this
            );

            yield return StartCoroutine(SpawnWave(wave));

            // Do not start the next wave until every enemy
            // in the current wave has been defeated.
            while (livingEnemies > 0)
                yield return null;

            if (currentWaveHasInvalidConfiguration ||
                successfullySpawnedThisWave == 0)
            {
                Debug.LogError(
                    $"Arena '{name}' stopped after wave {waveIndex + 1} because its configuration is invalid. " +
                    "The encounter was not marked cleared and its gates will remain closed.",
                    this
                );
                UnlockPlayer();
                yield break;
            }

            if (waveIndex < waves.Count - 1 &&
                delayBetweenWaves > 0f)
            {
                yield return new WaitForSeconds(delayBetweenWaves);
            }
        }

        // Persist immediately after the final valid wave is defeated. This is
        // intentionally before the opening animation so checkpoint restart
        // cannot replay an already-cleared arena.
        GameSession.CompleteEvent(completionSaveKey);
        GameSession.Instance?.EndArenaMusic(this);
        state = ArenaState.OpeningGates;

        foreach (ArenaGate gate in gates)
        {
            if (gate != null)
                gate.OpenGate();
        }

        // Wait until the gates have completely disappeared.
        yield return new WaitForSeconds(GetGateDuration());

        UnlockPlayer();

        state = ArenaState.Cleared;
        Debug.Log($"Arena '{name}' cleared!", this);
    }

    private IEnumerator SpawnWave(ArenaWave wave)
    {
        successfullySpawnedThisWave = 0;
        currentWaveHasInvalidConfiguration = false;

        if (wave.enemies == null)
        {
            currentWaveHasInvalidConfiguration = true;
            yield break;
        }

        // Inspector list order determines spawn order.
        foreach (ArenaSpawnEntry entry in wave.enemies)
        {
            if (entry == null ||
                entry.enemyPrefab == null ||
                entry.spawnPoint == null)
            {
                Debug.LogWarning(
                    $"Arena '{name}' has an incomplete spawn entry.",
                    this
                );
                currentWaveHasInvalidConfiguration = true;
                continue;
            }

            int count = Mathf.Max(1, entry.count);

            for (int i = 0; i < count; i++)
            {
                GameObject enemyObject = Instantiate(
                    entry.enemyPrefab,
                    entry.spawnPoint.position,
                    entry.spawnPoint.rotation
                );

                ArenaEnemy arenaEnemy =
                    enemyObject.GetComponent<ArenaEnemy>();

                if (arenaEnemy == null)
                {
                    Debug.LogError(
                        $"Enemy prefab '{entry.enemyPrefab.name}' " +
                        "needs an ArenaEnemy component.",
                        enemyObject
                    );

                    currentWaveHasInvalidConfiguration = true;
                    Destroy(enemyObject);
                }
                else
                {
                    arenaEnemy.Initialize(this);
                    activeEnemies.Add(arenaEnemy);
                    livingEnemies++;
                    successfullySpawnedThisWave++;

                    Debug.Log(
                        $"Spawned {entry.enemyPrefab.name} " +
                        $"({i + 1}/{count})",
                        enemyObject
                    );
                }

                // Delay between consecutive spawn attempts,
                // including different enemy types.
                if (delayBetweenEnemySpawns > 0f)
                    yield return new WaitForSeconds(
                        delayBetweenEnemySpawns);
            }
        }
    }

    public void NotifyEnemyDefeated(ArenaEnemy enemy)
    {
        if (enemy == null)
            return;

        // Prevent the same enemy being counted twice.
        if (!activeEnemies.Remove(enemy))
            return;

        livingEnemies = Mathf.Max(0, livingEnemies - 1);
    }

    private float GetGateDuration()
    {
        float longest = 0f;

        foreach (ArenaGate gate in gates)
        {
            if (gate != null)
            {
                longest = Mathf.Max(
                    longest,
                    gate.MoveDuration
                );
            }
        }

        return longest;
    }

    private void LockPlayer()
    {
        if (playerMovement == null)
        {
            Debug.LogWarning(
                "Arena: Assign the player's movement component " +
                "to Player Movement.",
                this
            );
            return;
        }

        // Keep HeroKnight updating physics and animation while arena input is locked.
        if (playerMovement is HeroKnight hero)
        {
            stagedHero = hero;
            movementLocked = true;
            hero.SetArenaMovementLocked(true);
            return;
        }

        movementWasEnabled = playerMovement.enabled;
        movementLocked = true;
        playerMovement.enabled = false;
    }

    private void UnlockPlayer()
    {
        if (!movementLocked) return;
        movementLocked = false;
        if (stagedHero != null)
        {
            stagedHero.SetArenaMovementLocked(false);
            stagedHero = null;
        }
        else if (playerMovement != null)
            playerMovement.enabled = movementWasEnabled;
    }

    private void OnDisable()
    {
        GameSession.Instance?.EndArenaMusic(this);
        StopAllCoroutines();
        UnlockPlayer();
    }
}

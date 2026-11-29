using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(HeroKnight), typeof(HeroKnightCombat))]
public class PlayerGravestoneRespawn : MonoBehaviour
{
    [Min(0f)] public float respawnDelay = 1f;
    [Min(0f)] public float invincibilityAfterRespawn = 1f;

    private HeroKnight hero;
    private HeroKnightCombat combat;
    private HealthSystem health;
    private Vector3 startingPosition;
    private Coroutine respawnRoutine;
    private static bool respawnAfterSceneReload;
    private static Vector3 pendingRespawnPosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearPendingRespawn()
    {
        respawnAfterSceneReload = false;
    }

    private void Awake()
    {
        hero = GetComponent<HeroKnight>();
        combat = GetComponent<HeroKnightCombat>();
        startingPosition = transform.position;
    }

    private void Start()
    {
        if (!respawnAfterSceneReload)
            return;

        respawnAfterSceneReload = false;
        Vector3 destination = pendingRespawnPosition;
        destination.z = startingPosition.z;
        transform.position = destination;
        GetComponent<Rigidbody2D>().position = destination;
        StartCoroutine(RestoreAfterSceneReload(destination));
    }

    private IEnumerator RestoreAfterSceneReload(Vector3 destination)
    {
        // HeroKnight initializes its Rigidbody2D and Animator in Start.
        yield return null;
        health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        if (health != null)
        {
            health.HealDamage(health.maxHitPoint - health.hitPoint);
            health.RestoreMana(health.maxManaPoint - health.manaPoint);
        }

        hero.Respawn(destination);
        ScreenArchetypeStrike special = GetComponent<ScreenArchetypeStrike>();
        if (special != null)
            special.ResetCooldownAfterRespawn();
        combat.ResetAfterRespawn(invincibilityAfterRespawn);
    }

    public void BeginRespawn()
    {
        if (respawnRoutine == null)
            respawnRoutine = StartCoroutine(RespawnAfterDeath());
    }

    public bool QueueRestartFromCheckpoint()
    {
        pendingRespawnPosition = CheckpointProgress.TryGetCurrent(SceneManager.GetActiveScene().name, out Vector3 saved)
            ? saved : startingPosition;
        pendingRespawnPosition.z = startingPosition.z;
        respawnAfterSceneReload = true;
        return true;
    }

    public static bool QueueSavedCheckpointForScene(string sceneName)
    {
        if (!CheckpointProgress.TryGetCurrent(sceneName, out Vector3 saved)) return false;
        pendingRespawnPosition = saved;
        respawnAfterSceneReload = true;
        return true;
    }

    private IEnumerator RespawnAfterDeath()
    {
        yield return new WaitForSeconds(respawnDelay);

        Vector3 destination = CheckpointProgress.TryGetCurrent(SceneManager.GetActiveScene().name, out Vector3 saved)
            ? saved : startingPosition;
        destination.z = startingPosition.z;

        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.buildIndex < 0)
        {
            Debug.LogError("The current level must be enabled in Build Settings to reset on death.", this);
            respawnRoutine = null;
            yield break;
        }

        pendingRespawnPosition = destination;
        respawnAfterSceneReload = true;
        SceneManager.LoadScene(activeScene.buildIndex);
    }
}

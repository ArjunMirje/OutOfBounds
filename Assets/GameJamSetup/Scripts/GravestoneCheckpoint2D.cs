using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class GravestoneCheckpoint2D : MonoBehaviour
{
    [Header("Interaction")]
    [Min(0.25f)] public float detectionRange = 2.5f;
    [Tooltip("Seconds to fill an empty health or mana globe while G is held.")]
    [Min(0.1f)] public float holdSeconds = 1.5f;
    [Tooltip("Seconds for the already-full confirmation to fade after a fresh refill-key press.")]
    [Min(0.1f)] public float fullVitalsNoticeDuration = 5f;

    [Header("Appearance and respawn")]
    public Color unavailableColor = new Color(0.947f, 0.434f, 0.434f, 1f);
    public Color activatedColor = new Color(0.45f, 0.72f, 1f, 1f);
    public Color currentColor = new Color(1f, 0.78f, 0.28f, 1f);
    [Range(0f, 1f)] public float currentPulseAmount = 0.22f;
    [Min(0f)] public float currentPulseSpeed = 3f;
    public Vector2 respawnOffset;

    [Header("Sound effects - assign clips in the Inspector")]
    public AudioClip activationSfx;
    public AudioClip refillCompleteSfx;

    private SpriteRenderer sprite;
    private AudioSource audioSource;
    private HeroKnightCombat player;
    private HealthSystem health;
    private bool activated;
    private bool current;
    private string checkpointId;

    public bool IsActivated => activated;
    public bool IsCurrent => current;
    public float FullVitalsNoticeStartedAt { get; private set; } = float.NegativeInfinity;
    public string RefillKeyLabel => GameControls.Display(GameAction.Checkpoint);
    public string InteractKeyLabel => GameControls.Display(GameAction.Interact);
    public Vector3 RespawnPosition => transform.position + new Vector3(respawnOffset.x, respawnOffset.y, 0f);

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        checkpointId = WorldSaveKey.For(transform, "checkpoint");
        RefreshFromSave();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    private void Update()
    {
        UpdateAppearance();
        if (GameSession.InputBlocked) return;
        if (player == null)
            player = FindFirstObjectByType<HeroKnightCombat>();
        if (health == null)
            health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        if (player == null || player.IsDead || health == null ||
            FindNearest(player.transform.position) != this ||
            Vector2.Distance(player.transform.position, transform.position) > detectionRange)
        {
            return;
        }

        bool alreadyFull = health.hitPoint >= health.maxHitPoint &&
            health.manaPoint >= health.maxManaPoint;
        if (!alreadyFull)
            FullVitalsNoticeStartedAt = float.NegativeInfinity;

        if (GameControls.Down(GameAction.Interact) && !current)
        {
            CheckpointProgress.ActivateAndSelect(checkpointId, gameObject.scene.name, RespawnPosition);
            RefreshAllCheckpoints();
            PlaySound(activationSfx);
        }

        if (!activated || !GameControls.Held(GameAction.Checkpoint))
            return;

        // A continued hold that just completed a refill must not display or
        // repeatedly restart this confirmation. Require a new press while full.
        if (current && alreadyFull && GameControls.Down(GameAction.Checkpoint))
            FullVitalsNoticeStartedAt = Time.time;

        RefillAtGravestone(Time.deltaTime);
    }

    private void RefreshFromSave()
    {
        activated = CheckpointProgress.IsActivated(checkpointId);
        current = CheckpointProgress.IsCurrent(checkpointId);
        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        if (sprite == null) return;
        if (!activated) sprite.color = unavailableColor;
        else if (!current) sprite.color = activatedColor;
        else
        {
            float pulse = (Mathf.Sin(Time.unscaledTime * currentPulseSpeed) + 1f) * 0.5f * currentPulseAmount;
            sprite.color = Color.Lerp(currentColor, Color.white, pulse);
        }
    }

    private static void RefreshAllCheckpoints()
    {
        foreach (GravestoneCheckpoint2D grave in FindObjectsByType<GravestoneCheckpoint2D>(FindObjectsSortMode.None))
            grave.RefreshFromSave();
    }

    private void RefillAtGravestone(float elapsedSeconds)
    {
        bool neededRefill = health.hitPoint < health.maxHitPoint ||
            health.manaPoint < health.maxManaPoint;
        float fillFraction = elapsedSeconds / holdSeconds;
        if (health.hitPoint < health.maxHitPoint)
            health.HealDamage(Mathf.Min(health.maxHitPoint - health.hitPoint,
                health.maxHitPoint * fillFraction));
        if (health.manaPoint < health.maxManaPoint)
            health.RestoreMana(Mathf.Min(health.maxManaPoint - health.manaPoint,
                health.maxManaPoint * fillFraction));
        if (neededRefill && health.hitPoint >= health.maxHitPoint &&
            health.manaPoint >= health.maxManaPoint)
            PlaySound(refillCompleteSfx);
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip, GameAudio.SfxVolume);
    }

    public static GravestoneCheckpoint2D FindNearest(Vector3 position)
    {
        GravestoneCheckpoint2D nearest = null;
        float bestDistance = float.PositiveInfinity;
        foreach (GravestoneCheckpoint2D grave in FindObjectsByType<GravestoneCheckpoint2D>(FindObjectsSortMode.None))
        {
            float distance = (grave.transform.position - position).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                nearest = grave;
            }
        }
        return nearest;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(RespawnPosition, 0.15f);
    }
}

public static class CheckpointProgress
{
    public static bool IsActivated(string id)
    {
        return !string.IsNullOrEmpty(id) && GameSaveStore.TryRead(out GameSaveData save) &&
            save.activatedCheckpoints.Contains(id);
    }

    public static bool IsCurrent(string id)
    {
        return !string.IsNullOrEmpty(id) && GameSaveStore.TryRead(out GameSaveData save) &&
            save.hasCheckpoint && save.currentCheckpointId == id;
    }

    public static void ActivateAndSelect(string id, string sceneName, Vector3 position)
    {
        if (string.IsNullOrEmpty(id)) return;
        GameSaveStore.TryRead(out GameSaveData save);
        if (!save.activatedCheckpoints.Contains(id)) save.activatedCheckpoints.Add(id);
        save.hasCheckpoint = true;
        save.currentCheckpointId = id;
        save.checkpointScene = sceneName ?? string.Empty;
        save.checkpointPosition = position;
        save.scene = save.checkpointScene;
        GameSaveStore.Write(save);
    }

    public static bool TryGetCurrent(string sceneName, out Vector3 position)
    {
        position = Vector3.zero;
        if (!GameSaveStore.TryRead(out GameSaveData save) || !save.hasCheckpoint ||
            save.checkpointScene != sceneName)
            return false;
        position = save.checkpointPosition;
        return true;
    }

    public static bool TryGetCurrentScene(out string sceneName)
    {
        sceneName = string.Empty;
        if (!GameSaveStore.TryRead(out GameSaveData save) || !save.hasCheckpoint ||
            string.IsNullOrEmpty(save.checkpointScene))
            return false;
        sceneName = save.checkpointScene;
        return true;
    }
}

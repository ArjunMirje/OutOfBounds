using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(Collider2D))]
public class HeartGoal : MonoBehaviour
{
    [Header("Goal")]
    [SerializeField, Min(1f)] private float maxHealth = 5f;
    [TextArea(1, 3)] public string[] dialogueLines =
    {
        "I HEAR YOU.",
        "COME CLOSER.",
        "BREAK THE CYCLE."
    };
    [Min(0.5f)] public float secondsPerLine = 3f;
    public GameObject dialoguePanel;
    public TMP_Text dialogueText;
    public HeartVictorySequence victorySequence;

    [Header("Hit feedback")]
    public Color flashColor = new Color(1f, 0.25f, 0.35f, 1f);
    [Min(0.01f)] public float flashSeconds = 0.16f;
    [Min(1f)] public float hitPulseScale = 1.1f;
    public GameObject hitEffectPrefab;
    [Min(0.01f)] public float hitEffectLifetime = 0.5f;

    [Header("Sound effects")]
    [Tooltip("Played once after the opening dialogue, then once at a random time inside every heartbeat interval.")]
    public AudioClip heartbeatSfx;
    [Min(1f)] public float heartbeatInterval = 120f;
    [Tooltip("How long each heartbeat burst is allowed to play.")]
    [Min(0.1f)] public float heartbeatDuration = 6f;
    [Tooltip("Keeps the special heartbeat burst that plays immediately after the opening dialogue.")]
    public bool playHeartbeatAfterOpeningDialogue = true;
    public AudioClip hitSfx;
    public AudioClip deathSfx;

    private SpriteRenderer spriteRenderer;
    private Collider2D hitCollider;
    private AudioSource audioSource;
    private AudioSource heartbeatAudioSource;
    private Canvas dialogueCanvas;
    private Vector3 originalScale;
    private Color originalColor;
    private Coroutine hitFeedback;
    private Coroutine dialogueRoutine;
    private Coroutine heartbeatRoutine;
    private Coroutine heartbeatPlaybackRoutine;
    private float health;
    private bool dead;
    private bool heartbeatStarted;
    private readonly HashSet<Collider2D> playerContacts = new HashSet<Collider2D>();

    public float Health => health;
    public bool IsDead => dead;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        hitCollider = GetComponent<Collider2D>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource != null)
        {
            if (heartbeatSfx == null) heartbeatSfx = audioSource.clip;
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.Stop();
        }
        CreateHeartbeatAudioSource();
        originalScale = transform.localScale;
        originalColor = spriteRenderer.color;
        health = maxHealth;

        if (dialoguePanel != null)
        {
            dialogueCanvas = dialoguePanel.GetComponentInParent<Canvas>();
            if (dialogueCanvas != null && dialogueCanvas.transform.IsChildOf(transform))
            {
                Vector3 worldPosition = dialogueCanvas.transform.position;
                Vector3 worldScale = dialogueCanvas.transform.lossyScale;
                dialogueCanvas.transform.SetParent(null, false);
                dialogueCanvas.transform.position = worldPosition;
                dialogueCanvas.transform.localScale = worldScale;
            }
        }
        if (dialogueText != null && dialogueLines != null && dialogueLines.Length > 0)
            dialogueText.text = dialogueLines[0];
        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
    }

    private void Start()
    {
        if (FindFirstObjectByType<StartMonologue>() == null)
            BeginHeartbeatSchedule();
    }

    private void OnEnable() => StartMonologue.OpeningDialogueCompleted += BeginHeartbeatSchedule;

    private void OnDisable()
    {
        StartMonologue.OpeningDialogueCompleted -= BeginHeartbeatSchedule;
        playerContacts.Clear();
        HideHeartDialogue();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (dead || other.isTrigger || other.GetComponentInParent<HeroKnight>() == null)
            return;
        playerContacts.Add(other);
        ShowHeartDialogue();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        playerContacts.Remove(other);
        if (playerContacts.Count == 0)
            HideHeartDialogue();
    }

    private void ShowHeartDialogue()
    {
        if (dead || dialoguePanel == null || dialogueText == null ||
            dialogueLines == null || dialogueLines.Length == 0)
            return;

        dialoguePanel.SetActive(true);
        if (dialogueRoutine == null)
            dialogueRoutine = StartCoroutine(CycleDialogue());
    }

    private void HideHeartDialogue()
    {
        if (dialogueRoutine != null)
        {
            StopCoroutine(dialogueRoutine);
            dialogueRoutine = null;
        }
        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
    }

    private void BeginHeartbeatSchedule()
    {
        if (heartbeatStarted || dead) return;
        heartbeatStarted = true;
        if (playHeartbeatAfterOpeningDialogue)
            StartHeartbeatBurst();
        heartbeatRoutine = StartCoroutine(HeartbeatSchedule());
    }

    private IEnumerator HeartbeatSchedule()
    {
        while (!dead)
        {
            float windowDuration = Mathf.Max(1f, heartbeatInterval);
            float latestStart = Mathf.Max(0f, windowDuration - heartbeatDuration);
            float randomStartTime = Random.Range(0f, latestStart);
            float gameplaySeconds = 0f;
            bool playedThisWindow = false;

            while (!dead && gameplaySeconds < windowDuration)
            {
                yield return null;

                bool dialoguePlaying = DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying;
                if (GameSession.InputBlocked || dialoguePlaying)
                    continue;

                gameplaySeconds += Time.deltaTime;
                if (!playedThisWindow && gameplaySeconds >= randomStartTime)
                {
                    playedThisWindow = true;
                    StartHeartbeatBurst();
                }
            }
        }
    }

    private void CreateHeartbeatAudioSource()
    {
        heartbeatAudioSource = gameObject.AddComponent<AudioSource>();
        heartbeatAudioSource.playOnAwake = false;
        heartbeatAudioSource.loop = true;
        heartbeatAudioSource.clip = heartbeatSfx;

        if (audioSource == null)
            return;

        heartbeatAudioSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
        heartbeatAudioSource.spatialBlend = audioSource.spatialBlend;
        heartbeatAudioSource.panStereo = audioSource.panStereo;
        heartbeatAudioSource.priority = audioSource.priority;
        heartbeatAudioSource.dopplerLevel = audioSource.dopplerLevel;
        heartbeatAudioSource.minDistance = audioSource.minDistance;
        heartbeatAudioSource.maxDistance = audioSource.maxDistance;
        heartbeatAudioSource.rolloffMode = audioSource.rolloffMode;
    }

    private void StartHeartbeatBurst()
    {
        if (dead || heartbeatAudioSource == null || heartbeatSfx == null)
            return;

        if (heartbeatPlaybackRoutine != null)
            StopCoroutine(heartbeatPlaybackRoutine);
        heartbeatPlaybackRoutine = StartCoroutine(PlayHeartbeatBurst());
    }

    private IEnumerator PlayHeartbeatBurst()
    {
        heartbeatAudioSource.Stop();
        heartbeatAudioSource.clip = heartbeatSfx;
        heartbeatAudioSource.volume = GameAudio.SfxVolume;
        heartbeatAudioSource.Play();

        float elapsed = 0f;
        while (!dead && elapsed < heartbeatDuration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        heartbeatAudioSource.Stop();
        heartbeatPlaybackRoutine = null;
    }

    private IEnumerator CycleDialogue()
    {
        int lineIndex = 0;
        while (!dead)
        {
            dialogueText.text = dialogueLines[lineIndex];
            yield return new WaitForSeconds(secondsPerLine);
            lineIndex = (lineIndex + 1) % dialogueLines.Length;
        }
    }

    public void TakeDamage(float amount)
    {
        if (dead || amount <= 0f)
            return;

        health = Mathf.Max(0f, health - amount);
        if (hitFeedback != null)
            StopCoroutine(hitFeedback);
        hitFeedback = StartCoroutine(PlayHitFeedback());

        if (hitEffectPrefab != null)
        {
            GameObject effect = Instantiate(hitEffectPrefab, hitCollider.bounds.center, Quaternion.identity);
            Destroy(effect, hitEffectLifetime);
        }

        CameraFollow cameraFollow = FindFirstObjectByType<CameraFollow>();
        if (cameraFollow != null)
            cameraFollow.ShakeCamera();

        if (health > 0f)
        {
            if (audioSource != null && hitSfx != null)
            audioSource.PlayOneShot(hitSfx, GameAudio.SfxVolume);
            return;
        }

        dead = true;
        if (heartbeatRoutine != null)
        {
            StopCoroutine(heartbeatRoutine);
            heartbeatRoutine = null;
        }
        if (heartbeatPlaybackRoutine != null)
        {
            StopCoroutine(heartbeatPlaybackRoutine);
            heartbeatPlaybackRoutine = null;
        }
        if (heartbeatAudioSource != null)
            heartbeatAudioSource.Stop();
        hitCollider.enabled = false;
        HideHeartDialogue();
        if (audioSource != null)
        {
            audioSource.Stop();
            if (deathSfx != null)
            audioSource.PlayOneShot(deathSfx, GameAudio.SfxVolume);
        }

        if (victorySequence == null)
            victorySequence = FindFirstObjectByType<HeartVictorySequence>();
        if (victorySequence != null)
            victorySequence.BeginVictory();
        else
            Debug.LogError("HeartGoal needs a HeartVictorySequence in the scene.", this);
    }

    private IEnumerator PlayHitFeedback()
    {
        if (GameAudio.VisualFlashes)
            spriteRenderer.color = flashColor;
        transform.localScale = originalScale * hitPulseScale;
        yield return new WaitForSeconds(flashSeconds);
        spriteRenderer.color = originalColor;
        transform.localScale = originalScale;
        hitFeedback = null;
    }

    private void OnDestroy()
    {
        StartMonologue.OpeningDialogueCompleted -= BeginHeartbeatSchedule;
        if (Application.isPlaying && dialogueCanvas != null)
            Destroy(dialogueCanvas.gameObject);
    }
}

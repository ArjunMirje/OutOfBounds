using TMPro;
using UnityEngine;

[RequireComponent(typeof(TextMeshProUGUI))]
public class GravestonePromptUI : MonoBehaviour
{
    private TextMeshProUGUI label;
    private HeroKnightCombat player;
    private HealthSystem health;
    private float normalAlpha;

    private GravestoneCheckpoint2D promptGrave;
    private string promptText;
    private float promptStartedAt = float.NegativeInfinity;

    private void Awake()
    {
        label = GetComponent<TextMeshProUGUI>();
        normalAlpha = label.alpha;
        label.enabled = false;
    }

    private void LateUpdate()
    {
        label.enabled = false;
        label.alpha = normalAlpha;

        if (GameSession.InputBlocked || (DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying))
            return;
        if (player == null)
            player = FindFirstObjectByType<HeroKnightCombat>();
        if (health == null)
            health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();

        GravestoneCheckpoint2D nearbyGrave = player != null && !player.IsDead
            ? GravestoneCheckpoint2D.FindNearest(player.transform.position) : null;
        bool inRange = nearbyGrave != null &&
            Vector2.Distance(player.transform.position, nearbyGrave.transform.position) <= nearbyGrave.detectionRange;

        UpdateActivationPrompt(nearbyGrave, inRange);

        // Timed confirmations are independent of detection range. Once shown,
        // they always complete their full fade even if Ian immediately runs away.
        if (ShowLatestFullVitalsNotice())
            return;
        if (ShowActivationPrompt())
            return;

        if (!inRange || health == null || !nearbyGrave.IsActivated || !nearbyGrave.IsCurrent)
            return;

        if (health.hitPoint < health.maxHitPoint || health.manaPoint < health.maxManaPoint)
        {
            label.text = $"Hold {nearbyGrave.RefillKeyLabel} to refill health and mana";
            label.enabled = true;
        }
    }

    private void UpdateActivationPrompt(GravestoneCheckpoint2D nearbyGrave, bool inRange)
    {
        if (promptGrave != null)
        {
            float duration = Mathf.Max(0.1f, promptGrave.fullVitalsNoticeDuration);
            bool finished = Time.time - promptStartedAt >= duration;
            bool stillAtPromptGrave = inRange && nearbyGrave == promptGrave;
            if (finished && !stillAtPromptGrave)
                ClearActivationPrompt();
        }

        bool needsPrompt = inRange && nearbyGrave != null &&
            (!nearbyGrave.IsActivated || !nearbyGrave.IsCurrent);
        if (!needsPrompt || promptGrave != null)
            return;

        promptGrave = nearbyGrave;
        promptStartedAt = Time.time;
        promptText = !nearbyGrave.IsActivated
            ? $"Press {nearbyGrave.InteractKeyLabel} to activate checkpoint"
            : $"Press {nearbyGrave.InteractKeyLabel} to set as current checkpoint";
    }

    private bool ShowActivationPrompt()
    {
        if (promptGrave == null)
            return false;

        float duration = Mathf.Max(0.1f, promptGrave.fullVitalsNoticeDuration);
        float elapsed = Time.time - promptStartedAt;
        if (elapsed < 0f || elapsed >= duration)
            return false;

        ShowFadingMessage(promptText, elapsed, duration);
        return true;
    }

    private bool ShowLatestFullVitalsNotice()
    {
        GravestoneCheckpoint2D newestNotice = null;
        float newestStart = float.NegativeInfinity;

        foreach (GravestoneCheckpoint2D grave in
                 FindObjectsByType<GravestoneCheckpoint2D>(FindObjectsSortMode.None))
        {
            float startedAt = grave.FullVitalsNoticeStartedAt;
            float duration = Mathf.Max(0.1f, grave.fullVitalsNoticeDuration);
            float elapsed = Time.time - startedAt;
            if (elapsed < 0f || elapsed >= duration || startedAt <= newestStart)
                continue;
            newestNotice = grave;
            newestStart = startedAt;
        }

        if (newestNotice == null)
            return false;

        float noticeDuration = Mathf.Max(0.1f, newestNotice.fullVitalsNoticeDuration);
        ShowFadingMessage("Current checkpoint - health and mana full",
            Time.time - newestStart, noticeDuration);
        return true;
    }

    private void ShowFadingMessage(string message, float elapsed, float duration)
    {
        label.text = message;
        label.alpha = normalAlpha * (1f - Mathf.Clamp01(elapsed / duration));
        label.enabled = true;
    }

    private void ClearActivationPrompt()
    {
        promptGrave = null;
        promptText = string.Empty;
        promptStartedAt = float.NegativeInfinity;
    }

    private void OnDisable()
    {
        ClearActivationPrompt();
        if (label == null)
            return;
        label.enabled = false;
        label.alpha = normalAlpha;
    }
}
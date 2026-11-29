
using UnityEngine;
using System.Collections.Generic;

public class DialogueTrigger : MonoBehaviour
{
    [TextArea(2, 5)]
    public string[] dialogueLines;

    [Header("Speaker Portrait (Optional)")]
    [Tooltip("Use Ian for the player. Other names automatically use the right portrait slot.")]
    public string speaker;
    public Sprite portrait;
    public DialogueManager.PortraitSide portraitSide = DialogueManager.PortraitSide.Auto;

    public bool triggerOnlyOnce = true;

    private bool hasTriggered = false;
    private string saveKey;
    private bool startedForVisit;
    private readonly HashSet<Collider2D> playerContacts = new HashSet<Collider2D>();
    private void Awake() => saveKey = WorldSaveKey.For(transform, "dialogue");

    void OnTriggerEnter2D(Collider2D other)
    {
        TryStartDialogue(other);
    }


    private void TryStartDialogue(Collider2D other)
    {
        if (other.isTrigger || other.GetComponentInParent<HeroKnight>() == null) return;
        playerContacts.Add(other);
        if (startedForVisit || GameSession.InputBlocked) return;

        if (triggerOnlyOnce && (hasTriggered || GameSession.HasCompletedEvent(saveKey))) return;

        if (DialogueManager.Instance == null ||
            DialogueManager.Instance.IsPlaying) return;

        if (!DialogueManager.Instance.TryStartDialogue(dialogueLines, speaker, portrait, portraitSide)) return;

        hasTriggered = true;
        startedForVisit = true;
        if (triggerOnlyOnce) StartCoroutine(RememberDialogue());
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        playerContacts.Remove(other);
        if (playerContacts.Count == 0)
            startedForVisit = false;
    }

    private void OnDisable()
    {
        playerContacts.Clear();
        startedForVisit = false;
    }

    private System.Collections.IEnumerator RememberDialogue()
    {
        while (DialogueManager.Instance != null && DialogueManager.Instance.IsPlaying) yield return null;
        GameSession.CompleteEvent(saveKey);
    }
}

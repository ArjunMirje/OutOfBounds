using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(BoxCollider2D))]
public class ConversationDialogueTrigger : MonoBehaviour
{
    public event System.Action ConversationStarted;
    public event System.Action ConversationCompleted;
    [Header("Conversation")]
    public DialogueManager.ConversationLine[] conversationLines;
    public bool triggerOnlyOnce = true;

    private bool hasTriggered;
    private bool startedForVisit;
    private readonly HashSet<Collider2D> playerContacts = new HashSet<Collider2D>();

    private void OnValidate()
    {
        BoxCollider2D trigger = GetComponent<BoxCollider2D>();
        if (trigger != null)
            trigger.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryStartConversation(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        BossFightAfterConversation bossIntroduction = GetComponent<BossFightAfterConversation>();
        if (bossIntroduction != null && bossIntroduction.HasSeenIntroductionThisSession)
            TryStartConversation(other);
    }

    private void TryStartConversation(Collider2D other)
    {
        HeroKnight hero = other.GetComponentInParent<HeroKnight>();
        if (other.isTrigger || hero == null)
            return;
        playerContacts.Add(other);
        if (startedForVisit || (triggerOnlyOnce && hasTriggered) || GameSession.InputBlocked)
            return;

        if (DialogueManager.Instance == null)
        {
            Debug.LogWarning("ConversationDialogueTrigger needs a DialogueManager in the scene.", this);
            return;
        }

        BossFightAfterConversation bossIntroduction = GetComponent<BossFightAfterConversation>();
        if (bossIntroduction != null && bossIntroduction.HasSeenIntroductionThisSession)
        {
            // A retry still needs the gate/fight completion callbacks, but no panel.
            // OnTriggerStay retries this once Ian has landed and finished rolling.
            if (DialogueManager.Instance.IsPlaying || !hero.IsReadyForGroundedEvent)
                return;
            hasTriggered = true;
            startedForVisit = true;
            ConversationStarted?.Invoke();
            ConversationCompleted?.Invoke();
            return;
        }

        if (DialogueManager.Instance.StartConversationDialogue(conversationLines,
                () => ConversationCompleted?.Invoke()))
        {
            hasTriggered = true;
            startedForVisit = true;
            ConversationStarted?.Invoke();
        }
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
}

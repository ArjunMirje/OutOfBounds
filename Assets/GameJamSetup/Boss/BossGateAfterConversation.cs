using UnityEngine;

[RequireComponent(typeof(ConversationDialogueTrigger))]
public class BossGateAfterConversation : MonoBehaviour
{
    [Tooltip("The solid BoxCollider2D that closes the boss room. Keep this collider disabled before the conversation.")]
    public BoxCollider2D gateCollider;
    [Tooltip("Optional visual for the gate. Keep it inactive before the conversation.")]
    public GameObject gateVisual;

    private ConversationDialogueTrigger conversation;

    private void Awake()
    {
        conversation = GetComponent<ConversationDialogueTrigger>();
        if (gateCollider != null && gateCollider != GetComponent<BoxCollider2D>())
            gateCollider.enabled = false;
        if (gateVisual != null)
            gateVisual.SetActive(false);
    }

    private void OnEnable()
    {
        conversation.ConversationCompleted += OnConversationCompleted;
    }

    private void OnDisable()
    {
        conversation.ConversationCompleted -= OnConversationCompleted;
    }

    private void OnConversationCompleted()
    {
        CloseGate();
    }

    public bool CloseGate()
    {
        if (gateCollider == null || gateCollider == GetComponent<BoxCollider2D>())
        {
            Debug.LogWarning("Assign a separate boss-room gate collider, not the conversation trigger.", this);
            return false;
        }

        if (gateVisual != null)
            gateVisual.SetActive(true);
        gateCollider.enabled = true;
        return true;
    }
}

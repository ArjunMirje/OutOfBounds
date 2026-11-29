
using UnityEngine;

public class CutsceneDialogue : MonoBehaviour
{
    [TextArea(2, 5)]
    public string[] dialogueLines;

    [Header("Speaker Portrait (Optional)")]
    [Tooltip("Use Ian for the player. Other names automatically use the right portrait slot.")]
    public string speaker;
    public Sprite portrait;
    public DialogueManager.PortraitSide portraitSide = DialogueManager.PortraitSide.Auto;

    public void PlayCutscene()
    {
        if (DialogueManager.Instance != null)
            DialogueManager.Instance.TryStartDialogue(dialogueLines, speaker, portrait, portraitSide);
    }
}

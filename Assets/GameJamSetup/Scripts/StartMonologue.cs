
using System.Collections;
using UnityEngine;

public class StartMonologue : MonoBehaviour
{
    public static event System.Action OpeningDialogueCompleted;
    [TextArea(2, 5)]
    public string[] monologueLines;

    public float startDelay = 0.5f;
    private string saveKey;
    private void Awake() => saveKey = WorldSaveKey.For(transform, "intro");

    IEnumerator Start()
    {
        if (GameSession.HasCompletedEvent(saveKey))
        {
            yield return null;
            OpeningDialogueCompleted?.Invoke();
            yield break;
        }
        yield return new WaitForSeconds(startDelay);
        DialogueManager dialogue = DialogueManager.Instance;
        if (dialogue == null || dialogue.IsPlaying || monologueLines == null || monologueLines.Length == 0)
        {
            OpeningDialogueCompleted?.Invoke();
            yield break;
        }
        dialogue.StartDialogue(monologueLines);
        while (dialogue != null && dialogue.IsPlaying) yield return null;
        GameSession.CompleteEvent(saveKey);
        OpeningDialogueCompleted?.Invoke();
    }
}

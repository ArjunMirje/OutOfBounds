using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Scene-authored choice UI. A selection loads exactly one isolated cinematic scene.</summary>
public class BossEndingChoice : MonoBehaviour
{
    public GameObject choiceRoot;
    public Button killVaelButton, forgiveVaelButton;
    public DialogueManager dialogueManager;
    public string killScene = OpeningCutsceneController.EndingOneScene;
    public string forgiveScene = OpeningCutsceneController.EndingTwoScene;
    public static bool IsChoosing { get; private set; }
    private static string arrivalScene;
    private bool showing, accepted, armed;
    private int shownFrame;
    private float previousTimeScale;
    private bool previousCursor;
    private readonly List<Behaviour> disabledControls = new List<Behaviour>();
    private readonly Dictionary<AudioSource, bool> mutedAudio = new Dictionary<AudioSource, bool>();
    public bool IsArmed => armed;
    public bool HasAccepted => accepted;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { IsChoosing = false; arrivalScene = null; }
    public static bool ConsumeArrival(string scene)
    {
        bool matches = arrivalScene == scene; arrivalScene = null; return matches;
    }
    public static void ClearArrival() => arrivalScene = null;
    public void ShowChoices()
    {
        if (showing || accepted) return;
        if (choiceRoot == null || killVaelButton == null || forgiveVaelButton == null ||
            !Application.CanStreamedLevelBeLoaded(killScene) || !Application.CanStreamedLevelBeLoaded(forgiveScene))
        {
            Debug.LogError("Ending choice references or build scenes are missing. Run GameJam/Endings/Validate Setup.", this);
            return;
        }
        showing = IsChoosing = true; armed = false; shownFrame = Time.frameCount;
        previousTimeScale = Time.timeScale; previousCursor = Cursor.visible;
        Time.timeScale = 0f; Cursor.visible = true;
        if (dialogueManager != null && dialogueManager.dialoguePanel != null) dialogueManager.dialoguePanel.SetActive(false);
        foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (behaviour is HeroKnight || behaviour is HeroKnightCombat || behaviour is ScreenArchetypeStrike ||
                behaviour is DialogueManager || behaviour is ConversationDialogueTrigger || behaviour is DialogueTrigger)
            {
                if (behaviour.enabled) { disabledControls.Add(behaviour); behaviour.enabled = false; }
            }
        }
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        { mutedAudio[source] = source.mute; source.mute = true; }
        killVaelButton.interactable = forgiveVaelButton.interactable = false;
        choiceRoot.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }
    private bool SelectionHeld() => Input.GetKey(KeyCode.Alpha1) || Input.GetKey(KeyCode.Alpha2) ||
        Input.GetKey(KeyCode.Keypad1) || Input.GetKey(KeyCode.Keypad2) || Input.GetMouseButton(0) ||
        GameControls.Held(GameAction.Dialogue) || Input.GetButton("Submit");
    private void Update()
    {
        if (!showing || accepted) return;
        if (!armed)
        {
            if (Time.frameCount > shownFrame + 1 && !SelectionHeld())
            {
                armed = true;
                killVaelButton.interactable = forgiveVaelButton.interactable = true;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(killVaelButton.gameObject);
            }
            return;
        }
        bool kill = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        bool forgive = Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
        if (kill && forgive) { armed = false; killVaelButton.interactable = forgiveVaelButton.interactable = false; return; }
        if (kill) KillVael(); else if (forgive) ForgiveVael();
    }
    public void KillVael() => SelectEnding(killScene);
    public void ForgiveVael() => SelectEnding(forgiveScene);
    private void SelectEnding(string destination)
    {
        if (!showing || accepted || !armed) return;
        accepted = true; armed = false;
        killVaelButton.interactable = forgiveVaelButton.interactable = false;
        choiceRoot.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        arrivalScene = destination;
        if (GameSession.Instance != null) GameSession.Instance.LoadGameplayScene(destination);
        else SceneManager.LoadScene(destination);
    }
    private void LateUpdate() { if (showing) Time.timeScale = 0f; }
    private void OnDisable()
    {
        if (!showing) return;
        showing = IsChoosing = false;
        if (choiceRoot != null) choiceRoot.SetActive(false);
        foreach (var behaviour in disabledControls) if (behaviour != null) behaviour.enabled = true;
        disabledControls.Clear();
        foreach (var entry in mutedAudio) if (entry.Key != null) entry.Key.mute = entry.Value;
        mutedAudio.Clear();
        if (GameSession.Instance == null || !GameSession.Instance.IsLoading) Time.timeScale = previousTimeScale;
        Cursor.visible = previousCursor;
    }
}


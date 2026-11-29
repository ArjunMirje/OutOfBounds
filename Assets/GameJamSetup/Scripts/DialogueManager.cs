using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class DialogueManager : MonoBehaviour
{
    public enum PortraitSide
    {
        Auto,
        Left,
        Right
    }

    [Serializable]
    public sealed class ConversationLine
    {
        public string speaker;
        public Sprite portrait;
        [Tooltip("Auto puts Ian on the left and every other speaker on the right.")]
        public PortraitSide portraitSide = PortraitSide.Auto;
        [TextArea(2, 6)] public string text;
    }

    public static DialogueManager Instance { get; private set; }

    [Header("UI")]
    public GameObject dialoguePanel;
    public TMP_Text dialogueText;
    public TMP_Text speakerNameText;
    [Tooltip("Legacy portrait reference. New conversations use the left and right portrait slots below.")]
    public Image speakerPortrait;
    public GameObject speakerInfoGroup;

    [Header("Universal Portrait Layout")]
    [Tooltip("Ian's portrait slot on the left. If empty, it is found or created automatically.")]
    public Image leftSpeakerPortrait;
    [Tooltip("Vael and every other character use this slot on the right. If empty, it is found or created automatically.")]
    public Image rightSpeakerPortrait;
    [Tooltip("Speaker name which is automatically treated as the player/left-side speaker.")]
    public string playerSpeakerName = "Ian";
    [Tooltip("Optional additional speaker names that should also appear on the left.")]
    public string[] additionalLeftSpeakerNames = Array.Empty<string>();
    [Tooltip("Used only when a scene does not already contain an Ian portrait object.")]
    public Vector2 generatedLeftPortraitPosition = new Vector2(-304.3081f, 130.9169f);
    [Tooltip("Used only when a scene does not already contain an NPC portrait object.")]
    public Vector2 generatedRightPortraitPosition = new Vector2(304.3081f, 130.9169f);
    [Tooltip("Size of portrait slots generated for scenes that do not already have them.")]
    public Vector2 generatedPortraitSize = new Vector2(160f, 160f);

    [Header("Typing Settings")]
    [Min(0f)] public float typingSpeed = 0.03f;

    [Header("Player Movement")]
    public Behaviour[] movementScripts;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip panelOpenSFX;
    public AudioClip panelCloseSFX;
    public AudioClip[] typingSFX;
    [Min(1)] public int soundEveryXCharacters = 3;
    [Range(0f, 1f)] public float panelVolume = 0.8f;
    [Range(0f, 1f)] public float typingVolume = 0.2f;
    [Range(0.1f, 3f)] public float minPitch = 0.95f;
    [Range(0.1f, 3f)] public float maxPitch = 1.05f;

    private ConversationLine[] lines = Array.Empty<ConversationLine>();
    private int currentLine;
    private bool isTyping;
    private Coroutine typingCoroutine;
    private Action completionCallback;
    private Coroutine pendingStartCoroutine;
    private bool conversationStarted;
    private float nextAdvanceAllowedAt;
    private HeroKnight conversationHero;
    private readonly List<Behaviour> conversationControls = new List<Behaviour>();
    private Rigidbody2D conversationBody;
    private RigidbodyConstraints2D originalBodyConstraints;
    private bool createdConversationUI;
    private RectTransform dialogueTextRect;
    private Vector2 originalDialogueTextPosition;
    private Vector2 originalDialogueTextSize;

    public bool IsPlaying { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Multiple DialogueManager components were found. The newer duplicate was disabled.", this);
            enabled = false;
            return;
        }
        Instance = this;
        ResolveSceneUIReferences();
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        HideDialogueImmediate();
    }

    private void Update()
    {
        if (!IsPlaying || !conversationStarted || GameSession.InputBlocked ||
            Time.unscaledTime < nextAdvanceAllowedAt || !AdvancePressed())
            return;

        nextAdvanceAllowedAt = Time.unscaledTime + 0.12f;
        if (isTyping)
            CompleteTyping();
        else
            NextLine();
    }

    public void StartDialogue(string[] newLines)
    {
        TryStartDialogue(newLines);
    }

    public bool TryStartDialogue(string[] newLines)
    {
        return TryStartDialogue(newLines, string.Empty, null, PortraitSide.Auto);
    }

    public bool TryStartDialogue(string[] newLines, string speaker, Sprite portrait,
        PortraitSide portraitSide = PortraitSide.Auto)
    {
        if (newLines == null || newLines.Length == 0)
            return false;
        var conversation = new ConversationLine[newLines.Length];
        for (int i = 0; i < newLines.Length; i++)
            conversation[i] = new ConversationLine
            {
                speaker = speaker,
                portrait = portrait,
                portraitSide = portraitSide,
                text = newLines[i]
            };
        return StartConversationDialogue(conversation, null);
    }

    public bool StartConversationDialogue(ConversationLine[] newLines, Action onCompleted = null)
    {
        if (IsPlaying || newLines == null || newLines.Length == 0)
            return false;

        EnsureConversationUI();
        if (dialoguePanel == null || dialogueText == null)
            return false;

        lines = newLines;
        currentLine = 0;
        completionCallback = onCompleted;
        IsPlaying = true;
        pendingStartCoroutine = StartCoroutine(BeginWhenPlayerIsGrounded());
        return true;
    }

    private IEnumerator BeginWhenPlayerIsGrounded()
    {
        // Reserving the conversation must not freeze a jump/roll before it ends.
        yield return null;
        while (IsPlaying)
        {
            HeroKnight hero = FindFirstObjectByType<HeroKnight>();
            if (!GameSession.InputBlocked && Time.timeScale > 0f &&
                (hero == null || hero.IsReadyForGroundedEvent))
                break;
            yield return null;
        }
        pendingStartCoroutine = null;
        if (!IsPlaying)
            yield break;
        conversationStarted = true;
        dialoguePanel.SetActive(true);
        dialogueText.gameObject.SetActive(true);
        SetConversationTextLayout(true);
        LockConversationControls();
        PlayOneShot(panelOpenSFX, panelVolume);
        ShowLine();
    }

    private void ShowLine()
    {
        if (currentLine < 0 || currentLine >= lines.Length)
        {
            EndDialogue();
            return;
        }
        ConversationLine line = lines[currentLine] ?? new ConversationLine();
        nextAdvanceAllowedAt = Mathf.Max(nextAdvanceAllowedAt, Time.unscaledTime + 0.12f);
        UpdateSpeaker(line);
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);
        typingCoroutine = StartCoroutine(TypeLine(line.text ?? string.Empty));
    }

    private IEnumerator TypeLine(string text)
    {
        isTyping = true;
        dialogueText.text = string.Empty;
        for (int i = 0; i < text.Length; i++)
        {
            dialogueText.text += text[i];
            if (i % Mathf.Max(1, soundEveryXCharacters) == 0)
                PlayTypingSound();
            if (typingSpeed > 0f)
                yield return new WaitForSecondsRealtime(typingSpeed / Mathf.Max(0.01f, GameAudio.DialogueSpeed));
        }
        dialogueText.text = text;
        isTyping = false;
        typingCoroutine = null;
    }

    private void CompleteTyping()
    {
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);
        typingCoroutine = null;
        ConversationLine line = currentLine >= 0 && currentLine < lines.Length ? lines[currentLine] : null;
        dialogueText.text = line != null ? line.text ?? string.Empty : string.Empty;
        isTyping = false;
    }

    private void NextLine()
    {
        currentLine++;
        if (currentLine < lines.Length)
            ShowLine();
        else
            EndDialogue();
    }

    public void EndDialogue()
    {
        if (!IsPlaying)
            return;
        if (pendingStartCoroutine != null)
            StopCoroutine(pendingStartCoroutine);
        pendingStartCoroutine = null;
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);
        typingCoroutine = null;
        isTyping = false;
        IsPlaying = false;
        conversationStarted = false;
        HideDialogueImmediate();
        SetConversationTextLayout(false);
        UnlockConversationControls();
        PlayOneShot(panelCloseSFX, panelVolume);
        Action callback = completionCallback;
        completionCallback = null;
        lines = Array.Empty<ConversationLine>();
        callback?.Invoke();
    }

    private void UpdateSpeaker(ConversationLine line)
    {
        bool hasName = !string.IsNullOrWhiteSpace(line.speaker);
        bool hasPortrait = line.portrait != null;
        bool showSpeaker = hasName || hasPortrait;
        if (speakerInfoGroup != null)
            speakerInfoGroup.SetActive(showSpeaker);
        if (speakerNameText != null)
        {
            speakerNameText.gameObject.SetActive(hasName);
            speakerNameText.text = hasName ? line.speaker : string.Empty;
        }

        PortraitSide side = ResolvePortraitSide(line);
        SetPortrait(leftSpeakerPortrait, hasPortrait && side == PortraitSide.Left, line.portrait);
        SetPortrait(rightSpeakerPortrait, hasPortrait && side == PortraitSide.Right, line.portrait);
    }

    private PortraitSide ResolvePortraitSide(ConversationLine line)
    {
        if (line.portraitSide != PortraitSide.Auto)
            return line.portraitSide;

        string leftSpeakerName = string.IsNullOrWhiteSpace(playerSpeakerName) ? "Ian" : playerSpeakerName;
        if (string.Equals(line.speaker?.Trim(), leftSpeakerName.Trim(),
                StringComparison.OrdinalIgnoreCase))
            return PortraitSide.Left;

        if (additionalLeftSpeakerNames != null)
            foreach (string speakerName in additionalLeftSpeakerNames)
                if (!string.IsNullOrWhiteSpace(speakerName) &&
                    string.Equals(line.speaker?.Trim(), speakerName.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                    return PortraitSide.Left;

        return PortraitSide.Right;
    }

    private static void SetPortrait(Image portraitImage, bool visible, Sprite portrait)
    {
        if (portraitImage == null)
            return;
        portraitImage.sprite = visible ? portrait : null;
        portraitImage.preserveAspect = true;
        portraitImage.enabled = true;
        portraitImage.gameObject.SetActive(visible);
    }

    public void HideSpeakerPresentation()
    {
        if (speakerNameText != null)
        {
            speakerNameText.text = string.Empty;
            speakerNameText.gameObject.SetActive(false);
        }
        if (speakerInfoGroup != null)
            speakerInfoGroup.SetActive(false);
        SetPortrait(leftSpeakerPortrait, false, null);
        SetPortrait(rightSpeakerPortrait, false, null);
    }

    private void HideDialogueImmediate()
    {
        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
        if (dialogueText != null)
            dialogueText.text = string.Empty;
        HideSpeakerPresentation();
    }

    private void PlayTypingSound()
    {
        if (audioSource == null || typingSFX == null || typingSFX.Length == 0)
            return;
        AudioClip clip = typingSFX[UnityEngine.Random.Range(0, typingSFX.Length)];
        if (clip == null)
            return;
        audioSource.pitch = UnityEngine.Random.Range(Mathf.Min(minPitch, maxPitch), Mathf.Max(minPitch, maxPitch));
            audioSource.PlayOneShot(clip, typingVolume * GameAudio.SfxVolume);
    }

    private void PlayOneShot(AudioClip clip, float volume)
    {
        if (audioSource == null || clip == null)
            return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(clip, volume * GameAudio.SfxVolume);
    }

    private static bool AdvancePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (GameControls.Down(GameAction.Dialogue))
            return true;
#endif
        return false;
    }

    private void OnDisable()
    {
        if (!IsPlaying)
            return;
        if (pendingStartCoroutine != null)
            StopCoroutine(pendingStartCoroutine);
        pendingStartCoroutine = null;
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);
        typingCoroutine = null;
        isTyping = false;
        IsPlaying = false;
        conversationStarted = false;
        completionCallback = null;
        HideDialogueImmediate();
        SetConversationTextLayout(false);
        UnlockConversationControls();
    }

    private void ResolveSceneUIReferences()
    {
        if (dialoguePanel == null)
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas canvas in canvases)
            {
                Transform panel = canvas.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(child => child.name == "DialoguePanel");
                if (panel == null)
                    continue;
                dialoguePanel = panel.gameObject;
                break;
            }
        }

        if (dialoguePanel == null)
            return;

        if (dialogueText == null)
            dialogueText = dialoguePanel.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(text => text.name == "Dialogue_Box");
        if (speakerNameText == null)
            speakerNameText = dialoguePanel.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(text => text.name == "Character_Names");
        if (speakerInfoGroup == null)
        {
            Transform group = dialoguePanel.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(child => child.name == "DialoguePortraitSlots");
            if (group != null)
                speakerInfoGroup = group.gameObject;
        }

        ResolvePortraitSlots();
    }

    private void EnsureConversationUI()
    {
        if (dialoguePanel == null || dialogueText == null)
            return;

        if (speakerNameText == null)
        {
            GameObject label = Instantiate(dialogueText.gameObject, dialoguePanel.transform);
            label.name = "ConversationSpeakerName";
            speakerNameText = label.GetComponent<TMP_Text>();
            speakerNameText.text = string.Empty;
            speakerNameText.fontSize = 17f;
            speakerNameText.fontStyle = FontStyles.Bold;
            speakerNameText.raycastTarget = false;
            RectTransform rect = label.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(84f, -3f);
            rect.sizeDelta = new Vector2(-96f, 22f);
            createdConversationUI = true;
        }

        ResolvePortraitSlots();

        if (createdConversationUI && dialogueTextRect == null)
        {
            dialogueTextRect = dialogueText.GetComponent<RectTransform>();
            if (dialogueTextRect != null)
            {
                originalDialogueTextPosition = dialogueTextRect.anchoredPosition;
                originalDialogueTextSize = dialogueTextRect.sizeDelta;
            }
        }
    }

    private void ResolvePortraitSlots()
    {
        if (leftSpeakerPortrait == null)
            leftSpeakerPortrait = FindPortraitSlot("Ians_Image", "Ian_Image", "IanPortrait", "LeftSpeakerPortrait");
        if (rightSpeakerPortrait == null)
            rightSpeakerPortrait = FindPortraitSlot("Other_Character's_image", "Other_Characters_Image",
                "OtherCharacterPortrait", "RightSpeakerPortrait");

        // Older scenes used one generic portrait on the right. Preserve that
        // reference while the new left slot is added automatically.
        if (rightSpeakerPortrait == null && speakerPortrait != null && speakerPortrait != leftSpeakerPortrait)
            rightSpeakerPortrait = speakerPortrait;

        if (leftSpeakerPortrait == null)
        {
            leftSpeakerPortrait = CreatePortraitSlot("Ians_Image", generatedLeftPortraitPosition);
            createdConversationUI = true;
        }
        if (rightSpeakerPortrait == null)
        {
            rightSpeakerPortrait = CreatePortraitSlot("Other_Character's_image", generatedRightPortraitPosition);
            createdConversationUI = true;
        }

        PreparePortraitSlot(leftSpeakerPortrait);
        PreparePortraitSlot(rightSpeakerPortrait);
        speakerPortrait = rightSpeakerPortrait;
    }

    private Image FindPortraitSlot(params string[] acceptedNames)
    {
        if (dialoguePanel == null)
            return null;
        Image[] images = dialoguePanel.GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
            foreach (string acceptedName in acceptedNames)
                if (string.Equals(image.gameObject.name, acceptedName, StringComparison.OrdinalIgnoreCase))
                    return image;
        return null;
    }

    private Image CreatePortraitSlot(string objectName, Vector2 position)
    {
        GameObject portraitObject = new GameObject(objectName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        portraitObject.transform.SetParent(dialoguePanel.transform, false);
        RectTransform rect = portraitObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = generatedPortraitSize;
        Image image = portraitObject.GetComponent<Image>();
        image.color = Color.white;
        image.gameObject.SetActive(false);
        return image;
    }

    private static void PreparePortraitSlot(Image portraitImage)
    {
        if (portraitImage == null)
            return;
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;
        portraitImage.sprite = null;
        portraitImage.enabled = true;
        portraitImage.gameObject.SetActive(false);
    }

    private void SetConversationTextLayout(bool active)
    {
        if (!createdConversationUI || dialogueTextRect == null)
            return;

        dialogueTextRect.anchoredPosition = originalDialogueTextPosition +
            (active ? new Vector2(38f, -10f) : Vector2.zero);
        dialogueTextRect.sizeDelta = originalDialogueTextSize +
            (active ? new Vector2(-76f, 0f) : Vector2.zero);
    }

    private void LockConversationControls()
    {
        HeroKnight hero = FindFirstObjectByType<HeroKnight>();
        if (hero == null)
            return;

        conversationHero = hero;
        hero.PrepareForDialogue();

        conversationBody = hero.GetComponent<Rigidbody2D>();
        if (conversationBody != null)
        {
            originalBodyConstraints = conversationBody.constraints;
            conversationBody.linearVelocity = Vector2.zero;
            conversationBody.constraints |= RigidbodyConstraints2D.FreezePositionX |
                RigidbodyConstraints2D.FreezePositionY;
        }

        DisableForConversation(hero);
        DisableForConversation(hero.GetComponent<HeroKnightCombat>());
        DisableForConversation(hero.GetComponent<ScreenArchetypeStrike>());
        if (movementScripts != null)
            foreach (Behaviour control in movementScripts)
                DisableForConversation(control);
    }

    private void DisableForConversation(Behaviour control)
    {
        if (control == null || !control.enabled)
            return;
        control.enabled = false;
        conversationControls.Add(control);
    }

    private void UnlockConversationControls()
    {
        if (conversationBody != null)
        {
            conversationBody.constraints = originalBodyConstraints;
            conversationBody.linearVelocity = Vector2.zero;
            conversationBody = null;
        }
        if (conversationHero != null)
        {
            conversationHero.FinishDialogue();
            conversationHero = null;
        }
        foreach (Behaviour control in conversationControls)
            if (control != null)
                control.enabled = true;
        conversationControls.Clear();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}

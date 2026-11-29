using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public sealed class GameInterface
{
    private readonly GameSession session;
    private readonly GameUITheme theme;
    private Canvas canvas;
    private Button creditsButton;
    private GameObject mainScreen, pauseScreen, pausePanel, musicPanel, graphicsPanel, controlsPanel, loadingScreen;
    private TMP_Text prompt, loadingText, notice, musicValue, masterValue, sfxValue, dialogueValue, bindingPrompt;
    private Slider loadingBar;
    private TMP_Text loadingTip;
    private int nextLoadingTip;
    private GameObject menuConfirmation, bossBar;
    private Image bossFill;
    private CanvasGroup bossBarGroup;
    private BlackKnightBoss displayedBoss;
    private float bossReveal;
    private AudioSource menuAudio;
    private float lastHoverSound;
    private Button resumeButton, musicBack, graphicsBack;
    private GameObject eventSystemObject;
    private int submenu;
    private float noticeUntil;
    private GameAction? pendingBinding;
    private int bindingInputConsumedFrame = -1;
    private readonly Dictionary<GameAction, Button> bindingButtons = new Dictionary<GameAction, Button>();
    private static readonly Color Gold = new Color(0.91f, 0.76f, 0.44f);
    private static readonly Color Pale = new Color(0.91f, 0.91f, 0.85f);

    public GameInterface(GameSession owner, GameUITheme style)
    {
        session = owner;
        theme = style;
        GameInterfaceView view = Object.FindFirstObjectByType<GameInterfaceView>(FindObjectsInactive.Include);
        if (view == null) view = GameInterfaceView.Create(theme);
        view.gameObject.SetActive(true);
        view.transform.SetParent(owner.transform, false);

        canvas = view.canvas;
        mainScreen = view.mainScreen;
        pauseScreen = view.pauseScreen;
        pausePanel = view.pausePanel;
        musicPanel = view.musicPanel;
        graphicsPanel = view.graphicsPanel;
        loadingScreen = view.loadingScreen;
        prompt = view.prompt;
        loadingText = view.loadingText;
        notice = view.notice;
        musicValue = view.musicValue;
        loadingBar = view.loadingBar;
        resumeButton = view.resumeButton;
        musicBack = view.musicBackButton;
        graphicsBack = view.graphicsBackButton;

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        menuAudio = owner.gameObject.AddComponent<AudioSource>();
        menuAudio.playOnAwake = false;
        menuAudio.spatialBlend = 0f;
        Bind(view.resumeButton, session.Resume);
        Bind(view.musicButton, ShowMusic);
        Bind(view.graphicsButton, ShowGraphics);
        Bind(view.exitButton, session.SaveAndExit);
        Bind(view.musicBackButton, ShowPause);
        Bind(view.graphicsBackButton, ShowPause);
        BuildExpandedMenus(view);
        creditsButton = Button("CREDITS [C]", mainScreen.transform, new Vector2(0, -480), () => session.LoadGameplayScene(CreditsController.SceneName));
        AddMenuSounds(creditsButton);
        loadingTip = Label("LoadingTip", loadingScreen.transform, "", new Vector2(0, -190),
            new Vector2(1100, 100), 25, Pale);

        view.musicSlider.onValueChanged.RemoveAllListeners();
        view.musicSlider.SetValueWithoutNotify(session.Settings.MusicVolume);
        view.musicSlider.onValueChanged.AddListener(value =>
        {
            session.Settings.SetMusic(value);
            UpdateMusicLabel();
        });
        UpdateMusicLabel();

        TMP_Dropdown resolution = view.resolutionDropdown;
        resolution.onValueChanged.RemoveAllListeners();
        resolution.ClearOptions();
        resolution.AddOptions(new System.Collections.Generic.List<string>(session.Settings.ResolutionLabels));
        resolution.SetValueWithoutNotify(session.Settings.ResolutionIndex);
        resolution.onValueChanged.AddListener(session.Settings.SetResolution);

        view.fullscreenToggle.onValueChanged.RemoveAllListeners();
        view.fullscreenToggle.SetIsOnWithoutNotify(session.Settings.Fullscreen);
        view.fullscreenToggle.onValueChanged.AddListener(session.Settings.SetFullscreen);
        view.vsyncToggle.onValueChanged.RemoveAllListeners();
        view.vsyncToggle.SetIsOnWithoutNotify(session.Settings.VSync);
        view.vsyncToggle.onValueChanged.AddListener(session.Settings.SetVSync);

        mainScreen.SetActive(false);
        pauseScreen.SetActive(false);
        loadingScreen.SetActive(false);
        pausePanel.SetActive(true);
        musicPanel.SetActive(false);
        graphicsPanel.SetActive(false);
        controlsPanel.SetActive(false);
        EnsureEventSystem();
    }

    // Check the pointer directly: GameSession updates before EventSystem hover events.
    public bool HandleCreditsInput()
    {
        Vector2 pointer = new Vector2(-10000, -10000);
        bool requested = false;
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Keyboard.current != null)
            requested = UnityEngine.InputSystem.Keyboard.current.cKey.wasPressedThisFrame;
        if (UnityEngine.InputSystem.Mouse.current != null)
            pointer = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        requested |= Input.GetKeyDown(KeyCode.C);
        pointer = Input.mousePosition;
#endif
        if (requested) { session.LoadGameplayScene(CreditsController.SceneName); return true; }
        return creditsButton != null && RectTransformUtility.RectangleContainsScreenPoint(
            creditsButton.GetComponent<RectTransform>(), pointer, null);
    }

    public bool IsCapturingBinding => pendingBinding.HasValue || Time.frameCount <= bindingInputConsumedFrame;

    private void BuildExpandedMenus(GameInterfaceView view)
    {
        Place(pausePanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(960, 650));
        Transform heading = pausePanel.transform.Find("Heading");
        if (heading != null) Place(heading.GetComponent<RectTransform>(), new Vector2(0, 255), new Vector2(700, 70));
        Place(view.resumeButton.GetComponent<RectTransform>(), new Vector2(0, 155), new Vector2(390, 64));
        Place(view.musicButton.GetComponent<RectTransform>(), new Vector2(-210, 65), new Vector2(390, 64));
        Place(view.graphicsButton.GetComponent<RectTransform>(), new Vector2(210, 65), new Vector2(390, 64));
        Button controls = Button("CONTROLS", pausePanel.transform, new Vector2(-210, -25), ShowControls);
        Button restart = Button("RESTART CHECKPOINT", pausePanel.transform, new Vector2(210, -25), session.RestartFromCheckpoint);
        Button mainMenu = Button("MAIN MENU", pausePanel.transform, new Vector2(-210, -115), ConfirmMainMenu);
        Place(view.exitButton.GetComponent<RectTransform>(), new Vector2(210, -115), new Vector2(390, 64));

        Place(musicPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(760, 650));
        Transform audioHeading = musicPanel.transform.Find("Heading");
        TMP_Text headingText = audioHeading != null ? audioHeading.GetComponent<TMP_Text>() : null;
        if (headingText != null) headingText.text = "AUDIO";
        if (audioHeading != null) Place(audioHeading.GetComponent<RectTransform>(), new Vector2(0, 255), new Vector2(650, 70));
        masterValue = Label("MasterValue", musicPanel.transform, "", new Vector2(0, 160), new Vector2(600, 40), 27, Pale);
        Slider master = Slider("MasterSlider", musicPanel.transform, new Vector2(0, 115), 540);
        master.SetValueWithoutNotify(session.Settings.MasterVolume);
        master.onValueChanged.AddListener(value => { session.Settings.SetMaster(value); UpdateAudioLabels(); });
        Place(musicValue.rectTransform, new Vector2(0, 55), new Vector2(600, 40));
        Place(view.musicSlider.GetComponent<RectTransform>(), new Vector2(0, 10), new Vector2(540, 40));
        sfxValue = Label("SfxValue", musicPanel.transform, "", new Vector2(0, -50), new Vector2(600, 40), 27, Pale);
        Slider sfx = Slider("SfxSlider", musicPanel.transform, new Vector2(0, -95), 540);
        sfx.SetValueWithoutNotify(session.Settings.SfxVolume);
        sfx.onValueChanged.AddListener(value => { session.Settings.SetSfx(value); UpdateAudioLabels(); });
        Place(view.musicBackButton.GetComponent<RectTransform>(), new Vector2(0, -205), new Vector2(390, 64));
        UpdateAudioLabels();

        controlsPanel = Window("Controls Panel", pauseScreen.transform, new Vector2(1240, 920));
        Label("Heading", controlsPanel.transform, "CONTROLS & ACCESSIBILITY", new Vector2(0, 390), new Vector2(1000, 70), 42, Gold);
        bindingPrompt = Label("BindingPrompt", controlsPanel.transform, "Select an action to rebind", new Vector2(0, 330), new Vector2(1000, 42), 23, Pale);
        GameAction[] actions = (GameAction[])System.Enum.GetValues(typeof(GameAction));
        for (int i = 0; i < actions.Length; i++)
        {
            GameAction action = actions[i];
            float x = i % 2 == 0 ? -265f : 265f;
            float y = 245f - (i / 2) * 70f;
            Button button = Button("", controlsPanel.transform, new Vector2(x, y), () => BeginBinding(action));
            bindingButtons[action] = button;
        }
        Toggle("Screen shake", controlsPanel.transform, new Vector2(-265, -125), session.Settings.ScreenShakeEnabled, session.Settings.SetScreenShake);
        Toggle("Visual flashes", controlsPanel.transform, new Vector2(265, -125), session.Settings.VisualFlashesEnabled, session.Settings.SetVisualFlashes);
        dialogueValue = Label("DialogueValue", controlsPanel.transform, "", new Vector2(0, -205), new Vector2(600, 38), 25, Pale);
        Slider dialogue = Slider("DialogueSpeed", controlsPanel.transform, new Vector2(0, -245), 520);
        dialogue.minValue = 0.5f; dialogue.maxValue = 3f;
        dialogue.SetValueWithoutNotify(session.Settings.DialogueSpeed);
        dialogue.onValueChanged.AddListener(value => { session.Settings.SetDialogueSpeed(value); UpdateDialogueLabel(); });
        Button("RESET TO DEFAULTS", controlsPanel.transform, new Vector2(-210, -350), () =>
        {
            pendingBinding = null;
            GameControls.ResetDefaults();
            UpdateBindingLabels();
            bindingPrompt.text = "Default key bindings restored";
            bindingInputConsumedFrame = Time.frameCount;
        });
        Button back = Button("BACK", controlsPanel.transform, new Vector2(210, -350), ShowPause);
        UpdateBindingLabels();
        UpdateDialogueLabel();
        controlsPanel.SetActive(false);
        menuConfirmation = Window("Main Menu Confirmation", pauseScreen.transform, new Vector2(1000, 400));
        Label("Heading", menuConfirmation.transform, "RETURN TO MAIN MENU?", new Vector2(0, 110), new Vector2(900, 65), 36, Gold);
        Label("Explanation", menuConfirmation.transform, "You will continue from your saved checkpoint.", new Vector2(0, 25), new Vector2(900, 80), 25, Pale);
        Button("CANCEL", menuConfirmation.transform, new Vector2(-210, -100), ShowPause);
        Button("RETURN", menuConfirmation.transform, new Vector2(210, -100), session.ReturnToMainMenu);
        menuConfirmation.SetActive(false);
        foreach (Button button in pauseScreen.GetComponentsInChildren<Button>(true)) AddMenuSounds(button);

        bossBar = FullPanel("Vael Health", canvas.transform, new Color(.08f, .025f, .025f, .95f));
        RectTransform bossRect = bossBar.GetComponent<RectTransform>();
        Place(bossRect, new Vector2(0, 60), new Vector2(820, 24));
        bossRect.anchorMin = bossRect.anchorMax = new Vector2(.5f, 0);
        bossBar.GetComponent<Image>().raycastTarget = false;
        bossFill = FullPanel("Health Fill", bossBar.transform, new Color(.65f, .12f, .12f)).GetComponent<Image>();
        bossFill.raycastTarget = false;
        Label("Boss Name", bossBar.transform, "VAEL", new Vector2(0, 38), new Vector2(820, 45), 27, Gold);
        bossBarGroup = bossBar.AddComponent<CanvasGroup>();
        bossBarGroup.blocksRaycasts = false;
        bossBarGroup.alpha = 0f;
        bossBar.SetActive(false);
    }

    private void AddMenuSounds(Button button)
    {
        button.onClick.AddListener(() => { if (theme != null && theme.menuSelectSfx != null) menuAudio.PlayOneShot(theme.menuSelectSfx, .55f * GameAudio.SfxVolume); });
        EventTrigger trigger = button.GetComponent<EventTrigger>();
        if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();
        foreach (EventTriggerType type in new[] { EventTriggerType.PointerEnter, EventTriggerType.Select })
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ =>
            {
                if (!button.interactable || Time.unscaledTime - lastHoverSound < .06f) return;
                lastHoverSound = Time.unscaledTime;
                if (theme != null && theme.menuHoverSfx != null) menuAudio.PlayOneShot(theme.menuHoverSfx, .25f * GameAudio.SfxVolume);
            });
            trigger.triggers.Add(entry);
        }
    }

    private void ConfirmMainMenu()
    {
        submenu = 4;
        pausePanel.SetActive(false);
        menuConfirmation.SetActive(true);
        Select(menuConfirmation.GetComponentInChildren<Button>());
    }

    private void BeginBinding(GameAction action)
    {
        pendingBinding = action;
        bindingPrompt.text = "Press a key for " + ActionName(action) + "  (Esc is allowed)";
        Select(bindingButtons[action]);
    }

    private void UpdateBindingLabels()
    {
        foreach (var pair in bindingButtons)
        {
            TMP_Text text = pair.Value.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = ActionName(pair.Key) + "  :  " + GameControls.Display(pair.Key);
        }
    }

    private static string ActionName(GameAction action)
    {
        switch (action)
        {
            case GameAction.MoveLeft: return "Move Left";
            case GameAction.MoveRight: return "Move Right";
            case GameAction.Checkpoint: return "Refill (hold)";
            case GameAction.Dialogue: return "Dialogue / Advance";
            case GameAction.Special: return "Special Attack";
            default: return action.ToString();
        }
    }

    private static void Bind(Button button, UnityEngine.Events.UnityAction action)
    {
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    public void EnsureEventSystem()
    {
        if (eventSystemObject == null)
        {
            eventSystemObject = new GameObject("Menu EventSystem");
            eventSystemObject.SetActive(false);
            eventSystemObject.transform.SetParent(session.transform, false);
            eventSystemObject.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            eventSystemObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
#else
            eventSystemObject.AddComponent<StandaloneInputModule>();
#endif
        }
        bool hasOther = false;
        foreach (EventSystem system in Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            if (system.gameObject != eventSystemObject && system.isActiveAndEnabled) hasOther = true;
        eventSystemObject.SetActive(!hasOther);
    }

    public void ShowMenu()
    {
        mainScreen.SetActive(true); pauseScreen.SetActive(false); loadingScreen.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void ShowGameplay()
    {
        mainScreen.SetActive(false); pauseScreen.SetActive(false); loadingScreen.SetActive(false);
        displayedBoss = Object.FindFirstObjectByType<BlackKnightBoss>();
    }

    public void ShowPause()
    {
        submenu = 0;
        menuConfirmation.SetActive(false);
        pendingBinding = null;
        pauseScreen.SetActive(true); pausePanel.SetActive(true); musicPanel.SetActive(false); graphicsPanel.SetActive(false); controlsPanel.SetActive(false);
        session.Settings.Save();
        Select(resumeButton);
    }

    private void ShowMusic()
    {
        submenu = 1; pausePanel.SetActive(false); musicPanel.SetActive(true); graphicsPanel.SetActive(false); controlsPanel.SetActive(false);
        Select(musicBack);
    }

    private void ShowGraphics()
    {
        submenu = 2; pausePanel.SetActive(false); musicPanel.SetActive(false); graphicsPanel.SetActive(true); controlsPanel.SetActive(false);
        Select(graphicsBack);
    }

    private void ShowControls()
    {
        submenu = 3; pausePanel.SetActive(false); musicPanel.SetActive(false); graphicsPanel.SetActive(false); controlsPanel.SetActive(true);
        bindingPrompt.text = "Select an action to rebind";
        UpdateBindingLabels();
        Select(bindingButtons[GameAction.MoveLeft]);
    }

    public void Escape()
    {
        if (submenu == 0) session.Resume(); else ShowPause();
    }

    public void ShowLoading(float progress)
    {
        if (!loadingScreen.activeSelf)
        {
            string[] tips =
            {
                "Tap " + GameControls.Display(GameAction.Jump) + " for a short jump; hold it to jump higher.",
                "Press " + GameControls.Display(GameAction.Interact) + " near a gravestone to activate your checkpoint.",
                "Hold " + GameControls.Display(GameAction.Checkpoint) + " near an activated gravestone to refill health and mana.",
                "Time " + GameControls.Display(GameAction.Parry) + " just before a hit to perform a perfect parry.",
                "Cleared arenas stay completed when you restart from a checkpoint.",
                "Open Pause > Controls to view or change your key bindings."
            };
            loadingTip.text = "TIP  " + tips[nextLoadingTip % tips.Length];
            nextLoadingTip++;
        }
        mainScreen.SetActive(false); pauseScreen.SetActive(false); loadingScreen.SetActive(true);
        loadingBar.SetValueWithoutNotify(Mathf.Clamp01(progress));
        loadingText.text = "Loading... " + Mathf.RoundToInt(Mathf.Clamp01(progress) * 100) + "%";
    }

    public void Notify(string text)
    {
        notice.text = text;
        noticeUntil = Time.unscaledTime + 7f;
    }

    public void Tick()
    {
        bool showBoss = displayedBoss != null && displayedBoss.IsAttackable && !session.IsLoading &&
            !mainScreen.activeSelf && !pauseScreen.activeSelf;
        bossBar.SetActive(showBoss);
        if (displayedBoss == null || displayedBoss.IsDead) bossReveal = 0f;
        if (showBoss)
        {
            bossReveal = Mathf.MoveTowards(bossReveal, 1f, Time.unscaledDeltaTime / .7f);
            float reveal = Mathf.SmoothStep(0, 1, bossReveal);
            bossBarGroup.alpha = reveal;
            bossBar.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, Mathf.Lerp(25, 60, reveal));
            bossFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(displayedBoss.Health / displayedBoss.MaxHealth) * reveal, 1);
        }
        if (pendingBinding.HasValue && GameControls.TryGetPressedKey(out KeyCode key))
        {
            GameControls.Set(pendingBinding.Value, key);
            pendingBinding = null;
            bindingInputConsumedFrame = Time.frameCount;
            bindingPrompt.text = "Binding saved";
            UpdateBindingLabels();
        }
        if (mainScreen.activeSelf) prompt.alpha = 0.72f + Mathf.Sin(Time.unscaledTime * 2f) * 0.23f;
        if (noticeUntil > 0f && Time.unscaledTime >= noticeUntil) { notice.text = ""; noticeUntil = 0f; }
    }

    private void UpdateMusicLabel() => musicValue.text = "Volume   " + Mathf.RoundToInt(session.Settings.MusicVolume * 100) + "%";
    private void UpdateAudioLabels()
    {
        masterValue.text = "Master   " + Mathf.RoundToInt(session.Settings.MasterVolume * 100) + "%";
        musicValue.text = "Music   " + Mathf.RoundToInt(session.Settings.MusicVolume * 100) + "%";
        sfxValue.text = "SFX   " + Mathf.RoundToInt(session.Settings.SfxVolume * 100) + "%";
    }
    private void UpdateDialogueLabel() => dialogueValue.text = "Dialogue speed   " + session.Settings.DialogueSpeed.ToString("0.0") + "x";

    private static void Select(Selectable control)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(control.gameObject);
    }

    private GameObject FullPanel(string name, Transform parent, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        obj.GetComponent<Image>().color = color;
        return obj;
    }

    private GameObject Window(string name, Transform parent, Vector2 size)
    {
        GameObject obj = theme != null && theme.panelPrefab != null ? Object.Instantiate(theme.panelPrefab, parent, false) :
            new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.name = name;
        obj.transform.SetParent(parent, false);
        // This prefab normally stacks children; these screens use explicit, predictable positions.
        LayoutGroup layout = obj.GetComponent<LayoutGroup>();
        if (layout != null) layout.enabled = false;
        ContentSizeFitter fitter = obj.GetComponent<ContentSizeFitter>();
        if (fitter != null) fitter.enabled = false;
        Place(obj.GetComponent<RectTransform>(), Vector2.zero, size);
        if (theme == null || theme.panelPrefab == null) obj.GetComponent<Image>().color = new Color(0.12f, 0.09f, 0.07f);
        return obj;
    }

    private TMP_Text Label(string name, Transform parent, string text, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        TMP_Text label = obj.GetComponent<TMP_Text>();
        if (theme != null && theme.font != null) label.font = theme.font;
        label.text = text; label.fontSize = fontSize; label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Min(16, fontSize); label.fontSizeMax = fontSize;
        label.color = color; label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        Place(label.rectTransform, position, size);
        return label;
    }

    private Button Button(string label, Transform parent, Vector2 position, UnityEngine.Events.UnityAction callback)
    {
        GameObject obj;
        if (theme != null && theme.buttonPrefab != null) obj = Object.Instantiate(theme.buttonPrefab, parent, false);
        else
        {
            obj = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<Image>().color = new Color(0.25f, 0.19f, 0.12f);
            Label("Label", obj.transform, label, Vector2.zero, new Vector2(350, 55), 28, Pale);
        }
        obj.name = label;
        Place(obj.GetComponent<RectTransform>(), position, new Vector2(390, 64));
        TMP_Text text = obj.GetComponentInChildren<TMP_Text>(true);
        if (text != null) { text.text = label; text.fontSize = 28; text.enableAutoSizing = true; text.fontSizeMax = 28;
            if (theme != null && theme.font != null) text.font = theme.font; }
        Button button = obj.GetComponent<Button>();
        button.onClick.RemoveAllListeners(); button.onClick.AddListener(callback);
        return button;
    }

    private Slider Slider(string name, Transform parent, Vector2 position, float width)
    {
        GameObject obj;
        if (theme != null && theme.sliderPrefab != null) obj = Object.Instantiate(theme.sliderPrefab, parent, false);
        else
        {
            obj = new GameObject(name, typeof(RectTransform), typeof(Slider));
            obj.transform.SetParent(parent, false);
            Image fill = FullPanel("Fill", obj.transform, Gold).GetComponent<Image>();
            obj.GetComponent<Slider>().fillRect = fill.rectTransform;
        }
        obj.name = name;
        Place(obj.GetComponent<RectTransform>(), position, new Vector2(width, 40));
        Slider slider = obj.GetComponent<Slider>();
        slider.minValue = 0; slider.maxValue = 1; slider.wholeNumbers = false;
        slider.onValueChanged.RemoveAllListeners();
        return slider;
    }

    private TMP_Dropdown Dropdown(Transform parent, Vector2 position)
    {
        GameObject obj = theme != null && theme.dropdownPrefab != null ? Object.Instantiate(theme.dropdownPrefab, parent, false) :
            TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
        obj.name = "Resolution"; obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), position, new Vector2(430, 58));
        foreach (TMP_Text text in obj.GetComponentsInChildren<TMP_Text>(true))
        {
            if (theme != null && theme.font != null) text.font = theme.font;
            text.fontSize = 24;
        }
        TMP_Dropdown dropdown = obj.GetComponent<TMP_Dropdown>();
        dropdown.onValueChanged.RemoveAllListeners();
        return dropdown;
    }

    private void Toggle(string text, Transform parent, Vector2 position, bool value, UnityEngine.Events.UnityAction<bool> callback)
    {
        GameObject obj = theme != null && theme.togglePrefab != null ? Object.Instantiate(theme.togglePrefab, parent, false) :
            DefaultControls.CreateToggle(new DefaultControls.Resources());
        obj.name = text; obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), position, new Vector2(430, 52));
        TMP_Text label = obj.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.text = text; label.fontSize = 28; label.color = Pale;
            if (theme != null && theme.font != null) label.font = theme.font;
        }
        Text legacyLabel = obj.GetComponentInChildren<Text>(true);
        if (legacyLabel != null) { legacyLabel.text = text; legacyLabel.fontSize = 28; legacyLabel.color = Pale; }
        HorizontalLayoutGroup layout = obj.GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.spacing = 20; layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
            foreach (Transform child in obj.transform)
            {
                if (child.GetComponent<TMP_Text>() != null) continue;
                LayoutElement box = child.GetComponent<LayoutElement>();
                if (box == null) box = child.gameObject.AddComponent<LayoutElement>();
                box.minWidth = box.preferredWidth = box.minHeight = box.preferredHeight = 42;
                box.flexibleWidth = box.flexibleHeight = 0;
            }
        }
        Toggle toggle = obj.GetComponent<Toggle>();
        toggle.onValueChanged.RemoveAllListeners(); toggle.SetIsOnWithoutNotify(value); toggle.onValueChanged.AddListener(callback);
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position; rect.sizeDelta = size; rect.localScale = Vector3.one;
    }
}


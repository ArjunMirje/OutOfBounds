using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GameInterfaceView : MonoBehaviour
{
    public Canvas canvas;
    public GameObject mainScreen;
    public GameObject pauseScreen;
    public GameObject pausePanel;
    public GameObject musicPanel;
    public GameObject graphicsPanel;
    public GameObject loadingScreen;
    public TMP_Text prompt;
    public TMP_Text loadingText;
    public TMP_Text notice;
    public TMP_Text musicValue;
    public Slider loadingBar;
    public Slider musicSlider;
    public Button resumeButton;
    public Button musicButton;
    public Button graphicsButton;
    public Button exitButton;
    public Button musicBackButton;
    public Button graphicsBackButton;
    public TMP_Dropdown resolutionDropdown;
    public Toggle fullscreenToggle;
    public Toggle vsyncToggle;

    private static readonly Color Gold = new Color(0.91f, 0.76f, 0.44f);
    private static readonly Color Pale = new Color(0.91f, 0.91f, 0.85f);

    public static GameInterfaceView Create(GameUITheme theme)
    {
        GameObject root = new GameObject("Hollow Crown Interface", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(GameInterfaceView));
        GameInterfaceView view = root.GetComponent<GameInterfaceView>();
        view.canvas = root.GetComponent<Canvas>();
        view.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        view.canvas.sortingOrder = 5000;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        view.mainScreen = FullPanel("Main Menu", root.transform, new Color(0.035f, 0.055f, 0.075f));
        if (theme != null && theme.background != null)
        {
            Image background = FullPanel("Background", view.mainScreen.transform, Color.white).GetComponent<Image>();
            background.sprite = theme.background;
            background.raycastTarget = false;
            AspectRatioFitter cover = background.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = theme.background.rect.width / theme.background.rect.height;
        }
        FullPanel("Shade", view.mainScreen.transform, new Color(0.025f, 0.035f, 0.055f, 0.22f))
            .GetComponent<Image>().raycastTarget = false;
        TMP_Text title = Label("Title", view.mainScreen.transform,
            theme != null ? theme.gameTitle : "THE HOLLOW CROWN", Vector2.zero, new Vector2(1100, 160), 76, Gold, theme);
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = Vector2.one;
        title.rectTransform.anchoredPosition = new Vector2(-72, -64);
        title.alignment = TextAlignmentOptions.TopRight;
        Shadow titleShadow = title.gameObject.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0, 0, 0, 0.7f);
        titleShadow.effectDistance = new Vector2(3, -3);
        view.prompt = Label("Press Any Button", view.mainScreen.transform, "Press any button to play",
            Vector2.zero, new Vector2(1250, 90), 38, Pale, theme);
        view.prompt.rectTransform.anchorMin = view.prompt.rectTransform.anchorMax = new Vector2(0.5f, 0);
        view.prompt.rectTransform.anchoredPosition = new Vector2(0, 135);

        view.pauseScreen = FullPanel("Pause Screen", root.transform, new Color(0, 0, 0, 0.68f));
        view.pausePanel = Window("Pause Menu", view.pauseScreen.transform, new Vector2(560, 550), theme);
        Label("Heading", view.pausePanel.transform, "PAUSED", new Vector2(0, 205), new Vector2(440, 60), 40, Gold, theme);
        view.resumeButton = CreateButton("Resume Game", view.pausePanel.transform, new Vector2(0, 95), theme);
        view.musicButton = CreateButton("Music", view.pausePanel.transform, new Vector2(0, 10), theme);
        view.graphicsButton = CreateButton("Graphics", view.pausePanel.transform, new Vector2(0, -75), theme);
        view.exitButton = CreateButton("Exit Game", view.pausePanel.transform, new Vector2(0, -160), theme);

        view.musicPanel = Window("Music Panel", view.pauseScreen.transform, new Vector2(640, 430), theme);
        Label("Heading", view.musicPanel.transform, "MUSIC", new Vector2(0, 145), new Vector2(500, 60), 40, Gold, theme);
        view.musicValue = Label("Volume", view.musicPanel.transform, "Volume   100%",
            new Vector2(0, 65), new Vector2(500, 45), 28, Pale, theme);
        view.musicSlider = CreateSlider("Music Volume", view.musicPanel.transform, new Vector2(0, -5), 430, theme);
        view.musicBackButton = CreateButton("Back", view.musicPanel.transform, new Vector2(0, -125), theme);

        view.graphicsPanel = Window("Graphics Panel", view.pauseScreen.transform, new Vector2(690, 620), theme);
        Label("Heading", view.graphicsPanel.transform, "GRAPHICS", new Vector2(0, 230), new Vector2(560, 60), 40, Gold, theme);
        Label("Resolution Label", view.graphicsPanel.transform, "Resolution", new Vector2(0, 150),
            new Vector2(520, 40), 28, Pale, theme);
        view.resolutionDropdown = CreateDropdown(view.graphicsPanel.transform, new Vector2(0, 90), theme);
        view.fullscreenToggle = CreateToggle("Fullscreen", view.graphicsPanel.transform, new Vector2(0, 0), theme);
        view.vsyncToggle = CreateToggle("VSync", view.graphicsPanel.transform, new Vector2(0, -80), theme);
        Label("Editor Hint", view.graphicsPanel.transform, "Display changes apply in the built game.",
            new Vector2(0, -145), new Vector2(600, 40), 19, Pale, theme);
        view.graphicsBackButton = CreateButton("Back", view.graphicsPanel.transform, new Vector2(0, -230), theme);

        view.notice = Label("Status", root.transform, "", Vector2.zero, new Vector2(1500, 90), 24, Pale, theme);
        view.notice.rectTransform.anchorMin = view.notice.rectTransform.anchorMax = new Vector2(0.5f, 0);
        view.notice.rectTransform.anchoredPosition = new Vector2(0, 55);

        view.loadingScreen = FullPanel("Loading Screen", root.transform, new Color(0.025f, 0.035f, 0.05f, 1));
        Label("Loading Title", view.loadingScreen.transform, "THE HOLLOW CROWN", new Vector2(0, 105),
            new Vector2(1400, 100), 48, Gold, theme);
        view.loadingText = Label("Loading Text", view.loadingScreen.transform, "Loading...",
            new Vector2(0, -15), new Vector2(1400, 65), 30, Pale, theme);
        view.loadingBar = CreateSlider("Loading Progress", view.loadingScreen.transform, new Vector2(0, -105), 650, theme);
        view.loadingBar.interactable = false;
        if (view.loadingBar.handleRect != null) view.loadingBar.handleRect.gameObject.SetActive(false);

        view.pauseScreen.SetActive(false);
        view.musicPanel.SetActive(false);
        view.graphicsPanel.SetActive(false);
        view.loadingScreen.SetActive(false);
        return view;
    }

    private static GameObject FullPanel(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        Stretch(obj.GetComponent<RectTransform>());
        obj.GetComponent<Image>().color = color;
        return obj;
    }

    private static GameObject Window(string name, Transform parent, Vector2 size, GameUITheme theme)
    {
        GameObject obj = theme != null && theme.panelPrefab != null
            ? Instantiate(theme.panelPrefab, parent, false)
            : new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.name = name;
        obj.transform.SetParent(parent, false);
        LayoutGroup layout = obj.GetComponent<LayoutGroup>();
        if (layout != null) layout.enabled = false;
        ContentSizeFitter fitter = obj.GetComponent<ContentSizeFitter>();
        if (fitter != null) fitter.enabled = false;
        Place(obj.GetComponent<RectTransform>(), Vector2.zero, size);
        if ((theme == null || theme.panelPrefab == null) && obj.TryGetComponent(out Image image))
            image.color = new Color(0.12f, 0.09f, 0.07f);
        return obj;
    }

    private static TMP_Text Label(string name, Transform parent, string value, Vector2 position, Vector2 size,
        float fontSize, Color color, GameUITheme theme)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        TMP_Text label = obj.GetComponent<TMP_Text>();
        if (theme != null && theme.font != null) label.font = theme.font;
        label.text = value;
        label.fontSize = fontSize;
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Min(16, fontSize);
        label.fontSizeMax = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        Place(label.rectTransform, position, size);
        return label;
    }

    private static Button CreateButton(string label, Transform parent, Vector2 position, GameUITheme theme)
    {
        GameObject obj;
        if (theme != null && theme.buttonPrefab != null) obj = Instantiate(theme.buttonPrefab, parent, false);
        else
        {
            obj = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<Image>().color = new Color(0.25f, 0.19f, 0.12f);
            Label("Label", obj.transform, label, Vector2.zero, new Vector2(350, 55), 28, Pale, theme);
        }
        obj.name = label;
        Place(obj.GetComponent<RectTransform>(), position, new Vector2(390, 64));
        TMP_Text text = obj.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.text = label;
            text.fontSize = 28;
            text.enableAutoSizing = true;
            text.fontSizeMax = 28;
            if (theme != null && theme.font != null) text.font = theme.font;
        }
        Button button = obj.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        return button;
    }

    private static Slider CreateSlider(string name, Transform parent, Vector2 position, float width, GameUITheme theme)
    {
        GameObject obj;
        if (theme != null && theme.sliderPrefab != null) obj = Instantiate(theme.sliderPrefab, parent, false);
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
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.wholeNumbers = false;
        slider.onValueChanged.RemoveAllListeners();
        return slider;
    }

    private static TMP_Dropdown CreateDropdown(Transform parent, Vector2 position, GameUITheme theme)
    {
        GameObject obj = theme != null && theme.dropdownPrefab != null
            ? Instantiate(theme.dropdownPrefab, parent, false)
            : TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
        obj.name = "Resolution";
        obj.transform.SetParent(parent, false);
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

    private static Toggle CreateToggle(string labelText, Transform parent, Vector2 position, GameUITheme theme)
    {
        GameObject obj = theme != null && theme.togglePrefab != null
            ? Instantiate(theme.togglePrefab, parent, false)
            : DefaultControls.CreateToggle(new DefaultControls.Resources());
        obj.name = labelText;
        obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), position, new Vector2(430, 52));
        TMP_Text label = obj.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.text = labelText;
            label.fontSize = 28;
            label.color = Pale;
            if (theme != null && theme.font != null) label.font = theme.font;
        }
        Text legacyLabel = obj.GetComponentInChildren<Text>(true);
        if (legacyLabel != null)
        {
            legacyLabel.text = labelText;
            legacyLabel.fontSize = 28;
            legacyLabel.color = Pale;
        }
        HorizontalLayoutGroup layout = obj.GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.spacing = 20;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }
        Toggle toggle = obj.GetComponent<Toggle>();
        toggle.onValueChanged.RemoveAllListeners();
        return toggle;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }
}

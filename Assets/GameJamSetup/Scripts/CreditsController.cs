using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class CreditsController : MonoBehaviour
{
    public const string SceneName = "Credits";
    private bool leaving;
    private CanvasGroup page;
    private TMP_Text heading, names;
    private GameUITheme theme;
    private readonly string[,] entries = {
        { "GAME DESIGN & DIRECTION", "Arya Ghate\nArjun Mirje\nSarish Anasane" },
        { "PROGRAMMING & GAMEPLAY SYSTEMS", "Arjun Mirje\nArya Ghate" },
        { "LEVEL DESIGN", "Arya Ghate\nArjun Mirje" },
        { "STORY & DIALOGUE", "Sarish Anasane\nArya Ghate" },
        { "ART & ANIMATION", "Arjun Mirje\nArya Ghate" },
        { "MUSIC & SOUND", "Arjun Mirje\nArya Ghate" },
        { "ASSET CREDITS", "Luiz Melo  —  Monsters & Characters\nFellor / BitBlast Studio  —  Black Knight\nKristian Grundström  —  Hero Fantasy Pack Vol. 1\nAdmurin  —  Enemy Galore & Pixel FX – Fire\nSven Thole  —  Hero Knight" },
        { "ASSET CREDITS", "Superposition Principle  —  FTTGR & American Forest\nCainos  —  Village Props\nBatareya  —  Big Portraits Pack\nNullTale  —  Dungeon Tale & LutLight2D\nDigital Moons  —  Pixel Skies DEMO" },
        { "ASSET CREDITS", "Leohpaz  —  RPG Essentials Free\nPixogen  —  Pixel Art RPG VFX Lite\nheyheythere  —  Pixel UI Free\nAD Sounds  —  Dialog Text Sound Effects\nGGBotNet  —  Public Pixel Font\nZombiSoft  —  TinyHealthSystem" },
        { "TEAM MEMBERS", "Arya Ghate\nArjun Mirje\nSarish Anasane\nAryan Mokal" },
        { "THE HOLLOW CROWN", "Thank you for playing." }
    };

    private IEnumerator Start()
    {
        theme = Resources.Load<GameUITheme>("GameMenuTheme");
        var cameraObject = new GameObject("Credits Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.transform.SetParent(transform);
        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.025f, .035f, .055f);
        camera.cullingMask = 0;
        var root = new GameObject("Credits Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        Text(root.transform, "THE HOLLOW CROWN", 410, 40, new Color(.91f, .76f, .44f));
        var content = new GameObject("Credit Page", typeof(RectTransform), typeof(CanvasGroup));
        content.transform.SetParent(root.transform, false);
        page = content.GetComponent<CanvasGroup>();
        page.alpha = 0;
        heading = Text(content.transform, "", 220, 42, new Color(.91f, .76f, .44f));
        names = Text(content.transform, "", -30, 34, new Color(.91f, .91f, .85f));
        names.rectTransform.sizeDelta = new Vector2(1550, 420);
        names.lineSpacing = 18;
        var back = new GameObject("Return to Main Menu", typeof(RectTransform), typeof(Image), typeof(Button));
        back.transform.SetParent(root.transform, false);
        var rect = back.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(520, 70);
        rect.anchoredPosition = new Vector2(0, -440);
        back.GetComponent<Image>().color = new Color(.15f, .12f, .08f);
        var label = Text(back.transform, "MAIN MENU  /  ESC", 0, 26, Color.white);
        label.rectTransform.sizeDelta = new Vector2(510, 65);
        back.GetComponent<Button>().onClick.AddListener(Return);
        while (GameSession.Instance != null && GameSession.Instance.IsLoading) yield return null;
        for (int i = 0; i < entries.GetLength(0); i++)
        {
            heading.text = entries[i, 0]; names.text = entries[i, 1];
            yield return Fade(0, 1);
            yield return new WaitForSecondsRealtime(entries[i, 0] == "ASSET CREDITS" ? 12f : 6f);
            yield return Fade(1, 0);
        }
        Return();
    }

    private TMP_Text Text(Transform parent, string value, float y, int size, Color color)
    {
        var obj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        var text = obj.GetComponent<TextMeshProUGUI>();
        if (theme != null && theme.font != null) text.font = theme.font;
        text.text = value; text.fontSize = size; text.color = color;
        text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(1600, 100);
        text.rectTransform.anchoredPosition = new Vector2(0, y);
        return text;
    }
    private IEnumerator Fade(float from, float to)
    {
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime)
        { page.alpha = Mathf.Lerp(from, to, t); yield return null; }
        page.alpha = to;
    }
    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Return();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) Return();
#endif
    }
    private void Return()
    {
        if (leaving || GameSession.Instance != null && GameSession.Instance.IsLoading) return;
        leaving = true;
        StopAllCoroutines();
        if (GameSession.Instance != null) GameSession.Instance.ReturnToMainMenu();
        else SceneManager.LoadScene(GameSession.MenuScene);
    }
}

// Runtime, screen-filling comic panels for the boss ending.
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ComicPanelCutscene : MonoBehaviour
{
    [Header("Comic panels")]
    [SerializeField] private Sprite[] panels;
    [SerializeField, TextArea(2, 5)] private string[] captions;
    [SerializeField, Min(0f)] private float fadeDuration = 0.35f;

    private Canvas canvas;
    private CanvasGroup canvasGroup;
    private Image panelImage;
    private TMP_Text captionText;
    private TMP_Text promptText;
    private Coroutine playback;
    private Action onComplete;
    private Sprite[] activePanels;
    private string[] activeCaptions;
    private float previousTimeScale = 1f;
    private readonly List<Behaviour> disabledControls = new List<Behaviour>();

    public bool IsPlaying => playback != null;

    public void Play(Action completed = null)
    {
        PlayPanels(panels, captions, completed);
    }

    public void PlayPanels(Sprite[] selectedPanels, string[] selectedCaptions, Action completed = null)
    {
        if (playback != null)
            return;

        activePanels = selectedPanels;
        activeCaptions = selectedCaptions;
        onComplete = completed;
        playback = StartCoroutine(PlaySequence());
    }

    private IEnumerator PlaySequence()
    {
        EnsureUi();
        LockGameplay();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        canvas.enabled = true;

        int panelCount = Mathf.Max(activePanels != null ? activePanels.Length : 0,
                                   activeCaptions != null ? activeCaptions.Length : 0);
        if (panelCount == 0)
            panelCount = 1;

        for (int i = 0; i < panelCount; i++)
        {
            Sprite panel = activePanels != null && i < activePanels.Length ? activePanels[i] : null;
            panelImage.sprite = panel;
            panelImage.enabled = panel != null;

            string caption = activeCaptions != null && i < activeCaptions.Length ? activeCaptions[i] : null;
            captionText.text = string.IsNullOrWhiteSpace(caption)
                ? (panel != null ? string.Empty : "Add comic panel sprites and captions to this cutscene in the Inspector.")
                : caption;

            promptText.text = i + 1 < panelCount
                ? "Z  ·  NEXT"
                : "Z  ·  CLOSE";

            canvasGroup.alpha = 0f;
            yield return Fade(0f, 1f);
            while (!GameControls.Down(GameAction.Dialogue))
                yield return null;
            yield return Fade(1f, 0f);
        }

        Finish();
    }

    private void EnsureUi()
    {
        if (canvas != null)
            return;

        GameObject root = new GameObject("Comic Cutscene Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGroup = root.GetComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = true;
        canvas.enabled = false;

        Image backdrop = MakeImage("Dark Backdrop", root.transform, new Color(0.025f, 0.02f, 0.025f, 1f));
        Stretch(backdrop.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        Image frame = MakeImage("Panel Frame", root.transform, new Color(0.16f, 0.12f, 0.13f, 1f));
        Stretch(frame.rectTransform, new Vector2(0.035f, 0.055f), new Vector2(0.965f, 0.945f),
            Vector2.zero, Vector2.zero);

        panelImage = MakeImage("Comic Artwork", frame.transform, Color.white);
        panelImage.preserveAspect = true;
        Stretch(panelImage.rectTransform, new Vector2(0.035f, 0.255f), new Vector2(0.965f, 0.965f),
            Vector2.zero, Vector2.zero);
        panelImage.enabled = false;

        Image captionPlate = MakeImage("Caption Plate", frame.transform, new Color(0.035f, 0.025f, 0.03f, 0.96f));
        Stretch(captionPlate.rectTransform, new Vector2(0.035f, 0.035f), new Vector2(0.965f, 0.235f),
            Vector2.zero, Vector2.zero);

        captionText = MakeText("Caption", captionPlate.transform, 30f, TextAlignmentOptions.Center);
        Stretch(captionText.rectTransform, new Vector2(0.035f, 0.08f), new Vector2(0.965f, 0.92f),
            Vector2.zero, Vector2.zero);
        captionText.color = new Color(1f, 0.94f, 0.88f, 1f);

        promptText = MakeText("Continue Prompt", root.transform, 20f, TextAlignmentOptions.Right);
        Stretch(promptText.rectTransform, new Vector2(0.72f, 0.012f), new Vector2(0.955f, 0.05f),
            Vector2.zero, Vector2.zero);
        promptText.color = new Color(0.9f, 0.84f, 0.78f, 0.9f);
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text MakeText(string name, Transform parent, float size, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TMP_Text text = go.GetComponent<TMP_Text>();
        text.fontSize = size;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private IEnumerator Fade(float from, float to)
    {
        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / fadeDuration));
            yield return null;
        }
        canvasGroup.alpha = to;
    }

    private void LockGameplay()
    {
        HeroKnight hero = FindFirstObjectByType<HeroKnight>();
        if (hero == null)
            return;

        DisableControl(hero);
        DisableControl(hero.GetComponent<HeroKnightCombat>());
        DisableControl(hero.GetComponent<ScreenArchetypeStrike>());
        Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
        if (body != null)
            body.linearVelocity = Vector2.zero;
    }

    private void DisableControl(Behaviour control)
    {
        if (control != null && control.enabled)
        {
            control.enabled = false;
            disabledControls.Add(control);
        }
    }

    private void Finish()
    {
        Time.timeScale = previousTimeScale;
        foreach (Behaviour control in disabledControls)
            if (control != null)
                control.enabled = true;
        disabledControls.Clear();

        if (canvas != null)
            canvas.enabled = false;

        playback = null;
        activePanels = null;
        activeCaptions = null;
        Action completed = onComplete;
        onComplete = null;
        completed?.Invoke();
    }

    private void OnDisable()
    {
        if (playback != null)
        {
            StopCoroutine(playback);
            Finish();
        }
    }
}

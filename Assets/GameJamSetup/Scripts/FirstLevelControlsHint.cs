using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class FirstLevelControlsHint : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && (scene.name == "Level_1" || scene.name == "Level_1_Start"))
            new GameObject("Controls Hint").AddComponent<FirstLevelControlsHint>();
    }
    private IEnumerator Start()
    {
        while (GameSession.Instance != null && GameSession.Instance.IsLoading) yield return null;
        var player = FindFirstObjectByType<HeroKnightCombat>();
        if (player == null) { Destroy(gameObject); yield break; }
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var label = new GameObject("Controls Hint Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(transform, false);
        var text = label.GetComponent<TextMeshProUGUI>();
        var theme = Resources.Load<GameUITheme>("GameMenuTheme");
        if (theme != null && theme.font != null) text.font = theme.font;
        text.text = "Press escape and go in controls for keybinds";
        text.fontSize = 25;
        text.alignment = TextAlignmentOptions.TopRight;
        text.color = Color.white;
        text.raycastTarget = false;
        text.outlineWidth = .2f;
        text.outlineColor = Color.black;
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-36, -36);
        rect.sizeDelta = new Vector2(720, 130);
        float initialX = player.transform.position.x;
        while (player != null && (GameSession.InputBlocked || Mathf.Abs(GameControls.Horizontal()) < .01f ||
            Mathf.Abs(player.transform.position.x - initialX) < .05f)) yield return null;
        for (float elapsed = 0f; elapsed < 10f; elapsed += Time.deltaTime)
        {
            text.alpha = 1f - Mathf.Clamp01(elapsed / 10f);
            yield return null;
        }
        Destroy(gameObject);
    }
}

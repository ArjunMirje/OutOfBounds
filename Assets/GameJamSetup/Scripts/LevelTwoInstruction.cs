using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class LevelTwoInstruction : MonoBehaviour
{
    public const string SceneName = "Level_2_Instruction";
    public const string ParryRewardScene = "Level_3_Instruction";
    public const string IceWarningScene = "Ice_Curse_Warning";
    public static bool IsShowing => SceneManager.GetActiveScene().name == SceneName ||
        SceneManager.GetActiveScene().name == IceWarningScene ||
        SceneManager.GetActiveScene().name == ParryRewardScene;
    private IEnumerator Start()
    {
        var camera = new GameObject("Instruction Camera", typeof(Camera)).GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 0;
        var root = new GameObject("Instruction", typeof(Canvas), typeof(CanvasScaler));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var label = new GameObject("Attack Instruction", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(root.transform, false);
        var text = label.GetComponent<TextMeshProUGUI>();
        var theme = Resources.Load<GameUITheme>("GameMenuTheme");
        if (theme != null && theme.font != null) text.font = theme.font;
        bool iceWarning = SceneManager.GetActiveScene().name == IceWarningScene;
        bool parryReward = SceneManager.GetActiveScene().name == ParryRewardScene;
        text.text = parryReward ? "Now parrying regains some of your health and mana" : iceWarning ? "Your shield has been cursed\nIt no longer functions the same way." :
            "Press \"F\" to perform a multiple damaging attack";
        text.fontSize = 38;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = new Vector2(1600, 300);
        while (GameSession.Instance != null && GameSession.Instance.IsLoading) yield return null;
        float elapsed = 0f;
        while (elapsed < 5f && !Input.GetKeyDown(KeyCode.Z))
        { elapsed += Time.unscaledDeltaTime; yield return null; }
        if (GameSession.Instance != null) GameSession.Instance.LoadGameplayScene(parryReward ? "Level_3" : iceWarning ? "ArjunICE" : "Level_2");
        else SceneManager.LoadScene(parryReward ? "Level_3" : iceWarning ? "ArjunICE" : "Level_2");
    }
}

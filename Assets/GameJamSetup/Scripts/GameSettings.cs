using System;
using System.Collections.Generic;
using UnityEngine;

public enum GameAction
{
    MoveLeft, MoveRight, Jump, Roll, Attack, Parry, Special, Interact, Checkpoint, Dialogue
}

public static class GameControls
{
    private const string Prefix = "HollowCrown.Key.";
    private static readonly Dictionary<GameAction, KeyCode> Defaults = new Dictionary<GameAction, KeyCode>
    {
        { GameAction.MoveLeft, KeyCode.A }, { GameAction.MoveRight, KeyCode.D },
        { GameAction.Jump, KeyCode.Space }, { GameAction.Roll, KeyCode.LeftShift },
        { GameAction.Attack, KeyCode.Mouse0 }, { GameAction.Parry, KeyCode.Mouse1 },
        { GameAction.Special, KeyCode.F }, { GameAction.Interact, KeyCode.E },
        { GameAction.Checkpoint, KeyCode.G }, { GameAction.Dialogue, KeyCode.Z }
    };
    private static KeyCode[] allKeys;
    public static void ResetDefaults()
    {
        foreach (GameAction action in Defaults.Keys) PlayerPrefs.DeleteKey(Prefix + action);
        PlayerPrefs.Save();
    }

    public static KeyCode Get(GameAction action) => (KeyCode)PlayerPrefs.GetInt(Prefix + action, (int)Defaults[action]);
    public static bool Down(GameAction action) => Input.GetKeyDown(Get(action));
    public static bool Up(GameAction action) => Input.GetKeyUp(Get(action));
    public static bool Held(GameAction action) => Input.GetKey(Get(action));
    public static float Horizontal()
    {
        float keyboard = (Held(GameAction.MoveRight) ? 1f : 0f) - (Held(GameAction.MoveLeft) ? 1f : 0f);
        if (Mathf.Abs(keyboard) > 0.01f) return keyboard;
        return Input.GetAxisRaw("Horizontal");
    }
    public static string Display(GameAction action)
    {
        string value = Get(action).ToString();
        if (value == "Mouse0") return "Left Mouse";
        if (value == "Mouse1") return "Right Mouse";
        if (value == "LeftShift") return "Left Shift";
        return value;
    }
    public static void Set(GameAction action, KeyCode key)
    {
        PlayerPrefs.SetInt(Prefix + action, (int)key);
        PlayerPrefs.Save();
    }
    public static bool TryGetPressedKey(out KeyCode key)
    {
        if (allKeys == null) allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
        foreach (KeyCode candidate in allKeys)
            if (candidate != KeyCode.None && Input.GetKeyDown(candidate)) { key = candidate; return true; }
        key = KeyCode.None;
        return false;
    }
}

public static class GameAudio
{
    public static float SfxVolume => GameSession.Instance != null ? GameSession.Instance.Settings.SfxVolume : 1f;
    public static bool ScreenShake => GameSession.Instance == null || GameSession.Instance.Settings.ScreenShakeEnabled;
    public static bool VisualFlashes => GameSession.Instance == null || GameSession.Instance.Settings.VisualFlashesEnabled;
    public static float DialogueSpeed => GameSession.Instance != null ? GameSession.Instance.Settings.DialogueSpeed : 1f;
}

public sealed class GameSettings
{
    private const string Prefix = "HollowCrown.";
    public float MasterVolume { get; private set; }
    public float MusicVolume { get; private set; }
    public float SfxVolume { get; private set; }
    public bool ScreenShakeEnabled { get; private set; }
    public bool VisualFlashesEnabled { get; private set; }
    public float DialogueSpeed { get; private set; }
    public bool Fullscreen { get; private set; }
    public bool VSync { get; private set; }
    public int ResolutionIndex { get; private set; }
    public readonly List<Vector2Int> Resolutions = new List<Vector2Int>();
    public string[] ResolutionLabels => Resolutions.ConvertAll(size => size.x + " x " + size.y).ToArray();
    public event Action Changed;

    public GameSettings()
    {
        foreach (Resolution mode in Screen.resolutions)
        {
            var size = new Vector2Int(mode.width, mode.height);
            if (!Resolutions.Contains(size)) Resolutions.Add(size);
        }
        var current = new Vector2Int(Mathf.Max(640, Screen.width), Mathf.Max(360, Screen.height));
        if (!Resolutions.Contains(current)) Resolutions.Add(current);
        Resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Master", 1f));
        const string musicMigrationKey = Prefix + "MusicDefault75Applied";
        if (PlayerPrefs.GetInt(musicMigrationKey, 0) == 0)
        {
            if (!PlayerPrefs.HasKey(Prefix + "Music") || PlayerPrefs.GetFloat(Prefix + "Music", 0f) <= 0.0001f)
                PlayerPrefs.SetFloat(Prefix + "Music", 0.75f);
            PlayerPrefs.SetInt(musicMigrationKey, 1);
            PlayerPrefs.Save();
        }
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Music", 0.75f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Sfx", 0.85f));
        ScreenShakeEnabled = PlayerPrefs.GetInt(Prefix + "ScreenShake", 1) != 0;
        VisualFlashesEnabled = PlayerPrefs.GetInt(Prefix + "VisualFlashes", 1) != 0;
        DialogueSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "DialogueSpeed", 1f), 0.5f, 3f);
        Fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", Screen.fullScreen ? 1 : 0) != 0;
        VSync = PlayerPrefs.GetInt(Prefix + "VSync", 1) != 0;
        var saved = new Vector2Int(PlayerPrefs.GetInt(Prefix + "Width", current.x), PlayerPrefs.GetInt(Prefix + "Height", current.y));
        ResolutionIndex = Resolutions.IndexOf(saved);
        if (ResolutionIndex < 0) ResolutionIndex = Resolutions.IndexOf(current);
        ApplyRuntime();
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        if (!Application.isEditor && PlayerPrefs.HasKey(Prefix + "Width")) ApplyDisplay();
    }

    public void SetMaster(float value) { MasterVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Prefix + "Master", MasterVolume); ApplyRuntime(); Changed?.Invoke(); }
    public void SetMusic(float value) { MusicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Prefix + "Music", MusicVolume); Changed?.Invoke(); }
    public void SetSfx(float value) { SfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Prefix + "Sfx", SfxVolume); Changed?.Invoke(); }
    public void SetScreenShake(bool value) { ScreenShakeEnabled = value; PlayerPrefs.SetInt(Prefix + "ScreenShake", value ? 1 : 0); Changed?.Invoke(); }
    public void SetVisualFlashes(bool value) { VisualFlashesEnabled = value; PlayerPrefs.SetInt(Prefix + "VisualFlashes", value ? 1 : 0); Changed?.Invoke(); }
    public void SetDialogueSpeed(float value) { DialogueSpeed = Mathf.Clamp(value, 0.5f, 3f); PlayerPrefs.SetFloat(Prefix + "DialogueSpeed", DialogueSpeed); Changed?.Invoke(); }
    public void ApplyRuntime() => AudioListener.volume = MasterVolume;
    public void SetResolution(int index) { ResolutionIndex = Mathf.Clamp(index, 0, Resolutions.Count - 1); ApplyDisplay(); }
    public void SetFullscreen(bool value) { Fullscreen = value; ApplyDisplay(); }
    public void SetVSync(bool value) { VSync = value; QualitySettings.vSyncCount = value ? 1 : 0; PlayerPrefs.SetInt(Prefix + "VSync", value ? 1 : 0); }

    private void ApplyDisplay()
    {
        Vector2Int size = Resolutions[ResolutionIndex];
        PlayerPrefs.SetInt(Prefix + "Width", size.x); PlayerPrefs.SetInt(Prefix + "Height", size.y);
        PlayerPrefs.SetInt(Prefix + "Fullscreen", Fullscreen ? 1 : 0);
        if (!Application.isEditor) Screen.SetResolution(size.x, size.y,
            Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }
    public void Save() => PlayerPrefs.Save();
}

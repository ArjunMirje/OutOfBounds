using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

[DefaultExecutionOrder(-10000)]
public class GameSession : MonoBehaviour
{
    public const string MenuScene = "Main Menu";
    public static GameSession Instance { get; private set; }
    public static bool InputBlocked => LevelTwoInstruction.IsShowing || BossEndingChoice.IsChoosing || BossDefeatSequence.IsStaging || Instance != null && (Instance.IsLoading || Instance.IsPaused ||
        Instance.menuVisible || CombatHitStop.IsActive || Time.frameCount <= Instance.blockInputThroughFrame);
    public bool IsLoading { get; private set; }
    public bool IsPaused { get; private set; }
    public GameSettings Settings { get; private set; }
    public GameSessionProgress Progress { get; private set; }
    private GameUITheme theme;
    private GameInterface ui;
    private AudioSource music;
    private Coroutine musicFade;
    private float musicWeight = 1f;
    private AudioClip beforeArenaMusic;
    private ArenaController musicArena;
    private HeroKnightCombat player;
    private Transform playerRoot;
    private Rigidbody2D playerBody;
    private bool menuVisible, loadInFlight;
    private float previousTimeScale = 1f;
    private int blockInputThroughFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance == null) new GameObject("Game Session").AddComponent<GameSession>();
    }
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        IsLoading = true;
        Time.timeScale = 0f;
        theme = Resources.Load<GameUITheme>("GameMenuTheme");
        Settings = new GameSettings();
        Progress = new GameSessionProgress();
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false; music.loop = true; music.spatialBlend = 0f;
        music.volume = Settings.MusicVolume;
        Settings.Changed += ApplyMusicVolume;
        ui = new GameInterface(this, theme);
        SceneManager.sceneLoaded += SceneLoaded;
    }
    private void Update()
    {
        ui?.Tick();
        if (SceneManager.GetActiveScene().name == CreditsController.SceneName || BossEndingChoice.IsChoosing || BossDefeatSequence.IsStaging || IsLoading || OpeningCutsceneController.IsCinematicScene(SceneManager.GetActiveScene().name)) return;
        if (ui != null && ui.IsCapturingBinding) return;
        if (menuVisible)
        {
            if (ui.HandleCreditsInput()) return;
            if (Time.frameCount > blockInputThroughFrame && AnyButtonPressed()) ContinueGame();
            return;
        }
        if (EscapePressed()) { if (IsPaused) ui.Escape(); else Pause(); }
        if (IsPaused || InputBlocked || player == null || player.IsDead) return;
    }
    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        IsLoading = true; IsPaused = false; Time.timeScale = 0f;
        player = null; playerRoot = null; playerBody = null;
        ui.EnsureEventSystem();
        StartCoroutine(SceneReady(scene));
    }
    private IEnumerator SceneReady(Scene scene)
    {
        // Wait for scene objects to finish Start before restoring their data.
        yield return null;
        try
        {
            menuVisible = scene.name == MenuScene;
            if (menuVisible)
            {
                foreach (Canvas old in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (!old.transform.IsChildOf(transform)) old.enabled = false;
                ui.ShowMenu();
            }
            else
            {
                player = FindFirstObjectByType<HeroKnightCombat>();
                if (player != null)
                {
                    playerBody = player.GetComponentInParent<Rigidbody2D>();
                    playerRoot = playerBody != null ? playerBody.transform : player.transform;
                    Physics2D.SyncTransforms();
                    SnapCamera();
                }
                ui.ShowGameplay();
            }
            PlaySceneMusic(scene.name);
        }
        catch (System.Exception error)
        {
            Debug.LogException(error);
            ui.ShowGameplay(); ui.Notify("The level could not finish loading. See the Console.");
        }
        finally
        {
            IsLoading = false; IsPaused = false; loadInFlight = false;
            Time.timeScale = 1f; blockInputThroughFrame = Time.frameCount + 1;
            Cursor.visible = menuVisible || scene.name == CreditsController.SceneName; Cursor.lockState = CursorLockMode.None;
        }
    }
    public void ContinueGame()
    {
        if (IsLoading || loadInFlight) return;
        string destination = Application.CanStreamedLevelBeLoaded(OpeningCutsceneController.SceneName) ? OpeningCutsceneController.SceneName : FirstGameplaySceneInBuildOrder();
        if (CheckpointProgress.TryGetCurrentScene(out string checkpointScene) &&
            Application.CanStreamedLevelBeLoaded(checkpointScene))
            destination = checkpointScene;
        if (string.IsNullOrEmpty(destination))
        {
            ui.Notify("No enabled gameplay scene was found after the Main Menu in the active Build Profile.");
            return;
        }
        PlayerGravestoneRespawn.QueueSavedCheckpointForScene(destination);
        StartCoroutine(LoadSceneRoutine(destination));
    }
    public void LoadGameplayScene(string name)
    {
        if (IsLoading || loadInFlight || string.IsNullOrEmpty(name) || name == MenuScene) return;
        if (name == "Level_3" && !LevelTwoInstruction.IsShowing) name = LevelTwoInstruction.ParryRewardScene;
        if (name == "ArjunICE" && !LevelTwoInstruction.IsShowing) name = LevelTwoInstruction.IceWarningScene;
        if (name == "Level_2" && !LevelTwoInstruction.IsShowing) name = LevelTwoInstruction.SceneName;
        StartCoroutine(LoadSceneRoutine(name));
    }
    private static string FirstGameplaySceneInBuildOrder()
    {
        for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(index);
            if (string.IsNullOrEmpty(path)) continue;
            string sceneName = Path.GetFileNameWithoutExtension(path);
            if (sceneName == CreditsController.SceneName || sceneName == MenuScene || OpeningCutsceneController.IsCinematicScene(sceneName)) continue;
            if (Application.CanStreamedLevelBeLoaded(sceneName)) return sceneName;
        }
        return null;
    }
    private IEnumerator LoadSceneRoutine(string name)
    {
        if (name == "Level_3" && !LevelTwoInstruction.IsShowing) name = LevelTwoInstruction.ParryRewardScene;
        if (name == "ArjunICE" && !LevelTwoInstruction.IsShowing) name = LevelTwoInstruction.IceWarningScene;
        if (name == "Level_2" && !LevelTwoInstruction.IsShowing) name = LevelTwoInstruction.SceneName;
        if (!Application.CanStreamedLevelBeLoaded(name))
        {
            ui.Notify("Scene " + name + " is missing from the Build Profiles scene list."); yield break;
        }
        IsLoading = true; loadInFlight = true; IsPaused = false; Time.timeScale = 0f;
        ui.ShowLoading(0f); yield return null;
        AsyncOperation operation = null;
        try { operation = SceneManager.LoadSceneAsync(name); }
        catch (System.Exception error) { Debug.LogException(error); }
        if (operation == null)
        {
            IsLoading = false; loadInFlight = false; menuVisible = true; Time.timeScale = 1f;
            ui.ShowMenu(); ui.Notify("Unable to load the level. Press a button to retry."); yield break;
        }
        operation.allowSceneActivation = false;
        float startedAt = Time.unscaledTime;
        while (operation.progress < 0.9f || Time.unscaledTime - startedAt < 0.65f)
        {
            ui.ShowLoading(Mathf.Clamp01(operation.progress / 0.9f) * 0.95f); yield return null;
        }
        ui.ShowLoading(1f); yield return null; operation.allowSceneActivation = true;
    }
    public void Pause()
    {
        if (SceneManager.GetActiveScene().name == CreditsController.SceneName || BossEndingChoice.IsChoosing || BossDefeatSequence.IsStaging || IsLoading || menuVisible || IsPaused ||
            OpeningCutsceneController.IsCinematicScene(SceneManager.GetActiveScene().name)) return;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        IsPaused = true; Time.timeScale = 0f;
        Cursor.visible = true; Cursor.lockState = CursorLockMode.None; ui.ShowPause();
    }
    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false; Time.timeScale = previousTimeScale;
        blockInputThroughFrame = Time.frameCount + 1;
        Settings.Save(); ui.ShowGameplay(); Cursor.visible = false;
    }
    public void SaveAndExit()
    {
        Settings.Save();
        ReturnToMainMenu();
    }
    public void RestartFromCheckpoint()
    {
        if (IsLoading || loadInFlight || menuVisible) return;
        PlayerGravestoneRespawn respawn = FindFirstObjectByType<PlayerGravestoneRespawn>();
        if (respawn == null || !respawn.QueueRestartFromCheckpoint())
        {
            ui.Notify("The player respawn component could not be found.");
            return;
        }
        StartCoroutine(LoadSceneRoutine(SceneManager.GetActiveScene().name));
    }
    public void ReturnToMainMenu()
    {
        if (!IsLoading && !loadInFlight) StartCoroutine(LoadSceneRoutine(MenuScene));
    }
    private void SnapCamera()
    {
        Camera main = Camera.main;
        if (main == null) return;
        CameraFollow follow = main.GetComponent<CameraFollow>();
        if (follow != null && follow.Target != null)
            follow.SnapToTarget();
    }
    public static bool IsGameScene(string scene) => !string.IsNullOrEmpty(scene) && scene != MenuScene && !OpeningCutsceneController.IsCinematicScene(scene) &&
        Application.CanStreamedLevelBeLoaded(scene);
    public static bool HasCompletedEvent(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        if (Instance != null && Instance.Progress.completedEvents.Contains(key)) return true;
        return GameSaveStore.TryRead(out GameSaveData save) && save.completedEvents.Contains(key);
    }
    public static void CompleteEvent(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (Instance != null) AddOnce(Instance.Progress.completedEvents, key);
        GameSaveStore.TryRead(out GameSaveData save);
        AddOnce(save.completedEvents, key);
        GameSaveStore.Write(save);
    }
    private static void AddOnce(System.Collections.Generic.List<string> list, string value) { if (!list.Contains(value)) list.Add(value); }
    private void ApplyMusicVolume() { if (music != null) music.volume = Settings.MusicVolume * musicWeight; }
    public void BeginArenaMusic(ArenaController arena)
    {
        if (theme == null || theme.arenaMusic == null || musicArena != null) return;
        musicArena = arena;
        beforeArenaMusic = music.clip;
        TransitionMusic(theme.arenaMusic);
    }
    public void EndArenaMusic(ArenaController arena)
    {
        if (musicArena != arena) return;
        musicArena = null;
        TransitionMusic(beforeArenaMusic);
        beforeArenaMusic = null;
    }
    public void FadeOutSceneMusic() => TransitionMusic(null);
    private void TransitionMusic(AudioClip next)
    {
        if (!isActiveAndEnabled || music == null) return;
        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = StartCoroutine(FadeSceneMusic(next));
    }
    private IEnumerator FadeSceneMusic(AudioClip next)
    {
        float from = musicWeight;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime)
        { musicWeight = Mathf.Lerp(from, 0f, t); ApplyMusicVolume(); yield return null; }
        music.Stop(); music.clip = next; musicWeight = 0f; ApplyMusicVolume();
        if (next != null)
        {
            music.Play();
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime)
            { musicWeight = t; ApplyMusicVolume(); yield return null; }
            musicWeight = 1f; ApplyMusicVolume();
        }
        musicFade = null;
    }
    private void PlaySceneMusic(string scene)
    {
        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = null; musicArena = null; beforeArenaMusic = null;
        musicWeight = 1f; ApplyMusicVolume();
        if (OpeningCutsceneController.IsCinematicScene(scene)) { music.Stop(); music.clip = null; return; }
        if (theme == null) return;
        AudioClip clip = (scene == MenuScene || scene == CreditsController.SceneName) ? theme.menuMusic : scene == "ArjunICE" ? theme.iceMusic :
            scene == "Arjun_Fire" ? theme.fireMusic : theme.forestMusic;
        if (clip == null || music.clip == clip && music.isPlaying) return;
        music.clip = clip; music.Play();
    }
    private void OnApplicationFocus(bool focus)
    {
        if (!focus && !Application.isEditor && !menuVisible && !IsLoading) Pause();
    }
    private void OnApplicationQuit() { if (Instance == this) Settings?.Save(); }
    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= SceneLoaded;
        if (Settings != null) Settings.Changed -= ApplyMusicVolume;
        Instance = null; Time.timeScale = 1f; Cursor.visible = true;
    }
    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }
    private static bool AnyButtonPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
        if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame ||
            Mouse.current.middleButton.wasPressedThisFrame || Mouse.current.backButton.wasPressedThisFrame || Mouse.current.forwardButton.wasPressedThisFrame)) return true;
        foreach (Gamepad pad in Gamepad.all)
            foreach (var control in pad.allControls)
                if (control is ButtonControl button && button.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.anyKeyDown) return true;
#endif
        return false;
    }
}


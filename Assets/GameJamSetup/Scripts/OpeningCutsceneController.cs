using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class OpeningCutsceneController : MonoBehaviour
{
    public const string SceneName = "OpeningCutscene";
    [Header("Sequence / completion")]
    public OpeningCutsceneShot[] shots;
    public string gameplayScene = "Level_1";
    [Header("Scene UI references")]
    public RectTransform viewport;
    public RawImage imageDisplay;
    public TMP_Text dialogueText;
    [HideInInspector] public int presentationVersion;
    public Image fadeOverlay;
    [Header("Timing")]
    [Min(0f)] public float secondsPerCharacter = 0.03f;
    [Min(0.01f)] public float fadeSeconds = 0.65f;
    [Min(0f)] public float holdAfterTextSeconds = 5f;
    public bool zoomOverWholeShot = true;
    [Header("Cutscene soundtrack (scene-visible sources)")]
    public AudioSource musicSourceA, musicSourceB;
    [Min(0.01f)] public float musicFadeSeconds = 3f;
    [Range(0f, 1f)] public float soundtrackVolume = 0.8f;
    private float musicWeightA, musicWeightB;
    private bool activeSourceA;
    private AudioClip currentMusic;
    private Coroutine musicRoutine;
    private int shotIndex, lineIndex;
    private float zoomElapsed, typedCharacters, holdElapsed, effectiveZoomDuration;
    private bool transitioning = true, finishing, ready;

    private IEnumerator Start()
    {
        if (!ValidSequence()) { Debug.LogError("Opening cutscene has missing images, narration or UI references.", this); yield break; }
        fadeOverlay.color = Color.black;
        if (endingMode) PrepareEnding();
        while (GameSession.Instance != null && GameSession.Instance.IsLoading) yield return null;
        SelectShot();
        ready = true;
        yield return Fade(1f, 0f);
        transitioning = false;
    }
    private bool ValidSequence()
    {
        if (viewport == null || imageDisplay == null || dialogueText == null || fadeOverlay == null || shots == null || shots.Length == 0) return false;
        if (endingMode && (dialoguePanel == null || speakerName == null || endingTitle == null)) return false;
        foreach (var shot in shots)
        {
            if (shot == null || shot.image == null || shot.narration == null || shot.narration.Length == 0) return false;
            if (endingMode && (shot.speakers == null || shot.speakers.Length != shot.narration.Length)) return false;
        }
        return true;
    }
    private void Update()
    {
        ApplyMusicVolume();
        if (endingMode) UpdateEndingAudio();
        if (!ready || finishing || GameSession.Instance != null && GameSession.Instance.IsLoading) return;
        if (Input.GetKeyDown(KeyCode.Z))
        {
            StopAllCoroutines();
            finishing = true;
            if (endingMode)
            {
                StopEndingAudio();
                if (BossEndingChoice.ConsumeArrival(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
                    GameSession.CompleteEvent(completionEvent);
                if (completionScene == GameSession.MenuScene) GameSession.Instance.ReturnToMainMenu();
                else GameSession.Instance.LoadGameplayScene(completionScene);
            }
            else StartCoroutine(Finish());
            return;
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        AdvancePlayback(dt);
        ApplyFraming();
    }
    private void AdvancePlayback(float dt)
    {
        if (endingMode) { AdvanceEndingPlayback(dt); return; }
        if (!transitioning)
        {
            zoomElapsed += dt;
            if (!FullyRevealed)
            {
                typedCharacters += secondsPerCharacter <= 0f ? 100000f : dt * GameAudio.DialogueSpeed / secondsPerCharacter;
                dialogueText.maxVisibleCharacters = Mathf.Min(dialogueText.textInfo.characterCount, (int)typedCharacters);
                holdElapsed = 0f;
            }
            else
            {
                holdElapsed += dt;
                if (holdElapsed >= holdAfterTextSeconds)
                {
                    if (++lineIndex < shots[shotIndex].narration.Length) SelectLine();
                    else StartCoroutine(NextShot());
                }
            }
        }
    }
    private bool FullyRevealed => dialogueText.maxVisibleCharacters >= dialogueText.textInfo.characterCount;
    private void SelectShot()
    {
        zoomElapsed = 0f;
        lineIndex = 0;
        imageDisplay.texture = shots[shotIndex].image;
        effectiveZoomDuration = shots[shotIndex].zoomDuration;
        if (zoomOverWholeShot)
        {
            effectiveZoomDuration = 0f;
            foreach (string line in shots[shotIndex].narration)
                effectiveZoomDuration += line.Length * secondsPerCharacter / Mathf.Max(0.01f, GameAudio.DialogueSpeed) + holdAfterTextSeconds;
        }
        CueMusic(shots[shotIndex].musicCue);
        if (endingMode) SelectEndingShot();
        SelectLine();
        Canvas.ForceUpdateCanvases();
        ApplyFraming();
    }
    private void SelectLine()
    {
        dialogueText.text = shots[shotIndex].narration[lineIndex];
        if (endingMode) SelectEndingLine();
        dialogueText.maxVisibleCharacters = int.MaxValue;
        dialogueText.ForceMeshUpdate();
        typedCharacters = 0f;
        holdElapsed = 0f;
        dialogueText.maxVisibleCharacters = 0;
    }
    private void ApplyFraming()
    {
        var shot = shots[shotIndex];
        Vector2 area = viewport.rect.size;
        float fit = endingMode && preserveWholeArtwork ? Mathf.Min(area.x / shot.image.width, area.y / shot.image.height) : Mathf.Max(area.x / shot.image.width, area.y / shot.image.height);
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(zoomElapsed / Mathf.Max(0.1f, effectiveZoomDuration)));
        if (endingMode && shot.zoomEase != null) t = Mathf.Clamp01(shot.zoomEase.Evaluate(Mathf.Clamp01(zoomElapsed / Mathf.Max(.1f, effectiveZoomDuration))));
        float zoom = Mathf.Lerp(Mathf.Max(1f, shot.startZoom), Mathf.Max(1f, shot.endZoom), t);
        Vector2 size = new Vector2(shot.image.width, shot.image.height) * fit * zoom;
        imageDisplay.rectTransform.sizeDelta = size;
        Vector2 desired = Vector2.Scale(Vector2.one * 0.5f - shot.focalPoint, size) * t;
        if (endingMode) desired += shot.panOffset * t;
        Vector2 limit = new Vector2(Mathf.Max(0f, size.x - area.x), Mathf.Max(0f, size.y - area.y)) * 0.5f;
        imageDisplay.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(desired.x, -limit.x, limit.x), Mathf.Clamp(desired.y, -limit.y, limit.y));
    }
    private IEnumerator NextShot()
    {
        if (endingMode) { yield return NextEndingShot(); yield break; }
        transitioning = true;
        yield return Fade(0f, 1f);
        if (shotIndex + 1 >= shots.Length) { yield return Finish(); yield break; }
        shotIndex++;
        SelectShot();
        yield return Fade(1f, 0f);
        transitioning = false;
    }
    private IEnumerator Finish()
    {
        finishing = true;
        transitioning = true;
        if (musicRoutine != null) StopCoroutine(musicRoutine);
        musicRoutine = StartCoroutine(FadeMusic(null));
        yield return Fade(fadeOverlay.color.a, 1f);
        yield return musicRoutine;
        if (GameSession.Instance != null) GameSession.Instance.LoadGameplayScene(gameplayScene);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(gameplayScene);
    }
    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;
        while (elapsed < Mathf.Max(0.01f, fadeSeconds))
        {
            fadeOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, elapsed / Mathf.Max(0.01f, fadeSeconds)));
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            yield return null;
        }
        fadeOverlay.color = new Color(0f, 0f, 0f, to);
    }
    private void CueMusic(AudioClip clip)
    {
        if (!Application.isPlaying || clip == null || clip == currentMusic || musicSourceA == null || musicSourceB == null) return;
        if (musicRoutine != null) StopCoroutine(musicRoutine);
        musicRoutine = StartCoroutine(FadeMusic(clip));
    }
    private IEnumerator FadeMusic(AudioClip clip)
    {
        if (musicSourceA == null || musicSourceB == null) yield break;
        currentMusic = clip;
        float fromA = musicWeightA, fromB = musicWeightB;
        float toA = 0f, toB = 0f;
        if (clip != null)
        {
            activeSourceA = !activeSourceA;
            var source = activeSourceA ? musicSourceA : musicSourceB;
            source.Stop(); source.clip = clip; source.loop = true; source.volume = 0f;
            source.Play();
            toA = activeSourceA ? 1f : 0f;
            toB = activeSourceA ? 0f : 1f;
        }
        float elapsed = 0f;
        while (elapsed < Mathf.Max(0.01f, musicFadeSeconds))
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(0.01f, musicFadeSeconds));
            musicWeightA = Mathf.Lerp(fromA, toA, t);
            musicWeightB = Mathf.Lerp(fromB, toB, t);
            ApplyMusicVolume();
            elapsed += Mathf.Min(Time.unscaledDeltaTime, .1f);
            yield return null;
        }
        musicWeightA = toA; musicWeightB = toB;
        ApplyMusicVolume();
        if (toA == 0f) musicSourceA.Stop();
        if (toB == 0f) musicSourceB.Stop();
    }
    private void ApplyMusicVolume()
    {
        float volume = soundtrackVolume * (GameSession.Instance != null ? GameSession.Instance.Settings.MusicVolume : 1f);
        if (musicSourceA != null) musicSourceA.volume = volume * musicWeightA;
        if (musicSourceB != null) musicSourceB.volume = volume * musicWeightB;
    }
}

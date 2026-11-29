using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Optional ending features on the opening player: the opening's automatic playback is unchanged.
public sealed partial class OpeningCutsceneController
{
    public const string EndingOneScene = "Ending_1_Cutscene", EndingTwoScene = "Ending_2_Cutscene";
    public static bool IsCinematicScene(string scene) => scene == LevelTwoInstruction.ParryRewardScene || scene == LevelTwoInstruction.IceWarningScene || scene == LevelTwoInstruction.SceneName || scene == SceneName || scene == EndingOneScene || scene == EndingTwoScene;
    [Header("Ending mode (off for the opening)")]
    public bool endingMode;
    [Tooltip("Fit the entire artwork with intentional black bars instead of cropping at narrow aspect ratios.")]
    public bool preserveWholeArtwork = false;
    public GameObject dialoguePanel;
    public TMP_Text speakerName, endingTitle;
    public string endingTitleText, completionEvent;
    public string completionScene = GameSession.MenuScene;
    [Min(0f)] public float finalImageHold = 5f, titleHoldSeconds = 4f;
    [Min(.01f)] public float titleFadeSeconds = 1f;
    [Header("Ending audio sources")]
    public AudioSource ambienceSource, atmosphereSource, effectsSource, heartSource;
    private float nextHeartTime, heartStopTime, audioWeight = 1f;
    private bool effectPlayed, heartPlayed;
    public int CurrentShot => shotIndex;
    public int CurrentLine => lineIndex;
    public bool IsTransitioning => transitioning;
    public bool IsFinishing => finishing;
    public bool IsTextRevealed => FullyRevealed;

    private void PrepareEnding()
    {
        dialoguePanel.SetActive(true);
        endingTitle.gameObject.SetActive(false);
    }
    private void SelectEndingShot()
    {
        StopEndingAudio();
        audioWeight = 1f;
        var shot = shots[shotIndex];
        PlayLoop(ambienceSource, shot.ambience);
        PlayLoop(atmosphereSource, shot.atmosphere);
        effectPlayed = heartPlayed = false;
        nextHeartTime = shot.heartDelay;
        heartStopTime = float.PositiveInfinity;
        UpdateEndingAudio();
    }
    private static void PlayLoop(AudioSource source, AudioClip clip)
    {
        if (source == null) return;
        source.Stop(); source.clip = clip; source.loop = true;
        if (clip != null) source.Play();
    }
    private void SelectEndingLine()
    {
        var speakers = shots[shotIndex].speakers;
        string speaker = speakers != null && lineIndex < speakers.Length ? speakers[lineIndex] : "";
        bool named = !string.IsNullOrWhiteSpace(speaker) && !string.Equals(speaker, "NARRATOR", System.StringComparison.OrdinalIgnoreCase);
        speakerName.text = named ? (string.Equals(speaker, "IAN", System.StringComparison.OrdinalIgnoreCase) ? "Ian" :
            string.Equals(speaker, "VAEL", System.StringComparison.OrdinalIgnoreCase) ? "Vael" : speaker) : "";
        speakerName.gameObject.SetActive(named);
        dialogueText.rectTransform.anchorMax = new Vector2(.9f, named ? .73f : .88f);
    }
    private void AdvanceEndingPlayback(float dt)
    {
        if (transitioning) return;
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
                else { StartCoroutine(NextShot()); return; }
            }
        }
        var shot = shots[shotIndex];
        if (!effectPlayed && zoomElapsed >= shot.effectDelay)
        {
            effectPlayed = true;
            if (effectsSource != null && shot.effect != null) effectsSource.PlayOneShot(shot.effect, shot.effectVolume);
        }
        if (heartSource != null && shot.heartPulse != null)
        {
            if (zoomElapsed >= heartStopTime) { heartSource.Stop(); heartStopTime = float.PositiveInfinity; }
            if ((!heartPlayed || shot.heartRepeatSeconds > 0f) && zoomElapsed >= nextHeartTime)
            {
                heartPlayed = true; heartSource.clip = shot.heartPulse; heartSource.loop = false; heartSource.Play();
                heartStopTime = zoomElapsed + shot.heartDuration;
                nextHeartTime = zoomElapsed + Mathf.Max(shot.heartDuration + .1f, shot.heartRepeatSeconds);
            }
        }
    }
    private IEnumerator NextEndingShot()
    {
        transitioning = true;
        dialoguePanel.SetActive(false);
        if (shotIndex + 1 >= shots.Length) { yield return CompleteEnding(); yield break; }
        var shot = shots[shotIndex];
        float normalFade = fadeSeconds;
        fadeSeconds = shot.strikeTransition ? shot.strikeFadeSeconds : shot.transitionSeconds;
        yield return Fade(0f, 1f);
        StopEndingAudio();
        if (shot.strikeTransition)
        {
            if (effectsSource != null && shot.strikeSound != null) effectsSource.PlayOneShot(shot.strikeSound, shot.strikeVolume);
            yield return new WaitForSecondsRealtime(shot.blackHoldSeconds);
        }
        shotIndex++;
        SelectShot();
        dialoguePanel.SetActive(true);
        fadeSeconds = shot.transitionSeconds;
        yield return Fade(1f, 0f);
        fadeSeconds = normalFade;
        transitioning = false;
    }
    private IEnumerator CompleteEnding()
    {
        finishing = true;
        // The last landscape holds without dialogue, including one controlled final pulse on Ending I.
        if (heartSource != null) heartSource.Stop();
        var finalShot = shots[shotIndex];
        if (heartSource != null && finalShot.heartPulse != null)
        {
            heartSource.clip = finalShot.heartPulse; heartSource.Play();
        }
        float elapsed = 0f;
        while (elapsed < finalImageHold)
        {
            elapsed += Time.unscaledDeltaTime;
            zoomElapsed += Time.unscaledDeltaTime; ApplyFraming();
            if (heartSource != null && elapsed >= finalShot.heartDuration) heartSource.Stop();
            yield return null;
        }
        if (musicRoutine != null) StopCoroutine(musicRoutine);
        musicRoutine = StartCoroutine(FadeMusic(null));
        elapsed = 0f;
        float duration = Mathf.Max(.01f, fadeSeconds);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            fadeOverlay.color = new Color(0, 0, 0, t); audioWeight = 1f - t;
            yield return null;
        }
        fadeOverlay.color = Color.black;
        StopEndingAudio();
        if (musicRoutine != null) yield return musicRoutine;
        endingTitle.text = endingTitleText;
        endingTitle.gameObject.SetActive(true);
        yield return FadeTitle(0, 1);
        yield return new WaitForSecondsRealtime(titleHoldSeconds);
        yield return FadeTitle(1, 0);
        // Previewing a scene directly does not write progress.
        if (BossEndingChoice.ConsumeArrival(SceneManager.GetActiveScene().name)) GameSession.CompleteEvent(completionEvent);
        string destination = Application.CanStreamedLevelBeLoaded(completionScene) ? completionScene : GameSession.MenuScene;
        if (GameSession.Instance != null)
        {
            if (destination == GameSession.MenuScene) GameSession.Instance.ReturnToMainMenu();
            else GameSession.Instance.LoadGameplayScene(destination);
        }
        else SceneManager.LoadScene(destination);
    }
    private IEnumerator FadeTitle(float from, float to)
    {
        float elapsed = 0f;
        while (elapsed < Mathf.Max(.01f, titleFadeSeconds))
        {
            elapsed += Time.unscaledDeltaTime;
            endingTitle.alpha = Mathf.Lerp(from, to, elapsed / Mathf.Max(.01f, titleFadeSeconds));
            yield return null;
        }
        endingTitle.alpha = to;
    }
    private void UpdateEndingAudio()
    {
        if (shots == null || shots.Length == 0 || shots[shotIndex] == null) return;
        var shot = shots[shotIndex];
        float sfx = GameAudio.SfxVolume * audioWeight;
        if (ambienceSource != null) ambienceSource.volume = shot.ambienceVolume * sfx;
        if (atmosphereSource != null) atmosphereSource.volume = shot.atmosphereVolume * sfx;
        if (effectsSource != null) effectsSource.volume = sfx;
        if (heartSource != null) heartSource.volume = shot.heartVolume * sfx;
    }
    private void StopEndingAudio()
    {
        foreach (var source in new[] { ambienceSource, atmosphereSource, effectsSource, heartSource })
            if (source != null) source.Stop();
    }
    private void OnDisable()
    {
        if (!endingMode) return;
        StopAllCoroutines(); StopEndingAudio();
        if (musicSourceA != null) musicSourceA.Stop();
        if (musicSourceB != null) musicSourceB.Stop();
        BossEndingChoice.ClearArrival();
    }
}

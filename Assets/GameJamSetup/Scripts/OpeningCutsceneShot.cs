using UnityEngine;

public sealed class OpeningCutsceneShot : MonoBehaviour
{
    public Texture2D image;
    [Tooltip("Optional new loop to crossfade into at this shot. Empty continues the previous loop.")]
    public AudioClip musicCue;
    [TextArea(3, 7)] public string[] narration;
    [Tooltip("One speaker per narration entry. Used by ending scenes only.")]
    public string[] speakers;
    [Min(1f)] public float startZoom = 1f;
    [Min(1f)] public float endZoom = 1.12f;
    [Tooltip("Normalized image coordinates, measured from the bottom left.")]
    public Vector2 focalPoint = new Vector2(0.5f, 0.5f);
    [Min(0.1f)] public float zoomDuration = 18f;
    public Vector2 panOffset;
    public AnimationCurve zoomEase = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [Header("Optional ending audio (empty means silence)")]
    public AudioClip ambience, atmosphere, effect, heartPulse;
    [Range(0f, 1f)] public float ambienceVolume = .18f, atmosphereVolume = .12f, effectVolume = .2f, heartVolume = .08f;
    [Min(0f)] public float effectDelay = .2f, heartDelay = 2f;
    [Min(.1f)] public float heartDuration = 1.5f;
    [Tooltip("Zero plays once; positive repeats at this interval.")]
    [Min(0f)] public float heartRepeatSeconds;
    [Header("Ending transition after this image")]
    public bool strikeTransition;
    public AudioClip strikeSound;
    [Range(0f, 1f)] public float strikeVolume = .25f;
    [Min(.01f)] public float transitionSeconds = .7f, strikeFadeSeconds = .25f;
    [Min(0f)] public float blackHoldSeconds = .45f;
}

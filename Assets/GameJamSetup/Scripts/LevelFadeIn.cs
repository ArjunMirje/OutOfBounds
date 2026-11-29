using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class LevelFadeIn : MonoBehaviour
{
    [SerializeField, Min(0f)] private float blackHoldSeconds = 0.6f;
    [SerializeField, Min(0.01f)] private float fadeSeconds = 2f;

    private Image overlay;
    private float elapsed;

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;

        overlay = GetComponent<Image>();
        overlay.raycastTarget = false;
        overlay.color = Color.black;
        overlay.enabled = true;
        transform.SetAsLastSibling();
        elapsed = 0f;
    }

    private void Update()
    {
        // Editor startup can report several seconds in a single first frame.
        // Cap long frames so the opening fade cannot finish before it is rendered.
        elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        float fadeProgress = Mathf.Clamp01((elapsed - blackHoldSeconds) / fadeSeconds);
        overlay.color = new Color(0f, 0f, 0f, 1f - fadeProgress);
        if (fadeProgress >= 1f)
        {
            overlay.enabled = false;
            enabled = false;
        }
    }
}

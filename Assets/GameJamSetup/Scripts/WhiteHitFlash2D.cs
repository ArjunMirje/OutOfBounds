using System.Collections;
using UnityEngine;

/// <summary>Briefly renders a sprite as solid white when it receives damage.</summary>
public sealed class WhiteHitFlash2D : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float flashDuration = 0.12f;

    private SpriteRenderer target;
    private Material originalMaterial;
    private Material whiteMaterial;
    private Coroutine flashRoutine;

    private void Awake()
    {
        target = GetComponentInChildren<SpriteRenderer>();
        if (target == null)
            return;

        originalMaterial = target.sharedMaterial;
        Shader shader = Shader.Find("GameJam/WhiteHitFlash");
        if (shader != null)
            whiteMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
    }

    public void Flash()
    {
        if (!GameAudio.VisualFlashes) return;
        if (target == null || whiteMaterial == null)
            return;

        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        target.sharedMaterial = whiteMaterial;
        yield return new WaitForSeconds(flashDuration);
        if (target != null)
            target.sharedMaterial = originalMaterial;
        flashRoutine = null;
    }

    private void OnDisable()
    {
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }
        if (target != null)
            target.sharedMaterial = originalMaterial;
    }

    private void OnDestroy()
    {
        if (whiteMaterial != null)
            Destroy(whiteMaterial);
    }
}

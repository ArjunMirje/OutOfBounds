using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ParryRewardCooldownUI : MonoBehaviour
{
    [Header("Visible hierarchy references")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image cooldownFill;

    private float remaining;
    private float duration = 1f;

    public bool IsCoolingDown => remaining > 0f;

    private void Awake()
    {
        if (backgroundImage == null)
            backgroundImage = GetComponent<Image>();
        HideVisuals();
    }

    private void Update()
    {
        if (remaining <= 0f)
            return;

        remaining = Mathf.Max(0f, remaining - Time.deltaTime);
        if (cooldownFill != null)
            cooldownFill.fillAmount = remaining / duration;

        if (remaining <= 0f)
            HideVisuals();
    }

    public void BeginCooldown(float seconds)
    {
        duration = Mathf.Max(0.01f, seconds);
        remaining = duration;
        if (backgroundImage != null)
            backgroundImage.enabled = true;
        if (cooldownFill != null)
        {
            cooldownFill.enabled = true;
            cooldownFill.fillAmount = 1f;
        }
    }

    public void ResetCooldown()
    {
        remaining = 0f;
        HideVisuals();
    }

    private void HideVisuals()
    {
        if (backgroundImage != null)
            backgroundImage.enabled = false;
        if (cooldownFill != null)
        {
            cooldownFill.fillAmount = 0f;
            cooldownFill.enabled = false;
        }
    }
}

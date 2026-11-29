
using UnityEngine;

public class DisappearingPlatform : MonoBehaviour
{
    [Header("Platform Settings")]
    [SerializeField] private bool startOn = true;

    [Header("Timing")]
    [SerializeField] private float toggleInterval = 2f;

    private float timer;
    private Collider2D[] platformColliders;
    private Renderer[] platformRenderers;

    private void Awake()
    {
        platformColliders = GetComponentsInChildren<Collider2D>(true);
        platformRenderers = GetComponentsInChildren<Renderer>(true);
    }

    private void Start()
    {
        SetPlatformState(startOn);
        timer = 0f;
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (timer >= toggleInterval)
        {
            timer -= toggleInterval;
            SetPlatformState(!startOn);
            startOn = !startOn;
        }
    }

    private void SetPlatformState(bool isOn)
    {
        foreach (Renderer platformRenderer in platformRenderers)
        {
            platformRenderer.enabled = isOn;
        }

        foreach (Collider2D platformCollider in platformColliders)
        {
            platformCollider.enabled = isOn;
        }
    }
}

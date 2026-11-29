using UnityEngine;
using UnityEngine.Tilemaps;

public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform Target;
    [Tooltip("Camera framing relative to the player. Positive Y moves the camera upward, making the world and player appear lower on screen.")]
    public Vector2 targetOffset = new Vector2(0f, 1f);

    [Header("Follow tuning")]
    [Tooltip("Retained for existing scene compatibility. New smoothing values below control each axis.")]
    public float FollowSpeed = 5f;
    [Min(0.01f)] public float horizontalFollowSpeed = 7f;
    [Min(0.01f)] public float verticalFollowSpeed = 5f;
    [Tooltip("The target can move inside this area without moving the camera.")]
    public Vector2 deadZone = new Vector2(0.18f, 0.1f);

    [Header("Movement look-ahead")]
    [Min(0f)] public float horizontalLookAhead = 0.9f;
    [Min(0.01f)] public float lookAheadSpeed = 5f;
    [Min(0f)] public float movingThreshold = 0.1f;

    [Header("Level bounds")]
    [Tooltip("Optional explicit boundary. When empty, all enabled TilemapCollider2D bounds are combined.")]
    public Collider2D levelBoundsOverride;
    public bool autoDetectTilemapBounds = false;

    [Header("Pixel-perfect movement")]
    public bool snapToPixelGrid = true;
    [Min(1f)] public float pixelsPerUnit = 32f;

    [Header("Screen shake")]
    public float shakeDuration;
    public float shakeAmount = 0.1f;
    public float decreaseFactor = 1f;

    private Camera gameCamera;
    private Rigidbody2D targetBody;
    private Vector3 basePosition;
    private float currentLookAhead;
    private Bounds levelBounds;
    private bool hasLevelBounds;

    private void Awake()
    {
        Cursor.visible = false;
        gameCamera = GetComponent<Camera>();
        basePosition = transform.position;
    }

    private void Start()
    {
        CacheTargetComponents();
        RefreshLevelBounds();
        SnapToTarget();
    }

    private void LateUpdate()
    {
        // Following is visual state, not player input. Dialogue, hit-stop and the
        // one-frame input guard must never permanently strand the camera.
        if (Target == null)
            return;

        if (targetBody == null || targetBody.transform != Target)
            CacheTargetComponents();

        float horizontalVelocity = targetBody != null ? targetBody.linearVelocity.x : 0f;
        float wantedLookAhead = Mathf.Abs(horizontalVelocity) >= movingThreshold
            ? Mathf.Sign(horizontalVelocity) * horizontalLookAhead : 0f;
        float lookT = 1f - Mathf.Exp(-lookAheadSpeed * Time.deltaTime);
        currentLookAhead = Mathf.Lerp(currentLookAhead, wantedLookAhead, lookT);

        Vector3 desired = Target.position + (Vector3)targetOffset + Vector3.right * currentLookAhead;
        desired.z = transform.position.z;
        desired = ApplyDeadZone(desired);

        float horizontalT = 1f - Mathf.Exp(-horizontalFollowSpeed * Time.deltaTime);
        float verticalT = 1f - Mathf.Exp(-verticalFollowSpeed * Time.deltaTime);
        basePosition.x = Mathf.Lerp(basePosition.x, desired.x, horizontalT);
        basePosition.y = Mathf.Lerp(basePosition.y, desired.y, verticalT);
        basePosition.z = desired.z;
        basePosition = ClampToLevel(basePosition);
        basePosition = PixelSnap(basePosition);

        Vector3 shakeOffset = Vector3.zero;
        if (shakeDuration > 0f && GameAudio.ScreenShake)
        {
            shakeOffset = (Vector3)(Random.insideUnitCircle * shakeAmount);
            shakeDuration = Mathf.Max(0f, shakeDuration - Time.deltaTime * decreaseFactor);
        }
        transform.position = basePosition + shakeOffset;
    }

    public void SnapToTarget()
    {
        if (Target == null) return;
        CacheTargetComponents();
        currentLookAhead = 0f;
        basePosition = Target.position + (Vector3)targetOffset;
        basePosition.z = transform.position.z;
        basePosition = PixelSnap(ClampToLevel(basePosition));
        transform.position = basePosition;
    }

    public void RefreshLevelBounds()
    {
        hasLevelBounds = false;
        if (levelBoundsOverride != null && levelBoundsOverride.enabled)
        {
            levelBounds = levelBoundsOverride.bounds;
            hasLevelBounds = true;
            return;
        }
        if (!autoDetectTilemapBounds) return;

        foreach (TilemapCollider2D tilemap in FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None))
        {
            if (!tilemap.enabled || !tilemap.gameObject.activeInHierarchy) continue;
            if (!hasLevelBounds) { levelBounds = tilemap.bounds; hasLevelBounds = true; }
            else levelBounds.Encapsulate(tilemap.bounds);
        }
    }

    public void ShakeCamera()
    {
        if (!GameAudio.ScreenShake) return;
        shakeDuration = Mathf.Max(shakeDuration, 0.2f);
    }

    private void CacheTargetComponents()
    {
        if (Target == null) return;
        targetBody = Target.GetComponent<Rigidbody2D>();
        if (targetBody == null) targetBody = Target.GetComponentInParent<Rigidbody2D>();
    }

    private Vector3 ApplyDeadZone(Vector3 desired)
    {
        Vector2 difference = desired - basePosition;
        if (Mathf.Abs(difference.x) <= deadZone.x) desired.x = basePosition.x;
        else desired.x -= Mathf.Sign(difference.x) * deadZone.x;
        if (Mathf.Abs(difference.y) <= deadZone.y) desired.y = basePosition.y;
        else desired.y -= Mathf.Sign(difference.y) * deadZone.y;
        return desired;
    }

    private Vector3 ClampToLevel(Vector3 position)
    {
        if (!hasLevelBounds || gameCamera == null || !gameCamera.orthographic) return position;
        float halfHeight = gameCamera.orthographicSize;
        float halfWidth = halfHeight * gameCamera.aspect;
        if (levelBounds.size.x > halfWidth * 2f)
            position.x = Mathf.Clamp(position.x, levelBounds.min.x + halfWidth, levelBounds.max.x - halfWidth);
        else position.x = levelBounds.center.x;
        if (levelBounds.size.y > halfHeight * 2f)
            position.y = Mathf.Clamp(position.y, levelBounds.min.y + halfHeight, levelBounds.max.y - halfHeight);
        else position.y = levelBounds.center.y;
        return position;
    }

    private Vector3 PixelSnap(Vector3 position)
    {
        if (!snapToPixelGrid || pixelsPerUnit <= 0f) return position;
        float unit = 1f / pixelsPerUnit;
        position.x = Mathf.Round(position.x / unit) * unit;
        position.y = Mathf.Round(position.y / unit) * unit;
        return position;
    }

    private void OnDrawGizmosSelected()
    {
        if (Target != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(Target.position + (Vector3)targetOffset, deadZone * 2f);
        }
        if (hasLevelBounds)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(levelBounds.center, levelBounds.size);
        }
    }
}

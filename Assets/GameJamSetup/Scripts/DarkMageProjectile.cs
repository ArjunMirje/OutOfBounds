using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public sealed class DarkMageProjectile : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 12f;
    [SerializeField, Min(0.1f)] private float speed = 6f;
    [SerializeField, Min(0.1f)] private float lifetime = 4f;
    [SerializeField, Min(1)] private int flightFrames = 10;
    private Rigidbody2D body;
    private CircleCollider2D hitbox;
    private SpriteRenderer visual;
    private PatrolEnemy2D owner;
    private LayerMask terrain;
    private Vector2 direction;
    private float damage;
    private float startedAt;
    private float impactAt;
    private bool impacted;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        hitbox = GetComponent<CircleCollider2D>();
        visual = GetComponentInChildren<SpriteRenderer>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        hitbox.isTrigger = true;
        startedAt = Time.time;
    }

    public void Launch(Vector2 aim, float amount, LayerMask terrainMask,
        PatrolEnemy2D caster, SpriteRenderer casterVisual)
    {
        direction = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
        damage = amount;
        terrain = terrainMask;
        owner = caster;
        body.rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        if (casterVisual != null)
        {
            visual.sortingLayerID = casterVisual.sortingLayerID;
            visual.sortingOrder = casterVisual.sortingOrder + 1;
        }
        ShowFrame(0);
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0) { Destroy(gameObject); return; }
        int loopCount = Mathf.Clamp(flightFrames, 1, frames.Length);
        if (impacted)
        {
            int index = loopCount + Mathf.FloorToInt((Time.time - impactAt) * framesPerSecond);
            if (index >= frames.Length) { Destroy(gameObject); return; }
            ShowFrame(index);
        }
        else
        {
            ShowFrame(Mathf.FloorToInt((Time.time - startedAt) * framesPerSecond) % loopCount);
            if (Time.time - startedAt >= lifetime) Destroy(gameObject);
        }
    }

    private void ShowFrame(int index)
    {
        if (frames == null || index >= frames.Length || frames[index] == null) return;
        Sprite frame = frames[index];
        visual.sprite = frame;
        // The source frames are trimmed differently. Keep their original 40x32
        // canvas aligned around the projectile head instead of centering each crop.
        Vector2 center = (frame.rect.center - new Vector2(26f, 16f)) / frame.pixelsPerUnit;
        Vector3 offset = (Vector3)center - frame.bounds.center;
        visual.transform.localPosition = Vector3.Scale(offset, visual.transform.localScale);
    }

    private void FixedUpdate()
    {
        if (impacted) return;
        float distance = speed * Time.fixedDeltaTime;
        float radius = hitbox.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        // Sweep the entire step so fast shots cannot tunnel through the hero or walls.
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(body.position, radius, direction, distance))
        {
            Collider2D target = hit.collider;
            if (target == null || target.isTrigger || target.transform.IsChildOf(transform)) continue;
            if (owner != null && target.transform.IsChildOf(owner.transform)) continue;
            HeroKnightCombat hero = target.GetComponentInParent<HeroKnightCombat>();
            if (hero != null)
            {
                if (!hero.IsDead) hero.TryTakeDamage(damage, body.position);
                Impact(hit.distance);
                return;
            }
            if (target.GetComponentInParent<PatrolEnemy2D>() != null) continue;
            if ((terrain.value & (1 << target.gameObject.layer)) != 0)
            {
                Impact(hit.distance);
                return;
            }
        }
        body.MovePosition(body.position + direction * distance);
    }

    private void Impact(float distance)
    {
        impacted = true;
        impactAt = Time.time;
        body.position += direction * Mathf.Max(0f, distance);
        body.linearVelocity = Vector2.zero;
        hitbox.enabled = false;
        ShowFrame(flightFrames);
    }
}

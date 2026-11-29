using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(Rigidbody2D))]
public class BossSwordWave : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float speed = 6f;
    [SerializeField, Min(0.1f)] private float travelDistance = 10f;
    [SerializeField, Min(0f)] private float damage = 20f;
    [Tooltip("Solid terrain stops the wave. Player triggers and enemy bodies are ignored.")]
    [SerializeField] private LayerMask terrainLayers = ~0;
    private BlackKnightBoss owner;
    private Rigidbody2D body;
    private BoxCollider2D hitbox;
    private int direction = 1;
    private float travelled;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        hitbox = GetComponent<BoxCollider2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        hitbox.isTrigger = true;
        SpriteRenderer renderer = GetComponent<SpriteRenderer>();
        if (renderer != null && renderer.renderingLayerMask == 0)
            renderer.renderingLayerMask = 1;
    }

    public void Launch(BlackKnightBoss caster, int facing, float attackDamage, float moveSpeed, float range)
    {
        owner = caster;
        direction = facing < 0 ? -1 : 1;
        damage = attackDamage;
        speed = moveSpeed;
        travelDistance = range;
        travelled = 0f;
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * direction;
        transform.localScale = scale;
    }

    public void EnsureGroundClearance(float feetY)
    {
        // Keep even edited/larger hitboxes above the standing surface on release.
        float bottom = body.position.y + hitbox.offset.y * transform.lossyScale.y -
            hitbox.size.y * Mathf.Abs(transform.lossyScale.y) * 0.5f;
        float lift = feetY + 0.08f - bottom;
        if (lift > 0f)
            body.position += Vector2.up * lift;
    }

    private void FixedUpdate()
    {
        if ((owner != null && owner.IsDead) ||
            (GameSession.Instance != null && GameSession.Instance.IsLoading))
        {
            Destroy(gameObject);
            return;
        }
        float step = Mathf.Min(speed * Time.fixedDeltaTime, travelDistance - travelled);
        Vector2 forward = Vector2.right * direction;
        // Sweep the real box over this step to avoid tunnelling past Ian.
        // Use the Rigidbody position directly. Freshly spawned/mirrored objects
        // may not yet have synced their Collider.bounds with the physics world.
        Vector2 boxCenter = body.position + Vector2.Scale(hitbox.offset,
            new Vector2(transform.lossyScale.x, transform.lossyScale.y));
        Vector2 boxSize = Vector2.Scale(hitbox.size,
            new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y)));
        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(boxCenter, boxSize, 0f, forward, step))
        {
            Collider2D other = hit.collider;
            if (other == null || !other.enabled || other.isTrigger ||
                other.transform.IsChildOf(transform)) continue;
            if (owner != null && other.transform.IsChildOf(owner.transform)) continue;
            HeroKnightCombat player = other.GetComponentInParent<HeroKnightCombat>();
            if (player != null)
            {
                if (player.IsDead) continue;
                // TryTakeDamage routes a perfectly timed shield press to parry feedback.
                player.TryTakeDamage(damage, body.position);
                Destroy(gameObject);
                return;
            }
            if (other.GetComponentInParent<PatrolEnemy2D>() != null ||
                other.GetComponentInParent<BlackKnightBoss>() != null) continue;
            if ((terrainLayers.value & (1 << other.gameObject.layer)) != 0)
            {
                Destroy(gameObject);
                return;
            }
        }
        body.MovePosition(body.position + forward * step);
        travelled += step;
        if (travelled >= travelDistance) Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.TransformPoint(box.offset),
            Vector2.Scale(box.size, new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y))));
    }
}

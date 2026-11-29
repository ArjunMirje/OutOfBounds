using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class MageFireball : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float speed = 6f;
    [SerializeField, Min(0.1f)] private float lifetime = 5f;
    private Rigidbody2D body;
    private CircleCollider2D hitbox;
    private Vector2 direction = Vector2.right;
    private float damage = 12f;
    private float expiresAt;
    private LayerMask terrainLayers = ~0;
    private PatrolEnemy2D owner;
    private bool impacted;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        hitbox = GetComponent<CircleCollider2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        hitbox.isTrigger = true;
        expiresAt = Time.time + lifetime;
    }

    public void Launch(Vector2 aim, float attackDamage, LayerMask groundLayers, PatrolEnemy2D caster)
    {
        direction = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
        damage = attackDamage;
        terrainLayers = groundLayers;
        owner = caster;
        body.rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        expiresAt = Time.time + lifetime;
    }

    private void FixedUpdate()
    {
        if (impacted) return;
        if (Time.time >= expiresAt) { Destroy(gameObject); return; }
        float distance = speed * Time.fixedDeltaTime;
        // Rigidbody rotation is set on launch. Use that pose directly so the
        // first sweep also matches a left-facing or angled projectile.
        Vector2 offset = Vector2.Scale(hitbox.offset, transform.lossyScale);
        Vector2 center = body.position + (Vector2)(Quaternion.Euler(0f, 0f, body.rotation) * offset);
        float radius = hitbox.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        // Swept collision prevents a fast projectile from skipping a thin collider.
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(center, radius, direction, distance))
        {
            Collider2D target = hit.collider;
            if (target == null || !target.enabled || target.isTrigger || target.transform.IsChildOf(transform)) continue;
            if (owner != null && target.transform.IsChildOf(owner.transform)) continue;
            HeroKnightCombat player = target.GetComponentInParent<HeroKnightCombat>();
            if (player != null)
            {
                if (!player.IsDead) player.TryTakeDamage(damage, body.position);
                StartCoroutine(Impact(hit.point));
                return;
            }
            if (target.GetComponentInParent<PatrolEnemy2D>() != null) continue;
            if ((terrainLayers.value & (1 << target.gameObject.layer)) != 0)
            {
                StartCoroutine(Impact(hit.point));
                return;
            }
        }
        body.MovePosition(body.position + direction * distance);
    }

    private System.Collections.IEnumerator Impact(Vector2 point)
    {
        impacted = true;
        hitbox.enabled = false;
        body.linearVelocity = Vector2.zero;
        body.position = point;
        Animator animation = GetComponent<Animator>();
        if (animation != null) animation.enabled = false;
        SpriteRenderer visual = GetComponentInChildren<SpriteRenderer>();
        Vector3 scale = transform.localScale;
        Color color = visual != null ? visual.color : Color.white;
        for (float t = 0; t < .2f; t += Time.deltaTime)
        {
            float phase = t / .2f;
            transform.localScale = scale * Mathf.Lerp(1f, 1.7f, phase);
            if (visual != null)
            {
                Color burst = GameAudio.VisualFlashes ? Color.Lerp(Color.white, color, phase) : color;
                burst.a = color.a * (1f - phase);
                visual.color = burst;
            }
            yield return null;
        }
        Destroy(gameObject);
    }
}

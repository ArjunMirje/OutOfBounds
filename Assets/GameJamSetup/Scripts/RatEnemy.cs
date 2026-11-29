using System.Collections;
using UnityEngine;

// Attach instead of PatrolEnemy2D. Shared health keeps player sword/special attacks compatible.
public class RatEnemy : PatrolEnemy2D
{
    [Header("Rat Animator states (Base Layer, Speed 1)")]
    [SerializeField] private string idleState = "Rat_Idle";
    [SerializeField] private string walkState = "Rat_Walk";
    [SerializeField] private string biteState = "Rat_Attack";
    [SerializeField] private string hurtState = "Rat_Hurt";
    [SerializeField] private string deathState = "Rat_Death";

    [Header("Bite")]
    [SerializeField, Min(0f)] private float biteDamage = 8f;
    [Tooltip("Offset from the FRONT EDGE of the normal body collider, in world units.")]
    [SerializeField] private Vector2 mouthOffset = new Vector2(0.1f, 0.02f);
    [SerializeField] private Vector2 biteSize = new Vector2(0.65f, 0.4f);
    [SerializeField, Range(0f, 1f)] private float damageStartsAt = 0.3f;
    [SerializeField, Range(0f, 1f)] private float damageEndsAt = 0.65f;

    [Header("Forward lunge")]
    [SerializeField, Min(0f)] private float lungeDistance = 0.45f;
    [SerializeField, Range(0f, 1f)] private float lungeStartsAt = 0.15f;
    [SerializeField, Range(0f, 1f)] private float lungeEndsAt = 0.5f;
    [Tooltip("Choose ground and wall layers. Non-trigger player colliders also stop the lunge.")]
    [SerializeField] private LayerMask obstacleLayers = ~0;
    [SerializeField, Min(0.01f)] private float groundProbeDepth = 0.2f;

    [Header("Damage flash")]
    [SerializeField] private Shader whiteFlashShader;
    [SerializeField, Min(0.01f)] private float flashDuration = 0.12f;

    private BoxCollider2D normalBody;
    private float biteDuration = 1f;
    private float hurtTime = 0.35f;
    private float deathTime = 0.5f;
    private float attackStartedAt;
    private float lungeStartX;
    private bool lungeBlocked;
    private bool damageApplied;
    private int facing = 1;
    private readonly RaycastHit2D[] castHits = new RaycastHit2D[32];
    private Coroutine flashRoutine;
    private Material normalMaterial;
    private Material whiteFlashMaterial;

    public override string ArchetypeId => "Rat";
    protected override string AttackAnimation => biteState;
    protected override float AttackDuration => biteDuration;
    protected override float HurtDuration => hurtTime;
    protected override float DeathDuration => deathTime;

    protected override void Start()
    {
        normalBody = GetComponent<BoxCollider2D>();
        if (sprite == null || animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("RatEnemy needs a SpriteRenderer and Animator with Rat_Enemy assigned on Visual.", this);
            enabled = false;
            return;
        }
        biteDuration = ClipLength(biteState, biteDuration);
        hurtTime = ClipLength(hurtState, hurtTime);
        deathTime = ClipLength(deathState, deathTime);
        foreach (string name in new[] { idleState, walkState, biteState, hurtState, deathState })
            if (!animator.HasState(0, Animator.StringToHash("Base Layer." + name)))
                Debug.LogWarning("Rat Animator is missing state: " + name, this);
        base.Start();
        normalMaterial = sprite.sharedMaterial;
        if (whiteFlashShader != null)
            whiteFlashMaterial = new Material(whiteFlashShader) { hideFlags = HideFlags.DontSave };
    }

    public override void TakeDamage(float amount)
    {
        float previousHealth = Health;
        base.TakeDamage(amount);
        if (Health >= previousHealth || sprite == null || whiteFlashMaterial == null)
            return;
        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashOnHit());
    }

    private IEnumerator FlashOnHit()
    {
        sprite.sharedMaterial = whiteFlashMaterial;
        yield return new WaitForSeconds(flashDuration);
        if (sprite != null)
            sprite.sharedMaterial = normalMaterial;
        flashRoutine = null;
    }

    private void OnDestroy()
    {
        if (whiteFlashMaterial != null)
            Destroy(whiteFlashMaterial);
    }

    protected override void BeginAttack()
    {
        facing = player.transform.position.x >= transform.position.x ? 1 : -1;
        lungeStartX = body.position.x;
        attackStartedAt = Time.time;
        lungeBlocked = false;
        damageApplied = false;
        base.BeginAttack();
    }

    protected override bool CanHitPlayer()
    {
        if (player == null || player.IsDead || !HasClearPathToPlayer()) return false;
        int direction = player.transform.position.x >= transform.position.x ? 1 : -1;
        Bounds reach = BiteBounds(direction);
        reach.center += Vector3.right * (direction * lungeDistance * 0.5f);
        reach.size += Vector3.right * lungeDistance;
        return PlayerOverlaps(reach);
    }

    protected override void FixedUpdate()
    {
        if (!IsAttacking)
        {
            base.FixedUpdate();
            return;
        }
        StopHorizontalMovement();
        float progress = (Time.time - attackStartedAt) / biteDuration;
        if (lungeBlocked || progress < lungeStartsAt || progress >= lungeEndsAt) return;

        float duration = Mathf.Max(0.01f, (lungeEndsAt - lungeStartsAt) * biteDuration);
        float remaining = Mathf.Max(0f, lungeDistance - Mathf.Abs(body.position.x - lungeStartX));
        float step = Mathf.Min(remaining, lungeDistance / duration * Time.fixedDeltaTime);
        if (step <= 0f) return;

        // Keep the leading foot over solid ground; never lunge blindly over a ledge.
        Bounds bounds = normalBody.bounds;
        Vector2 foot = new Vector2(bounds.center.x + facing * (bounds.extents.x + step), bounds.min.y + 0.05f);
        bool supported = false;
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(foot, Vector2.down, groundProbeDepth + 0.05f, obstacleLayers))
            if (IsGround(hit.collider)) { supported = true; break; }
        if (!supported) { lungeBlocked = true; return; }

        var filter = new ContactFilter2D();
        filter.SetLayerMask(obstacleLayers);
        filter.useTriggers = false;
        int count = body.Cast(Vector2.right * facing, filter, castHits, step + 0.02f);
        float allowed = step;
        for (int i = 0; i < count; i++)
        {
            Collider2D obstacle = castHits[i].collider;
            if (obstacle != null && !obstacle.isTrigger &&
                obstacle.GetComponentInParent<PatrolEnemy2D>() == null &&
                castHits[i].normal.x * facing < -0.1f)
                allowed = Mathf.Min(allowed, Mathf.Max(0f, castHits[i].distance - 0.02f));
        }
        if (allowed < step) lungeBlocked = true;
        body.linearVelocity = new Vector2(facing * allowed / Time.fixedDeltaTime, body.linearVelocity.y);
    }

    // Check after animation evaluation; hit only during the bite, once per attack.
    protected override void ApplyAttackHit() { }

    private void LateUpdate()
    {
        if (!IsAttacking || damageApplied || player == null || player.IsDead) return;
        float progress = (Time.time - attackStartedAt) / biteDuration;
        if (progress < damageStartsAt || progress > Mathf.Max(damageStartsAt, damageEndsAt)) return;
        if (!animator.GetCurrentAnimatorStateInfo(0).IsName(biteState)) return;
        if (PlayerOverlaps(BiteBounds(facing)) && HasClearPathToPlayer())
            damageApplied = player.TryTakeDamage(biteDamage, transform.position);
    }

    private bool IsGround(Collider2D collider)
    {
        return collider != null && !collider.isTrigger &&
            collider.GetComponentInParent<PatrolEnemy2D>() == null &&
            collider.GetComponentInParent<HeroKnightCombat>() == null;
    }

    private Bounds BiteBounds(int direction)
    {
        BoxCollider2D collider = normalBody != null ? normalBody : GetComponent<BoxCollider2D>();
        Bounds bodyBounds = collider.bounds;
        Vector3 center = bodyBounds.center + new Vector3(direction * (bodyBounds.extents.x + mouthOffset.x), mouthOffset.y, 0f);
        return new Bounds(center, new Vector3(Mathf.Max(0.01f, biteSize.x), Mathf.Max(0.01f, biteSize.y), 0f));
    }

    private bool PlayerOverlaps(Bounds bounds)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(bounds.center, bounds.size, 0f))
            if (hit.GetComponentInParent<HeroKnightCombat>() == player) return true;
        return false;
    }

    protected override void SetAnimation(string animationName)
    {
        switch (animationName)
        {
            case "Idle": animationName = idleState; break;
            case "Move": animationName = walkState; break;
            case "Hurt": animationName = hurtState; break;
            case "Death": animationName = deathState; break;
        }

        // Locomotion states must never remain on the final sprite if a clip is
        // accidentally made non-looping later. This also safely recovers old
        // scene instances that were already evaluated with the former idle clip.
        if (animator != null && animator.isActiveAndEnabled)
        {
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            bool isLocomotion = animationName == idleState || animationName == walkState;
            if (isLocomotion && current.IsName(animationName) &&
                !current.loop && current.normalizedTime >= 1f)
            {
                animator.Play(animationName, 0, 0f);
                return;
            }
        }
        base.SetAnimation(animationName);
    }

    private float ClipLength(string name, float fallback)
    {
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == name) return Mathf.Max(0.01f, clip.length);
        return fallback;
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        if (GetComponent<BoxCollider2D>() == null) return;
        SpriteRenderer visual = GetComponentInChildren<SpriteRenderer>();
        int direction = visual != null && visual.flipX ? -1 : 1;
        Bounds bite = BiteBounds(direction);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(bite.center, bite.size);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(bite.center + Vector3.right * direction * lungeDistance, bite.size);
    }
}

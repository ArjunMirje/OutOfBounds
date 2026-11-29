
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SlimeEnemy : PatrolEnemy2D
{
    [Header("Nature")]
    [Tooltip("When enabled, the Slime ignores Ian until Ian damages it first.")]
    [SerializeField] private bool startsNeutral = true;

    [Header("Slime Animator States")]
    [SerializeField] private string idleState = "Slime_Idle";
    [SerializeField] private string moveState = "Slime_Walk";
    [SerializeField] private string attackState = "Slime_Attack";
    [SerializeField] private string hurtState = "Slime_Hurt";
    [SerializeField] private string deathState = "Slime_Death";

    [Header("Stretch Attack")]
    [SerializeField, Min(0f)]
    private float stretchDamage = 12f;

    [SerializeField, Min(1f)]
    private float attackReachMultiplier = 2.75f;

    [SerializeField, Range(0f, 1f)]
    private float damageStartsAt = 0.2f;

    [SerializeField, Range(0f, 1f)]
    private float damageEndsAt = 0.8f;

    [SerializeField, Min(0f)]
    private float hitboxInset = 0.02f;

    [SerializeField]
    private bool followSpriteMesh = true;

    [SerializeField, Min(0.01f)]
    private float stretchDuration = 1f;

    [SerializeField]
    private AnimationCurve fallbackStretch = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.25f, 0f),
        new Keyframe(0.45f, 1f),
        new Keyframe(0.65f, 1f),
        new Keyframe(1f, 0f)
    );

    // =========================================
    // HIT EFFECT SETTINGS
    // =========================================

    [Header("Hit Knockback")]
    [SerializeField]
    private bool enableKnockback = true;

    [SerializeField, Min(0f)]
    private float knockbackForce = 4f;

    [Header("Hit Bounce / Squash")]
    [SerializeField]
    private bool enableHitBounce = true;

    [SerializeField, Range(0f, 0.5f)]
    private float squashAmount = 0.15f;

    [SerializeField, Min(0.01f)]
    private float bounceDuration = 0.18f;

    // =========================================
    // PRIVATE VARIABLES
    // =========================================

    private BoxCollider2D normalBody;
    private Rigidbody2D rb;

    private float slimeHurtDuration = 0.35f;
    private float slimeDeathDuration = 0.5f;
    private float attackStartedAt;

    private bool hitApplied;
    private bool provoked;
    private int attackFacing = 1;

    private Color originalColor;
    private Vector3 originalScale;

    private Coroutine bounceCoroutine;
    private WhiteHitFlash2D whiteHitFlash;

    private readonly Dictionary<Sprite, Bounds> meshBounds =
        new Dictionary<Sprite, Bounds>();

    public override string ArchetypeId => "Slime";

    protected override float AttackDuration => stretchDuration;
    protected override float HurtDuration => slimeHurtDuration;
    protected override float DeathDuration => slimeDeathDuration;
    protected override string AttackAnimation => attackState;

    // Slimes are neutral wildlife. They continue their normal patrol and only
    // become hostile after Ian damages them. Once provoked they retain the
    // normal shared awareness/chase behaviour for the rest of their lifetime.
    protected override bool CanSeePlayerForAwareness()
    {
        return (!startsNeutral || provoked) && base.CanSeePlayerForAwareness();
    }

    public override void TakeDamage(float amount)
    {
        if (amount > 0f && !IsDead)
            provoked = true;
        base.TakeDamage(amount);
    }

    // =========================================
    // START
    // =========================================

    protected override void Start()
    {
        normalBody = GetComponent<BoxCollider2D>();
        rb = GetComponent<Rigidbody2D>();

        if (sprite == null ||
            animator == null ||
            animator.runtimeAnimatorController == null)
        {
            Debug.LogError(
                "SlimeEnemy needs a SpriteRenderer and Animator.",
                this
            );

            enabled = false;
            return;
        }

        originalColor = sprite.color;
        originalScale = sprite.transform.localScale;

        stretchDuration = ClipLength(
            attackState, stretchDuration
        );

        slimeHurtDuration = ClipLength(
            hurtState, slimeHurtDuration
        );

        slimeDeathDuration = ClipLength(
            deathState, slimeDeathDuration
        );

        foreach (string name in new[]
        {
            idleState,
            moveState,
            attackState,
            hurtState,
            deathState
        })
        {
            if (!animator.HasState(
                0,
                Animator.StringToHash("Base Layer." + name)))
            {
                Debug.LogWarning(
                    "Slime Animator needs state: " + name,
                    this
                );
            }
        }

        base.Start();
    }

    // =========================================
    // HIT EFFECT SYSTEM
    // =========================================

    private void PlayHitEffect()
    {
        if (bounceCoroutine != null)
            StopCoroutine(bounceCoroutine);

        sprite.transform.localScale = originalScale;

        if (whiteHitFlash == null)
        {
            whiteHitFlash = GetComponent<WhiteHitFlash2D>();
            if (whiteHitFlash == null)
                whiteHitFlash = gameObject.AddComponent<WhiteHitFlash2D>();
        }
        whiteHitFlash.Flash();

        if (enableHitBounce)
            bounceCoroutine = StartCoroutine(HitBounce());

        if (enableKnockback)
            ApplyKnockback();
    }

    // Squash and stretch on impact
    private IEnumerator HitBounce()
    {
        float timer = 0f;

        while (timer < bounceDuration)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(
                timer / bounceDuration
            );

            float bounce = Mathf.Sin(
                progress * Mathf.PI
            );

            float scaleX = 1f + bounce * squashAmount;
            float scaleY = 1f - bounce * squashAmount;

            sprite.transform.localScale = new Vector3(
                originalScale.x * scaleX,
                originalScale.y * scaleY,
                originalScale.z
            );

            yield return null;
        }

        sprite.transform.localScale = originalScale;

        bounceCoroutine = null;
    }

    // Push enemy away from player
    private void ApplyKnockback()
    {
        if (rb == null || player == null)
            return;

        float direction =
            transform.position.x >= player.transform.position.x
            ? 1f : -1f;

        rb.AddForce(
            Vector2.right * direction * knockbackForce,
            ForceMode2D.Impulse
        );
    }

    // =========================================
    // ATTACK SYSTEM
    // =========================================

    protected override void BeginAttack()
    {
        attackFacing =
            player.transform.position.x >= transform.position.x
            ? 1 : -1;

        attackStartedAt = Time.time;
        hitApplied = false;

        base.BeginAttack();
    }

    protected override void ApplyAttackHit()
    {
        // Damage is handled in LateUpdate.
    }

    private void LateUpdate()
    {
        if (!IsAttacking ||
            hitApplied ||
            player == null ||
            player.IsDead)
            return;

        float progress =
            (Time.time - attackStartedAt) /
            Mathf.Max(0.01f, stretchDuration);

        if (progress < damageStartsAt ||
            progress > Mathf.Max(
                damageStartsAt, damageEndsAt))
            return;

        if (!animator.GetCurrentAnimatorStateInfo(0)
            .IsName(attackState))
            return;

        Bounds area = CurrentHitBounds(progress);

        if (PlayerOverlaps(area) &&
            HasClearPathToPlayer())
        {
            hitApplied = player.TryTakeDamage(
                stretchDamage,
                transform.position
            );
        }
    }

    protected override bool CanHitPlayer()
    {
        if (player == null ||
            player.IsDead ||
            !HasClearPathToPlayer())
            return false;

        int facing =
            player.transform.position.x >= transform.position.x
            ? 1 : -1;

        return PlayerOverlaps(
            ExtendedBodyBounds(
                facing,
                attackReachMultiplier
            )
        );
    }

    private bool PlayerOverlaps(Bounds area)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(
            area.center,
            area.size,
            0f))
        {
            if (hit.GetComponentInParent<HeroKnightCombat>()
                == player)
                return true;
        }

        return false;
    }

    // =========================================
    // SPRITE HITBOX
    // =========================================

    private Bounds CurrentHitBounds(float progress)
    {
        if (!followSpriteMesh || sprite.sprite == null)
        {
            float stretch =
                fallbackStretch == null
                ? 1f
                : Mathf.Clamp01(
                    fallbackStretch.Evaluate(progress)
                );

            return ExtendedBodyBounds(
                attackFacing,
                Mathf.Lerp(
                    1f,
                    attackReachMultiplier,
                    stretch
                )
            );
        }

        Sprite frame = sprite.sprite;

        if (!meshBounds.TryGetValue(frame, out Bounds local))
        {
            Vector2[] vertices = frame.vertices;

            local = new Bounds(
                vertices.Length > 0
                    ? (Vector3)vertices[0]
                    : frame.bounds.center,
                Vector3.zero
            );

            foreach (Vector2 vertex in vertices)
                local.Encapsulate(vertex);

            meshBounds.Add(frame, local);
        }

        Bounds world = new Bounds(
            SpritePoint(local.min.x, local.min.y),
            Vector3.zero
        );

        world.Encapsulate(
            SpritePoint(local.min.x, local.max.y)
        );

        world.Encapsulate(
            SpritePoint(local.max.x, local.min.y)
        );

        world.Encapsulate(
            SpritePoint(local.max.x, local.max.y)
        );

        world.size = new Vector3(
            Mathf.Max(
                0.01f,
                world.size.x - 2f * hitboxInset
            ),
            Mathf.Max(
                0.01f,
                world.size.y - 2f * hitboxInset
            ),
            0f
        );

        return world;
    }

    private Vector3 SpritePoint(float x, float y)
    {
        return sprite.transform.TransformPoint(
            new Vector3(
                sprite.flipX ? -x : x,
                sprite.flipY ? -y : y,
                0f
            )
        );
    }

    private Bounds ExtendedBodyBounds(
        int facing,
        float multiplier)
    {
        BoxCollider2D collider =
            normalBody != null
            ? normalBody
            : GetComponent<BoxCollider2D>();

        Bounds area = collider.bounds;

        float extraWidth =
            area.size.x *
            (Mathf.Max(1f, multiplier) - 1f);

        area.center += Vector3.right *
            (facing * extraWidth * 0.5f);

        area.size = new Vector3(
            area.size.x + extraWidth,
            area.size.y,
            0f
        );

        return area;
    }

    // =========================================
    // ANIMATION SYSTEM
    // =========================================

    protected override void SetAnimation(string animationName)
    {
        switch (animationName)
        {
            case "Idle":
                animationName = idleState;
                break;

            case "Move":
                animationName = moveState;
                break;

            case "Hurt":
                animationName = hurtState;

                // Automatically trigger hit effects
                PlayHitEffect();
                break;

            case "Death":
                animationName = deathState;
                break;
        }

        base.SetAnimation(animationName);
    }

    private float ClipLength(
        string name,
        float fallback)
    {
        foreach (AnimationClip clip in
            animator.runtimeAnimatorController.animationClips)
        {
            if (clip.name == name)
                return Mathf.Max(0.01f, clip.length);
        }

        return fallback;
    }

    // =========================================
    // RESET EFFECTS
    // =========================================

    private void OnDisable()
    {
        if (sprite != null)
        {
            sprite.color = originalColor;
            sprite.transform.localScale = originalScale;
        }
    }

    // =========================================
    // GIZMOS
    // =========================================

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();

        if (GetComponent<BoxCollider2D>() == null)
            return;

        SpriteRenderer visual =
            GetComponentInChildren<SpriteRenderer>();

        int facing =
            visual != null && visual.flipX
            ? -1 : 1;

        Gizmos.color = Color.yellow;

        Bounds maximum = ExtendedBodyBounds(
            facing,
            attackReachMultiplier
        );

        Gizmos.DrawWireCube(
            maximum.center,
            maximum.size
        );

        if (Application.isPlaying &&
            IsAttacking &&
            sprite != null)
        {
            float progress =
                (Time.time - attackStartedAt) /
                Mathf.Max(0.01f, stretchDuration);

            Gizmos.color =
                progress >= damageStartsAt &&
                progress <= damageEndsAt
                ? Color.red
                : Color.gray;

            Bounds current = CurrentHitBounds(progress);

            Gizmos.DrawWireCube(
                current.center,
                current.size
            );
        }
    }
}

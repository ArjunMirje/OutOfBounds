
using System.Collections;
using UnityEngine;

public class VampEnemy : PatrolEnemy2D
{
    [Header("Flight and Wandering")]
    [SerializeField, Min(0.01f)] private float blockSize = 1f;
    [SerializeField, Min(0f)] private float hoverBlocks = 3f;
    [SerializeField, Min(0.1f)] private float flightPatrolHalfWidth = 2f;
    [SerializeField, Min(0f)] private float flightPatrolSpeed = 1.2f;
    [SerializeField, Min(0f)] private float hoverBobHeight = 0.12f;
    [SerializeField, Min(0f)] private float hoverBobSpeed = 1.7f;
    [SerializeField, Min(0f)] private float flightChaseSpeed = 2.5f;
    [SerializeField, Min(1f)] private float closeChaseMultiplier = 1.5f;
    [SerializeField, Min(0f)] private float closeChaseRange = 3f;
    [SerializeField] private float chaseHeightAbovePlayer = 0.25f;
    [SerializeField, Min(0f)] private float flightDetectionRange = 7f;
    [Tooltip("Maximum gap between the vampire and player colliders before a bite starts.")]
    [SerializeField, Min(0f)] private float flightAttackDistance = 0.15f;
    [SerializeField] private LayerMask terrainLayers = ~0;
    [SerializeField, Min(1f)] private float groundSearchDistance = 20f;

    [Header("Fang Attack")]
    [SerializeField, Min(0f)] private float fangDamage = 12f;
    [SerializeField, Min(0)] private int strikeFrame = 7;
    [SerializeField, Min(0f)] private float dashDistance = 0.8f;
    [SerializeField, Min(0.01f)] private float dashDuration = 0.18f;
    [SerializeField] private Vector2 fangOffset = new Vector2(0.1f, -0.05f);
    [SerializeField] private Vector2 fangSize = new Vector2(0.7f, 0.6f);
    [SerializeField, Min(0f)] private float closeAttackDistance = 0.45f;

    [Header("Falling Death")]
    [SerializeField, Min(0.01f)] private float fallingGravity = 2f;
    [SerializeField, Min(1f)] private float maximumFallTime = 15f;

    [Header("Animator States")]
    [SerializeField] private string flyingState = "Vamp_Flying";
    [SerializeField] private string attackState = "Vamp_Attack";
    [SerializeField] private string hurtState = "Vamp_Hurt";
    [SerializeField] private string fallingState = "Vamp_Fall";
    [SerializeField] private string deathState = "Vamp_Death";

    // =========================================
    // HIT FLASH SETTINGS
    // =========================================

    [Header("Hit Bounce")]
    [SerializeField] private bool enableHitBounce = true;
    [SerializeField, Range(0f, 0.5f)] private float squashAmount = 0.15f;
    [SerializeField, Min(0.01f)] private float bounceDuration = 0.18f;

    // =========================================
    // PRIVATE VARIABLES
    // =========================================

    private BoxCollider2D normalBody;
    private Vector2 home;

    private int patrolDirection = 1;
    private int facing = 1;

    private float clipDuration = 0.9166666f;
    private float attackSampleRate = 12f;
    private float hurtTime = 0.25f;
    private float deathTime = 0.3333333f;

    private float attackStartedAt;
    private float dashStartX;

    private bool dashStarted;
    private bool dashBlocked;
    private bool fangHitApplied;
    private bool closeStrike;

    private Collider2D vampPlayerBodyCollider;
    private bool landed;

    private readonly RaycastHit2D[] movementHits = new RaycastHit2D[32];
    private readonly ContactPoint2D[] landingContacts = new ContactPoint2D[32];

    // Hit effect variables
    private Color originalColor = Color.white;
    private Vector3 originalScale = Vector3.one;

    private Coroutine bounceCoroutine;
    private WhiteHitFlash2D whiteHitFlash;

    private float lastHitEffectTime = -1f;

    public override string ArchetypeId => "Vamp";

    private float StrikeTime => Mathf.Clamp(
        strikeFrame / attackSampleRate,
        0f,
        Mathf.Max(0f, clipDuration - 1f / attackSampleRate)
    );

    protected override float AttackDuration =>
        Mathf.Max(clipDuration, StrikeTime + dashDuration + 0.05f);

    protected override string AttackAnimation => attackState;
    protected override float HurtDuration => hurtTime;
    protected override float DeathDuration => deathTime;

    // =========================================
    // AWAKE
    // =========================================

    protected override void Awake()
    {
        base.Awake();

        normalBody = GetComponent<BoxCollider2D>();

        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    // =========================================
    // START
    // =========================================

    protected override void Start()
    {
        if (sprite == null ||
            animator == null ||
            animator.runtimeAnimatorController == null)
        {
            Debug.LogError(
                "VampEnemy needs SpriteRenderer and Animator.",
                this
            );

            enabled = false;
            return;
        }

        // Store original visual settings
        originalColor = sprite.color;
        originalScale = sprite.transform.localScale;

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip.name == attackState)
            {
                clipDuration = Mathf.Max(0.01f, clip.length);
                attackSampleRate = Mathf.Max(1f, clip.frameRate);
            }

            if (clip.name == hurtState)
                hurtTime = Mathf.Max(0.01f, clip.length);

            if (clip.name == deathState)
                deathTime = Mathf.Max(0.01f, clip.length);
        }

        foreach (string name in new[]
        {
            flyingState,
            attackState,
            hurtState,
            fallingState,
            deathState
        })
        {
            if (!animator.HasState(
                0,
                Animator.StringToHash("Base Layer." + name)))
            {
                Debug.LogWarning(
                    "Vamp Animator is missing state: " + name,
                    this
                );
            }
        }

        base.Start();

        PreparePlayerCollision();

        home = body.position;

        Vector2 position = body.position;
        position.y = HoverY(position);

        body.position = position;
        home = position;
    }

    // =========================================
    // HIT FLASH + BOUNCE SYSTEM
    // =========================================

    private void PlayHitEffect()
    {
        if (sprite == null || IsDead)
            return;

        // Prevent duplicate triggers in the same instant
        if (Time.time - lastHitEffectTime < 0.02f)
            return;

        lastHitEffectTime = Time.time;

        if (whiteHitFlash == null)
        {
            whiteHitFlash = GetComponent<WhiteHitFlash2D>();
            if (whiteHitFlash == null)
                whiteHitFlash = gameObject.AddComponent<WhiteHitFlash2D>();
        }

        if (bounceCoroutine != null)
            StopCoroutine(bounceCoroutine);

        sprite.color = originalColor;
        sprite.transform.localScale = originalScale;

        whiteHitFlash.Flash();

        if (enableHitBounce)
            bounceCoroutine = StartCoroutine(HitBounce());
    }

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

    private void StopHitEffects()
    {
        if (bounceCoroutine != null)
        {
            StopCoroutine(bounceCoroutine);
            bounceCoroutine = null;
        }

        if (sprite != null)
        {
            sprite.color = originalColor;
            sprite.transform.localScale = originalScale;
        }
    }

    // =========================================
    // FLIGHT MOVEMENT
    // =========================================

    protected override void FixedUpdate()
    {
        if (IsDead)
        {
            if (!landed)
                CheckLanding();

            return;
        }

        // Preserve rebound from PatrolEnemy2D
        if (IsRebounding)
            return;

        if (IsActionLocked)
        {
            if (IsAttacking)
                UpdateDash();
            else
                StopHorizontalMovement();

            return;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<HeroKnightCombat>();
            PreparePlayerCollision();
        }
        else if (vampPlayerBodyCollider == null)
        {
            PreparePlayerCollision();
        }

        Vector2 target = PlayerCenter();

        bool seesPlayer =
            player != null &&
            !player.IsDead &&
            Vector2.Distance(
                normalBody.bounds.center,
                target
            ) <= flightDetectionRange;
        ObservePlayer(seesPlayer, target);

        if (CurrentAwareness == AwarenessPhase.Noticing)
        {
            StopHorizontalMovement();
            SetAnimation("Idle");
            return;
        }

        if (CurrentAwareness == AwarenessPhase.Chasing)
        {
            Face(target.x - normalBody.bounds.center.x);

            float playerGap = PlayerGap();
            if (AttackReady && PlayerOverlaps(AttackStartBounds()) &&
                ClearPath(PlayerCenter()))
            {
                BeginAttack();
                return;
            }

            float yOffset =
                normalBody.bounds.center.y - body.position.y;

            float desiredY =
                target.y - yOffset + chaseHeightAbovePlayer *
                Mathf.Clamp01((playerGap - flightAttackDistance) /
                    Mathf.Max(0.01f, closeChaseRange));

            float stopDistance =
                normalBody.bounds.extents.x +
                (vampPlayerBodyCollider != null
                    ? vampPlayerBodyCollider.bounds.extents.x
                    : 0.4f) +
                Mathf.Min(0.05f, flightAttackDistance * 0.5f);

            Vector2 destination = new Vector2(
                target.x - facing * stopDistance,
                desiredY
            );

            float distance = Vector2.Distance(
                body.position,
                destination
            );

            float speed = flightChaseSpeed *
                (distance <= closeChaseRange
                    ? closeChaseMultiplier
                    : 1f);

            MoveTowards(destination, speed, true);
        }
        else if (CurrentAwareness == AwarenessPhase.Investigating)
        {
            Face(LastKnownPlayerPosition.x - normalBody.bounds.center.x);
            if (Vector2.Distance(body.position, LastKnownPlayerPosition) > 0.15f)
                MoveTowards(LastKnownPlayerPosition, flightChaseSpeed, true);
            else
                StopHorizontalMovement();
        }
        else if (CurrentAwareness == AwarenessPhase.Returning)
        {
            if (Vector2.Distance(body.position, home) <= 0.15f)
            {
                StopHorizontalMovement();
                CompleteReturn();
            }
            else
            {
                Face(home.x - body.position.x);
                MoveTowards(home, flightPatrolSpeed, true);
            }
        }
        else
        {
            if (body.position.x >=
                home.x + flightPatrolHalfWidth)
                patrolDirection = -1;

            if (body.position.x <=
                home.x - flightPatrolHalfWidth)
                patrolDirection = 1;

            Face(patrolDirection);

            Vector2 destination = new Vector2(
                home.x + patrolDirection * flightPatrolHalfWidth,
                home.y + Mathf.Sin(Time.time * hoverBobSpeed)
                * hoverBobHeight
            );

            if (!MoveTowards(destination, flightPatrolSpeed))
                patrolDirection *= -1;
        }

        SetAnimation("Move");
    }

    // =========================================
    // ATTACK SYSTEM
    // =========================================

    protected override void BeginAttack()
    {
        attackStartedAt = Time.time;

        dashStarted = false;
        dashBlocked = false;
        fangHitApplied = false;

        closeStrike = IsPlayerClose();

        base.BeginAttack();
    }

    private void UpdateDash()
    {
        StopHorizontalMovement();

        float elapsed =
            Time.time - attackStartedAt - StrikeTime;

        if (elapsed < 0f ||
            elapsed >= dashDuration ||
            dashBlocked ||
            closeStrike)
            return;

        if (IsPlayerClose())
        {
            dashBlocked = true;
            return;
        }

        if (!dashStarted)
        {
            dashStarted = true;
            dashStartX = body.position.x;
        }

        float remaining = Mathf.Max(
            0f,
            dashDistance - Mathf.Abs(
                body.position.x - dashStartX
            )
        );

        float step = Mathf.Min(
            remaining,
            dashDistance / dashDuration * Time.fixedDeltaTime
        );

        if (step <= 0f)
            return;

        if (!MoveSafely(
            body.position + Vector2.right * facing * step))
        {
            dashBlocked = true;
        }
    }

    protected override void ApplyAttackHit()
    {
        // Attack damage is handled by LateUpdate.
    }

    private void LateUpdate()
    {
        if (!IsAttacking ||
            IsDead ||
            fangHitApplied ||
            player == null ||
            player.IsDead)
            return;

        float elapsed =
            Time.time - attackStartedAt - StrikeTime;

        if (elapsed < 0f || elapsed > dashDuration)
            return;

        // A ranged fang attack cannot deal damage before its dash has actually
        // begun. Close strikes do not need a dash, but still require the real
        // fang box to overlap Ian below.
        if (!closeStrike && !dashStarted)
            return;

        if (PlayerOverlaps(FangBounds()) && ClearPath(PlayerCenter()))
        {
            fangHitApplied = true;

            if (player.TryTakeDamage(
                fangDamage,
                transform.position))
            {
                PlaySound(attackHitSfx);
            }
        }
    }

    // =========================================
    // DEATH SYSTEM
    // =========================================

    protected override void OnDeath()
    {
        StopHitEffects();

        landed = false;

        body.linearVelocity = Vector2.zero;
        body.gravityScale = fallingGravity;
        body.simulated = true;

        normalBody.enabled = true;
        normalBody.isTrigger = false;

        if (player != null)
        {
            foreach (Collider2D collider in
                player.GetComponentsInChildren<Collider2D>())
            {
                Physics2D.IgnoreCollision(
                    normalBody,
                    collider,
                    true
                );
            }
        }

        base.SetAnimation(fallingState);

        StartCoroutine(FadeIfGroundIsNeverReached());

        CheckLanding();
    }

    private IEnumerator FadeIfGroundIsNeverReached()
    {
        yield return new WaitForSeconds(maximumFallTime);

        if (landed)
            yield break;

        landed = true;

        body.linearVelocity = Vector2.zero;
        body.simulated = false;

        normalBody.enabled = false;

        NotifyArenaDeath();
        BeginDeathFade(0f, false);
    }

    private void CheckLanding()
    {
        int count = body.GetContacts(landingContacts);

        for (int i = 0; i < count; i++)
        {
            if (landingContacts[i].normal.y > 0.5f &&
                IsTerrain(landingContacts[i].collider))
            {
                Land();
                return;
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (IsDead && !landed)
            CheckLanding();
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (IsDead && !landed)
            CheckLanding();
    }

    private void Land()
    {
        landed = true;

        body.linearVelocity = Vector2.zero;
        body.gravityScale = 0f;
        body.simulated = false;

        normalBody.enabled = false;

        base.SetAnimation(deathState);

        NotifyArenaDeath();
        BeginDeathFade(deathTime);
    }

    // =========================================
    // HOVER POSITION
    // =========================================

    private float HoverY(Vector2 position)
    {
        float bottomOffset =
            normalBody.bounds.min.y - body.position.y;

        Vector2 origin =
            position + Vector2.up * blockSize;

        foreach (RaycastHit2D hit in Physics2D.RaycastAll(
            origin,
            Vector2.down,
            groundSearchDistance,
            terrainLayers))
        {
            if (IsTerrain(hit.collider) &&
                hit.normal.y > 0.5f)
            {
                return hit.point.y +
                    hoverBlocks * blockSize -
                    bottomOffset;
            }
        }

        return home.y;
    }

    // =========================================
    // MOVEMENT HELPERS
    // =========================================

    private bool MoveTowards(
        Vector2 destination,
        float speed,
        bool seekPlayer = false)
    {
        float step = speed * Time.fixedDeltaTime;

        if (MoveSafely(Vector2.MoveTowards(
            body.position,
            destination,
            step)))
        {
            return true;
        }

        if (!seekPlayer)
            return false;

        if (Mathf.Abs(
            destination.y - body.position.y) > 0.0001f &&
            MoveSafely(Vector2.MoveTowards(
                body.position,
                new Vector2(
                    body.position.x,
                    destination.y
                ),
                step)))
        {
            return true;
        }

        if (Mathf.Abs(
            destination.x - body.position.x) > 0.0001f &&
            MoveSafely(Vector2.MoveTowards(
                body.position,
                new Vector2(
                    destination.x,
                    body.position.y
                ),
                step)))
        {
            return true;
        }

        StopHorizontalMovement();

        return false;
    }

    private bool MoveSafely(Vector2 destination)
    {
        Vector2 delta = destination - body.position;
        float distance = delta.magnitude;

        if (distance < 0.0001f)
        {
            StopHorizontalMovement();
            return true;
        }

        var filter = new ContactFilter2D();

        filter.SetLayerMask(terrainLayers);
        filter.useTriggers = false;

        int count = body.Cast(
            delta / distance,
            filter,
            movementHits,
            distance + 0.025f
        );

        float allowed = distance;

        for (int i = 0; i < count; i++)
        {
            if (IsTerrain(movementHits[i].collider))
            {
                allowed = Mathf.Min(
                    allowed,
                    Mathf.Max(
                        0f,
                        movementHits[i].distance - 0.025f
                    )
                );
            }
        }

        body.linearVelocity =
            delta.normalized *
            (allowed / Time.fixedDeltaTime);

        return allowed >= distance;
    }

    private bool IsTerrain(Collider2D collider)
    {
        return collider != null &&
            !collider.isTrigger &&
            (terrainLayers.value &
             (1 << collider.gameObject.layer)) != 0 &&
            collider.GetComponentInParent<PatrolEnemy2D>() == null &&
            collider.GetComponentInParent<HeroKnightCombat>() == null;
    }

    private bool ClearPath(Vector2 target)
    {
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(
            normalBody.bounds.center,
            target,
            terrainLayers))
        {
            if (IsTerrain(hit.collider))
                return false;
        }

        return true;
    }

    private Vector2 PlayerCenter()
    {
        if (player == null)
            return normalBody.bounds.center;

        Collider2D activeCollider = GetActivePlayerCollider();
        return activeCollider != null
            ? (Vector2)activeCollider.bounds.center
            : (Vector2)player.transform.position + Vector2.up;
    }

    private Collider2D GetActivePlayerCollider()
    {
        if (vampPlayerBodyCollider != null && vampPlayerBodyCollider.enabled &&
            vampPlayerBodyCollider.gameObject.activeInHierarchy && !vampPlayerBodyCollider.isTrigger)
            return vampPlayerBodyCollider;

        vampPlayerBodyCollider = null;
        if (player == null)
            return null;

        foreach (Collider2D collider in player.GetComponentsInChildren<Collider2D>())
        {
            if (!collider.enabled || !collider.gameObject.activeInHierarchy || collider.isTrigger)
                continue;
            vampPlayerBodyCollider = collider;
            break;
        }
        return vampPlayerBodyCollider;
    }

    private void PreparePlayerCollision()
    {
        vampPlayerBodyCollider = null;

        if (player == null)
            return;

        foreach (Collider2D collider in
            player.GetComponentsInChildren<Collider2D>())
        {
            if (collider.isTrigger)
                continue;

            if (vampPlayerBodyCollider == null && collider.enabled &&
                collider.gameObject.activeInHierarchy)
                vampPlayerBodyCollider = collider;

            Physics2D.IgnoreCollision(
                normalBody,
                collider,
                true
            );
        }
    }

    private float PlayerGap()
    {
        Collider2D activeCollider = GetActivePlayerCollider();
        return activeCollider != null
            ? normalBody.Distance(activeCollider).distance
            : float.PositiveInfinity;
    }

    private bool IsPlayerClose()
    {
        return PlayerGap() <= closeAttackDistance;
    }

    // =========================================
    // FANG HITBOX
    // =========================================

    private Bounds FangBounds()
    {
        BoxCollider2D collider =
            normalBody != null
            ? normalBody
            : GetComponent<BoxCollider2D>();

        Bounds bounds = collider.bounds;

        return new Bounds(
            bounds.center + new Vector3(
                facing * (
                    bounds.extents.x + fangOffset.x
                ),
                fangOffset.y
            ),
            new Vector3(
                Mathf.Max(0.01f, fangSize.x),
                Mathf.Max(0.01f, fangSize.y),
                0f
            )
        );
    }

    private Bounds AttackStartBounds()
    {
        Bounds bounds = FangBounds();

        bounds.center += Vector3.right *
            (facing * dashDistance * 0.5f);

        bounds.size += Vector3.right * dashDistance;

        return bounds;
    }

    private bool PlayerOverlaps(Bounds bounds)
    {
        Collider2D activeBody = GetActivePlayerCollider();
        if (activeBody == null)
            return false;

        Bounds playerBounds = activeBody.bounds;
        // Compare only X/Y because this is 2D combat. More importantly, this
        // checks Ian's active standing/rolling body directly, so interaction,
        // ground-check or other trigger colliders can never cause fang damage.
        return bounds.min.x <= playerBounds.max.x && bounds.max.x >= playerBounds.min.x &&
            bounds.min.y <= playerBounds.max.y && bounds.max.y >= playerBounds.min.y;
    }

    private void Face(float horizontal)
    {
        if (Mathf.Abs(horizontal) < 0.01f)
            return;

        facing = horizontal < 0f ? -1 : 1;

        sprite.flipX = facing < 0;
    }

    protected override void StopHorizontalMovement()
    {
        body.linearVelocity = Vector2.zero;
    }

    // =========================================
    // ANIMATION + HIT EFFECT
    // =========================================

    protected override void SetAnimation(string animationName)
    {
        switch (animationName)
        {
            case "Idle":
            case "Move":
                animationName = flyingState;
                break;

            case "Hurt":
                animationName = hurtState;

                // Flash and bounce when damage is received
                PlayHitEffect();
                break;

            case "Death":
                animationName = deathState;
                break;
        }

        base.SetAnimation(animationName);
    }

    // =========================================
    // RESET VISUALS
    // =========================================

    private void OnDisable()
    {
        StopHitEffects();
    }

    // =========================================
    // GIZMOS
    // =========================================

    protected override void OnDrawGizmosSelected()
    {
        normalBody = GetComponent<BoxCollider2D>();

        if (normalBody == null)
            return;

        SpriteRenderer visual =
            GetComponentInChildren<SpriteRenderer>();

        if (!Application.isPlaying)
        {
            facing = visual != null && visual.flipX
                ? -1
                : 1;
        }

        Gizmos.color = Color.red;

        Bounds hit = FangBounds();

        Gizmos.DrawWireCube(
            hit.center,
            hit.size
        );

        Gizmos.color = Color.yellow;

        Bounds reach = AttackStartBounds();

        Gizmos.DrawWireCube(
            reach.center,
            reach.size
        );

        Gizmos.color = Color.cyan;

        Gizmos.DrawWireSphere(
            normalBody.bounds.center,
            flightDetectionRange
        );

        Gizmos.DrawLine(
            transform.position +
            Vector3.left * flightPatrolHalfWidth,
            transform.position +
            Vector3.right * flightPatrolHalfWidth
        );
    }
}

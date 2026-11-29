using UnityEngine;

// Inherits health and combat integration, but replaces ground movement with flight.
public class BatEnemy : PatrolEnemy2D
{
    private WhiteHitFlash2D whiteHitFlash;
    [Header("Flight (world units)")]
    [SerializeField, Min(0.01f)] private float blockSize = 1f;
    [SerializeField, Min(0f)] private float hoverBlocks = 2f;
    [SerializeField, Min(0.1f)] private float flightPatrolWidth = 2f;
    [SerializeField, Min(0f)] private float flightPatrolSpeed = 1.3f;
    [SerializeField, Min(0f)] private float hoverBobHeight = 0.12f;
    [SerializeField, Min(0f)] private float hoverBobSpeed = 2f;
    [SerializeField, Min(0f)] private float flightChaseSpeed = 2.5f;
    [SerializeField, Min(1f)] private float closeChaseMultiplier = 1.5f;
    [SerializeField, Min(0f)] private float closeChaseRange = 3f;
    [SerializeField] private float chaseHeightAbovePlayer = 0.25f;
    [SerializeField, Min(0f)] private float flightDetectionRange = 7f;
    [Tooltip("Maximum gap between the bat and player colliders before a bite starts.")]
    [SerializeField, Min(0f)] private float flightAttackDistance = 0.15f;
    [Tooltip("Start Attack2 while the player is within this collider-to-collider distance. Attack1 is used inside closeAttackDistance.")]
    [SerializeField, Min(0.1f)] private float attack2StartDistance = 3f;
    [Tooltip("Select terrain layers. Characters are excluded automatically.")]
    [SerializeField] private LayerMask terrainLayers = ~0;
    [SerializeField, Min(1f)] private float groundSearchDistance = 20f;

    [Header("Bite - Attack 1 (yellow box)")]
    [SerializeField, Min(0f)] private float biteDamage = 10f;
    [SerializeField, Min(0f)] private float biteHitTime = 0.35f;
    [SerializeField, Min(0f)] private float closeAttackDistance = 0.45f;
    [SerializeField] private Vector2 biteOffset = new Vector2(0.6f, 0f);
    [SerializeField] private Vector2 biteSize = new Vector2(1f, 1f);

    [Header("Spin swoop - Attack 2")]
    [SerializeField, Min(0.1f)] private float swoopChargeSpeed = 8.5f;
    [SerializeField, Min(0f)] private float swoopDamage = 15f;
    [SerializeField, Min(0f)] private float swoopWindup = 0.25f;
    [SerializeField, Min(0.1f)] private float swoopTravelTime = 1.1f;
    [SerializeField, Min(0f)] private float swoopRecovery = 0.25f;
    [Tooltip("Attack cooldown multiplier when Attack2 ends without touching Ian. Parried spins use the normal cooldown.")]
    [SerializeField, Min(1f)] private float missedSpinRecoveryMultiplier = 2f;
    [SerializeField] private Vector2 spinHitboxOffset = Vector2.zero;
    [SerializeField] private Vector2 spinHitboxSize = new Vector2(0.8f, 0.8f);

    [Header("Animator states (Base Layer, Speed 1)")]
    [SerializeField] private string moveState = "Bat_Move";
    [SerializeField] private string biteState = "Bat_Attack1";
    [SerializeField] private string spinState = "Bat_Attack2";
    [SerializeField] private string hurtState = "Bat_Hurt";
    [SerializeField] private string deathState = "Bat_Death";

    private float biteDuration = 0.8333333f;
    private float hurtTime = 0.3333333f;
    private float deathTime = 0.3333333f;
    private Vector2 home;
    private int facing = 1;
    private int patrolDirection = 1;
    private bool spinning;
    private bool spinHitApplied;
    private bool swoopStopped;
    private Collider2D playerBodyCollider;
    private BoxCollider2D swoopAttackCollider;
    private Vector2 bodyColliderWorldSize;
    private Vector2 bodyColliderWorldOffset;
    private float attackStartedAt;
    private string playingState;
    private readonly RaycastHit2D[] movementHits = new RaycastHit2D[32];

    public override string ArchetypeId => "Bat";
    protected override float AttackDuration => spinning
        ? swoopWindup + swoopTravelTime * 0.8f + swoopRecovery : biteDuration;
    // A dodged spin leaves the Bat exposed for twice its normal cooldown.
    // Contact with Ian, including a perfect parry, counts as a connected
    // attack and therefore keeps the normal cooldown.
    protected override float AttackRecoveryMultiplier =>
        spinning && !spinHitApplied ? missedSpinRecoveryMultiplier : 1f;
    protected override float AttackHitTime => Mathf.Clamp(biteHitTime, 0f, biteDuration);
    protected override float HurtDuration => hurtTime;
    protected override float DeathDuration => deathTime;
    protected override string AttackAnimation => spinning ? spinState : biteState;

    protected override void Awake()
    {
        base.Awake();
        body.gravityScale = 0f;
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        bodyColliderWorldSize = bodyCollider.bounds.size;
        bodyColliderWorldOffset = (Vector2)bodyCollider.bounds.center - body.position;

        // A separate trigger is the swoop's damage area. The main box remains the
        // bat's sword/hurt target and is only disabled for the duration of Attack2.
        GameObject hitboxObject = new GameObject("Attack2Hitbox");
        hitboxObject.transform.SetParent(transform, false);
        hitboxObject.layer = gameObject.layer;
        swoopAttackCollider = hitboxObject.AddComponent<BoxCollider2D>();
        swoopAttackCollider.isTrigger = true;
        Vector3 scale = transform.lossyScale;
        swoopAttackCollider.size = new Vector2(
            spinHitboxSize.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
            spinHitboxSize.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)));
        swoopAttackCollider.enabled = false;
    }

    protected override void Start()
    {
        if (animator == null || animator.runtimeAnimatorController == null || sprite == null)
        {
            Debug.LogError("BatEnemy needs a SpriteRenderer and Animator with Bat_Enemy assigned.", this);
            enabled = false;
            return;
        }
        biteDuration = ClipLength(biteState, biteDuration);
        hurtTime = ClipLength(hurtState, hurtTime);
        deathTime = ClipLength(deathState, deathTime);
        foreach (string name in new[] { moveState, biteState, spinState, hurtState, deathState })
            if (!animator.HasState(0, Animator.StringToHash("Base Layer." + name)))
                Debug.LogError("Bat Animator is missing state: " + name, this);
        base.Start();
        PreparePlayerCollision();
        Vector2 position = body.position;
        position.y = HoverY(position);
        body.position = position;
        home = position;
    }

    protected override void FixedUpdate()
    {
        if (IsRebounding) return;
        if (!IsAttacking && !IsActionLocked && !bodyCollider.enabled)
        {
            bodyCollider.enabled = true;
            swoopAttackCollider.enabled = false;
            spinning = false;
        }
        if (IsActionLocked)
        {
            if (IsAttacking && spinning)
                UpdateSwoop();
            else
                StopHorizontalMovement();
            return;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<HeroKnightCombat>();
            PreparePlayerCollision();
        }
        else if (playerBodyCollider == null)
            PreparePlayerCollision();
        Vector2 target = PlayerCenter();
        bool detected = player != null && !player.IsDead &&
            Vector2.Distance(bodyCollider.bounds.center, target) <= flightDetectionRange &&
            ClearLine(bodyCollider.bounds.center, target);
        ObservePlayer(detected, target);

        if (CurrentAwareness == AwarenessPhase.Noticing)
        {
            StopHorizontalMovement();
            SetAnimation("Idle");
            return;
        }

        if (CurrentAwareness == AwarenessPhase.Chasing)
        {
            FaceTarget(target.x - body.position.x);
            float playerGap = PlayerGap();
            if (AttackReady && ClearLine(bodyCollider.bounds.center, target) &&
                playerGap > closeAttackDistance && playerGap <= attack2StartDistance)
            {
                BeginAttack();
                return;
            }
            if (AttackReady && playerGap <= flightAttackDistance &&
                ClearLine(bodyCollider.bounds.center, target))
            {
                BeginAttack();
                return;
            }
            // Descend to the player's height while pursuing; hover height is for patrol only.
            float colliderOffsetY = bodyCollider.bounds.center.y - body.position.y;
            float approachOffset = bodyCollider.bounds.extents.x +
                (playerBodyCollider != null ? playerBodyCollider.bounds.extents.x : 0.4f) +
                Mathf.Min(0.05f, flightAttackDistance * 0.5f);
            float hoverOffset = chaseHeightAbovePlayer *
                Mathf.Clamp01((playerGap - flightAttackDistance) /
                    Mathf.Max(0.01f, closeChaseRange));
            Vector2 destination = new Vector2(target.x - facing * approachOffset,
                target.y - colliderOffsetY + hoverOffset);
            float distance = Vector2.Distance(body.position, destination);
            float speed = flightChaseSpeed * 0.85f * (distance <= closeChaseRange ? closeChaseMultiplier : 1f);
            FlyTowards(destination, speed, true);
        }
        else if (CurrentAwareness == AwarenessPhase.Investigating)
        {
            FaceTarget(LastKnownPlayerPosition.x - body.position.x);
            if (Vector2.Distance(body.position, LastKnownPlayerPosition) > 0.15f)
                FlyTowards(LastKnownPlayerPosition, flightChaseSpeed * 0.85f, true);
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
                FaceTarget(home.x - body.position.x);
                FlyTowards(home, flightPatrolSpeed, true);
            }
        }
        else
        {
            if (body.position.x >= home.x + flightPatrolWidth) patrolDirection = -1;
            if (body.position.x <= home.x - flightPatrolWidth) patrolDirection = 1;
            FaceTarget(patrolDirection);
            Vector2 destination = new Vector2(home.x + patrolDirection * flightPatrolWidth,
                home.y + Mathf.Sin(Time.time * hoverBobSpeed) * hoverBobHeight);
            if (!FlyTowards(destination, flightPatrolSpeed)) patrolDirection *= -1;
        }
        SetAnimation("Move");
    }

    protected override void BeginAttack()
    {
        spinning = !IsPlayerClose();
        attackStartedAt = Time.time;
        spinHitApplied = false;
        swoopStopped = false;
        if (spinning)
        {
            bodyCollider.enabled = false;
            UpdateSwoopHitboxTransform();
            // Keep this collider available as the bat's sword target for the full
            // attack, while only checking player damage during the travel window.
            swoopAttackCollider.enabled = true;
        }
        base.BeginAttack();
    }

    public override void TakeDamage(float amount)
    {
        bool interruptSwoop = spinning && IsAttacking;
        base.TakeDamage(amount);
        if (!interruptSwoop)
            return;

        // Base combat changes the state and starts the hurt animation. Clear the
        // swoop state and restore the sword target so the attack is interruptible.
        spinning = false;
        swoopAttackCollider.enabled = false;
        if (!IsDead)
            bodyCollider.enabled = true;
        body.linearVelocity = Vector2.zero;
    }

    protected override void ApplyAttackHit()
    {
        if (!spinning && player != null && !player.IsDead &&
            PlayerInside(biteOffset, biteSize) &&
            ClearLine(body.position, PlayerCenter()) &&
            player.TryTakeDamage(biteDamage, body.position))
            PlaySound(attackHitSfx);
    }

    private void UpdateSwoop()
    {
        float elapsed = Time.time - attackStartedAt - swoopWindup;
        if (elapsed < 0f || elapsed >= swoopTravelTime * 0.8f || swoopStopped)
        {
            StopHorizontalMovement();
            return;
        }
        UpdateSwoopHitboxTransform();
        swoopAttackCollider.enabled = true;
        if (!spinHitApplied && PlayerInsideSwoopCollider())
        {
            if (player != null && !player.IsDead &&
                player.TryTakeDamage(swoopDamage, body.position))
                PlaySound(attackHitSfx);
            spinHitApplied = true;
            swoopStopped = true;
            swoopAttackCollider.enabled = false;
            StopHorizontalMovement();
            return;
        }

        Vector2 target = PlayerCenter();
        float step = Mathf.Min(swoopChargeSpeed * Time.fixedDeltaTime,
            Mathf.Max(0f, PlayerGap() - closeAttackDistance * 0.5f));
        Vector2 direct = Vector2.MoveTowards(body.position, target, step);
        bool moved = step > 0.0001f && MoveSafely(direct);
        if (!moved && Mathf.Abs(target.x - body.position.x) > 0.0001f)
            moved = MoveSafely(Vector2.MoveTowards(body.position,
                new Vector2(target.x, body.position.y), step));
        if (!moved && Mathf.Abs(target.y - body.position.y) > 0.0001f)
            moved = MoveSafely(Vector2.MoveTowards(body.position,
                new Vector2(body.position.x, target.y), step));
        if (!moved)
        {
            StopHorizontalMovement();
        }
    }

    private bool FlyTowards(Vector2 destination, float speed, bool seekPlayer = false)
    {
        float step = speed * Time.fixedDeltaTime;
        if (MoveSafely(Vector2.MoveTowards(body.position, destination, step))) return true;
        if (!seekPlayer) return false;
        if (Mathf.Abs(destination.y - body.position.y) > 0.0001f &&
            MoveSafely(Vector2.MoveTowards(body.position,
                new Vector2(body.position.x, destination.y), step))) return true;
        if (Mathf.Abs(destination.x - body.position.x) > 0.0001f &&
            MoveSafely(Vector2.MoveTowards(body.position,
                new Vector2(destination.x, body.position.y), step))) return true;
        StopHorizontalMovement();
        return false;
    }

    private bool MoveSafely(Vector2 destination)
    {
        Vector2 delta = destination - body.position;
        float distance = delta.magnitude;
        if (distance <= 0.0001f) { body.linearVelocity = Vector2.zero; return true; }
        var filter = new ContactFilter2D();
        filter.SetLayerMask(terrainLayers);
        filter.useTriggers = false;
        float allowed = distance;
        int count;
        if (bodyCollider.enabled)
        {
            count = body.Cast(delta / distance, filter, movementHits, distance + 0.03f);
            for (int i = 0; i < count; i++)
                if (IsTerrain(movementHits[i].collider))
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, movementHits[i].distance - 0.03f));
        }
        else
        {
            foreach (RaycastHit2D hit in Physics2D.BoxCastAll(body.position + bodyColliderWorldOffset,
                         bodyColliderWorldSize, transform.eulerAngles.z, delta / distance,
                         distance + 0.03f, terrainLayers.value))
                if (IsTerrain(hit.collider))
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - 0.03f));
        }
        body.linearVelocity = delta.normalized * (allowed / Time.fixedDeltaTime);
        return allowed >= distance;
    }

    private float HoverY(Vector2 position)
    {
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(position, Vector2.down, groundSearchDistance, terrainLayers))
            if (IsTerrain(hit.collider)) return hit.point.y + hoverBlocks * blockSize;
        // With no ground below, maintain the original altitude over gaps.
        return home == Vector2.zero ? position.y : home.y;
    }

    private bool IsTerrain(Collider2D collider)
    {
        return collider != null && !collider.isTrigger &&
            collider.GetComponentInParent<PatrolEnemy2D>() == null &&
            collider.GetComponentInParent<HeroKnightCombat>() == null;
    }

    private bool ClearLine(Vector2 from, Vector2 to)
    {
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(from, to, terrainLayers))
            if (IsTerrain(hit.collider)) return false;
        return true;
    }

    private Vector2 PlayerCenter()
    {
        if (player == null) return body.position;
        Collider2D activeCollider = GetActivePlayerCollider();
        return activeCollider != null ? (Vector2)activeCollider.bounds.center :
            (Vector2)player.transform.position + Vector2.up;
    }

    private void PreparePlayerCollision()
    {
        playerBodyCollider = null;
        if (player == null) return;
        foreach (Collider2D collider in player.GetComponentsInChildren<Collider2D>())
        {
            if (collider.isTrigger) continue;
            if (playerBodyCollider == null && collider.enabled && collider.gameObject.activeInHierarchy)
                playerBodyCollider = collider;
            Physics2D.IgnoreCollision(bodyCollider, collider, true);
        }
    }

    private Collider2D GetActivePlayerCollider()
    {
        if (playerBodyCollider != null && playerBodyCollider.enabled &&
            playerBodyCollider.gameObject.activeInHierarchy && !playerBodyCollider.isTrigger)
            return playerBodyCollider;

        playerBodyCollider = null;
        if (player == null) return null;
        foreach (Collider2D collider in player.GetComponentsInChildren<Collider2D>())
            if (collider.enabled && collider.gameObject.activeInHierarchy && !collider.isTrigger)
            {
                playerBodyCollider = collider;
                break;
            }
        return playerBodyCollider;
    }

    private float PlayerGap()
    {
        Collider2D activeCollider = GetActivePlayerCollider();
        if (activeCollider == null)
            return float.PositiveInfinity;
        if (bodyCollider.enabled)
            return bodyCollider.Distance(activeCollider).distance;

        Bounds target = activeCollider.bounds;
        Vector2 center = body.position + bodyColliderWorldOffset;
        Vector2 enemyHalf = bodyColliderWorldSize * 0.5f;
        float dx = Mathf.Max(0f, Mathf.Abs(target.center.x - center.x) - enemyHalf.x - target.extents.x);
        float dy = Mathf.Max(0f, Mathf.Abs(target.center.y - center.y) - enemyHalf.y - target.extents.y);
        return new Vector2(dx, dy).magnitude;
    }

    private bool IsPlayerClose() => PlayerGap() <= closeAttackDistance;

    private bool PlayerInside(Vector2 offset, Vector2 size)
    {
        Vector2 center = body.position + new Vector2(facing * offset.x, offset.y);
        size = new Vector2(Mathf.Max(0.01f, size.x), Mathf.Max(0.01f, size.y));
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, size, 0f))
            if (!hit.isTrigger && hit == GetActivePlayerCollider() &&
                hit.GetComponentInParent<HeroKnightCombat>() == player) return true;
        return false;
    }

    private void UpdateSwoopHitboxTransform()
    {
        Vector3 worldOffset = new Vector3(facing * spinHitboxOffset.x, spinHitboxOffset.y, 0f);
        swoopAttackCollider.transform.localPosition = transform.InverseTransformVector(worldOffset);
    }

    private bool PlayerInsideSwoopCollider()
    {
        if (swoopAttackCollider == null || !swoopAttackCollider.enabled || player == null)
            return false;

        Bounds bounds = swoopAttackCollider.bounds;
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(bounds.center, bounds.size, transform.eulerAngles.z))
        {
            if (hit != null && hit.GetComponentInParent<HeroKnightCombat>() == player &&
                ClearLine(body.position, PlayerCenter()))
                return true;
        }
        return false;
    }

    private void FaceTarget(float horizontal)
    {
        if (Mathf.Abs(horizontal) < 0.01f) return;
        facing = horizontal < 0f ? -1 : 1;
        sprite.flipX = facing < 0;
    }

    protected override void StopHorizontalMovement() => body.linearVelocity = Vector2.zero;

    protected override void SetAnimation(string animationName)
    {
        switch (animationName)
        {
            case "Idle": case "Move": animationName = moveState; break;
            case "Hurt": animationName = hurtState; break;
            case "Death": animationName = deathState; break;
        }
        if (animationName == hurtState)
        {
            if (whiteHitFlash == null)
            {
                whiteHitFlash = GetComponent<WhiteHitFlash2D>();
                if (whiteHitFlash == null)
                    whiteHitFlash = gameObject.AddComponent<WhiteHitFlash2D>();
            }
            whiteHitFlash.Flash();
        }
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (playingState == animationName) return;
        playingState = animationName;
        animator.Play(animationName, 0, 0f);
    }

    private float ClipLength(string name, float fallback)
    {
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == name) return Mathf.Max(0.01f, clip.length);
        return fallback;
    }

    protected override void OnDrawGizmosSelected()
    {
        int direction = 1;
        SpriteRenderer visual = GetComponentInChildren<SpriteRenderer>();
        if (visual != null && visual.flipX) direction = -1;
        Vector2 position = transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(position + new Vector2(direction * biteOffset.x, biteOffset.y), biteSize);
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(position + new Vector2(direction * spinHitboxOffset.x, spinHitboxOffset.y), spinHitboxSize);
        if (Application.isPlaying && IsAttacking && spinning && player != null)
            Gizmos.DrawLine(body.position, PlayerCenter());
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(position, flightDetectionRange);
    }
}


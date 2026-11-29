
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class Mage2GirlEnemy : PatrolEnemy2D
{
    [System.Serializable]
    private class StaffAttack
    {
        public string state = "Mage_2_Attack";
        [Min(0f)] public float damage = 15f;
        [Min(0.1f)] public float startReach = 2.2f;
        public float heightOffset = 0.15f;
        [Min(0.01f)] public float hitboxHeight = 1.6f;
        [Range(0f, 1f)] public float damageStartsAt = 0.34f;
        [Range(0f, 1f)] public float damageEndsAt = 0.78f;
        [Min(0.01f)] public float duration = 1.0833334f;
    }

    [Header("Mage Girl Animations")]
    [SerializeField] private string idleState = "Mage_2_Idle";
    [SerializeField] private string runState = "Mage_2_Run";
    [SerializeField] private string jumpState = "Mage_2_Jump";
    [SerializeField] private string fallState = "Mage_2_Fall";
    [SerializeField] private string hurtState = "Mage_2_Hurt";
    [SerializeField] private string deathState = "Mage_2_Death";

    [Header("Staff Melee Attack")]
    [SerializeField] private StaffAttack staffAttack = new StaffAttack();

    [Header("Dark Wand Projectile")]
    [SerializeField] private DarkMageProjectile rangedProjectile;
    [SerializeField, Min(0f)] private float rangedThresholdBlocks = 5f;
    [SerializeField, Min(0f)] private float rangedDamage = 12f;
    [Tooltip("Projectile spawn height measured upward from the top of her current sprite.")]
    [SerializeField, Min(0f)] private float projectileHeightAboveHeadBlocks = 2f;
    [SerializeField, Range(0f, 1f)] private float rangedReleaseAt = 0.64f;
    private bool rangedAttack;
    private bool projectileReleased;

    [Header("Half Health Jump")]
    [SerializeField, Min(0.01f)] private float blockSize = 1f;
    [SerializeField, Min(0.1f)] private float jumpHeightBlocks = 2.5f;
    [SerializeField, Min(0.1f)] private float jumpWidthBlocks = 5f;
    [SerializeField, Min(0.1f)] private float jumpTravelTime = 1.6f;
    [SerializeField] private LayerMask terrainLayers = ~0;

    [Header("Chase Movement")]
    [SerializeField, Min(0.01f)] private float girlChaseSpeed = 2.25f;
    [SerializeField, Min(0.01f)] private float girlDetectionRange = 7f;
    [SerializeField, Min(0.01f)] private float girlMaxVerticalTargetDistance = 1.25f;
    [SerializeField, Min(0.01f)] private float chaseGroundProbe = 0.25f;
    [SerializeField, Min(0.01f)] private float chaseWallProbe = 0.12f;

    private bool jumping;
    private bool jumpPending;
    private bool jumpUsed;
    private bool arcFinished;

    private float savedGravity;
    private float jumpStartedAt;

    private Vector2 jumpStart;
    private Vector2 jumpEnd;

    private int facing = 1;

    private float hurtTime = 0.25f;
    private float deathTime = 1f;

    private StaffAttack activeStaff;
    private float actionStartedAt;
    private bool meleeHitApplied;

    private readonly RaycastHit2D[] sweepHits =
        new RaycastHit2D[32];

    private readonly ContactPoint2D[] groundContacts =
        new ContactPoint2D[32];

    public override string ArchetypeId => "Mage";

    protected override float AttackDuration =>
        activeStaff != null ? activeStaff.duration : staffAttack.duration;

    protected override float AttackHitTime =>
        rangedAttack ? AttackDuration * rangedReleaseAt : activeStaff != null
            ? activeStaff.duration *
              (activeStaff.damageStartsAt + activeStaff.damageEndsAt) * 0.5f
            : staffAttack.duration * 0.56f;

    protected override string AttackAnimation =>
        activeStaff != null ? activeStaff.state : staffAttack.state;

    protected override float HurtDuration => hurtTime;

    protected override float DeathDuration => deathTime;

    // -------------------------------------------------------
    // EDITOR PRESET
    // -------------------------------------------------------

#if UNITY_EDITOR

    private void Reset()
    {
        ApplyMage2GirlPreset();
    }

    [ContextMenu("Apply Mage 2 Girl Preset")]
    private void ApplyMage2GirlPreset()
    {
        UnityEditor.SerializedObject data =
            new UnityEditor.SerializedObject(this);

        data.Update();

        SetString(data, "archetypeId", "Mage");

        SetFloat(data, "patrolHalfWidth", 4f);
        SetFloat(data, "patrolSpeed", 1.35f);
        SetFloat(data, "chaseSpeed", 2.25f);
        SetFloat(data, "detectionRange", 7f);
        SetFloat(data, "attackRange", 1.25f);
        SetFloat(data, "maxVerticalTargetDistance", 1.25f);

        SetFloat(data, "directionalAttackReach", 0.65f);
        SetFloat(data, "directionalAttackHeightRatio", 0.65f);

        SetFloat(data, "patrolTurnIdleDuration", 2f);
        SetFloat(data, "noticeDuration", 0.25f);
        SetFloat(data, "investigateDuration", 1.5f);

        SetFloat(data, "groundProbeDistance", 0.2f);
        SetFloat(data, "ledgeLookAhead", 0.08f);
        SetFloat(data, "wallProbeDistance", 0.08f);

        SetFloat(data, "maxHealth", 5f);
        SetFloat(data, "attackDamage", 10f);
        SetFloat(data, "attackCooldown", 0.8f);
        SetFloat(data, "corpseFadeDuration", 5f);

        SetString(data, "idleState", "Mage_2_Idle");
        SetString(data, "runState", "Mage_2_Run");
        SetString(data, "jumpState", "Mage_2_Jump");
        SetString(data, "fallState", "Mage_2_Fall");
        SetString(data, "hurtState", "Mage_2_Hurt");
        SetString(data, "deathState", "Mage_2_Death");

        ConfigureStaffAttack(
            data,
            "Mage_2_Attack",
            15f,
            2.2f,
            0.15f,
            1.6f,
            0.34f,
            0.78f,
            1.0833334f
        );

        SetFloat(data, "blockSize", 1f);
        SetFloat(data, "jumpHeightBlocks", 2.5f);
        SetFloat(data, "jumpWidthBlocks", 5f);
        SetFloat(data, "jumpTravelTime", 1.6f);

        SetFloat(data, "chaseGroundProbe", 0.25f);
        SetFloat(data, "chaseWallProbe", 0.12f);

        SetLayerMask(data, "groundLayers", ~0);
        SetLayerMask(data, "terrainLayers", ~0);

        data.ApplyModifiedPropertiesWithoutUndo();
        UnityEditor.EditorUtility.SetDirty(this);
    }

    private static void ConfigureStaffAttack(
        UnityEditor.SerializedObject data,
        string state,
        float damage,
        float reach,
        float heightOffset,
        float hitboxHeight,
        float damageStart,
        float damageEnd,
        float duration)
    {
        UnityEditor.SerializedProperty attack =
            data.FindProperty("staffAttack");

        if (attack == null)
            return;

        attack.FindPropertyRelative("state").stringValue = state;
        attack.FindPropertyRelative("damage").floatValue = damage;
        attack.FindPropertyRelative("startReach").floatValue = reach;
        attack.FindPropertyRelative("heightOffset").floatValue = heightOffset;
        attack.FindPropertyRelative("hitboxHeight").floatValue = hitboxHeight;
        attack.FindPropertyRelative("damageStartsAt").floatValue = damageStart;
        attack.FindPropertyRelative("damageEndsAt").floatValue = damageEnd;
        attack.FindPropertyRelative("duration").floatValue = duration;
    }

    private static void SetFloat(
        UnityEditor.SerializedObject data,
        string property,
        float value)
    {
        UnityEditor.SerializedProperty field =
            data.FindProperty(property);

        if (field != null)
            field.floatValue = value;
    }

    private static void SetString(
        UnityEditor.SerializedObject data,
        string property,
        string value)
    {
        UnityEditor.SerializedProperty field =
            data.FindProperty(property);

        if (field != null)
            field.stringValue = value;
    }

    private static void SetLayerMask(
        UnityEditor.SerializedObject data,
        string property,
        int value)
    {
        UnityEditor.SerializedProperty field =
            data.FindProperty(property);

        if (field != null)
            field.intValue = value;
    }

#endif

    // -------------------------------------------------------
    // INITIALIZATION
    // -------------------------------------------------------

    protected override void Start()
    {
        if (sprite == null ||
            animator == null ||
            animator.runtimeAnimatorController == null)
        {
            Debug.LogError(
                "Mage2GirlEnemy needs a SpriteRenderer and Animator Controller.",
                this);

            enabled = false;
            return;
        }

        staffAttack.duration =
            ClipLength(staffAttack.state, staffAttack.duration);

        hurtTime = ClipLength(hurtState, hurtTime);
        deathTime = ClipLength(deathState, deathTime);

        string[] states =
        {
            idleState,
            runState,
            jumpState,
            fallState,
            hurtState,
            deathState,
            staffAttack.state
        };

        foreach (string state in states)
        {
            if (!animator.HasState(
                0,
                Animator.StringToHash("Base Layer." + state)))
            {
                Debug.LogWarning(
                    "Mage 2 Girl Animator is missing state: " + state,
                    this);
            }
        }

        body.constraints |= RigidbodyConstraints2D.FreezeRotation;

        if (rangedProjectile == null)
            rangedProjectile = Resources.Load<DarkMageProjectile>("Mage2DarkProjectile");

        base.Start();
    }

    // -------------------------------------------------------
    // MOVEMENT AND CHASING
    // -------------------------------------------------------

    protected override void FixedUpdate()
    {
        if (IsRebounding)
            return;

        if (IsDead)
        {
            base.FixedUpdate();
            return;
        }

        if (jumping)
        {
            UpdateJump();
            return;
        }

        if (jumpPending && !IsActionLocked && IsGrounded())
        {
            BeginJump();
            return;
        }

        if (IsActionLocked)
        {
            base.FixedUpdate();
            return;
        }

        if (player == null)
            player = FindFirstObjectByType<HeroKnightCombat>();

        ObservePlayer(
            CanSeePlayerForAwareness(),
            player != null ? PlayerCenter() : (Vector2)transform.position
        );

        // Custom chase movement avoids relying on MageEnemy movement logic.
        if (CurrentAwareness == AwarenessPhase.Chasing &&
            player != null &&
            !player.IsDead)
        {
            if (CanHitPlayer())
            {
                base.FixedUpdate();
                return;
            }

            int direction =
                PlayerCenter().x >= bodyCollider.bounds.center.x ? 1 : -1;

            MoveGirl(direction, girlChaseSpeed);
            return;
        }

        // Keep the shared patrol, investigation and return systems.
        base.FixedUpdate();
    }

    protected override bool CanSeePlayerForAwareness()
    {
        return player != null &&
            !player.IsDead &&
            IsPlayerWithinBounds(
                girlDetectionRange,
                girlMaxVerticalTargetDistance
            ) &&
            HasClearPathToPlayer();
    }

    private void MoveGirl(int direction, float speed)
    {
        if (!HasGroundAhead(direction) || HasWallAhead(direction))
        {
            StopHorizontalMovement();
            SetAnimation("Idle");
            return;
        }

        facing = direction;

        sprite.flipX = facing < 0;

        body.linearVelocity = new Vector2(
            direction * speed,
            body.linearVelocity.y
        );

        SetAnimation("Move");
    }

    private bool HasGroundAhead(int direction)
    {
        Bounds bounds = bodyCollider.bounds;

        Vector2 origin = new Vector2(
            bounds.center.x +
            direction * (bounds.extents.x + 0.08f),
            bounds.min.y + 0.12f
        );

        foreach (RaycastHit2D hit in Physics2D.RaycastAll(
            origin,
            Vector2.down,
            chaseGroundProbe + 0.15f,
            terrainLayers))
        {
            if (IsTerrain(hit.collider))
                return true;
        }

        return false;
    }

    private bool HasWallAhead(int direction)
    {
        // Do not cast the feet: touching the floor produces zero-distance
        // overlap hits whose synthetic normal looks like a wall in a body cast.
        Bounds bounds = bodyCollider.bounds;
        Vector2 size = new Vector2(Mathf.Max(0.02f, bounds.size.x - 0.04f),
            Mathf.Max(0.02f, bounds.size.y - 0.2f));
        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(bounds.center, size, 0f,
                     Vector2.right * direction, chaseWallProbe + 0.02f, terrainLayers))
        {
            if (IsTerrain(hit.collider) && hit.normal.x * direction < -0.5f)
            {
                return true;
            }
        }

        return false;
    }

    // -------------------------------------------------------
    // Both attacks use the same animation; choose once at attack startup.
    // -------------------------------------------------------

    protected override bool CanHitPlayer()
    {
        if (player == null ||
            player.IsDead ||
            GetPlayerBodyCollider() == null ||
            !HasClearPathToPlayer())
        {
            return false;
        }

        int direction =
            PlayerCenter().x >= bodyCollider.bounds.center.x ? 1 : -1;

        if (WantsRangedAttack())
            return rangedProjectile != null && CanSeePlayerForAwareness();

        return PlayerOverlaps(MeleeHitBounds(staffAttack, direction));
    }

    private bool WantsRangedAttack()
    {
        return player != null && Mathf.Abs(PlayerCenter().x - bodyCollider.bounds.center.x)
            > rangedThresholdBlocks * blockSize;
    }

    protected override void BeginAttack()
    {
        facing =
            PlayerCenter().x >= bodyCollider.bounds.center.x ? 1 : -1;

        sprite.flipX = facing < 0;

        activeStaff = staffAttack;
        rangedAttack = WantsRangedAttack() && rangedProjectile != null;
        projectileReleased = false;
        meleeHitApplied = false;
        actionStartedAt = Time.time;

        base.BeginAttack();
    }

    protected override void ApplyAttackHit()
    {
        if (rangedAttack)
        {
            if (projectileReleased || jumping || IsDead || player == null || player.IsDead)
                return;
            projectileReleased = true;
            Vector3 origin = new Vector3(
                bodyCollider.bounds.center.x,
                sprite.bounds.max.y + projectileHeightAboveHeadBlocks * blockSize,
                transform.position.z
            );
            Vector2 aim = PlayerCenter() - (Vector2)origin;
            // Never fire backward through the caster if the hero crosses during windup.
            if (aim.x * facing <= 0f || !HasClearPathToPlayer()) return;
            DarkMageProjectile shot = Instantiate(rangedProjectile, origin, Quaternion.identity);
            shot.Launch(aim, rangedDamage, terrainLayers, this, sprite);
            return;
        }

        if (meleeHitApplied ||
            jumping ||
            activeStaff == null ||
            player == null ||
            player.IsDead ||
            GetPlayerBodyCollider() == null)
        {
            return;
        }

        Bounds area = MeleeHitBounds(activeStaff, facing);

        if (area.size.x <= 0f || area.size.y <= 0f)
            return;

        if (!PlayerOverlaps(area))
            return;

        if (!HasClearPathToPlayer())
            return;

        meleeHitApplied = player.TryTakeDamage(
            activeStaff.damage,
            transform.position
        );
    }

    // -------------------------------------------------------
    // HALF-HEALTH JUMP
    // -------------------------------------------------------

    public override void TakeDamage(float amount)
    {
        float previousHealth = Health;

        base.TakeDamage(amount);

        if (!IsDead &&
            !jumpUsed &&
            previousHealth > MaxHealth * 0.5f &&
            Health <= MaxHealth * 0.5f)
        {
            jumpUsed = true;
            jumpPending = true;
        }
    }

    private void BeginJump()
    {
        jumpPending = false;
        jumping = true;
        arcFinished = false;

        jumpStartedAt = Time.time;

        savedGravity = body.gravityScale > 0f
            ? body.gravityScale
            : 2f;

        body.gravityScale = 0f;
        body.linearVelocity = Vector2.zero;

        jumpStart = body.position;

        int direction =
            player == null
                ? facing
                : (PlayerCenter().x >= body.position.x ? -1 : 1);

        facing = direction;
        sprite.flipX = facing < 0;

        jumpEnd = jumpStart +
            Vector2.right * (direction * jumpWidthBlocks * blockSize);

        base.SetAnimation(jumpState);
    }

    private void UpdateJump()
    {
        if (arcFinished)
        {
            body.linearVelocity = new Vector2(
                0f,
                body.linearVelocity.y
            );

            base.SetAnimation(fallState);

            if (IsGrounded() && body.linearVelocity.y <= 0.1f)
                FinishJump();

            return;
        }

        float t = Mathf.Clamp01(
            (Time.time - jumpStartedAt + Time.fixedDeltaTime) /
            jumpTravelTime
        );

        base.SetAnimation(t < 0.5f ? jumpState : fallState);

        Vector2 destination = JumpPoint(t);
        Vector2 delta = destination - body.position;

        float distance = delta.magnitude;
        float allowed = distance;

        if (distance > 0.0001f)
        {
            var filter = new ContactFilter2D();

            filter.SetLayerMask(terrainLayers);
            filter.useTriggers = false;

            int count = body.Cast(
                delta / distance,
                filter,
                sweepHits,
                distance + 0.02f
            );

            for (int i = 0; i < count; i++)
            {
                if (IsTerrain(sweepHits[i].collider) &&
                    Vector2.Dot(sweepHits[i].normal, delta) < -0.0001f)
                {
                    allowed = Mathf.Min(
                        allowed,
                        Mathf.Max(0f, sweepHits[i].distance - 0.02f)
                    );
                }
            }

            body.linearVelocity =
                delta.normalized * (allowed / Time.fixedDeltaTime);
        }

        if (allowed < distance || t >= 1f)
        {
            arcFinished = true;
            body.gravityScale = savedGravity;
        }
    }

    private Vector2 JumpPoint(float t)
    {
        return Vector2.Lerp(jumpStart, jumpEnd, t) +
               Vector2.up *
               (4f * jumpHeightBlocks * blockSize * t * (1f - t));
    }

    private void FinishJump()
    {
        jumping = false;

        body.gravityScale = savedGravity;

        StopHorizontalMovement();
        ResetPatrolOrigin();
    }

    private bool IsGrounded()
    {
        int count = body.GetContacts(groundContacts);

        for (int i = 0; i < count; i++)
        {
            if (groundContacts[i].normal.y > 0.5f &&
                IsTerrain(groundContacts[i].collider))
            {
                return true;
            }
        }

        return false;
    }

    // -------------------------------------------------------
    // DEATH
    // -------------------------------------------------------

    protected override void OnDeath()
    {
        jumping = false;
        jumpPending = false;

        if (body != null)
            body.gravityScale = savedGravity > 0f ? savedGravity : 2f;

        base.OnDeath();
    }

    // -------------------------------------------------------
    // HITBOXES
    // -------------------------------------------------------

    private Bounds MeleeHitBounds(StaffAttack attack, int direction)
    {
        Bounds enemy = bodyCollider.bounds;
        float reach = Mathf.Max(0.05f, attack.startReach);

        return new Bounds(
            new Vector3(
                direction > 0
                    ? enemy.max.x + reach * 0.5f
                    : enemy.min.x - reach * 0.5f,
                enemy.center.y + attack.heightOffset,
                enemy.center.z
            ),
            new Vector3(
                reach,
                attack.hitboxHeight,
                0f
            )
        );
    }

    private Bounds StaffHitBounds(StaffAttack attack)
    {
        return MeleeHitBounds(attack, facing);
    }

    private bool PlayerOverlaps(Bounds area)
    {
        Collider2D target = GetPlayerBodyCollider();

        if (target == null)
            return false;

        Bounds playerBounds = target.bounds;
        return area.min.x <= playerBounds.max.x &&
               area.max.x >= playerBounds.min.x &&
               area.min.y <= playerBounds.max.y &&
               area.max.y >= playerBounds.min.y;
    }

    // -------------------------------------------------------
    // SHARED HELPERS
    // -------------------------------------------------------

    private Vector2 PlayerCenter()
    {
        Collider2D collider = GetPlayerBodyCollider();

        return collider != null
            ? (Vector2)collider.bounds.center
            : (Vector2)player.transform.position + Vector2.up;
    }

    private bool IsTerrain(Collider2D collider)
    {
        return collider != null &&
               !collider.isTrigger &&
               (terrainLayers.value & (1 << collider.gameObject.layer)) != 0 &&
               collider.GetComponentInParent<PatrolEnemy2D>() == null &&
               collider.GetComponentInParent<HeroKnightCombat>() == null;
    }

    private float ClipLength(string state, float fallback)
    {
        foreach (AnimationClip clip in
                 animator.runtimeAnimatorController.animationClips)
        {
            if (clip.name == state)
                return Mathf.Max(0.01f, clip.length);
        }

        return fallback;
    }

    // -------------------------------------------------------
    // ANIMATION CONTROL
    // -------------------------------------------------------

    protected override void SetAnimation(string animationName)
    {
        if (jumping &&
            !IsDead &&
            (animationName == "Idle" ||
             animationName == "Move" ||
             animationName == "Hurt"))
        {
            return;
        }

        switch (animationName)
        {
            case "Idle":
                animationName = idleState;
                break;

            case "Move":
                animationName = runState;
                break;

            case "Hurt":
                animationName = hurtState;
                break;

            case "Death":
                animationName = deathState;
                break;
        }

        base.SetAnimation(animationName);
    }

    // -------------------------------------------------------
    // DEBUG
    // -------------------------------------------------------

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();

        if (!Application.isPlaying || bodyCollider == null)
            return;

        if (jumping)
        {
            Gizmos.color = Color.cyan;

            Vector2 previous = jumpStart;

            for (int i = 1; i <= 32; i++)
            {
                Vector2 next = JumpPoint(i / 32f);

                Gizmos.DrawLine(previous, next);

                previous = next;
            }
        }
        else if (IsAttacking && activeStaff != null && sprite != null)
        {
            Gizmos.color = Color.magenta;

            Bounds area = StaffHitBounds(activeStaff);

            Gizmos.DrawWireCube(area.center, area.size);
        }
    }
}

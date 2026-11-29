
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class Mage3BoyEnemy : PatrolEnemy2D
{
    [System.Serializable]
    private class StaffAttack
    {
        public string state = "Mage_3_Attack";
        [Min(0f)] public float damage = 15f;
        [Min(0.1f)] public float startReach = 2.2f;
        public float heightOffset = 0.15f;
        [Min(0.01f)] public float hitboxHeight = 1.6f;
        [Range(0f, 1f)] public float damageStartsAt = 0.34f;
        [Range(0f, 1f)] public float damageEndsAt = 0.78f;
        [Min(0.01f)] public float duration = 0.5833333f;
    }

    [Header("Mage 3 Boy Animations")]
    [SerializeField] private string idleState = "Mage_3_Idle";
    [SerializeField] private string runState = "Mage_3_Move";
    [SerializeField] private string hurtState = "Mage_3_Hurt";
    [SerializeField] private string deathState = "Mage_3_Death";

    [Header("Staff Melee Attack")]
    [SerializeField] private StaffAttack staffAttack = new StaffAttack();

    [Header("Independent Movement Settings")]
    [SerializeField, Min(0.01f)] private float boyChaseSpeed = 2.25f;
    [SerializeField, Min(0.01f)] private float boyDetectionRange = 7f;
    [SerializeField, Min(0.01f)] private float boyMaxVerticalTargetDistance = 1.25f;

    [Header("Terrain Checks")]
    [SerializeField] private LayerMask terrainLayers = ~0;
    [SerializeField, Min(0.01f)] private float chaseGroundProbe = 0.25f;
    [SerializeField, Min(0.01f)] private float chaseWallProbe = 0.12f;

    private StaffAttack activeStaff;

    private int facing = 1;

    private float hurtTime = 0.25f;
    private float deathTime = 1f;
    private float actionStartedAt;

    private bool meleeHitApplied;

    private readonly RaycastHit2D[] sweepHits =
        new RaycastHit2D[32];

    private readonly Dictionary<Sprite, Bounds> spriteBounds =
        new Dictionary<Sprite, Bounds>();

    public override string ArchetypeId => "Mage";

    protected override float AttackDuration =>
        activeStaff != null ? activeStaff.duration : staffAttack.duration;

    protected override float AttackHitTime =>
        AttackDuration *
        (staffAttack.damageStartsAt + staffAttack.damageEndsAt) * 0.5f;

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
        ApplyMage3BoyPreset();
    }

    [ContextMenu("Apply Mage 3 Boy Preset")]
    private void ApplyMage3BoyPreset()
    {
        UnityEditor.SerializedObject data =
            new UnityEditor.SerializedObject(this);

        data.Update();

        SetString(data, "archetypeId", "Mage");

        SetFloat(data, "patrolHalfWidth", 4f);
        SetFloat(data, "patrolSpeed", 1.35f);

        SetFloat(data, "boyChaseSpeed", 2.25f);
        SetFloat(data, "boyDetectionRange", 7f);
        SetFloat(data, "boyMaxVerticalTargetDistance", 1.25f);

        SetFloat(data, "attackRange", 1.25f);
        SetFloat(data, "directionalAttackReach", 0.65f);
        SetFloat(data, "directionalAttackHeightRatio", 0.65f);

        SetFloat(data, "patrolTurnIdleDuration", 2f);
        SetFloat(data, "noticeDuration", 0.25f);
        SetFloat(data, "investigateDuration", 1.5f);

        SetFloat(data, "groundProbeDistance", 0.2f);
        SetFloat(data, "ledgeLookAhead", 0.08f);
        SetFloat(data, "wallProbeDistance", 0.08f);

        // Mage 3 Boy has 5 health.
        SetFloat(data, "maxHealth", 5f);

        SetFloat(data, "attackDamage", 10f);
        SetFloat(data, "attackCooldown", 0.8f);
        SetFloat(data, "corpseFadeDuration", 5f);

        SetString(data, "idleState", "Mage_3_Idle");
        SetString(data, "runState", "Mage_3_Move");
        SetString(data, "hurtState", "Mage_3_Hurt");
        SetString(data, "deathState", "Mage_3_Death");

        ConfigureStaffAttack(
            data,
            "Mage_3_Attack",
            15f,
            2.2f,
            0.15f,
            1.6f,
            0.34f,
            0.78f,
            0.5833333f
        );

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
                "Mage3BoyEnemy requires a SpriteRenderer and Animator Controller.",
                this
            );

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
            hurtState,
            deathState,
            staffAttack.state
        };

        foreach (string stateName in states)
        {
            if (!animator.HasState(
                0,
                Animator.StringToHash("Base Layer." + stateName)))
            {
                Debug.LogWarning(
                    "Mage 3 Boy Animator is missing state: " + stateName,
                    this
                );
            }
        }

        body.constraints |= RigidbodyConstraints2D.FreezeRotation;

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

        // Use the independent chase movement when the player is detected.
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

            MoveBoy(direction, boyChaseSpeed);
            return;
        }

        // Preserve inherited patrol, investigation and return behaviour.
        base.FixedUpdate();
    }

    protected override bool CanSeePlayerForAwareness()
    {
        return player != null &&
               !player.IsDead &&
               GetPlayerBodyCollider() != null &&
               IsPlayerWithinBounds(
                   boyDetectionRange,
                   boyMaxVerticalTargetDistance
               ) &&
               HasClearPathToPlayer();
    }

    private void MoveBoy(int direction, float speed)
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
        ContactFilter2D filter = new ContactFilter2D();

        filter.SetLayerMask(terrainLayers);
        filter.useTriggers = false;

        int count = body.Cast(
            Vector2.right * direction,
            filter,
            sweepHits,
            chaseWallProbe
        );

        for (int i = 0; i < count; i++)
        {
            if (IsTerrain(sweepHits[i].collider) &&
                sweepHits[i].normal.x * direction < -0.5f)
            {
                return true;
            }
        }

        return false;
    }

    // -------------------------------------------------------
    // STAFF MELEE ATTACK - ONLY ATTACK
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

        return PlayerOverlaps(StartBounds(staffAttack, direction));
    }

    protected override void BeginAttack()
    {
        facing =
            PlayerCenter().x >= bodyCollider.bounds.center.x ? 1 : -1;

        sprite.flipX = facing < 0;

        activeStaff = staffAttack;
        meleeHitApplied = false;
        actionStartedAt = Time.time;

        base.BeginAttack();
    }

    protected override void ApplyAttackHit()
    {
        // The actual hit is checked throughout the damage window in LateUpdate.
        // This prevents missing the player if they move slightly during the swing.
    }

    private void LateUpdate()
    {
        if (!IsAttacking ||
            activeStaff == null ||
            meleeHitApplied ||
            player == null ||
            player.IsDead ||
            sprite == null)
        {
            return;
        }

        float progress =
            (Time.time - actionStartedAt) / activeStaff.duration;

        if (progress < activeStaff.damageStartsAt ||
            progress > activeStaff.damageEndsAt)
        {
            return;
        }

        if (!animator.GetCurrentAnimatorStateInfo(0)
                .IsName(activeStaff.state))
        {
            return;
        }

        Bounds area = StaffHitBounds(activeStaff);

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
    // HITBOXES
    // -------------------------------------------------------

    private Bounds StartBounds(StaffAttack attack, int direction)
    {
        return new Bounds(
            bodyCollider.bounds.center +
            new Vector3(
                direction * attack.startReach * 0.5f,
                attack.heightOffset
            ),
            new Vector3(
                attack.startReach,
                attack.hitboxHeight,
                0f
            )
        );
    }

    private Bounds StaffHitBounds(StaffAttack attack)
    {
        Sprite frame = sprite.sprite;

        if (frame == null)
            return new Bounds();

        if (!spriteBounds.TryGetValue(frame, out Bounds local))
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

            spriteBounds.Add(frame, local);
        }

        Bounds visible = new Bounds(
            SpritePoint(local.min.x, local.min.y),
            Vector3.zero
        );

        visible.Encapsulate(SpritePoint(local.min.x, local.max.y));
        visible.Encapsulate(SpritePoint(local.max.x, local.min.y));
        visible.Encapsulate(SpritePoint(local.max.x, local.max.y));

        Vector3 origin =
            bodyCollider.bounds.center +
            Vector3.up * attack.heightOffset;

        float left = facing > 0 ? origin.x : visible.min.x;
        float right = facing > 0 ? visible.max.x : origin.x;

        float bottom = Mathf.Max(
            visible.min.y,
            origin.y - attack.hitboxHeight * 0.5f
        );

        float top = Mathf.Min(
            visible.max.y,
            origin.y + attack.hitboxHeight * 0.5f
        );

        return new Bounds(
            new Vector3(
                (left + right) * 0.5f,
                (bottom + top) * 0.5f
            ),
            new Vector3(
                Mathf.Max(0f, right - left),
                Mathf.Max(0f, top - bottom),
                0f
            )
        );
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

    private bool PlayerOverlaps(Bounds area)
    {
        Collider2D target = GetPlayerBodyCollider();

        if (target == null)
            return false;

        foreach (Collider2D hit in Physics2D.OverlapBoxAll(
            area.center,
            area.size,
            0f))
        {
            if (hit == target)
                return true;
        }

        return false;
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

        if (!Application.isPlaying ||
            bodyCollider == null ||
            !IsAttacking ||
            activeStaff == null ||
            sprite == null)
        {
            return;
        }

        Gizmos.color = Color.magenta;

        Bounds area = StaffHitBounds(activeStaff);

        Gizmos.DrawWireCube(area.center, area.size);
    }
}

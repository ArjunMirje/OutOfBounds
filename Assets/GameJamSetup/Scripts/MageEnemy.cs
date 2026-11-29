using System.Collections.Generic;
using UnityEngine;

public class MageEnemy : PatrolEnemy2D
{
    [System.Serializable]
    private class StaffAttack
    {
        public string state;
        [Min(0f)] public float damage = 12f;
        [Min(0.1f)] public float startReach = 2f;
        public float heightOffset = 0.4f;
        [Min(0.01f)] public float hitboxHeight = 1.8f;
        [Range(0f, 1f)] public float damageStartsAt = 0.34f;
        [Range(0f, 1f)] public float damageEndsAt = 0.78f;
        [Min(0.01f)] public float duration = 0.75f;
    }

    [Header("Mage Animator states - Base Layer, Speed 1")]
    [SerializeField] private string idleState = "Mage_Idle";
    [SerializeField] private string runState = "Mage_Run";
    [SerializeField] private string jumpState = "Mage_Jump";
    [SerializeField] private string fallState = "Mage_Fall";
    [SerializeField] private string hurtState = "Mage_Hurt";
    [SerializeField] private string deathState = "Mage_Death";

    [Header("Staff attack 2 - close-range overhead swing")]
    [SerializeField] private StaffAttack staff2 = new StaffAttack
    {
        state = "Mage_Attack2", damage = 15f, startReach = 2.2f,
        heightOffset = 0.15f, hitboxHeight = 1.6f
    };

    [Header("Ranged fireball - separate from staff attacks")]
    [SerializeField] private MageFireball fireballPrefab;
    [SerializeField, Min(0f)] private float fireballDamage = 12f;
    [SerializeField, Min(0.1f)] private float fireballRange = 7f;
    [SerializeField, Min(0f)] private float fireballCooldown = 2.5f;
    [SerializeField, Min(0.01f)] private float castDuration = 0.65f;
    [SerializeField, Range(0f, 1f)] private float castReleaseFraction = 0.55f;
    [Tooltip("Dedicated ranged casting state shown as Attack 3 in the Animator.")]
    [SerializeField] private string castState = "Mage_Attack3";
    [Tooltip("World-unit offset from body collider center; positive X is forward.")]
    [SerializeField] private Vector2 fireballSpawnOffset = new Vector2(1.25f, 0.65f);

    [Header("One-time half-health jump")]
    [SerializeField, Min(0.01f)] private float blockSize = 1f;
    [SerializeField, Min(0.1f)] private float jumpHeightBlocks = 5f;
    [SerializeField, Min(0.1f)] private float jumpWidthBlocks = 10f;
    [SerializeField, Min(0.1f)] private float jumpTravelTime = 1.6f;
    [SerializeField] private LayerMask terrainLayers = ~0;

    private BoxCollider2D normalBody;
    private StaffAttack activeStaff;
    private bool casting;
    private bool meleeHitApplied;
    private int facing = 1;
    private float actionStartedAt;
    private float nextCastAt;
    private float hurtTime = 0.25f;
    private float deathTime = 1f;
    private bool jumpUsed;
    private bool jumpPending;
    private bool jumping;
    private bool arcFinished;
    private float jumpStartedAt;
    private float savedGravity;
    private Vector2 jumpStart;
    private Vector2 jumpEnd;
    private readonly RaycastHit2D[] sweepHits = new RaycastHit2D[32];
    private readonly ContactPoint2D[] groundContacts = new ContactPoint2D[32];
    private readonly Dictionary<Sprite, Bounds> spriteBounds = new Dictionary<Sprite, Bounds>();

    public override string ArchetypeId => "Mage";
    protected override float AttackDuration => casting ? castDuration : activeStaff.duration;
    protected override float AttackHitTime => casting ? castDuration * castReleaseFraction : 0f;
    protected override string AttackAnimation => casting ? castState : activeStaff.state;
    protected override float HurtDuration => hurtTime;
    protected override float DeathDuration => deathTime;
    protected virtual bool UsesHalfHealthJump => true;

    private void Reset()
    {
#if UNITY_EDITOR
        // Defaults apply when first adding this component, preserving existing tuned instances.
        var settings = new UnityEditor.SerializedObject(this);
        settings.FindProperty("maxHealth").floatValue = 20f;
        settings.FindProperty("archetypeId").stringValue = "Mage";
        settings.FindProperty("patrolSpeed").floatValue = 1.35f;
        settings.FindProperty("chaseSpeed").floatValue = 2.25f;
        settings.FindProperty("detectionRange").floatValue = 7f;
        settings.ApplyModifiedPropertiesWithoutUndo();
#endif
    }

    protected override void Start()
    {
        normalBody = GetComponent<BoxCollider2D>();
        if (sprite == null || animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("MageEnemy needs its Visual SpriteRenderer and Mage_Enemy Animator controller.", this);
            enabled = false;
            return;
        }
        staff2.duration = ClipLength(staff2.state, staff2.duration);
        castDuration = ClipLength(castState, castDuration);
        hurtTime = ClipLength(hurtState, hurtTime);
        deathTime = ClipLength(deathState, deathTime);
        foreach (string name in new[] { idleState, runState, jumpState, fallState, hurtState,
                     deathState, staff2.state, castState })
            if (!animator.HasState(0, Animator.StringToHash("Base Layer." + name)))
                Debug.LogWarning("Mage Animator needs state: " + name, this);
        if (fireballPrefab == null) fireballPrefab = Resources.Load<MageFireball>("MageFireball");
        if (fireballPrefab == null)
            Debug.LogWarning("Fireball prefab missing. Use GameJam > Setup Mage Enemy, or assign a prefab.", this);
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        base.Start();
    }

    public override void TakeDamage(float amount)
    {
        float previousHealth = Health;
        base.TakeDamage(amount);

        if (UsesHalfHealthJump &&
            !IsDead &&
            !jumpUsed &&
            previousHealth > MaxHealth * 0.5f &&
            Health <= MaxHealth * 0.5f)
        {
            jumpUsed = true;
            jumpPending = true;
        }
    }

    protected override void FixedUpdate()
    {
        if (IsRebounding) return;
        if (IsDead) { base.FixedUpdate(); return; }
        if (jumping) { UpdateJump(); return; }
        if (jumpPending && !IsActionLocked && IsGrounded())
        {
            BeginJump();
            return;
        }
        if (IsActionLocked) { base.FixedUpdate(); return; }
        if (player == null) player = FindFirstObjectByType<HeroKnightCombat>();
        ObservePlayer(CanSeePlayerForAwareness(), player != null ? PlayerCenter() : (Vector2)transform.position);

        if (IsPlayerFullyDetected && player != null && !player.IsDead && GetPlayerBodyCollider() != null && fireballPrefab != null &&
            Vector2.Distance(normalBody.bounds.center, PlayerCenter()) <= fireballRange &&
            ClearPath(normalBody.bounds.center, PlayerCenter()))
        {
            int towardPlayer = PlayerCenter().x >= normalBody.bounds.center.x ? 1 : -1;
            bool inMeleeRange = PlayerOverlaps(StartBounds(staff2, towardPlayer));
            // Stop only to actually cast. Between casts, continue normal chase movement.
            if (!inMeleeRange && AttackReady && Time.time >= nextCastAt)
            {
                facing = towardPlayer;
                sprite.flipX = facing < 0;
                StopHorizontalMovement();
                SetAnimation("Idle");
                casting = true;
                nextCastAt = Time.time + fireballCooldown;
                base.BeginAttack();
                return;
            }
        }
        base.FixedUpdate();
    }

    protected override bool CanSeePlayerForAwareness()
    {
        return player != null && !player.IsDead && normalBody != null && GetPlayerBodyCollider() != null &&
            Vector2.Distance(normalBody.bounds.center, PlayerCenter()) <= fireballRange &&
            ClearPath(normalBody.bounds.center, PlayerCenter());
    }

    protected override bool CanHitPlayer()
    {
        if (player == null || player.IsDead || GetPlayerBodyCollider() == null ||
            !ClearPath(normalBody.bounds.center, PlayerCenter())) return false;
        int direction = PlayerCenter().x >= normalBody.bounds.center.x ? 1 : -1;
        return PlayerOverlaps(StartBounds(staff2, direction));
    }

    protected override void BeginAttack()
    {
        facing = PlayerCenter().x >= normalBody.bounds.center.x ? 1 : -1;
        activeStaff = staff2;
        casting = false;
        meleeHitApplied = false;
        actionStartedAt = Time.time;
        base.BeginAttack();
    }

    protected override void ApplyAttackHit()
    {
        if (!casting || jumping || player == null || player.IsDead || GetPlayerBodyCollider() == null ||
            fireballPrefab == null) return;
        Vector2 origin = (Vector2)normalBody.bounds.center +
            new Vector2(facing * fireballSpawnOffset.x, fireballSpawnOffset.y);
        if (!ClearPath(normalBody.bounds.center, origin) || !ClearPath(origin, PlayerCenter())) return;
        MageFireball projectile = Instantiate(fireballPrefab, origin, Quaternion.identity);
        projectile.Launch(PlayerCenter() - origin, fireballDamage, terrainLayers, this);
    }

    private void LateUpdate()
    {
        if (!IsAttacking || jumping || casting || activeStaff == null || meleeHitApplied ||
            player == null || player.IsDead) return;
        float progress = (Time.time - actionStartedAt) / activeStaff.duration;
        if (progress < activeStaff.damageStartsAt || progress > activeStaff.damageEndsAt) return;
        if (!animator.GetCurrentAnimatorStateInfo(0).IsName(activeStaff.state)) return;
        Bounds area = StaffHitBounds(activeStaff);
        if (area.size.x > 0f && area.size.y > 0f && PlayerOverlaps(area) &&
            ClearPath(normalBody.bounds.center, PlayerCenter()))
            meleeHitApplied = player.TryTakeDamage(activeStaff.damage, transform.position);
    }

    private void BeginJump()
    {
        jumpPending = false;
        jumping = true;
        arcFinished = false;
        jumpStartedAt = Time.time;
        savedGravity = body.gravityScale > 0f ? body.gravityScale : 2f;
        body.gravityScale = 0f;
        body.linearVelocity = Vector2.zero;
        jumpStart = body.position;
        int direction = player == null ? facing : (PlayerCenter().x >= body.position.x ? -1 : 1);
        facing = direction;
        sprite.flipX = facing < 0;
        jumpEnd = jumpStart + Vector2.right * (direction * jumpWidthBlocks * blockSize);
        base.SetAnimation(jumpState);
    }

    private void UpdateJump()
    {
        if (arcFinished)
        {
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            base.SetAnimation(fallState);
            if (IsGrounded() && body.linearVelocity.y <= 0.1f) FinishJump();
            return;
        }
        float t = Mathf.Clamp01((Time.time - jumpStartedAt + Time.fixedDeltaTime) / jumpTravelTime);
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
            int count = body.Cast(delta / distance, filter, sweepHits, distance + 0.02f);
            for (int i = 0; i < count; i++)
                if (IsTerrain(sweepHits[i].collider) && Vector2.Dot(sweepHits[i].normal, delta) < -0.0001f)
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, sweepHits[i].distance - 0.02f));
            body.linearVelocity = delta.normalized * (allowed / Time.fixedDeltaTime);
        }
        if (allowed < distance || t >= 1f)
        {
            arcFinished = true;
            body.gravityScale = savedGravity;
        }
    }

    private Vector2 JumpPoint(float t) => EvaluateJumpArc(jumpStart, jumpEnd, jumpHeightBlocks * blockSize, t);

    internal static Vector2 EvaluateJumpArc(Vector2 start, Vector2 end, float height, float t) =>
        Vector2.Lerp(start, end, t) + Vector2.up * (4f * height * t * (1f - t));

    private void FinishJump()
    {
        jumping = false;
        body.gravityScale = savedGravity;
        StopHorizontalMovement();
        ResetPatrolOrigin();
        FinishAttack();
    }

    protected override void OnDeath()
    {
        jumping = false;
        jumpPending = false;
        base.OnDeath();
    }

    private bool IsGrounded()
    {
        int count = body.GetContacts(groundContacts);
        for (int i = 0; i < count; i++)
            if (groundContacts[i].normal.y > 0.5f && IsTerrain(groundContacts[i].collider)) return true;
        return false;
    }

    private Bounds StartBounds(StaffAttack attack, int direction) => new Bounds(
        normalBody.bounds.center + new Vector3(direction * attack.startReach * 0.5f, attack.heightOffset),
        new Vector3(attack.startReach, attack.hitboxHeight, 0f));

    private Bounds StaffHitBounds(StaffAttack attack)
    {
        Sprite frame = sprite.sprite;
        if (frame == null) return new Bounds();
        if (!spriteBounds.TryGetValue(frame, out Bounds local))
        {
            Vector2[] vertices = frame.vertices;
            local = new Bounds(vertices.Length > 0 ? (Vector3)vertices[0] : frame.bounds.center, Vector3.zero);
            foreach (Vector2 vertex in vertices) local.Encapsulate(vertex);
            spriteBounds.Add(frame, local);
        }
        Bounds visible = new Bounds(SpritePoint(local.min.x, local.min.y), Vector3.zero);
        visible.Encapsulate(SpritePoint(local.min.x, local.max.y));
        visible.Encapsulate(SpritePoint(local.max.x, local.min.y));
        visible.Encapsulate(SpritePoint(local.max.x, local.max.y));
        Vector3 origin = normalBody.bounds.center + Vector3.up * attack.heightOffset;
        float left = facing > 0 ? origin.x : visible.min.x;
        float right = facing > 0 ? visible.max.x : origin.x;
        float bottom = Mathf.Max(visible.min.y, origin.y - attack.hitboxHeight * 0.5f);
        float top = Mathf.Min(visible.max.y, origin.y + attack.hitboxHeight * 0.5f);
        return new Bounds(new Vector3((left + right) * 0.5f, (bottom + top) * 0.5f),
            new Vector3(Mathf.Max(0f, right - left), Mathf.Max(0f, top - bottom), 0f));
    }

    private Vector3 SpritePoint(float x, float y) => sprite.transform.TransformPoint(
        new Vector3(sprite.flipX ? -x : x, sprite.flipY ? -y : y, 0f));

    private bool PlayerOverlaps(Bounds area)
    {
        Collider2D target = GetPlayerBodyCollider();
        if (target == null) return false;
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(area.center, area.size, 0f))
            if (hit == target) return true;
        return false;
    }

    private Vector2 PlayerCenter()
    {
        // The standing box is disabled while the capsule is active (and vice versa
        // during a roll). Disabled collider bounds are empty, not the hero's position.
        Collider2D collider = GetPlayerBodyCollider();
        return collider != null ? (Vector2)collider.bounds.center : (Vector2)player.transform.position + Vector2.up;
    }

    private bool IsTerrain(Collider2D collider) => collider != null && !collider.isTrigger &&
        (terrainLayers.value & (1 << collider.gameObject.layer)) != 0 &&
        collider.GetComponentInParent<PatrolEnemy2D>() == null && collider.GetComponentInParent<HeroKnightCombat>() == null;

    private bool ClearPath(Vector2 from, Vector2 to)
    {
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(from, to, terrainLayers))
            if (IsTerrain(hit.collider)) return false;
        return true;
    }

    protected override void SetAnimation(string animationName)
    {
        if (jumping && !IsDead && (animationName == "Idle" || animationName == "Move" || animationName == "Hurt")) return;
        switch (animationName)
        {
            case "Idle": animationName = idleState; break;
            case "Move": animationName = runState; break;
            case "Hurt": animationName = hurtState; break;
            case "Death": animationName = deathState; break;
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
        normalBody = GetComponent<BoxCollider2D>();
        if (normalBody != null)
        {
            Gizmos.color = new Color(0.7f, 0.25f, 1f);
            Gizmos.DrawWireSphere(normalBody.bounds.center, fireballRange);
        }
        if (!Application.isPlaying || normalBody == null) return;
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
        else if (IsAttacking && !casting && activeStaff != null && sprite != null)
        {
            Gizmos.color = Color.magenta;
            Bounds area = StaffHitBounds(activeStaff);
            Gizmos.DrawWireCube(area.center, area.size);
        }
    }
}

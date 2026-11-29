using System.Collections;
using UnityEngine;
using UnityEngine.Tilemaps;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class PatrolEnemy2D : MonoBehaviour
{
    [Header("Enemy family")]
    [SerializeField] private string archetypeId = "Enemy";

    [Header("Patrol and pursuit (world units / tiles)")]
    [SerializeField, Min(0.25f)] private float patrolHalfWidth = 2f;
    [SerializeField, Min(0f)] private float patrolSpeed = 1.2f;
    [SerializeField, Min(0f)] private float chaseSpeed = 2f;
    [SerializeField, Min(0f)] private float detectionRange = 4f;
    [SerializeField, Min(0f)] private float attackRange = 1.25f;
    [SerializeField, Min(0f)] private float maxVerticalTargetDistance = 1.25f;
    [Tooltip("Goblin/Skeleton only: forward distance covered by the grounded melee hitbox.")]
    [SerializeField, Min(0.05f)] private float directionalAttackReach = 0.65f;
    [Tooltip("Goblin/Skeleton only: fraction of the body height covered from the feet upward.")]
    [SerializeField, Range(0.1f, 1f)] private float directionalAttackHeightRatio = 0.65f;
    [Tooltip("How long the enemy waits in its Idle animation before turning at a patrol edge.")]
    [SerializeField, Min(0f)] private float patrolTurnIdleDuration = 0.45f;

    [Header("Awareness")]
    [Tooltip("Brief readable pause after spotting the hero, before pursuit begins.")]
    [SerializeField, Min(0f)] private float noticeDuration = 0.25f;
    [Tooltip("How long to inspect the hero's last seen position after losing sight.")]
    [SerializeField, Min(0f)] private float investigateDuration = 1.5f;

    [Header("Terrain checks")]
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField, Min(0.01f)] private float groundProbeDistance = 0.2f;
    [SerializeField, Min(0.01f)] private float ledgeLookAhead = 0.08f;
    [SerializeField, Min(0.01f)] private float wallProbeDistance = 0.08f;

    [Header("Combat")]
    [SerializeField, Min(1f)] private float maxHealth = 3f;
    [SerializeField, Min(0f)] private float attackDamage = 10f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.8f;
    [SerializeField, Min(0f)] private float attackHitTime = 0.32f;
    [SerializeField, Min(0.01f)] private float attackDuration = 0.67f;
    [SerializeField, Min(0.01f)] private float hurtDuration = 0.34f;
    [SerializeField, Min(0.01f)] private float deathDuration = 0.34f;

    [Header("Sound effects - assign clips in the Inspector")]
    [Tooltip("Looped footsteps while moving on screen, during patrol or chase.")]
    public AudioClip patrolSfx;

    [Header("Corpse fade")]
    [Tooltip("After the death animation finishes, fade its final pose to invisible. Five seconds = 20 percentage points per second.")]
    [SerializeField, Min(0.01f)] private float corpseFadeDuration = 5f;
    public AudioClip attackSwingSfx;
    public AudioClip attackHitSfx;
    public AudioClip hurtSfx;
    public AudioClip deathSfx;

    protected Rigidbody2D body;
    protected BoxCollider2D bodyCollider;
    protected SpriteRenderer sprite;
    protected Animator animator;
    private AudioSource audioSource;
    private AudioSource patrolAudioSource;
    private TilemapCollider2D ground;
    private Camera gameCamera;
    protected HeroKnightCombat player;
    private Collider2D playerBodyCollider;
    private float homeX;
    private HitRebound2D hitRebound;
    private float health;
    private float actionEndsAt;
    private float nextAttackAt;
    private bool attackHitApplied;
    private int direction = 1;
    private int pendingTurnDirection = 1;
    private float turnEndsAt;
    private readonly ContactPoint2D[] wallContacts = new ContactPoint2D[16];
    private State state;
    protected enum AwarenessPhase { Unaware, Noticing, Chasing, Investigating, Returning }
    private AwarenessPhase awareness;
    private Vector2 lastKnownPlayerPosition;
    private float awarenessEndsAt;

    private enum State { Patrol, Chase, TurnIdle, Attack, Hurt, Dead }

    public float Health => health;
    public bool IsDead => state == State.Dead;
    public virtual string ArchetypeId => archetypeId;
    public bool IsPlayerInDetectionRange
    {
        get
        {
            if (player == null)
                player = FindFirstObjectByType<HeroKnightCombat>();

            return player != null && !player.IsDead &&
                IsPlayerWithinBounds(detectionRange, maxVerticalTargetDistance) &&
                HasClearPathToPlayer();
        }
    }
    protected bool IsRebounding => hitRebound != null && hitRebound.IsActive;
    public float MaxHealth => maxHealth;
    protected AwarenessPhase CurrentAwareness => awareness;
    protected bool IsAttacking => state == State.Attack;
    protected bool IsPlayerFullyDetected => awareness == AwarenessPhase.Chasing;

    protected bool AttackReady => Time.time >= nextAttackAt;
    protected Vector2 LastKnownPlayerPosition => lastKnownPlayerPosition;

    protected virtual void FixedUpdate()
    {
        if (IsRebounding)
        {
            SetPatrolSound(false);
            return;
        }
        if (state == State.Dead || state == State.Hurt || state == State.Attack)
        {
            SetPatrolSound(false);
            StopHorizontalMovement();
            return;
        }

        if (player == null)
            player = FindFirstObjectByType<HeroKnightCombat>();

        bool seesPlayer = CanSeePlayerForAwareness();
        ObservePlayer(seesPlayer, player != null ? (Vector2)player.transform.position : lastKnownPlayerPosition);

        if (awareness == AwarenessPhase.Noticing)
        {
            StopHorizontalMovement();
            SetPatrolSound(false);
            SetAnimation("Idle");
            return;
        }

        if (awareness == AwarenessPhase.Chasing && CanStartAttack())
        {
            state = State.Chase;
            Face(player.transform.position.x - transform.position.x >= 0f ? 1 : -1);
            StopHorizontalMovement();
            SetPatrolSound(false);
            if (AttackReady)
                BeginAttack();
            else
                SetAnimation("Idle");
            return;
        }

        if (awareness == AwarenessPhase.Chasing)
        {
            state = State.Chase;
            int towardPlayer = player.transform.position.x >= transform.position.x ? 1 : -1;
            Move(towardPlayer, chaseSpeed);
            return;
        }

        if (awareness == AwarenessPhase.Investigating)
        {
            float delta = lastKnownPlayerPosition.x - transform.position.x;
            if (Mathf.Abs(delta) > 0.12f)
                Move(delta >= 0f ? 1 : -1, chaseSpeed);
            else
            {
                StopHorizontalMovement();
                SetPatrolSound(false);
                SetAnimation("Idle");
            }
            return;
        }

        if (awareness == AwarenessPhase.Returning)
        {
            float delta = homeX - transform.position.x;
            if (Mathf.Abs(delta) <= 0.12f)
            {
                StopHorizontalMovement();
                awareness = AwarenessPhase.Unaware;
                state = State.Patrol;
                SetAnimation("Idle");
            }
            else
                Move(delta >= 0f ? 1 : -1, patrolSpeed);
            return;
        }

        if (state == State.TurnIdle)
        {
            SetPatrolSound(false);
            StopHorizontalMovement();
            SetAnimation("Idle");
            if (Time.time < turnEndsAt)
                return;

            direction = pendingTurnDirection;
            Face(direction);
            state = State.Patrol;
        }

        state = State.Patrol;
        if (direction > 0 && transform.position.x >= homeX + patrolHalfWidth)
        {
            BeginPatrolTurn(-1);
            return;
        }
        if (direction < 0 && transform.position.x <= homeX - patrolHalfWidth)
        {
            BeginPatrolTurn(1);
            return;
        }
        Move(direction, patrolSpeed);
    }

    protected virtual bool CanSeePlayerForAwareness() => IsPlayerInDetectionRange;
    protected bool IsActionLocked => state == State.Attack || state == State.Hurt || state == State.Dead || IsRebounding;

    protected void ObservePlayer(bool seesPlayer, Vector2 playerPosition)
    {
        if (seesPlayer)
        {
            lastKnownPlayerPosition = playerPosition;
            if (awareness == AwarenessPhase.Unaware || awareness == AwarenessPhase.Investigating ||
                awareness == AwarenessPhase.Returning)
            {
                awareness = AwarenessPhase.Noticing;
                awarenessEndsAt = Time.time + noticeDuration;
            }
            else if (awareness == AwarenessPhase.Noticing && Time.time >= awarenessEndsAt)
                awareness = AwarenessPhase.Chasing;
            return;
        }

        if (awareness == AwarenessPhase.Noticing)
            awareness = AwarenessPhase.Unaware;
        else if (awareness == AwarenessPhase.Chasing)
        {
            awareness = AwarenessPhase.Investigating;
            awarenessEndsAt = Time.time + investigateDuration;
        }
        else if (awareness == AwarenessPhase.Investigating && Time.time >= awarenessEndsAt)
            awareness = AwarenessPhase.Returning;
    }

    protected void AlertToPlayer()
    {
        if (player == null) player = FindFirstObjectByType<HeroKnightCombat>();
        if (player != null)
        {
            lastKnownPlayerPosition = player.transform.position;
            awareness = AwarenessPhase.Chasing;
        }
    }

    private void Move(int moveDirection, float speed)
    {
        if (!HasGroundAhead(moveDirection) || HasWallAhead(moveDirection))
        {
            SetPatrolSound(false);
            StopHorizontalMovement();
            if (state == State.Patrol)
                BeginPatrolTurn(-moveDirection);
            else
            {
                Face(moveDirection);
                SetAnimation("Idle");
            }
            return;
        }

        Face(moveDirection);
        body.linearVelocity = new Vector2(moveDirection * speed, body.linearVelocity.y);
        SetPatrolSound(true);
        SetAnimation("Move");
    }

    protected void CompleteReturn()
    {
        awareness = AwarenessPhase.Unaware;
        SetAnimation("Idle");
    }

    private void BeginPatrolTurn(int newDirection)
    {
        pendingTurnDirection = newDirection < 0 ? -1 : 1;
        turnEndsAt = Time.time + patrolTurnIdleDuration;
        state = State.TurnIdle;
        SetPatrolSound(false);
        StopHorizontalMovement();
        SetAnimation("Idle");
    }

    private void SetPatrolSound(bool shouldPlay)
    {
        patrolAudioSource.volume = GameAudio.SfxVolume;
        if (patrolAudioSource.clip != patrolSfx)
            patrolAudioSource.clip = patrolSfx;
        if (!shouldPlay || patrolSfx == null || !IsOnScreen())
        {
            if (patrolAudioSource.isPlaying)
                patrolAudioSource.Stop();
        }
        else if (!patrolAudioSource.isPlaying)
            patrolAudioSource.Play();
    }

    private bool IsOnScreen()
    {
        if (gameCamera == null)
            gameCamera = Camera.main;
        if (gameCamera == null)
            return false;

        Bounds bounds = bodyCollider.bounds;
        Vector3 first = gameCamera.WorldToViewportPoint(bounds.min);
        Vector3 last = gameCamera.WorldToViewportPoint(bounds.max);
        return first.z > 0f && last.z > 0f &&
            Mathf.Min(first.x, last.x) <= 1f && Mathf.Max(first.x, last.x) >= 0f &&
            Mathf.Min(first.y, last.y) <= 1f && Mathf.Max(first.y, last.y) >= 0f;
    }

    private void Face(int newDirection)
    {
        direction = newDirection;
        sprite.flipX = direction < 0;
    }

    protected virtual float AttackDuration => attackDuration;

    protected virtual void BeginAttack()
    {
        state = State.Attack;
        attackHitApplied = false;
        actionEndsAt = Time.time + AttackDuration;
        StopHorizontalMovement();
        SetPatrolSound(false);
        SetAnimation(AttackAnimation);
        PlaySound(attackSwingSfx);
    }

    protected virtual void ApplyAttackHit()
    {
        if (CanHitPlayer() && player.TryTakeDamage(attackDamage, transform.position))
            PlaySound(attackHitSfx);
    }
    private bool deathFadeStarted;
    private ArenaEnemy arenaEnemy;
    protected virtual float HurtDuration => hurtDuration;
    protected virtual string AttackAnimation => "Attack";

    protected virtual bool CanHitPlayer()
    {
        if (player == null || player.IsDead || !HasClearPathToPlayer())
            return false;
        if (UsesDirectionalGroundAttack)
        {
            Collider2D target = GetPlayerBodyCollider();
            return target != null && OverlapsIn2D(DirectionalAttackBounds(), target.bounds);
        }
        return IsPlayerWithinBounds(attackRange, maxVerticalTargetDistance);
    }
    protected virtual float AttackHitTime => attackHitTime;

    private static bool OverlapsIn2D(Bounds first, Bounds second)
    {
        // Collider2D.bounds still uses Unity's 3D Bounds type. Bounds.Intersects
        // also compares Z, so two correctly overlapping 2D colliders can fail
        // when their sprite-sorting Z positions differ. Combat only uses X/Y.
        return first.min.x <= second.max.x && first.max.x >= second.min.x &&
            first.min.y <= second.max.y && first.max.y >= second.min.y;
    }

    // Starting an attack and applying its damage are deliberately separate.
    // The compact directional damage box should not also be used as the chase
    // stop test: solid body colliders keep the two characters a tiny distance
    // apart and could otherwise make Goblins/Skeletons run forever.
    protected virtual bool CanStartAttack()
    {
        // Enemies with bespoke attacks (Mushroom, Rat, Slime, Mimic, etc.)
        // already define their real startup reach in CanHitPlayer. Do not make
        // them begin an animation from the broader generic attackRange.
        if (!UsesDirectionalGroundAttack)
            return CanHitPlayer();

        float startDistance = attackRange;
        // A grounded melee enemy must walk inside its real sword reach before
        // committing. This prevents it from stopping, playing the attack, and
        // missing a stationary hero because the configured chase-stop range
        // is larger than its damage box.
        startDistance = Mathf.Min(startDistance, directionalAttackReach * 0.85f);
        return player != null && !player.IsDead && HasClearPathToPlayer() &&
            IsPlayerWithinBounds(startDistance, maxVerticalTargetDistance);
    }

    private bool UsesDirectionalGroundAttack => ArchetypeId == "Goblin" || ArchetypeId == "Skeleton";

    private Bounds DirectionalAttackBounds()
    {
        Bounds enemy = bodyCollider.bounds;
        float reach = Mathf.Max(0.05f, directionalAttackReach);
        float height = Mathf.Max(0.05f, enemy.size.y * directionalAttackHeightRatio);
        float centerX = direction > 0 ? enemy.max.x + reach * 0.5f : enemy.min.x - reach * 0.5f;
        // Anchor the box at the enemy's feet so it cannot damage the hero above the swing.
        float centerY = enemy.min.y + height * 0.5f;
        return new Bounds(new Vector3(centerX, centerY, enemy.center.z), new Vector3(reach, height, 0f));
    }
    protected virtual float DeathDuration => deathDuration;

    protected virtual void Update()
    {
        if (state == State.Dead || state == State.Hurt)
        {
            if (state == State.Hurt && Time.time >= actionEndsAt)
            {
                state = State.Patrol;
                SetAnimation("Idle");
            }
            return;
        }

        if (state != State.Attack)
            return;

        if (!attackHitApplied && Time.time >= actionEndsAt - AttackDuration + AttackHitTime)
        {
            attackHitApplied = true;
            ApplyAttackHit();
        }

        if (Time.time >= actionEndsAt)
            FinishAttack();
    }
    protected virtual float AttackRecoveryMultiplier => 1f;

    private void IgnoreOtherEnemyCollisions()
    {
        foreach (PatrolEnemy2D other in FindObjectsByType<PatrolEnemy2D>(FindObjectsSortMode.None))
        {
            if (other == this)
                continue;

            BoxCollider2D otherCollider = other.GetComponent<BoxCollider2D>();
            if (otherCollider != null)
                Physics2D.IgnoreCollision(bodyCollider, otherCollider, true);
        }
    }

    protected virtual void Start()
    {
        homeX = transform.position.x;
        ground = FindFirstObjectByType<TilemapCollider2D>();
        gameCamera = Camera.main;
        player = FindFirstObjectByType<HeroKnightCombat>();
        IgnoreOtherEnemyCollisions();
        SetAnimation("Idle");
    }

    protected virtual void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<BoxCollider2D>();
        bodyCollider.isTrigger = false;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        sprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        hitRebound = GetComponent<HitRebound2D>();
        arenaEnemy = GetComponent<ArenaEnemy>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        patrolAudioSource = gameObject.AddComponent<AudioSource>();
        patrolAudioSource.playOnAwake = false;
        patrolAudioSource.spatialBlend = 0f;
        patrolAudioSource.loop = true;
        patrolAudioSource.clip = patrolSfx;
        health = maxHealth;
    }

    protected void FinishAttack()
    {
        state = State.Patrol;
        nextAttackAt = Time.time + attackCooldown * Mathf.Max(0f, AttackRecoveryMultiplier);
        SetAnimation("Idle");
    }

    protected void ResetPatrolOrigin()
    {
        homeX = transform.position.x;
    }

    protected bool HasClearPathToPlayer()
    {
        if (player == null)
            return false;
        Vector2 from = bodyCollider.bounds.center;
        Collider2D playerCollider = GetPlayerBodyCollider();
        Vector2 to = playerCollider != null ? (Vector2)playerCollider.bounds.center : (Vector2)player.transform.position + Vector2.up;
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(from, to, groundLayers))
            if (IsGroundCollider(hit.collider))
                return false;
        return true;
    }

    protected bool IsPlayerWithinBounds(float horizontalDistance, float verticalDistance)
    {
        Collider2D targetCollider = GetPlayerBodyCollider();
        if (targetCollider == null || bodyCollider == null || !bodyCollider.enabled)
            return false;

        Bounds enemyBounds = bodyCollider.bounds;
        Bounds playerBounds = targetCollider.bounds;
        float horizontalGap = Mathf.Max(0f,
            Mathf.Max(enemyBounds.min.x - playerBounds.max.x,
                playerBounds.min.x - enemyBounds.max.x));
        float verticalGap = Mathf.Max(0f,
            Mathf.Max(enemyBounds.min.y - playerBounds.max.y,
                playerBounds.min.y - enemyBounds.max.y));

        return horizontalGap <= Mathf.Max(0f, horizontalDistance) &&
            verticalGap <= Mathf.Max(0f, verticalDistance);
    }

    protected Collider2D GetPlayerBodyCollider()
    {
        if (player == null)
        {
            playerBodyCollider = null;
            return null;
        }

        if (playerBodyCollider != null && playerBodyCollider.enabled &&
            !playerBodyCollider.isTrigger &&
            playerBodyCollider.GetComponentInParent<HeroKnightCombat>() == player)
            return playerBodyCollider;

        playerBodyCollider = null;
        foreach (Collider2D candidate in player.GetComponents<Collider2D>())
            if (candidate != null && candidate.enabled && !candidate.isTrigger)
            {
                playerBodyCollider = candidate;
                break;
            }

        if (playerBodyCollider == null)
            foreach (Collider2D candidate in player.GetComponentsInChildren<Collider2D>())
                if (candidate != null && candidate.enabled && !candidate.isTrigger)
                {
                    playerBodyCollider = candidate;
                    break;
                }

        return playerBodyCollider;
    }

    private bool HasGroundAhead(int moveDirection)
    {
        if (ground == null)
            return true;
        Bounds bounds = bodyCollider.bounds;
        Vector2 origin = new Vector2(bounds.center.x + moveDirection * (bounds.extents.x + ledgeLookAhead),
            bounds.min.y + 0.12f);
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(origin, Vector2.down,
                     groundProbeDistance + 0.15f, groundLayers))
            if (IsGroundCollider(hit.collider))
                return true;
        return false;
    }

    private bool HasWallAhead(int moveDirection)
    {
        if (ground == null)
            return false;

        int contactCount = body.GetContacts(wallContacts);
        for (int i = 0; i < contactCount; i++)
            if (IsGroundCollider(wallContacts[i].collider) &&
                wallContacts[i].normal.x * moveDirection < -0.5f)
                return true;

        Bounds bounds = bodyCollider.bounds;
        Vector2 origin = bounds.center;
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(origin, Vector2.right * moveDirection,
                     bounds.extents.x + wallProbeDistance + 0.04f, groundLayers))
            if (IsGroundCollider(hit.collider))
                return true;
        return false;
    }

    private bool IsGroundCollider(Collider2D other)
    {
        return other != null && !other.isTrigger &&
            (other is TilemapCollider2D ||
             (other is CompositeCollider2D && other.GetComponent<TilemapCollider2D>() != null));
    }

    protected virtual void StopHorizontalMovement()
    {
        body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
    }

    protected virtual void SetAnimation(string animationName)
    {
        if (animator != null && !animator.GetCurrentAnimatorStateInfo(0).IsName(animationName))
            animator.Play(animationName, 0, 0f);
    }

    public virtual void TakeDamage(float amount)
    {
        if (state == State.Dead || amount <= 0f)
            return;

        AlertToPlayer();
        health = Mathf.Max(0f, health - amount);
        StopHorizontalMovement();
        SetPatrolSound(false);
        if (health <= 0f)
        {
            state = State.Dead;
            OnDeath();
            PlaySound(deathSfx);
            return;
        }

        state = State.Hurt;
        actionEndsAt = Time.time + HurtDuration;
        SetAnimation("Hurt");
        PlaySound(hurtSfx);
        if (hitRebound != null && hitRebound.enabled && player != null)
            hitRebound.ApplyFrom(player.transform.position);
    }

    protected virtual void OnDeath()
    {
        NotifyArenaDeath();
        body.simulated = false;
        bodyCollider.enabled = false;
        SetAnimation("Death");
        BeginDeathFade(DeathDuration);
    }

    protected void NotifyArenaDeath()
    {
        if (arenaEnemy != null)
            arenaEnemy.NotifyDeath();
    }

    // Shared by all enemies, including Vamp after it actually lands.
    protected void BeginDeathFade(float fallbackAnimationDuration, bool waitForAnimation = true)
    {
        if (deathFadeStarted)
            return;
        deathFadeStarted = true;
        StartCoroutine(HoldFinalPoseAndFade(fallbackAnimationDuration, waitForAnimation));
    }

    protected void PlaySound(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip, GameAudio.SfxVolume);
    }

    private IEnumerator HoldFinalPoseAndFade(float fallbackAnimationDuration, bool waitForAnimation)
    {
        float animationDuration = Mathf.Max(0f, fallbackAnimationDuration);
        int finalStateHash = 0;
        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            // Evaluate the queued Play call before reading the selected death state's duration.
            animator.Update(0f);
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            finalStateHash = info.fullPathHash;
            float speed = Mathf.Abs(info.speed * info.speedMultiplier * animator.speed);
            if (info.length > 0f && speed > 0f)
                animationDuration = info.length / speed;
        }

        if (waitForAnimation && animationDuration > 0f)
            yield return new WaitForSeconds(animationDuration);

        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            // Just below 1 also selects the final frame if a death clip was accidentally looped.
            if (finalStateHash != 0)
            {
                animator.Play(finalStateHash, 0, 0.999999f);
                animator.Update(0f);
            }
            // Keep the pose fixed and prevent animation colour curves from overwriting the fade.
            animator.speed = 0f;
            animator.enabled = false;
        }

        SpriteRenderer[] corpseSprites = GetComponentsInChildren<SpriteRenderer>(true);
        float[] originalAlpha = new float[corpseSprites.Length];
        for (int i = 0; i < corpseSprites.Length; i++)
            originalAlpha[i] = corpseSprites[i].color.a;

        float fadeStartedAt = Time.time;
        float duration = Mathf.Max(0.01f, corpseFadeDuration);
        while (Time.time - fadeStartedAt < duration)
        {
            float opacity = 1f - Mathf.Clamp01((Time.time - fadeStartedAt) / duration);
            SetCorpseOpacity(corpseSprites, originalAlpha, opacity);
            yield return null;
        }
        SetCorpseOpacity(corpseSprites, originalAlpha, 0f);
        Destroy(gameObject);
    }

    public void KillInstantly()
    {
        if (!IsDead)
            TakeDamage(Mathf.Max(health, 1f));
    }

    private static void SetCorpseOpacity(SpriteRenderer[] renderers, float[] originalAlpha, float opacity)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;
            Color color = renderers[i].color;
            color.a = originalAlpha[i] * opacity;
            renderers[i].color = color;
        }
    }

    protected virtual void OnDrawGizmosSelected()
    {
        if (bodyCollider == null)
            bodyCollider = GetComponent<BoxCollider2D>();
        float center = Application.isPlaying ? homeX : transform.position.x;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(center - patrolHalfWidth, transform.position.y),
            new Vector3(center + patrolHalfWidth, transform.position.y));
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position + Vector3.up, detectionRange);
        Gizmos.color = Color.red;
        if (UsesDirectionalGroundAttack && bodyCollider != null)
            Gizmos.DrawWireCube(DirectionalAttackBounds().center, DirectionalAttackBounds().size);
        else
            Gizmos.DrawWireSphere(transform.position + Vector3.up, attackRange);
    }
}

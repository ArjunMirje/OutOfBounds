using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class BlackKnightBoss : MonoBehaviour
{
    [Header("Phase one")]
    [SerializeField, Min(1f)] private float maxHealth = 14f;
    [SerializeField, Min(0f)] private float moveSpeed = 2.53f;
    [SerializeField, Min(0f)] private float approachRange = 20f;
    [SerializeField, Min(0f)] private float attackRange = 1.35f;
    [SerializeField, Min(0f)] private float maxHeightDifference = 1.3f;
    [SerializeField, Min(0f)] private float attackDamage = 14f;
    [SerializeField, Min(0f)] private float quickRecovery = 0.55f;
    [SerializeField, Min(0f)] private float heavyRecovery = 0.9f;
    [SerializeField, Min(0f)] private float hurtReactionCooldown = 0.55f;

    [Header("Boss introduction")]
    [SerializeField] private AnimationClip weaponOnClip;
    [SerializeField] private AnimationClip weaponIdleClip;

    [Header("Additional melee attacks")]
    [SerializeField] private AnimationClip attack4Clip;
    [SerializeField, Min(0f)] private float attack4Damage = 18f;
    [SerializeField, Min(0f)] private float attack4HitTime = 0.33f;
    [SerializeField, Min(0.01f)] private float attack4HitDuration = 0.18f;
    [SerializeField, Min(0f)] private float attack4Recovery = 0.7f;
    [Tooltip("BK_Attack_4 flame bounds in Visual sprite units, relative to its pivot. Mirrored with facing.")]
    [SerializeField] private Vector2 attack4HitboxOffset = new Vector2(0.33f, -0.18f);
    [SerializeField] private Vector2 attack4HitboxSize = new Vector2(0.44f, 0.16f);
    [SerializeField] private AnimationClip weaponArtClip;
    [SerializeField, Min(0f)] private float weaponArtDamage = 22f;
    [SerializeField, Min(0.1f)] private float weaponArtStartRange = 2f;
    [SerializeField, Min(0f)] private float weaponArtSelectionWeight = 0.375f;
    [SerializeField, Range(0.1f, 2f)] private float weaponArtPlaybackSpeed = 0.5f;
    [SerializeField] private float[] weaponArtSwingTimes = { 0.2f, 0.67f, 1f, 1.53f, 1.8f };
    [SerializeField, Min(0.01f)] private float weaponArtHitDuration = 0.1f;
    [SerializeField, Min(0f)] private float weaponArtAdvancePerSwing = 1f;
    [SerializeField, Min(0f)] private float weaponArtRecovery = 1f;

    [Header("Heavy Attack 1 - ranged sword wave")]
    [SerializeField] private BossSwordWave swordWavePrefab;
    [SerializeField] private AnimationClip rangedAttackClip;
    [SerializeField, Min(0f)] private float waveDamage = 20f;
    [SerializeField, Min(0.1f)] private float waveTravelDistance = 10f;
    [SerializeField, Min(0.1f)] private float waveSpeed = 6f;
    [SerializeField, Min(0f)] private float waveMinimumRange = 5f;
    [SerializeField, Min(0f)] private float waveEngageRange = 10f;
    [SerializeField, Min(0f)] private float waveCooldown = 3f;
    [Tooltip("World units from the boss's feet; mirrored with facing.")]
    [SerializeField] private Vector2 waveSpawnOffset = new Vector2(0.85f, 0.95f);
    private bool waveReleased;
    private bool waveAttackActive;
    private float nextWaveAt;

    [Header("Phase two - starts at half health")]
    [SerializeField, Range(0.05f, 0.95f)] private float phaseTwoHealthFraction = 0.5f;
    [SerializeField, Min(1f)] private float phaseTwoMoveMultiplier = 1.35f;
    [SerializeField, Min(0f)] private float phaseTwoBuffDuration = 0.9f;

    [Header("Phase two - advancing ground fire")]
    [SerializeField] private GameObject groundFirePrefab;
    [SerializeField, Min(1)] private int groundFireSegmentCount = 4;
    [SerializeField, Min(0.1f)] private float groundFireSegmentWidth = 2f;
    [SerializeField, Min(0.05f)] private float groundFireStepDelay = 0.22f;
    [SerializeField, Min(0.1f)] private float groundFireDamageHeight = 0.8f;
    [SerializeField] private AnimationClip specialAttackClip;
    [SerializeField, Min(0f)] private float specialDamage = 20f;
    [SerializeField, Min(0.05f)] private float specialWindup = 0.45f;
    [SerializeField, Min(0f)] private float specialRecovery = 0.85f;
    [SerializeField] private Color phaseTwoTint = new Color(1f, 0.62f, 0.62f, 1f);

    [Header("Phase two - jumping sword plunge")]
    [SerializeField] private bool enableSwordPlunge = true;
    [SerializeField, Min(0f)] private float plungeMinimumRange = 3f;
    [SerializeField, Min(0.1f)] private float plungeMaximumRange = 8f;
    [SerializeField, Min(0.1f)] private float plungeJumpHeight = 3f;
    [SerializeField, Min(1f)] private float plungeAscentSpeedMultiplier = 1.625f;
    [SerializeField, Min(0f)] private float plungeWindup = 0.4f;
    [SerializeField, Min(0f)] private float plungeHoverTime = 0.25f;
    [SerializeField, Min(0.1f)] private float plungeFallSpeed = 13.5f;
    [SerializeField, Min(0f)] private float plungeDamage = 24f;
    [SerializeField, Min(0f)] private float plungeRecovery = 1.1f;
    [SerializeField, Min(0f)] private float plungeCooldown = 7f;
    [SerializeField] private Vector2 plungeHitboxOffset = new Vector2(0.15f, 0.35f);
    [SerializeField] private Vector2 plungeHitboxSize = new Vector2(0.85f, 1.25f);

    [Header("Sword hitbox from feet")]
    [SerializeField] private Vector2 hitboxOffset = new Vector2(1.05f, 0.95f);
    [SerializeField] private Vector2 hitboxSize = new Vector2(1.55f, 1.65f);
    [SerializeField] private BoxCollider2D swordTrigger;
    [SerializeField] private BoxCollider2D hurtTrigger;

    [Header("Sound effects")]
    public AudioClip quickSwingSfx;
    public AudioClip heavySwingSfx;
    public AudioClip hitSfx;
    public AudioClip hurtSfx;
    public AudioClip deathSfx;
    public AudioClip specialSfx;

    private Rigidbody2D body;
    private BoxCollider2D bodyCollider;
    private SpriteRenderer sprite;
    private Animator animator;
    private AudioSource audioSource;
    private WhiteHitFlash2D hitFlash;
    private HeroKnightCombat player;
    private Coroutine action;
    private float health;
    private float nextAttackAt;
    private float nextHurtReactionAt;
    private int facing = -1;
    private bool fightStarted;
    private bool dead;
    private bool weaponArtSpeedOverrideActive;
    private float animatorSpeedBeforeWeaponArt = 1f;
    private bool phaseTwoStarted;
    private bool swingHitApplied;
    private bool attack4HitboxActive;
    private float currentSwingDamage;
    private bool plungeAirborne;
    private bool plungeDiving;
    private bool plungeHitApplied;
    private float originalGravityScale;
    private float nextPlungeAt;
    private Vector2 previousPlungeCenter;
    private bool groundFireHitApplied;
    private bool specialAnimationFinished;
    private float specialAnimationEndsAt;
    private readonly List<GameObject> activeGroundFires = new List<GameObject>();
    private readonly ContactPoint2D[] plungeGroundContacts = new ContactPoint2D[16];
    private HeroKnight phaseTransitionHero;
    private Rigidbody2D phaseTransitionPlayerBody;
    private RigidbodyConstraints2D phaseTransitionPlayerConstraints;
    private readonly List<Behaviour> phaseTransitionDisabledControls = new List<Behaviour>();

    public event System.Action Defeated;

    
public float Health => health;
    public float MaxHealth => maxHealth;
    public bool IsDead => dead;
    public bool IsAttackable => fightStarted && !dead;
    public bool IsPhaseTwo => phaseTwoStarted;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        originalGravityScale = body.gravityScale;
        bodyCollider = GetComponent<BoxCollider2D>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.GetComponent<BossWaveAnimationEvents>() == null)
            animator.gameObject.AddComponent<BossWaveAnimationEvents>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        hitFlash = GetComponent<WhiteHitFlash2D>();
        ConfigureSwordTrigger();
        if (swordTrigger != null)
            swordTrigger.enabled = false;
        health = maxHealth;
    }

    private void OnValidate()
    {
        plungeMaximumRange = Mathf.Max(plungeMinimumRange, plungeMaximumRange);
        ConfigureSwordTrigger();
        if (hurtTrigger != null)
            hurtTrigger.isTrigger = true;
    }

    private void Start()
    {
        player = FindFirstObjectByType<HeroKnightCombat>();
        IgnorePlayerBodyCollisions();
        Play("UnarmedIdle");
    }

    public void FacePlayerForDialogue()
    {
        if (dead)
            return;
        if (player == null)
            player = FindFirstObjectByType<HeroKnightCombat>();
        if (player != null)
            Face(player.transform.position.x >= transform.position.x ? 1 : -1);
        StopMoving();
        Play("UnarmedIdle");
    }

    public float BeginWeaponDraw()
    {
        if (dead)
            return 0f;
        FacePlayerForDialogue();
        Play("WeaponOn");
        return weaponOnClip != null ? weaponOnClip.length : 1.2f;
    }

    public float PlayArmedIdleOnce()
    {
        if (dead)
            return 0f;
        Play("Idle");
        return weaponIdleClip != null ? weaponIdleClip.length : 0.4f;
    }

    public void EnterPostDeathDialoguePose()
    {
        if (dead)
            Play("UnarmedIdle");
    }

    public float BeginEndingReappearance(Vector3 position, Transform lookAt, bool reverseDeath)
    {
        if (!dead)
            return 0f;
        if (animator != null)
            animator.speed = 1f;
        transform.position = position;
        if (body != null)
        {
            body.position = position;
            body.linearVelocity = Vector2.zero;
            body.simulated = false;
        }
        if (sprite != null)
            sprite.enabled = true;
        if (lookAt != null)
            Face(lookAt.position.x >= transform.position.x ? 1 : -1);

        int deathState = Animator.StringToHash("Death");
        if (!reverseDeath || animator == null || !animator.HasState(0, deathState))
        {
            Play("UnarmedIdle");
            return 0f;
        }
        animator.Play(deathState, 0, 1f);
        animator.Update(0f);
        float duration = animator.GetCurrentAnimatorStateInfo(0).length;
        if (duration <= 0.01f)
        {
            Play("UnarmedIdle");
            return 0f;
        }
        animator.speed = 0f;
        return duration;
    }

    public void SetEndingReappearanceProgress(float normalizedTime)
    {
        if (animator == null)
            return;
        animator.Play(Animator.StringToHash("Death"), 0, Mathf.Clamp01(normalizedTime));
        animator.Update(0f);
    }

    public void FinishEndingReappearance(Transform lookAt)
    {
        if (animator != null)
            animator.speed = 1f;
        if (lookAt != null)
            Face(lookAt.position.x >= transform.position.x ? 1 : -1);
        Play("UnarmedIdle");
    }

    public void StartFight()
    {
        if (fightStarted || dead)
            return;
        player = FindFirstObjectByType<HeroKnightCombat>();
        IgnorePlayerBodyCollisions();
        fightStarted = true;
        nextAttackAt = Time.time + 0.5f;
        Play("Idle");
    }

    private void FixedUpdate()
    {
        if (plungeAirborne && !dead)
        {
            if (plungeDiving)
                CheckPlungeHit();
            return;
        }
        if (!fightStarted || dead || action != null)
        {
            StopMoving();
            return;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<HeroKnightCombat>();
            IgnorePlayerBodyCollisions();
        }
        if (player == null || player.IsDead)
        {
            StopMoving();
            Play("Idle");
            return;
        }

        Vector2 difference = player.transform.position - transform.position;
        float horizontalDistance = Mathf.Abs(difference.x);
        float verticalDistance = Mathf.Abs(difference.y);
        if (horizontalDistance > 0.05f)
            Face(difference.x > 0f ? 1 : -1);

        if (swordWavePrefab != null && IsPlayerInWaveRange() &&
            Time.time >= nextAttackAt && Time.time >= nextWaveAt)
        {
            action = StartCoroutine(PerformAttack(true));
            return;
        }

        if (phaseTwoStarted && enableSwordPlunge && Time.time >= nextAttackAt &&
            Time.time >= nextPlungeAt && horizontalDistance >= plungeMinimumRange &&
            horizontalDistance <= plungeMaximumRange &&
            verticalDistance <= maxHeightDifference && IsStandingOnTerrain())
        {
            action = StartCoroutine(PerformSwordPlunge());
            return;
        }

        float closeDecisionRange = phaseTwoStarted
            ? Mathf.Max(attackRange, weaponArtStartRange)
            : attackRange;
        if (verticalDistance <= maxHeightDifference && horizontalDistance <= closeDecisionRange &&
            Time.time >= nextAttackAt)
        {
            int attackIndex = ChooseCloseAttack(horizontalDistance);
            if (attackIndex >= 0)
            {
                action = attackIndex == 4
                    ? StartCoroutine(PerformSpecialAttack())
                    : StartCoroutine(PerformMeleeAttack(attackIndex));
                return;
            }
            // A weighted roll can choose a shorter-ranged attack while Ian is in
            // Weapon Art's outer range. Keep approaching briefly before rerolling.
            nextAttackAt = Time.time + 0.15f;
        }

        if (verticalDistance <= maxHeightDifference && horizontalDistance > attackRange * 0.8f &&
            horizontalDistance <= approachRange)
        {
            body.linearVelocity = new Vector2(facing * moveSpeed *
                (phaseTwoStarted ? phaseTwoMoveMultiplier : 1f), body.linearVelocity.y);
            Play("Run");
        }
        else
        {
            StopMoving();
            Play("Idle");
        }
    }

    private int ChooseCloseAttack(float horizontalDistance)
    {
        bool normalMeleeAvailable = horizontalDistance <= attackRange;
        const float normalWeight = 1f;
        float fireWeight = phaseTwoStarted ? 1f : 0f;
        float artWeight = phaseTwoStarted && horizontalDistance <= weaponArtStartRange
            ? Mathf.Max(0f, weaponArtSelectionWeight)
            : 0f;
        float totalWeight = normalWeight * 3f + fireWeight + artWeight;
        if (totalWeight <= 0f)
            return -1;

        float roll = Random.value * totalWeight;
        if ((roll -= normalWeight) < 0f) return normalMeleeAvailable ? 0 : -1;
        if ((roll -= normalWeight) < 0f) return normalMeleeAvailable ? 1 : -1;
        if ((roll -= normalWeight) < 0f) return normalMeleeAvailable ? 2 : -1;
        if ((roll -= fireWeight) < 0f) return normalMeleeAvailable ? 4 : -1;
        return 3;
    }

    private IEnumerator PerformAttack(bool heavy)
    {
        StopMoving();
        if (heavy)
        {
            waveReleased = false;
            waveAttackActive = true;
            Play("RangedAttack");
            // Keep release tied to the editable event, but do not depend on delivery
            // of an AnimationEvent (e.g. a missing receiver or a culled Animator).
            float duration = rangedAttackClip != null ? rangedAttackClip.length : 1.27f;
            float releaseTime = 11f / 15f;
            if (rangedAttackClip != null)
                foreach (AnimationEvent clipEvent in rangedAttackClip.events)
                    if (clipEvent.functionName == nameof(ReleaseSwordWave))
                    {
                        releaseTime = clipEvent.time;
                        break;
                    }
            releaseTime = Mathf.Clamp(releaseTime, 0f, duration);
            yield return new WaitForSeconds(releaseTime);
            ReleaseSwordWave();
            yield return new WaitForSeconds(Mathf.Max(0f, duration - releaseTime));
            waveAttackActive = false;
            nextWaveAt = Time.time + waveCooldown;
            nextAttackAt = Time.time + heavyRecovery * (phaseTwoStarted ? 0.75f : 1f);
        }
        action = null;
        Play("Idle");
    }

    private IEnumerator PerformMeleeAttack(int attackIndex)
    {
        StopMoving();
        if (attackIndex == 3)
        {
            yield return PerformWeaponArt();
            yield break;
        }
        string state;
        float damage;
        float hitTime;
        float hitDuration;
        float duration;
        float recovery;
        AudioClip swingSound;
        switch (attackIndex)
        {
            case 1:
                state = "Attack2";
                damage = attackDamage;
                hitTime = 0.22f;
                hitDuration = 0.16f;
                duration = 0.6f;
                recovery = quickRecovery;
                swingSound = quickSwingSfx;
                break;
            case 2:
                state = "Attack4";
                damage = attack4Damage;
                hitTime = attack4HitTime;
                hitDuration = attack4HitDuration;
                duration = attack4Clip != null ? attack4Clip.length : 0.733f;
                recovery = attack4Recovery;
                swingSound = quickSwingSfx;
                break;
            default:
                state = "Attack1";
                damage = attackDamage;
                hitTime = 0.22f;
                hitDuration = 0.16f;
                duration = 0.6f;
                recovery = quickRecovery;
                swingSound = quickSwingSfx;
                break;
        }

        hitTime = Mathf.Clamp(hitTime, 0f, duration);
        hitDuration = Mathf.Clamp(hitDuration, 0.01f, Mathf.Max(0.01f, duration - hitTime));
        attack4HitboxActive = attackIndex == 2;
        ConfigureSwordTrigger();
        Play(state);
        yield return new WaitForSeconds(hitTime);
        PlaySound(swingSound);
        OpenSwordWindow(damage);
        yield return new WaitForSeconds(hitDuration);
        CloseSwordWindow();
        yield return new WaitForSeconds(Mathf.Max(0f, duration - hitTime - hitDuration));
        nextAttackAt = Time.time + recovery * (phaseTwoStarted ? 0.7f : 1f);
        action = null;
        Play("Idle");
    }

    private IEnumerator PerformWeaponArt()
    {
        float playbackSpeed = Mathf.Max(0.1f, weaponArtPlaybackSpeed);
        float duration = (weaponArtClip != null ? weaponArtClip.length : 2.333f) / playbackSpeed;
        int swingCount = weaponArtSwingTimes != null ? weaponArtSwingTimes.Length : 0;
        BeginWeaponArtSpeedOverride(playbackSpeed);
        Play("WeaponArt");
        if (swingCount == 0)
        {
            yield return new WaitForSeconds(duration);
        }
        else
        {
            float elapsed = 0f;
            float damagePerSwing = weaponArtDamage / swingCount;
            for (int index = 0; index < swingCount && !dead; index++)
            {
                float swingAt = Mathf.Clamp(weaponArtSwingTimes[index] / playbackSpeed, elapsed, duration);
                yield return new WaitForSeconds(Mathf.Max(0f, swingAt - elapsed));
                FaceTowardCurrentPlayer();
                PlaySound(heavySwingSfx);
                OpenSwordWindow(damagePerSwing);
                float activeTime = Mathf.Min(weaponArtHitDuration / playbackSpeed,
                    Mathf.Max(0f, duration - swingAt));
                yield return new WaitForSeconds(activeTime);
                CloseSwordWindow();
                AdvanceTowardPlayer(weaponArtAdvancePerSwing);
                elapsed = swingAt + activeTime;
            }
            yield return new WaitForSeconds(Mathf.Max(0f, duration - elapsed));
        }

        CloseSwordWindow();
        RestoreAnimatorSpeedAfterWeaponArt();
        nextAttackAt = Time.time + weaponArtRecovery * (phaseTwoStarted ? 0.7f : 1f);
        action = null;
        Play("Idle");
    }

    private void BeginWeaponArtSpeedOverride(float playbackSpeed)
    {
        if (animator == null || weaponArtSpeedOverrideActive)
            return;
        animatorSpeedBeforeWeaponArt = animator.speed;
        animator.speed = animatorSpeedBeforeWeaponArt * playbackSpeed;
        weaponArtSpeedOverrideActive = true;
    }

    private void RestoreAnimatorSpeedAfterWeaponArt()
    {
        if (!weaponArtSpeedOverrideActive)
            return;
        if (animator != null)
            animator.speed = animatorSpeedBeforeWeaponArt;
        weaponArtSpeedOverrideActive = false;
    }

    private void FaceTowardCurrentPlayer()
    {
        if (player == null || player.IsDead)
            return;
        float difference = player.transform.position.x - body.position.x;
        if (Mathf.Abs(difference) > 0.05f)
            Face(difference > 0f ? 1 : -1);
    }

    private void AdvanceTowardPlayer(float distance)
    {
        if (distance <= 0f || player == null || player.IsDead)
            return;
        float difference = player.transform.position.x - body.position.x;
        float direction = Mathf.Sign(difference);
        float availableDistance = Mathf.Abs(difference);
        if (direction == 0f || availableDistance <= 0.05f)
            return;
        float movement = Mathf.Min(distance, availableDistance);
        body.position += Vector2.right * (direction * movement);
        Physics2D.SyncTransforms();
    }

    public void ReleaseSwordWave()
    {
        if (dead || !waveAttackActive || waveReleased || swordWavePrefab == null)
            return;
        waveReleased = true;
        // Once the ranged wind-up begins, always release the wave. This prevents
        // the heavy overhead swing from becoming an empty long-range melee attack
        // when the player crosses the five-block threshold during the animation.
        PlaySound(heavySwingSfx);
        // The scene boss has an offset/scaled body collider: its root is below
        // the floor. Anchor the projectile to the actual feet, not that root.
        float feetY = bodyCollider != null ? bodyCollider.bounds.min.y : transform.position.y;
        Vector3 origin = new Vector3(transform.position.x + facing * waveSpawnOffset.x,
            feetY + waveSpawnOffset.y, transform.position.z);
        BossSwordWave wave = Instantiate(swordWavePrefab, origin, Quaternion.identity);
        wave.Launch(this, facing, waveDamage, waveSpeed, waveTravelDistance);
        wave.EnsureGroundClearance(feetY);
    }

    private bool IsPlayerInWaveRange()
    {
        if (player == null || player.IsDead)
            return false;
        Vector2 difference = player.transform.position - transform.position;
        return Mathf.Abs(difference.x) > waveMinimumRange &&
            Mathf.Abs(difference.x) <= Mathf.Min(waveEngageRange, waveTravelDistance) &&
            Mathf.Abs(difference.y) <= maxHeightDifference;
    }

    private IEnumerator EnterPhaseTwo()
    {
        StopMoving();
        LockPlayerForPhaseTransition();
        Play("PhaseTwo");
        yield return new WaitForSeconds(phaseTwoBuffDuration);
        UnlockPlayerAfterPhaseTransition();
        if (dead)
            yield break;
        if (sprite != null)
            sprite.color = phaseTwoTint;
        nextAttackAt = Time.time + 0.25f;
        action = null;
        Play("Idle");
    }

    private void LockPlayerForPhaseTransition()
    {
        if (phaseTransitionHero != null)
            return;

        phaseTransitionHero = player != null
            ? player.GetComponentInParent<HeroKnight>()
            : FindFirstObjectByType<HeroKnight>();
        if (phaseTransitionHero == null)
            return;

        phaseTransitionHero.PrepareForDialogue();
        phaseTransitionPlayerBody = phaseTransitionHero.GetComponent<Rigidbody2D>();
        if (phaseTransitionPlayerBody != null)
        {
            phaseTransitionPlayerConstraints = phaseTransitionPlayerBody.constraints;
            phaseTransitionPlayerBody.linearVelocity = Vector2.zero;
            phaseTransitionPlayerBody.constraints |= RigidbodyConstraints2D.FreezePositionX |
                RigidbodyConstraints2D.FreezePositionY;
        }

        DisableForPhaseTransition(phaseTransitionHero);
        DisableForPhaseTransition(phaseTransitionHero.GetComponent<HeroKnightCombat>());
        DisableForPhaseTransition(phaseTransitionHero.GetComponent<ScreenArchetypeStrike>());
    }

    private void DisableForPhaseTransition(Behaviour control)
    {
        if (control == null || !control.enabled)
            return;
        control.enabled = false;
        phaseTransitionDisabledControls.Add(control);
    }

    private void UnlockPlayerAfterPhaseTransition()
    {
        if (phaseTransitionPlayerBody != null)
        {
            phaseTransitionPlayerBody.constraints = phaseTransitionPlayerConstraints;
            phaseTransitionPlayerBody.linearVelocity = Vector2.zero;
            phaseTransitionPlayerBody = null;
        }
        if (phaseTransitionHero != null)
        {
            phaseTransitionHero.FinishDialogue();
            phaseTransitionHero = null;
        }
        foreach (Behaviour control in phaseTransitionDisabledControls)
            if (control != null)
                control.enabled = true;
        phaseTransitionDisabledControls.Clear();
    }

    private IEnumerator PerformSpecialAttack()
    {
        StopMoving();
        CloseSwordWindow();
        Play("SpecialAttack");
        specialAnimationFinished = false;
        specialAnimationEndsAt = Time.time +
            (specialAttackClip != null ? specialAttackClip.length : 0.87f);
        yield return new WaitForSeconds(specialWindup);
        if (dead)
            yield break;

        if (player == null)
            player = FindFirstObjectByType<HeroKnightCombat>();

        PlaySound(specialSfx);
        groundFireHitApplied = false;
        ClearGroundFires();
        for (int index = 0; index < groundFireSegmentCount && !dead; index++)
        {
            GameObject flame = SpawnGroundFire(index);
            if (flame != null)
                activeGroundFires.Add(flame);
            if (activeGroundFires.Count > 2)
            {
                Destroy(activeGroundFires[0]);
                activeGroundFires.RemoveAt(0);
            }
            yield return MonitorGroundFire(groundFireStepDelay);
        }

        if (!specialAnimationFinished)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, specialAnimationEndsAt - Time.time));
            FinishSpecialAnimation();
        }
        ClearGroundFires();
        nextAttackAt = Time.time + specialRecovery;
        action = null;
        Play("Idle");
    }

    private GameObject SpawnGroundFire(int index)
    {
        if (groundFirePrefab == null || bodyCollider == null)
            return null;
        float floorY = bodyCollider.bounds.min.y;
        float centerX = bodyCollider.bounds.center.x + facing *
            (bodyCollider.bounds.extents.x + groundFireSegmentWidth * (index + 0.5f));
        GameObject flame = Instantiate(groundFirePrefab,
            new Vector3(centerX, floorY, transform.position.z), Quaternion.identity);
        SpriteRenderer flameSprite = flame.GetComponentInChildren<SpriteRenderer>();
        if (flameSprite != null)
        {
            float visibleWidth = Mathf.Max(0.01f, flameSprite.bounds.size.x);
            float scale = groundFireSegmentWidth / visibleWidth;
            flame.transform.localScale *= scale;
            flame.transform.position += Vector3.up * (floorY - flameSprite.bounds.min.y);
            flameSprite.flipX = facing < 0;
            if (sprite != null)
            {
                flameSprite.sortingLayerID = sprite.sortingLayerID;
                flameSprite.sortingOrder = sprite.sortingOrder + 1;
            }
        }
        return flame;
    }

    private IEnumerator MonitorGroundFire(float duration)
    {
        float endsAt = Time.time + duration;
        TryGroundFireDamage();
        while (!dead && Time.time < endsAt)
        {
            yield return new WaitForFixedUpdate();
            TryGroundFireDamage();
            if (!specialAnimationFinished && Time.time >= specialAnimationEndsAt)
                FinishSpecialAnimation();
        }
    }

    private void FinishSpecialAnimation()
    {
        specialAnimationFinished = true;
        if (!dead)
            Play("Idle");
    }

    private void TryGroundFireDamage()
    {
        if (groundFireHitApplied || player == null || player.IsDead || bodyCollider == null)
            return;
        float floorY = bodyCollider.bounds.min.y;
        foreach (GameObject flame in activeGroundFires)
        {
            if (flame == null)
                continue;
            SpriteRenderer flameSprite = flame.GetComponentInChildren<SpriteRenderer>();
            float centerX = flameSprite != null ? flameSprite.bounds.center.x : flame.transform.position.x;
            Vector2 center = new Vector2(centerX, floorY + groundFireDamageHeight * 0.5f);
            foreach (Collider2D hit in Physics2D.OverlapBoxAll(center,
                         new Vector2(groundFireSegmentWidth, groundFireDamageHeight), 0f))
            {
                if (!hit.enabled || hit.isTrigger ||
                    hit.GetComponentInParent<HeroKnightCombat>() != player)
                    continue;
                if (player.TryTakeDamage(specialDamage, transform.position, false))
                {
                    groundFireHitApplied = true;
                    PlaySound(hitSfx);
                }
                return;
            }
        }
    }

    private void ClearGroundFires()
    {
        foreach (GameObject flame in activeGroundFires)
            if (flame != null)
                Destroy(flame);
        activeGroundFires.Clear();
    }

    private IEnumerator PerformSwordPlunge()
    {
        StopMoving();
        CloseSwordWindow();
        plungeHitApplied = false;
        nextPlungeAt = Time.time + plungeCooldown;
        // Aim once during the tell; moving away afterward is a valid dodge.
        float targetX = player != null ? player.transform.position.x : body.position.x;
        targetX = Mathf.Clamp(targetX, body.position.x - plungeMaximumRange,
            body.position.x + plungeMaximumRange);
        Play("PlungeWindup");
        yield return new WaitForSeconds(plungeWindup);

        float ascentMultiplier = Mathf.Max(1f, plungeAscentSpeedMultiplier);
        float ascentGravityScale = Mathf.Max(0.1f, originalGravityScale) *
            ascentMultiplier * ascentMultiplier;
        float gravity = Mathf.Abs(Physics2D.gravity.y) * ascentGravityScale;
        float launchSpeed = Mathf.Sqrt(2f * gravity * plungeJumpHeight);
        float riseTime = launchSpeed / Mathf.Max(0.01f, gravity);
        plungeAirborne = true;
        body.gravityScale = ascentGravityScale;
        body.linearVelocity = new Vector2((targetX - body.position.x) / Mathf.Max(0.1f, riseTime), launchSpeed);
        Play("PlungeJump");
        float ascentDeadline = Time.time + riseTime + 0.3f;
        yield return new WaitForFixedUpdate();
        while (body.linearVelocity.y > 0.05f && Time.time < ascentDeadline)
            yield return new WaitForFixedUpdate();

        body.gravityScale = 0f;
        body.linearVelocity = Vector2.zero;
        Play("PlungeHover");
        yield return new WaitForSeconds(plungeHoverTime);

        Play("SwordPlunge");
        PlaySound(heavySwingSfx);
        previousPlungeCenter = PlungeCenter();
        plungeDiving = true;
        body.gravityScale = Mathf.Max(0.1f, originalGravityScale);
        body.linearVelocity = Vector2.down * plungeFallSpeed;
        float descentDeadline = Time.time + 3f;
        yield return new WaitForFixedUpdate();
        while (!IsStandingOnTerrain() && Time.time < descentDeadline)
            yield return new WaitForFixedUpdate();

        bool landed = IsStandingOnTerrain();
        if (landed)
            CheckPlungeHit();
        ResetPlungeMovement();
        if (landed)
        {
            body.linearVelocity = Vector2.zero;
            Play("PlungeLand");
            PlaySound(specialSfx);
        }
        else
            Play("Idle");
        nextPlungeAt = Time.time + plungeCooldown;
        yield return new WaitForSeconds(plungeRecovery);
        nextAttackAt = Time.time;
        action = null;
        Play("Idle");
    }

    private bool IsStandingOnTerrain()
    {
        int count = bodyCollider.GetContacts(plungeGroundContacts);
        for (int i = 0; i < count; i++)
        {
            ContactPoint2D contact = plungeGroundContacts[i];
            Collider2D other = contact.collider != null && contact.collider.attachedRigidbody == body
                ? contact.otherCollider : contact.collider;
            if (contact.normal.y > 0.65f && IsPlungeTerrain(other))
                return true;
        }
        return false;
    }

    private bool IsPlungeTerrain(Collider2D other)
    {
        return other != null && !other.isTrigger && other.attachedRigidbody != body &&
            other.GetComponentInParent<HeroKnight>() == null &&
            other.GetComponentInParent<PatrolEnemy2D>() == null &&
            other.GetComponentInParent<BlackKnightBoss>() == null;
    }

    private Vector2 PlungeCenter()
    {
        return new Vector2(body.position.x + facing * plungeHitboxOffset.x,
            bodyCollider.bounds.min.y + plungeHitboxOffset.y);
    }

    private void CheckPlungeHit()
    {
        Vector2 center = PlungeCenter();
        Vector2 travel = center - previousPlungeCenter;
        if (!plungeHitApplied && player != null && !player.IsDead)
        {
            // Sweep the short sword box during the descent, never the entire room.
            foreach (RaycastHit2D hit in Physics2D.BoxCastAll(previousPlungeCenter,
                         plungeHitboxSize, 0f, travel.sqrMagnitude > 0f ? travel.normalized : Vector2.down,
                         travel.magnitude))
            {
                Collider2D other = hit.collider;
                if (other == null || !other.enabled || other.isTrigger ||
                    other.GetComponentInParent<HeroKnightCombat>() != player)
                    continue;
                Vector2 tip = new Vector2(body.position.x, bodyCollider.bounds.min.y + 0.1f);
                bool blocked = false;
                foreach (RaycastHit2D obstruction in Physics2D.LinecastAll(tip, other.ClosestPoint(center)))
                    if (IsPlungeTerrain(obstruction.collider)) { blocked = true; break; }
                if (blocked) continue;
                // A perfect parry consumes this descent just like a connected hit.
                plungeHitApplied = true;
                if (player.TryTakeDamage(plungeDamage, tip))
                    PlaySound(hitSfx);
                break;
            }
        }
        previousPlungeCenter = center;
    }

    private void ResetPlungeMovement()
    {
        if (plungeAirborne && body != null)
        {
            body.gravityScale = originalGravityScale;
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        }
        plungeAirborne = false;
        plungeDiving = false;
    }

    private void OpenSwordWindow(float damage)
    {
        if (dead || swordTrigger == null)
            return;
        currentSwingDamage = damage;
        swingHitApplied = false;
        swordTrigger.enabled = true;
        Bounds bounds = swordTrigger.bounds;
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(bounds.center, bounds.size, 0f))
            TrySwordContact(hit);
    }

    private void CloseSwordWindow()
    {
        if (swordTrigger != null)
            swordTrigger.enabled = false;
        attack4HitboxActive = false;
        ConfigureSwordTrigger();
    }

    public void TrySwordContact(Collider2D other)
    {
        if (other == null || other.isTrigger || !other.enabled ||
            dead || swingHitApplied || swordTrigger == null || !swordTrigger.enabled ||
            player == null || player.IsDead)
            return;
        HeroKnightCombat target = other.GetComponentInParent<HeroKnightCombat>();
        if (target == player && target.TryTakeDamage(currentSwingDamage, transform.position))
        {
            swingHitApplied = true;
            PlaySound(hitSfx);
        }
    }

    private void IgnorePlayerBodyCollisions()
    {
        if (player == null)
            return;
        foreach (Collider2D playerCollider in player.GetComponentsInChildren<Collider2D>())
            Physics2D.IgnoreCollision(bodyCollider, playerCollider, true);
    }

    public void TakeDamage(float damage)
    {
        if (!IsAttackable || damage <= 0f)
            return;
        health = Mathf.Max(0f, health - damage);
        if (hitFlash != null)
            hitFlash.Flash();
        PlaySound(health <= 0f ? deathSfx : hurtSfx);
        if (health <= 0f)
        {
            dead = true;
            waveAttackActive = false;
            if (action != null)
                StopCoroutine(action);
            action = null;
            RestoreAnimatorSpeedAfterWeaponArt();
            UnlockPlayerAfterPhaseTransition();
            ResetPlungeMovement();
            CloseSwordWindow();
            ClearGroundFires();
            StopMoving();
            body.simulated = false;
            bodyCollider.enabled = false;
            if (hurtTrigger != null)
                hurtTrigger.enabled = false;
            Play("Death");
            Defeated?.Invoke();
            return;
        }
        if (!phaseTwoStarted && health <= maxHealth * phaseTwoHealthFraction)
        {
            phaseTwoStarted = true;
            waveAttackActive = false;
            if (action != null)
                StopCoroutine(action);
            CloseSwordWindow();
            ClearGroundFires();
            action = StartCoroutine(EnterPhaseTwo());
            return;
        }
        if (action == null && Time.time >= nextHurtReactionAt)
        {
            nextHurtReactionAt = Time.time + hurtReactionCooldown;
            action = StartCoroutine(ReactToHit());
        }
    }

    // The sword/flame trigger is an outgoing attack, never a target for Ian's sword.
    public bool IsHurtCollider(Collider2D target)
    {
        return target != null && target.enabled &&
            target == (hurtTrigger != null ? hurtTrigger : bodyCollider);
    }

    private IEnumerator ReactToHit()
    {
        StopMoving();
        Play("Hurt");
        yield return new WaitForSeconds(0.33f);
        action = null;
        Play("Idle");
    }

    private void Face(int direction)
    {
        facing = direction;
        if (sprite != null)
            sprite.flipX = facing < 0;
        ConfigureSwordTrigger();
    }

    private void OnDestroy()
    {
        ClearGroundFires();
    }

    private void OnDisable()
    {
        if (action != null)
            StopCoroutine(action);
        action = null;
        RestoreAnimatorSpeedAfterWeaponArt();
        UnlockPlayerAfterPhaseTransition();
        waveAttackActive = false;
        CloseSwordWindow();
        ClearGroundFires();
        ResetPlungeMovement();
    }

    private void ConfigureSwordTrigger()
    {
        if (swordTrigger != null)
        {
            float scaleX = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
            float scaleY = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.y));
            swordTrigger.isTrigger = true;
            swordTrigger.size = hitboxSize;
            swordTrigger.transform.localPosition = new Vector3(
                facing * Mathf.Abs(hitboxOffset.x) / scaleX,
                hitboxOffset.y / scaleY, 0f);
            swordTrigger.transform.localScale = new Vector3(1f / scaleX, 1f / scaleY, 1f);
            if (attack4HitboxActive)
            {
                GetAttack4Hitbox(out Vector2 center, out Vector2 size);
                swordTrigger.transform.position = new Vector3(center.x, center.y, transform.position.z);
                swordTrigger.size = size;
            }
        }
    }

    private void GetAttack4Hitbox(out Vector2 center, out Vector2 size)
    {
        SpriteRenderer visual = sprite != null ? sprite : GetComponentInChildren<SpriteRenderer>();
        Transform visualTransform = visual != null ? visual.transform : transform;
        int direction = visual != null ? (visual.flipX ? -1 : 1) : facing;
        center = visualTransform.TransformPoint(new Vector3(
            direction * Mathf.Abs(attack4HitboxOffset.x), attack4HitboxOffset.y, 0f));
        Vector3 scale = visualTransform.lossyScale;
        size = new Vector2(Mathf.Abs(attack4HitboxSize.x * scale.x),
            Mathf.Abs(attack4HitboxSize.y * scale.y));
    }

    private void StopMoving()
    {
        body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
    }

    private void Play(string state)
    {
        if (animator != null && !animator.GetCurrentAnimatorStateInfo(0).IsName(state))
            animator.Play(state, 0, 0f);
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip, GameAudio.SfxVolume);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.52f, 0.2f);
        float feetY = GetComponent<BoxCollider2D>().bounds.min.y;
        Gizmos.DrawWireCube(new Vector2(transform.position.x + facing * plungeHitboxOffset.x,
            feetY + plungeHitboxOffset.y), plungeHitboxSize);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube((Vector2)transform.position +
            new Vector2(facing * hitboxOffset.x, hitboxOffset.y), hitboxSize);
        Gizmos.color = Color.cyan;
        GetAttack4Hitbox(out Vector2 attack4Center, out Vector2 attack4Size);
        Gizmos.DrawWireCube(attack4Center, attack4Size);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = Color.magenta;
        float fireRange = groundFireSegmentCount * groundFireSegmentWidth;
        Gizmos.DrawWireCube(new Vector2(GetComponent<BoxCollider2D>().bounds.center.x + facing *
                (GetComponent<BoxCollider2D>().bounds.extents.x + fireRange * 0.5f),
                feetY + groundFireDamageHeight * 0.5f),
            new Vector2(fireRange, groundFireDamageHeight));
    }
}

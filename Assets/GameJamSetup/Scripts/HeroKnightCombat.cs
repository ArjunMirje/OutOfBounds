using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(HeroKnight))]
public class HeroKnightCombat : MonoBehaviour
{
    [Header("Sword")]
    [SerializeField, Min(0f)] private float swordDamage = 1f;
    [SerializeField] private Vector2 swordCenterFromFeet = new Vector2(1.15f, 1f);
    [SerializeField] private Vector2 swordHitboxSize = new Vector2(2.3f, 1.8f);
    [SerializeField, Range(0f, 1f)] private float attackHitFraction = 0.35f;

    [Header("Taking damage")]
    [SerializeField, Min(0f)] private float invincibilityDuration = 0.2f;

    [Header("Perfect parry")]
    [SerializeField, Min(0.01f)] private float parryWindow = 0.18f;
    [SerializeField, Min(0.01f)] private float parryDuration = 5f / 12f;
    [SerializeField, Min(0f)] private float parryEffectOffset = 0.7f;
    [SerializeField] private GameObject parrySuccessEffectPrefab;

    [Header("Perfect parry reward")]
    [SerializeField, Range(0f, 1f)] private float parryHealthRestoreFraction = 0.05f;
    [SerializeField, Range(0f, 1f)] private float parryManaRestoreFraction = 0.05f;
    [SerializeField, Min(0f)] private float parryRewardCooldown = 10f;
    [SerializeField] private ParryRewardCooldownUI parryRewardCooldownUI;

    [Header("Combat hit-stop")]
    [SerializeField, Range(0f, 0.12f)] private float swordHitStopDuration = 0.05f;
    [SerializeField, Range(0f, 0.3f)] private float parryHitStopDuration = 0.2f;

    [Header("Sound effects - assign clips in the Inspector")]
    public AudioClip swordSwingSfx;
    public AudioClip swordHitSfx;
    public AudioClip playerHurtSfx;
    public AudioClip parrySuccessSfx;

    private HeroKnight controller;
    private Animator animator;
    private HealthSystem health;
    private AudioSource audioSource;
    private PlayerGravestoneRespawn respawn;
    private HitRebound2D hitRebound;
    private WhiteHitFlash2D hitFlash;
    private float hurtAnimationDuration = 0.28f;
    private float invulnerableUntil;
    private float parryActiveUntil;
    private float parryEndsAt;
    private float lastParryFeedbackAt = float.NegativeInfinity;
    private float nextParryRewardAt;
    private int attackSequence;

    public bool IsDead => health != null && health.hitPoint <= 0f;
    public float InvincibilityDuration => invincibilityDuration;
    public float ParryDuration => Mathf.Max(parryDuration, parryWindow);
    public bool IsParrying => Time.time < parryEndsAt;
    public bool IsPerfectParryActive => Time.time < parryActiveUntil;

    private void Awake()
    {
        controller = GetComponent<HeroKnight>();
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        respawn = GetComponent<PlayerGravestoneRespawn>();
        hitRebound = GetComponent<HitRebound2D>();
        hitFlash = GetComponent<WhiteHitFlash2D>();
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == "HeroKnight_Hurt")
                hurtAnimationDuration = clip.length;
    }

    private void Start()
    {
        health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        ResolveParryRewardCooldownUI();
    }

    public void BeginSwordAttack(float animationDuration, int facingDirection)
    {
        if (IsDead)
            return;
        attackSequence++;
        PlaySound(swordSwingSfx);
        StartCoroutine(ApplySwordHit(animationDuration * attackHitFraction, facingDirection, attackSequence));
    }

    public bool TryBeginParry()
    {
        if (IsDead || IsParrying || GameSession.InputBlocked)
            return false;

        float duration = ParryDuration;
        parryActiveUntil = Time.time + Mathf.Min(parryWindow, duration);
        parryEndsAt = Time.time + duration;
        return true;
    }

    public void CancelParry()
    {
        parryActiveUntil = 0f;
        parryEndsAt = 0f;
    }

    public void CancelActionsForDialogue()
    {
        attackSequence++;
        CancelParry();
    }

    private IEnumerator ApplySwordHit(float delay, int facingDirection, int sequence)
    {
        yield return new WaitForSeconds(delay);
        if (sequence != attackSequence || IsDead)
            yield break;

        Vector2 center = (Vector2)transform.position +
            new Vector2(facingDirection * swordCenterFromFeet.x, swordCenterFromFeet.y);
        HashSet<PatrolEnemy2D> enemiesHit = new HashSet<PatrolEnemy2D>();
        HashSet<HeartGoal> heartsHit = new HashSet<HeartGoal>();
        HashSet<BlackKnightBoss> bossesHit = new HashSet<BlackKnightBoss>();
        foreach (Collider2D target in Physics2D.OverlapBoxAll(center, swordHitboxSize, 0f))
        {
            PatrolEnemy2D enemy = target.GetComponentInParent<PatrolEnemy2D>();
            HeartGoal heart = target.GetComponentInParent<HeartGoal>();
            BlackKnightBoss boss = target.GetComponentInParent<BlackKnightBoss>();
            if ((target.bounds.center.x - transform.position.x) * facingDirection <= 0f)
                continue;

            if (enemy != null && !enemy.IsDead)
                enemiesHit.Add(enemy);
            if (heart != null && !heart.IsDead)
                heartsHit.Add(heart);
            if (boss != null && boss.IsAttackable && boss.IsHurtCollider(target))
                bossesHit.Add(boss);
        }

        bool damagedAnything = false;
        foreach (PatrolEnemy2D enemy in enemiesHit)
        {
            float previousHealth = enemy.Health;
            enemy.TakeDamage(swordDamage);
            damagedAnything |= enemy.Health < previousHealth;
        }
        foreach (HeartGoal heart in heartsHit)
        {
            float previousHealth = heart.Health;
            heart.TakeDamage(swordDamage);
            damagedAnything |= heart.Health < previousHealth;
        }
        foreach (BlackKnightBoss boss in bossesHit)
        {
            float previousHealth = boss.Health;
            boss.TakeDamage(swordDamage);
            damagedAnything |= boss.Health < previousHealth;
        }

        if (damagedAnything)
        {
            PlaySound(swordHitSfx);
            CombatHitStop.Trigger(swordHitStopDuration);
        }
    }

    public bool TryTakeDamage(float amount, Vector2 attackerPosition, bool parryable = true)
    {
        if (GameSession.Instance != null && GameSession.Instance.IsLoading) return false;
        if (amount <= 0f || IsDead)
            return false;

        // A perfect parry consumes the incoming attack without starting the
        // normal damage invulnerability, so simultaneous attacks can all be parried.
        bool cursedParry = parryable && IsPerfectParryActive &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "ArjunICE";
        // The Shadow Rule reverses protection into partial damage in the ice level.
        if (cursedParry) amount *= 0.5f;
        if (parryable && IsPerfectParryActive && !cursedParry)
        {
            PlayParrySuccessFeedback(attackerPosition);
            TryGrantPerfectParryReward();
            parryEndsAt = Time.time;
            if (controller != null)
                controller.UnlockAfterPerfectParry();
            return true;
        }

        if (Time.time < invulnerableUntil)
            return false;
        if (health == null)
            health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        if (health == null)
            return false;

        CancelParry();
        invulnerableUntil = Time.time + invincibilityDuration;
        attackSequence++;
        health.TakeDamage(amount);
        PlaySound(playerHurtSfx);
        if (health.hitPoint <= 0f)
        {
            controller.PlayDeath();
            if (respawn != null)
                respawn.BeginRespawn();
        }
        else
        {
            if (hitFlash != null)
                hitFlash.Flash();
            if (hitRebound != null && hitRebound.enabled)
                hitRebound.ApplyFrom(attackerPosition);
            controller.PlayHurt(hurtAnimationDuration);
        }
        return true;
    }

    public void ResetAfterRespawn(float invincibilitySeconds)
    {
        StopAllCoroutines();
        attackSequence++;
        CancelParry();
        health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        invulnerableUntil = Time.time + Mathf.Max(0f, invincibilitySeconds);
        nextParryRewardAt = 0f;
        ResolveParryRewardCooldownUI();
        if (parryRewardCooldownUI != null)
            parryRewardCooldownUI.ResetCooldown();
    }

    private void TryGrantPerfectParryReward()
    {
        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (scene != "Level_3" && scene != "Level_6_boss") return;
        if (Time.time < nextParryRewardAt)
            return;

        if (health == null)
            health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        if (health == null)
            return;

        health.HealDamage(health.maxHitPoint * parryHealthRestoreFraction);
        health.RestoreMana(health.maxManaPoint * parryManaRestoreFraction);
        nextParryRewardAt = Time.time + parryRewardCooldown;

        ResolveParryRewardCooldownUI();
        if (parryRewardCooldownUI != null)
            parryRewardCooldownUI.BeginCooldown(parryRewardCooldown);
    }

    private void ResolveParryRewardCooldownUI()
    {
        if (parryRewardCooldownUI == null)
            parryRewardCooldownUI = FindFirstObjectByType<ParryRewardCooldownUI>(FindObjectsInactive.Include);
    }

    private void PlayParrySuccessFeedback(Vector2 attackerPosition)
    {
        // Several overlapping hitboxes may report a hit in the same frame. They
        // are all consumed, while feedback is kept to one clean impact burst.
        if (Time.time - lastParryFeedbackAt < 0.05f)
            return;

        lastParryFeedbackAt = Time.time;
        CombatHitStop.Trigger(parryHitStopDuration);
        PlaySound(parrySuccessSfx);

        if (parrySuccessEffectPrefab == null)
            return;

        Collider2D bodyCollider = null;
        foreach (Collider2D candidate in GetComponents<Collider2D>())
        {
            if (candidate.enabled && !candidate.isTrigger)
            {
                bodyCollider = candidate;
                break;
            }
        }
        Vector2 heroCenter = bodyCollider != null
            ? bodyCollider.bounds.center
            : (Vector2)transform.position + Vector2.up;
        Vector2 impactDirection = attackerPosition - heroCenter;
        if (impactDirection.sqrMagnitude < 0.001f)
            impactDirection = controller.FacingDirection < 0 ? Vector2.left : Vector2.right;

        Vector2 effectPosition = heroCenter + impactDirection.normalized * parryEffectOffset;
        GameObject effect = Instantiate(parrySuccessEffectPrefab, effectPosition, Quaternion.identity);
        SpriteRenderer effectSprite = effect.GetComponentInChildren<SpriteRenderer>();
        if (effectSprite != null)
        {
            effectSprite.flipX = impactDirection.x < 0f;
            SpriteRenderer heroSprite = GetComponentInChildren<SpriteRenderer>();
            if (heroSprite != null)
            {
                effectSprite.sortingLayerID = heroSprite.sortingLayerID;
                effectSprite.sortingOrder = heroSprite.sortingOrder + 1;
            }
        }
    }

    private void OnDisable()
    {
        CancelParry();
    }

    private void OnDrawGizmosSelected()
    {
        SpriteRenderer sprite = GetComponent<SpriteRenderer>();
        int facing = sprite != null && sprite.flipX ? -1 : 1;
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube((Vector2)transform.position +
            new Vector2(facing * swordCenterFromFeet.x, swordCenterFromFeet.y), swordHitboxSize);
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip, GameAudio.SfxVolume);
    }
}

/// <summary>Very short unscaled combat pause used to give sword and parry impacts weight.</summary>
public sealed class CombatHitStop : MonoBehaviour
{
    private static CombatHitStop instance;
    private float activeUntil;
    private float restoreTimeScale = 1f;
    private Coroutine routine;

    public static bool IsActive => instance != null && instance.routine != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static void Trigger(float duration)
    {
        if (duration <= 0f || GameSession.Instance != null &&
            (GameSession.Instance.IsLoading || GameSession.Instance.IsPaused))
            return;

        EnsureInstance();
        // Overlapping hits cannot stack or keep pushing the resume time back.
        // Do not claim a pause that belongs to another system, either.
        if (instance.routine != null || Time.timeScale <= 0f)
            return;
        instance.activeUntil = Time.unscaledTime + duration;
        instance.routine = instance.StartCoroutine(instance.Run());
    }

    private static void EnsureInstance()
    {
        if (instance != null)
            return;
        GameObject owner = GameSession.Instance != null
            ? GameSession.Instance.gameObject
            : new GameObject("Combat Hit Stop");
        instance = owner.GetComponent<CombatHitStop>();
        if (instance == null)
            instance = owner.AddComponent<CombatHitStop>();
        if (GameSession.Instance == null)
            DontDestroyOnLoad(owner);
    }

    private IEnumerator Run()
    {
        restoreTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        while (Time.unscaledTime < activeUntil)
            yield return null;

        routine = null;
        if (GameSession.Instance == null ||
            (!GameSession.Instance.IsPaused && !GameSession.Instance.IsLoading))
            Time.timeScale = restoreTimeScale;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}

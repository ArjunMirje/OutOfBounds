using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(HeroKnight), typeof(HeroKnightCombat))]
public class ScreenArchetypeStrike : MonoBehaviour
{
    [Header("Cast")]
    [SerializeField] private bool lockUntilUnlocked = true;
    [SerializeField, Min(0f)] private float healthCost = 20f;
    [SerializeField, Min(0f)] private float cooldown = 2f;
    [SerializeField] private Camera gameCamera;

    [Header("Optional effect prefab")]
    [SerializeField] private GameObject effectPrefab;
    [SerializeField, Min(0f)] private float effectLifetime = 0.6f;
    [SerializeField] private Vector2 effectOffsetFromEnemy;
    [SerializeField] private AudioClip specialCastSfx;

    private HeroKnight hero;
    private SpriteRenderer heroSprite;
    private HealthSystem health;
    private float specialAnimationDuration = 0.57f;
    private float nextCastTime;
    private bool castInProgress;
    private bool abilityUnlocked;
    private float baseCooldown;
    private AudioSource audioSource;

    private void Awake()
    {
        hero = GetComponent<HeroKnight>();
        heroSprite = GetComponent<SpriteRenderer>();
        audioSource = GetComponent<AudioSource>();
        baseCooldown = cooldown;
        abilityUnlocked = !lockUntilUnlocked;
        Animator animator = GetComponent<Animator>();
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == "HeroKnight_Attack3")
                specialAnimationDuration = clip.length;
    }

    private void Start()
    {
        health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        if (gameCamera == null)
            gameCamera = Camera.main;
        PlayerUpgradeProgression.ApplyCurrentProgression(this);
    }

    private void Update()
    {
        if (GameSession.InputBlocked) return;
        RechargeMana();
        if (GameControls.Down(GameAction.Special))
            TryCast();
    }

    private void RechargeMana()
    {
        if (health == null || nextCastTime <= 0f)
            return;

        float filledFraction = cooldown <= 0f ? 1f :
            Mathf.Clamp01(1f - (nextCastTime - Time.time) / cooldown);
        float targetMana = health.maxManaPoint * filledFraction;
        if (targetMana > health.manaPoint)
            health.RestoreMana(targetMana - health.manaPoint);
    }

    public bool TryCast()
    {
        if (GameSession.InputBlocked) return false;
        if (!abilityUnlocked || castInProgress || !hero.CanUseSpecial)
            return false;
        if (health == null)
            health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        RechargeMana();
        if (health != null && health.manaPoint < health.maxManaPoint - 0.01f)
        {
            health.ShowInsufficientMana();
            return false;
        }
        if (Time.time < nextCastTime) return false;
        if (gameCamera == null)
            gameCamera = Camera.main;
        if (health == null || gameCamera == null)
            return false;

        Plane[] view = GeometryUtility.CalculateFrustumPlanes(gameCamera);
        var candidates = new List<PatrolEnemy2D>();
        var counts = new Dictionary<string, int>();
        var nearestByArchetype = new Dictionary<string, float>();

        foreach (PatrolEnemy2D enemy in FindObjectsByType<PatrolEnemy2D>(FindObjectsSortMode.None))
        {
            if (enemy.IsDead)
                continue;
            float forwardDistance = (enemy.transform.position.x - transform.position.x) * hero.FacingDirection;
            if (forwardDistance <= 0f)
                continue;
            SpriteRenderer enemySprite = enemy.GetComponentInChildren<SpriteRenderer>();
            if (enemySprite == null || !GeometryUtility.TestPlanesAABB(view, enemySprite.bounds))
                continue;

            candidates.Add(enemy);
            string archetype = enemy.ArchetypeId;
            if (!counts.ContainsKey(archetype))
            {
                counts.Add(archetype, 0);
                nearestByArchetype.Add(archetype, forwardDistance);
            }
            counts[archetype]++;
            nearestByArchetype[archetype] = Mathf.Min(nearestByArchetype[archetype], forwardDistance);
        }

        string selectedArchetype = null;
        int largestGroup = 0;
        float closestGroup = float.PositiveInfinity;
        foreach (KeyValuePair<string, int> group in counts)
        {
            float groupDistance = nearestByArchetype[group.Key];
            if (group.Value > largestGroup ||
                (group.Value == largestGroup && groupDistance < closestGroup) ||
                (group.Value == largestGroup && groupDistance == closestGroup &&
                 string.CompareOrdinal(group.Key, selectedArchetype) < 0))
            {
                selectedArchetype = group.Key;
                largestGroup = group.Value;
                closestGroup = groupDistance;
            }
        }

        if (selectedArchetype == null || health.maxManaPoint <= 0f ||
            health.manaPoint < health.maxManaPoint - 0.01f ||
            !health.TrySpendHealth(healthCost))
            return false;

        health.UseMana(health.maxManaPoint);
        var targets = new List<PatrolEnemy2D>();
        var effects = new List<GameObject>();

        foreach (PatrolEnemy2D enemy in candidates)
            if (enemy.ArchetypeId == selectedArchetype)
            {
                targets.Add(enemy);
                GameObject enemyEffect = SpawnEffect(enemy);
                if (enemyEffect != null)
                    effects.Add(enemyEffect);
            }

        hero.PlaySpecial(specialAnimationDuration);
        if (audioSource != null && specialCastSfx != null)
            audioSource.PlayOneShot(specialCastSfx, GameAudio.SfxVolume);
        nextCastTime = Time.time + cooldown;
        castInProgress = true;
        StartCoroutine(FinishCast(targets, effects, effectPrefab != null ? effectLifetime : 0f));
        return true;
    }
    private bool heroSortingRaised;
    private int originalHeroSortingOrder;

    private IEnumerator FinishCast(List<PatrolEnemy2D> targets, List<GameObject> effects, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        foreach (GameObject effect in effects)
            if (effect != null)
            {
                effect.SetActive(false);
                Destroy(effect);
            }

        RestoreHeroSorting();

        foreach (PatrolEnemy2D enemy in targets)
            if (enemy != null && !enemy.IsDead)
                enemy.KillInstantly();

        castInProgress = false;
    }

    private GameObject SpawnEffect(PatrolEnemy2D enemy)
    {
        if (effectPrefab == null)
            return null;

        SpriteRenderer subject = enemy.GetComponentInChildren<SpriteRenderer>();
        Collider2D hitbox = enemy.GetComponent<Collider2D>();
        Vector3 targetPosition = hitbox != null ? hitbox.bounds.center : enemy.transform.position;
        targetPosition += new Vector3(effectOffsetFromEnemy.x, effectOffsetFromEnemy.y, 0f);

        GameObject effect = Instantiate(effectPrefab, targetPosition, Quaternion.identity);
        Vector3 scale = effect.transform.localScale;
        scale.x = Mathf.Abs(scale.x) * hero.FacingDirection;
        effect.transform.localScale = scale;

        SpriteRenderer[] effectSprites = effect.GetComponentsInChildren<SpriteRenderer>();
        if (effectSprites.Length > 0)
            effect.transform.position += targetPosition - effectSprites[0].bounds.center;
        effect.transform.SetParent(enemy.transform, true);

        if (subject != null && effectSprites.Length > 0)
        {
            int lowestEffectOrder = int.MaxValue;
            foreach (SpriteRenderer effectSprite in effectSprites)
                lowestEffectOrder = Mathf.Min(lowestEffectOrder, effectSprite.sortingOrder);
            int orderOffset = subject.sortingOrder + 1 - lowestEffectOrder;
            foreach (SpriteRenderer effectSprite in effectSprites)
            {
                effectSprite.sortingLayerID = subject.sortingLayerID;
                effectSprite.sortingOrder += orderOffset;
            }

            if (heroSprite != null && heroSprite.sortingLayerID == subject.sortingLayerID)
            {
                if (!heroSortingRaised)
                {
                    originalHeroSortingOrder = heroSprite.sortingOrder;
                    heroSortingRaised = true;
                }
                int highestEffectOrder = int.MinValue;
                foreach (SpriteRenderer effectSprite in effectSprites)
                    highestEffectOrder = Mathf.Max(highestEffectOrder, effectSprite.sortingOrder);
                heroSprite.sortingOrder = Mathf.Max(heroSprite.sortingOrder, highestEffectOrder + 1);
            }
        }

        return effect;
    }

    public void ApplyProgression(bool unlocked, float cooldownReduction)
    {
        abilityUnlocked = !lockUntilUnlocked || unlocked;
        cooldown = Mathf.Max(0f, baseCooldown - Mathf.Max(0f, cooldownReduction));
    }

    public void ResetCooldownAfterRespawn()
    {
        StopAllCoroutines();
        castInProgress = false;
        nextCastTime = 0f;
        health = HealthSystem.Instance != null ? HealthSystem.Instance : FindFirstObjectByType<HealthSystem>();
        if (health != null)
            health.RestoreMana(health.maxManaPoint - health.manaPoint);
    }

    private void RestoreHeroSorting()
    {
        if (!heroSortingRaised)
            return;
        if (heroSprite != null)
            heroSprite.sortingOrder = originalHeroSortingOrder;
        heroSortingRaised = false;
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Keeps heart rewards for the current run and resets them when a new run starts.</summary>
public static class PlayerUpgradeProgression
{
    private static readonly Dictionary<int, float> AppliedHealthBonuses = new Dictionary<int, float>();
    private static bool initialized;
    private static bool abilityUnlocked;
    private static float healthBonus;
    private static float manaCooldownReduction;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRunProgress()
    {
        if (initialized)
            SceneManager.sceneLoaded -= ApplyToLoadedScene;
        initialized = false;
        abilityUnlocked = false;
        healthBonus = 0f;
        manaCooldownReduction = 0f;
        AppliedHealthBonuses.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (initialized)
            return;

        initialized = true;
        SceneManager.sceneLoaded += ApplyToLoadedScene;
    }

    public static void GrantRewards(bool unlockSpecialAbility, float healthIncrease,
        float cooldownReduction, ScreenArchetypeStrike specialAbility)
    {
        if (unlockSpecialAbility)
            abilityUnlocked = true;

        if (healthIncrease > 0f)
        {
            healthBonus += healthIncrease;
            ApplyHealthBonus(FindHealthSystem(), healthBonus);
        }

        if (cooldownReduction > 0f)
        {
            manaCooldownReduction += cooldownReduction;
        }

        ApplyAbilityProgress(specialAbility);
    }

    private static void ApplyToLoadedScene(Scene scene, LoadSceneMode mode)
    {
        HealthSystem health = FindHealthSystem();
        AppliedHealthBonuses.Clear();
        if (health != null)
        {
            if (healthBonus > 0f)
                ApplyHealthBonus(health, healthBonus);
        }

        ApplyAbilityProgress(Object.FindFirstObjectByType<ScreenArchetypeStrike>());
    }

    private static void ApplyHealthBonus(HealthSystem health, float amount)
    {
        if (health == null || amount <= 0f)
            return;

        int instanceId = health.GetInstanceID();
        AppliedHealthBonuses.TryGetValue(instanceId, out float previouslyApplied);
        float bonusToApply = Mathf.Max(0f, amount - previouslyApplied);
        if (bonusToApply <= 0f)
            return;

        health.maxHitPoint += bonusToApply;
        health.HealDamage(bonusToApply);
        AppliedHealthBonuses[instanceId] = amount;
    }

    private static void ApplyAbilityProgress(ScreenArchetypeStrike specialAbility)
    {
        if (specialAbility == null)
            specialAbility = Object.FindFirstObjectByType<ScreenArchetypeStrike>();
        if (specialAbility == null)
            return;

        specialAbility.ApplyProgression(abilityUnlocked, manaCooldownReduction);
    }

    public static void ApplyCurrentProgression(ScreenArchetypeStrike specialAbility) =>
        ApplyAbilityProgress(specialAbility);

    private static HealthSystem FindHealthSystem() =>
        HealthSystem.Instance != null ? HealthSystem.Instance : Object.FindFirstObjectByType<HealthSystem>();
}

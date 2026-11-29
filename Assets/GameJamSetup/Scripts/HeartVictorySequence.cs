using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class HeartVictorySequence : MonoBehaviour
{
    [Header("Ability screen")]
    public TMP_Text abilityText;
    public string abilityName = "HEART'S ECHO";
    [TextArea(1, 3)] public string abilityDescription = "A new power stirs within you.";

    [Header("Victory rewards - enable the reward for this level")]
    [Tooltip("Unlock the player's ScreenArchetypeStrike ability when this victory completes.")]
    public bool unlockSpecialAbility;
    [Tooltip("Permanently add this much maximum health. The player is healed by the same amount.")]
    public bool increaseMaxHealth;
    [Min(0f)] public float healthIncreaseAmount = 20f;
    [Tooltip("Permanently reduce the special ability's mana refill cooldown by this many seconds.")]
    public bool reduceManaCooldown;
    [Min(0f)] public float manaCooldownReduction = 1f;
    [Tooltip("Drag the Hero Knight's ScreenArchetypeStrike component here. If empty, it is found on the player.")]
    public ScreenArchetypeStrike specialAbility;

    [Header("Sequence timing")]
    [Min(0f)] public float playerDeathSeconds = 1.1f;
    [Min(0.01f)] public float fadeToBlackSeconds = 0.7f;
    [Min(0f)] public float abilityScreenSeconds = 3.5f;
    [Min(0.01f)] public float fadeTextSeconds = 0.4f;

    [Header("Destination")]
    public string nextSceneName = "BasicMetroidvania";

    private Image overlay;
    private bool running;

    private void Awake()
    {
        overlay = GetComponent<Image>();
        if (abilityText != null)
            abilityText.gameObject.SetActive(false);
    }

    public void BeginVictory()
    {
        if (running)
            return;
        running = true;
        StartCoroutine(PlaySequence());
    }

    private IEnumerator PlaySequence()
    {
        GrantSelectedRewards();

        HeroKnight hero = FindFirstObjectByType<HeroKnight>();
        if (hero != null)
            hero.PlayDeath(); // The current Hero Knight uses its blood death clip.

        yield return new WaitForSecondsRealtime(playerDeathSeconds);

        // LevelFadeIn disables this image after the opening. Reuse it for the exit.
        LevelFadeIn openingFade = GetComponent<LevelFadeIn>();
        if (openingFade != null)
            openingFade.enabled = false;
        transform.SetAsLastSibling();
        overlay.color = new Color(0f, 0f, 0f, 0f);
        overlay.enabled = true;
        overlay.raycastTarget = true;
        yield return FadeBlack();

        if (abilityText != null)
        {
            abilityText.text = "<size=24>REWARD EARNED</size>\n" + abilityName +
                "\n<size=18>" + abilityDescription + "</size>";
            abilityText.alpha = 1f;
            abilityText.gameObject.SetActive(true);
        }

        yield return new WaitForSecondsRealtime(abilityScreenSeconds);

        if (abilityText != null)
            yield return FadeAbilityText();

        string destination = string.IsNullOrWhiteSpace(nextSceneName)
            ? SceneManager.GetActiveScene().name : nextSceneName;
        switch (SceneManager.GetActiveScene().name)
        {
            case "Level_1": destination = "Level_2"; break;
            case "Level_2": destination = "Level_3"; break;
            case "Level_3": destination = GameSession.MenuScene; break;
            case "ArjunICE": destination = "Level_6_boss"; break;
        }
        if (GameSession.Instance != null)
        {
            if (destination == GameSession.MenuScene) GameSession.Instance.ReturnToMainMenu();
            else GameSession.Instance.LoadGameplayScene(destination);
        }
        else SceneManager.LoadScene(destination);
    }

    private void GrantSelectedRewards()
    {
        PlayerUpgradeProgression.GrantRewards(
            unlockSpecialAbility,
            increaseMaxHealth ? healthIncreaseAmount : 0f,
            reduceManaCooldown ? manaCooldownReduction : 0f,
            specialAbility);

        if (abilityText == null)
            return;

        if (unlockSpecialAbility)
        {
            abilityName = "SPECIAL ABILITY UNLOCKED";
            abilityDescription = "The screen-wide archetype strike is now yours.";
        }
        else if (increaseMaxHealth)
        {
            abilityName = "HEALTH INCREASED";
            abilityDescription = "Maximum health increased by " + healthIncreaseAmount.ToString("0") + ".";
        }
        else if (reduceManaCooldown)
        {
            abilityName = "MANA RECHARGES FASTER";
            abilityDescription = "Special ability cooldown reduced by " + manaCooldownReduction.ToString("0.##") + " second(s).";
        }
    }

    private IEnumerator FadeBlack()
    {
        float elapsed = 0f;
        while (elapsed < fadeToBlackSeconds)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            overlay.color = new Color(0f, 0f, 0f, Mathf.Clamp01(elapsed / fadeToBlackSeconds));
            yield return null;
        }
        overlay.color = Color.black;
    }

    private IEnumerator FadeAbilityText()
    {
        float elapsed = 0f;
        while (elapsed < fadeTextSeconds)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            abilityText.alpha = 1f - Mathf.Clamp01(elapsed / fadeTextSeconds);
            yield return null;
        }
        abilityText.alpha = 0f;
    }
}

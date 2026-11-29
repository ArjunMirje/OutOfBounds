using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BlackKnightBoss))]
public class BossDefeatSequence : MonoBehaviour
{
    public static bool IsStaging { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsStaging = false;
    [Header("Post-defeat staging")]
    [Tooltip("Optional override. Empty uses the trigger that introduced and started this boss fight.")]
    [SerializeField] private Transform playerStagingPoint;
    [Tooltip("Optional override. Empty uses Vael's position when this scene loaded.")]
    [SerializeField] private Transform vaelReturnPoint;
    [SerializeField] private Vector2 playerStagingOffset;
    [SerializeField, Min(0f)] private float playerIdleSeconds = 2f;
    [SerializeField, Min(0.1f)] private float playerRunSpeed = 5f;
    [SerializeField, Min(0.01f)] private float playerArrivalTolerance = 0.04f;
    [SerializeField] private bool reverseVaelDeathAnimation = true;
    [SerializeField, Min(0f)] private float choiceDelaySeconds = 5f;

    [Header("Ending choice")]
    [SerializeField] private BossEndingChoice endingChoice;

    private BlackKnightBoss boss;
    private Coroutine endingRoutine;
    private Vector3 vaelOriginalPosition;
    private HeroKnight stagedHero;
    private Rigidbody2D stagedBody;
    private Animator stagedAnimator;
    private readonly List<Behaviour> stagedControls = new List<Behaviour>();

    private void Awake()
    {
        boss = GetComponent<BlackKnightBoss>();
        if (endingChoice == null)
            endingChoice = GetComponent<BossEndingChoice>();
        vaelOriginalPosition = transform.position;
        if (playerStagingPoint == null)
        {
            BossFightAfterConversation fightTrigger = FindFirstObjectByType<BossFightAfterConversation>();
            if (fightTrigger != null)
                playerStagingPoint = fightTrigger.transform;
        }
    }

    private void OnEnable()
    {
        if (boss == null)
            boss = GetComponent<BlackKnightBoss>();
        if (boss != null)
            boss.Defeated += HandleBossDefeated;
    }

    private void OnDisable()
    {
        if (boss != null)
            boss.Defeated -= HandleBossDefeated;
        if (endingRoutine != null)
            StopCoroutine(endingRoutine);
        endingRoutine = null;
        IsStaging = false;
        UnlockStagedPlayer();
    }

    private void HandleBossDefeated()
    {
        if (endingRoutine == null)
        {
            IsStaging = true;
            GameSession.Instance?.FadeOutSceneMusic();
            endingRoutine = StartCoroutine(BeginEnding());
        }
    }

    private IEnumerator BeginEnding()
    {
        if (!LockPlayerForStaging())
        {
            Debug.LogError("BossDefeatSequence could not find the player for ending staging.", this);
            IsStaging = false;
            endingRoutine = null;
            yield break;
        }

        yield return new WaitForSeconds(playerIdleSeconds);

        Vector3 destination = playerStagingPoint != null
            ? playerStagingPoint.position + (Vector3)playerStagingOffset
            : stagedHero.transform.position;
        yield return RunPlayerTo(destination.x);

        Vector3 vaelDestination = vaelReturnPoint != null
            ? vaelReturnPoint.position
            : vaelOriginalPosition;
        float reverseDuration = boss != null
            ? boss.BeginEndingReappearance(vaelDestination, stagedHero.transform,
                reverseVaelDeathAnimation)
            : 0f;
        if (reverseDuration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < reverseDuration)
            {
                elapsed += Time.deltaTime;
                boss.SetEndingReappearanceProgress(1f - elapsed / reverseDuration);
                yield return null;
            }
            boss.SetEndingReappearanceProgress(0f);
        }
        if (boss != null)
            boss.FinishEndingReappearance(stagedHero.transform);

        FacePlayerTowardVael();
        yield return new WaitForSeconds(choiceDelaySeconds);

        UnlockStagedPlayer();
        IsStaging = false;
        if (endingChoice != null)
            endingChoice.ShowChoices();
        else
            Debug.LogError("Assign BossEndingChoice to the boss ending sequence.", this);
        endingRoutine = null;
    }

    private bool LockPlayerForStaging()
    {
        stagedHero = FindFirstObjectByType<HeroKnight>();
        if (stagedHero == null)
            return false;
        stagedBody = stagedHero.GetComponent<Rigidbody2D>();
        stagedAnimator = stagedHero.GetComponent<Animator>();
        if (stagedBody == null || stagedAnimator == null)
            return false;
        stagedHero.PrepareForDialogue();
        DisableControl(stagedHero);
        DisableControl(stagedHero.GetComponent<HeroKnightCombat>());
        DisableControl(stagedHero.GetComponent<ScreenArchetypeStrike>());
        stagedBody.linearVelocity = Vector2.zero;
        return true;
    }

    private IEnumerator RunPlayerTo(float destinationX)
    {
        int direction = destinationX >= stagedBody.position.x ? 1 : -1;
        stagedHero.RestoreFacing(direction);
        stagedAnimator.SetInteger("AnimState", 1);
        stagedAnimator.SetBool("Grounded", true);

        while (Mathf.Abs(destinationX - stagedBody.position.x) > playerArrivalTolerance)
        {
            float nextX = Mathf.MoveTowards(stagedBody.position.x, destinationX,
                playerRunSpeed * Time.fixedDeltaTime);
            stagedBody.MovePosition(new Vector2(nextX, stagedBody.position.y));
            yield return new WaitForFixedUpdate();
        }

        stagedBody.position = new Vector2(destinationX, stagedBody.position.y);
        stagedBody.linearVelocity = Vector2.zero;
        stagedAnimator.SetInteger("AnimState", 0);
        stagedAnimator.Play("Idle", 0, 0f);
        stagedAnimator.Update(0f);
    }

    private void FacePlayerTowardVael()
    {
        if (stagedHero != null && boss != null)
            stagedHero.RestoreFacing(boss.transform.position.x >= stagedHero.transform.position.x ? 1 : -1);
    }

    private void DisableControl(Behaviour control)
    {
        if (control == null || !control.enabled)
            return;
        control.enabled = false;
        stagedControls.Add(control);
    }

    private void UnlockStagedPlayer()
    {
        if (stagedBody != null)
            stagedBody.linearVelocity = Vector2.zero;
        if (stagedHero != null)
            stagedHero.FinishDialogue();
        foreach (Behaviour control in stagedControls)
            if (control != null)
                control.enabled = true;
        stagedControls.Clear();
        stagedHero = null;
        stagedBody = null;
        stagedAnimator = null;
    }
}

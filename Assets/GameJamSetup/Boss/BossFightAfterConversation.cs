using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(ConversationDialogueTrigger))]
public class BossFightAfterConversation : MonoBehaviour
{
    [Tooltip("Drag the Black Knight boss from the scene here.")]
    public BlackKnightBoss boss;

    private ConversationDialogueTrigger conversation;
    // Deliberately kept in memory rather than in the checkpoint/save file.
    private static readonly HashSet<string> introductionsPlayed = new HashSet<string>();
    private string introductionKey;
    private Coroutine fightStartRoutine;
    private HeroKnight lockedHero;
    private Rigidbody2D lockedBody;
    private RigidbodyConstraints2D savedConstraints;
    private readonly List<Behaviour> lockedControls = new List<Behaviour>();

    public bool HasSeenIntroductionThisSession => introductionsPlayed.Contains(introductionKey);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionIntroductions()
    {
        introductionsPlayed.Clear();
    }

    private void Awake()
    {
        conversation = GetComponent<ConversationDialogueTrigger>();
        introductionKey = WorldSaveKey.For(transform, "boss-introduction");
    }

    private void OnEnable()
    {
        conversation.ConversationStarted += FaceBossTowardPlayer;
        conversation.ConversationCompleted += StartBossFight;
    }

    private void OnDisable()
    {
        conversation.ConversationStarted -= FaceBossTowardPlayer;
        conversation.ConversationCompleted -= StartBossFight;
        if (fightStartRoutine != null)
            StopCoroutine(fightStartRoutine);
        fightStartRoutine = null;
        UnlockPlayer();
    }

    private void FaceBossTowardPlayer()
    {
        if (boss != null)
            boss.FacePlayerForDialogue();
    }

    private void StartBossFight()
    {
        if (fightStartRoutine != null)
            return;
        BossGateAfterConversation gate = GetComponent<BossGateAfterConversation>();
        if (gate == null || !gate.CloseGate())
        {
            Debug.LogWarning("Boss fight needs a separate, assigned gate collider.", this);
            return;
        }
        if (boss != null)
            fightStartRoutine = StartCoroutine(DrawWeaponThenStartFight());
        else
            Debug.LogWarning("Assign a Black Knight boss to BossFightAfterConversation.", this);
    }

    private IEnumerator DrawWeaponThenStartFight()
    {
        LockPlayer();
        float drawDuration = boss.BeginWeaponDraw();
        yield return new WaitForSeconds(drawDuration);
        float idleDuration = boss.PlayArmedIdleOnce();
        yield return new WaitForSeconds(idleDuration);
        boss.StartFight();
        introductionsPlayed.Add(introductionKey);
        UnlockPlayer();
        fightStartRoutine = null;
    }

    private void LockPlayer()
    {
        lockedHero = FindFirstObjectByType<HeroKnight>();
        if (lockedHero == null)
            return;
        lockedHero.PrepareForDialogue();
        lockedBody = lockedHero.GetComponent<Rigidbody2D>();
        if (lockedBody != null)
        {
            savedConstraints = lockedBody.constraints;
            lockedBody.linearVelocity = Vector2.zero;
            lockedBody.constraints |= RigidbodyConstraints2D.FreezePositionX |
                RigidbodyConstraints2D.FreezePositionY;
        }
        DisableControl(lockedHero);
        DisableControl(lockedHero.GetComponent<HeroKnightCombat>());
        DisableControl(lockedHero.GetComponent<ScreenArchetypeStrike>());
    }

    private void DisableControl(Behaviour control)
    {
        if (control == null || !control.enabled)
            return;
        control.enabled = false;
        lockedControls.Add(control);
    }

    private void UnlockPlayer()
    {
        if (lockedBody != null)
        {
            lockedBody.constraints = savedConstraints;
            lockedBody.linearVelocity = Vector2.zero;
            lockedBody = null;
        }
        if (lockedHero != null)
        {
            lockedHero.FinishDialogue();
            lockedHero = null;
        }
        foreach (Behaviour control in lockedControls)
            if (control != null)
                control.enabled = true;
        lockedControls.Clear();
    }
}

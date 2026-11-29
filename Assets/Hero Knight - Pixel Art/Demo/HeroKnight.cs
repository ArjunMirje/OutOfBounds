using UnityEngine;
using System.Collections;

public class HeroKnight : MonoBehaviour {

    [SerializeField] float      m_speed = 4.0f;
    [SerializeField] float      m_jumpForce = 7.5f;
    [SerializeField] float      m_rollForce = 6.0f;
    [SerializeField] bool       m_noBlood = false;
    [SerializeField] GameObject m_slideDust;

    [Header("Jump feel")]
    [Tooltip("How long Ian may still jump after walking off a ledge.")]
    [SerializeField, Min(0f)] float m_coyoteTime = 0.1f;
    [Tooltip("How early Space may be pressed before landing and still trigger a jump.")]
    [SerializeField, Min(0f)] float m_jumpBufferTime = 0.12f;
    [Tooltip("Upward velocity retained when Space is released. Holding Space keeps the existing maximum jump height.")]
    [SerializeField, Range(0.1f, 1f)] float m_shortJumpVelocityMultiplier = 0.5f;

    [Header("Roll clearance")]
    [Tooltip("Rolling collider size in world units. A value below 1 fits through one-block passages.")]
    [SerializeField] Vector2    m_rollColliderWorldSize = new Vector2(0.8f, 0.8f);
    [SerializeField, Range(0.1f, 1f)] float m_compactMoveSpeedMultiplier = 0.55f;
    [SerializeField, Range(0.005f, 0.1f)] float m_standClearanceSkin = 0.02f;

    [Header("Roll feedback")]
    [SerializeField] AudioClip m_rollSfx;
    [SerializeField, Range(0f, 1f)] float m_rollSoundVolume = 0.8f;
    [SerializeField] Color m_compactTint = new Color(0.72f, 0.88f, 1f, 1f);
    [SerializeField, Min(0.03f)] float m_rollDustInterval = 0.13f;
    [SerializeField, Min(0.01f)] float m_rollTrailTime = 0.16f;
    [SerializeField, Min(0.01f)] float m_rollTrailWidth = 0.42f;

    [Header("Sound effects - assign clips in the Inspector")]
    public AudioClip jumpSfx;
    public AudioClip landingSfx;
    public AudioClip[] footstepSfx;
    [Min(0.05f)] public float footstepInterval = 0.28f;

    private Animator            m_animator;
    private Rigidbody2D         m_body2d;
    private Sensor_HeroKnight   m_wallSensorR1;
    private Sensor_HeroKnight   m_wallSensorR2;
    private Sensor_HeroKnight   m_wallSensorL1;
    private Sensor_HeroKnight   m_wallSensorL2;
    private bool                m_grounded = false;
    private bool                m_rolling = false;
    private int                 m_facingDirection = 1;
    private int                 m_currentAttack = 0;
    private float               m_timeSinceAttack = 0.0f;
    private float               m_delayToIdle = 0.0f;
    private float               m_rollDuration = 8.0f / 14.0f;
    private float               m_rollCurrentTime;
    private CapsuleCollider2D   m_capsuleCollider;
    private BoxCollider2D       m_boxCollider;
    private Vector2             m_standingColliderSize;
    private Vector2             m_standingColliderOffset;
    private bool                m_usesCapsuleCollider;
    private bool                m_waitingForStand;
    private bool                m_compactPoseApplied;
    private SpriteRenderer      m_spriteRenderer;
    private HeroKnightCombat    m_combat;
    private AudioSource         m_audioSource;
    private bool                m_hasBeenAirborne;
    private float m_fallPeakY;
    private float m_attackBufferedUntil = float.NegativeInfinity;
    private bool                m_jumpInProgress;
    private bool                m_jumpConsumed;
    private float               m_lastGroundedAt = float.NegativeInfinity;
    private float               m_jumpBufferedUntil = float.NegativeInfinity;
    private float               m_nextFootstepAt;
    private int                 m_lastFootstepIndex = -1;
    private float[]             m_attackLengths = new float[3];
    private float               m_attackEndsAt;
    private bool                m_dead;
    private Color               m_originalSpriteColor = Color.white;
    private TrailRenderer       m_rollTrail;
    private Material            m_rollTrailMaterial;
    private float               m_nextRollDustAt;
    private readonly ContactPoint2D[] m_groundContacts = new ContactPoint2D[32];
    private bool m_dialogueLocked;
    private bool m_arenaMovementLocked;
    private int m_dialogueInputBlockedThroughFrame = -1;

    public int FacingDirection => m_facingDirection;
    public bool IsReadyForGroundedEvent
    {
        get
        {
            if (m_body2d == null || m_animator == null || !isActiveAndEnabled || m_dead ||
                m_dialogueLocked || m_rolling || m_waitingForStand || m_jumpInProgress || m_jumpConsumed ||
                Time.time < m_attackEndsAt || Mathf.Abs(m_body2d.linearVelocity.y) > 0.1f ||
                (m_rebound != null && m_rebound.IsActive) ||
                (m_combat != null && m_combat.IsDead) ||
                GameControls.Down(GameAction.Jump) || GameControls.Down(GameAction.Roll) ||
                Time.time <= m_jumpBufferedUntil || !HasSolidGroundSupport())
                return false;
            if (IsAirOrRollAnimation(m_animator.GetCurrentAnimatorStateInfo(0)))
                return false;
            return !m_animator.IsInTransition(0) ||
                !IsAirOrRollAnimation(m_animator.GetNextAnimatorStateInfo(0));
        }
    }

    private static bool IsAirOrRollAnimation(AnimatorStateInfo state)
    {
        return state.IsName("Jump") || state.IsName("Fall") || state.IsName("Roll");
    }

    public void PrepareForDialogue()
    {
        m_dialogueLocked = true;
        m_jumpBufferedUntil = float.NegativeInfinity;
        m_jumpInProgress = false;
        m_jumpConsumed = false;
        m_currentAttack = 0;
        m_attackEndsAt = 0f;
        m_delayToIdle = 0f;
        m_grounded = true;
        m_body2d.linearVelocity = Vector2.zero;
        m_combat?.CancelActionsForDialogue();
        ResumeAnimatorFromCompactPose();
        StopRollFeedback(true);
        foreach (AnimatorControllerParameter parameter in m_animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger)
                m_animator.ResetTrigger(parameter.nameHash);
        m_animator.SetInteger("AnimState", 0);
        m_animator.SetFloat("AirSpeedY", 0f);
        m_animator.SetBool("Grounded", true);
        m_animator.SetBool("WallSlide", false);
        m_animator.SetBool("IdleBlock", false);
        m_animator.Play("Idle", 0, 0f);
        m_animator.Update(0f);
    }

    public void FinishDialogue()
    {
        m_dialogueLocked = false;
        m_jumpBufferedUntil = float.NegativeInfinity;
        m_dialogueInputBlockedThroughFrame = Time.frameCount + 1;
    }

    public void SetArenaMovementLocked(bool locked)
    {
        m_arenaMovementLocked = locked;
        m_jumpBufferedUntil = float.NegativeInfinity;
        if (m_body2d != null && locked)
            m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
        if (m_animator != null && locked)
            m_animator.SetInteger("AnimState", 0);
        if (!locked)
            m_dialogueInputBlockedThroughFrame = Time.frameCount + 1;
    }
    public void RestoreFacing(int direction)
    {
        m_facingDirection = direction < 0 ? -1 : 1;
        SpriteRenderer visual = GetComponent<SpriteRenderer>();
        if (visual != null) visual.flipX = m_facingDirection < 0;
    }
    private HitRebound2D        m_rebound;
    public bool CanUseSpecial => !m_dead && !m_rolling && !m_waitingForStand &&
        Time.time >= m_attackEndsAt;


    // Use this for initialization
    void Start ()
    {
        m_animator = GetComponent<Animator>();
        m_body2d = GetComponent<Rigidbody2D>();
        m_spriteRenderer = GetComponent<SpriteRenderer>();
        if (m_spriteRenderer != null)
            m_originalSpriteColor = m_spriteRenderer.color;
        m_combat = GetComponent<HeroKnightCombat>();
        m_rebound = GetComponent<HitRebound2D>();
        CacheStandingCollider();
        m_audioSource = GetComponent<AudioSource>();
        if (m_audioSource == null)
            m_audioSource = gameObject.AddComponent<AudioSource>();
        m_audioSource.playOnAwake = false;
        m_audioSource.spatialBlend = 0f;
        CreateRollTrail();
        foreach (AnimationClip clip in m_animator.runtimeAnimatorController.animationClips)
        {
            for (int i = 0; i < m_attackLengths.Length; i++)
                if (clip.name == "HeroKnight_Attack" + (i + 1))
                    m_attackLengths[i] = clip.length;
        }
        m_wallSensorR1 = transform.Find("WallSensor_R1").GetComponent<Sensor_HeroKnight>();
        m_wallSensorR2 = transform.Find("WallSensor_R2").GetComponent<Sensor_HeroKnight>();
        m_wallSensorL1 = transform.Find("WallSensor_L1").GetComponent<Sensor_HeroKnight>();
        m_wallSensorL2 = transform.Find("WallSensor_L2").GetComponent<Sensor_HeroKnight>();
    }

    public void UnlockAfterPerfectParry()
    {
        m_attackEndsAt = Time.time;
    }

    // Update is called once per frame
    void Update ()
    {
        if (m_dialogueLocked || Time.frameCount <= m_dialogueInputBlockedThroughFrame)
            return;
        if (GameSession.InputBlocked) return;
        if (m_dead)
        {
            m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
            return;
        }

        if (!m_arenaMovementLocked && GameControls.Down(GameAction.Attack))
            m_attackBufferedUntil = Time.time + 0.12f;
        if (!m_grounded) m_fallPeakY = Mathf.Max(m_fallPeakY, transform.position.y);
        if (!m_arenaMovementLocked && GameControls.Down(GameAction.Jump))
            m_jumpBufferedUntil = Time.time + m_jumpBufferTime;

        // Releasing Space can only shorten a jump. The original jump force and
        // therefore the maximum held-jump height remain unchanged.
        if (m_jumpInProgress && GameControls.Up(GameAction.Jump) && m_body2d.linearVelocity.y > 0f)
        {
            m_body2d.linearVelocity = new Vector2(m_body2d.linearVelocity.x,
                m_body2d.linearVelocity.y * m_shortJumpVelocityMultiplier);
            m_jumpInProgress = false;
        }

        // Increase timer that controls attack combo
        m_timeSinceAttack += Time.deltaTime;

        // Increase timer that checks roll duration
        if(m_rolling)
        {
            m_rollCurrentTime += Time.deltaTime;
            UpdateRollFeedback();
        }

        // Finish the roll only into a standing collider when there is headroom.
        if (m_rolling && m_rollCurrentTime > m_rollDuration)
            FinishRoll();

        // Re-arm jumping only from solid support under Ian's feet. The old
        // trigger sensor also counted NPC interaction zones and enemy bodies.
        bool touchingGround = HasSolidGroundSupport();
        if (touchingGround)
        {
            m_lastGroundedAt = Time.time;
            m_jumpConsumed = false;
            m_jumpInProgress = false;
        }

        //Check if character just landed on the ground
        if (!m_grounded && touchingGround)
        {
            m_grounded = true;
            m_animator.SetBool("Grounded", m_grounded);
            if (m_hasBeenAirborne && landingSfx != null)
                m_audioSource.PlayOneShot(landingSfx, GameAudio.SfxVolume * (m_fallPeakY - transform.position.y >= 3f ? 1.2f : 1f));
            if (m_hasBeenAirborne) SpawnRollDust();
            m_fallPeakY = transform.position.y;
            if (m_hasBeenAirborne)
                m_nextFootstepAt = Time.time + footstepInterval;
            m_hasBeenAirborne = false;
        }

        //Check if character just started falling
        if (m_grounded && !touchingGround)
        {
            m_grounded = false;
            m_animator.SetBool("Grounded", m_grounded);
            m_hasBeenAirborne = true;
        }

        if (m_rebound != null && m_rebound.IsActive)
        {
            m_animator.SetFloat("AirSpeedY", m_body2d.linearVelocity.y);
            return;
        }

        // -- Handle input and movement --
        bool attacking = Time.time < m_attackEndsAt;
        float inputX = m_arenaMovementLocked ? 0f : GameControls.Horizontal();

        if (m_waitingForStand)
        {
            if (CanUseStandingCollider())
                RestoreStandingCollider();
            else
            {
                UpdateCompactMovement(inputX, attacking);
                return;
            }
        }

        // Swap direction of sprite depending on walk direction
        if (!attacking && inputX > 0)
        {
            m_spriteRenderer.flipX = false;
            m_facingDirection = 1;
        }
            
        else if (!attacking && inputX < 0)
        {
            m_spriteRenderer.flipX = true;
            m_facingDirection = -1;
        }

        // Move
        if (attacking)
            m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
        else if (!m_rolling)
            m_body2d.linearVelocity = new Vector2(inputX * m_speed, m_body2d.linearVelocity.y);

        //Set AirSpeed in animator
        m_animator.SetFloat("AirSpeedY", m_body2d.linearVelocity.y);

        // -- Handle Animations --
        //Wall Slide
        // This level has ordinary solid walls; wall-slide would hold the hero
        // against adjacent tiles during a jump.
        m_animator.SetBool("WallSlide", false);

        if (m_arenaMovementLocked)
        {
            m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
            m_animator.SetInteger("AnimState", 0);
            UpdateFootsteps(0f);
            return;
        }

        //Attack
        if(Time.time <= m_attackBufferedUntil && !attacking && !m_rolling)
        {
            m_attackBufferedUntil = float.NegativeInfinity;
            m_currentAttack++;

            // Loop back to one after third attack
            if (m_currentAttack > 3)
                m_currentAttack = 1;

            // Reset Attack combo if time since last attack is too large
            if (m_timeSinceAttack > 1.0f)
                m_currentAttack = 1;

            // Call one of three attack animations "Attack1", "Attack2", "Attack3"
            m_animator.SetTrigger("Attack" + m_currentAttack);
            m_attackEndsAt = Time.time + m_attackLengths[m_currentAttack - 1];
            m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
            if (m_combat != null)
                m_combat.BeginSwordAttack(m_attackLengths[m_currentAttack - 1], m_facingDirection);

            // Reset timer
            m_timeSinceAttack = 0.0f;
        }

        // Perfect parry: one press plays the complete block animation. Holding
        // right-click cannot extend or automatically repeat it.
        else if (GameControls.Down(GameAction.Parry) && !m_rolling && !attacking &&
                 m_combat != null && m_combat.TryBeginParry())
        {
            m_currentAttack = 0;
            m_attackEndsAt = Time.time + m_combat.ParryDuration;
            m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
            m_animator.SetBool("IdleBlock", false);
            m_animator.SetTrigger("Block");
        }

        // Roll
        else if (GameControls.Down(GameAction.Roll) && !m_rolling && !attacking && CanStartGroundRoll())
        {
            m_rolling = true;
            m_rollCurrentTime = 0f;
            UseRollingCollider();
            BeginRollFeedback();
            m_animator.SetTrigger("Roll");
            m_body2d.linearVelocity = new Vector2(m_facingDirection * m_rollForce, m_body2d.linearVelocity.y);
        }
            

        //Jump
        else if (Time.time <= m_jumpBufferedUntil && !m_jumpConsumed &&
                 Time.time <= m_lastGroundedAt + m_coyoteTime && !m_rolling && !attacking)
        {
            m_jumpBufferedUntil = float.NegativeInfinity;
            m_jumpConsumed = true;
            m_jumpInProgress = true;
            m_lastGroundedAt = float.NegativeInfinity;
            m_animator.SetTrigger("Jump");
            m_grounded = false;
            m_animator.SetBool("Grounded", m_grounded);
            m_body2d.linearVelocity = new Vector2(m_body2d.linearVelocity.x, m_jumpForce);
            m_hasBeenAirborne = true;
            if (jumpSfx != null)
                m_audioSource.PlayOneShot(jumpSfx, GameAudio.SfxVolume);
        }

        //Run
        else if (!attacking && Mathf.Abs(inputX) > Mathf.Epsilon)
        {
            // Reset timer
            m_delayToIdle = 0.05f;
            m_animator.SetInteger("AnimState", 1);
        }

        //Idle
        else if (!attacking)
        {
            // Prevents flickering transitions to idle
            m_delayToIdle -= Time.deltaTime;
                if(m_delayToIdle < 0)
                    m_animator.SetInteger("AnimState", 0);
        }

        UpdateFootsteps(inputX);
    }

    private bool CanStartGroundRoll()
    {
        // The trigger sensor also overlaps enemies, pickups and walls. A roll
        // needs physical support underneath the active body collider instead.
        if (!m_grounded || m_jumpInProgress || m_jumpConsumed ||
            m_body2d.linearVelocity.y > 0.1f || Time.time <= m_jumpBufferedUntil)
            return false;

        return HasSolidGroundSupport();
    }

    private bool HasSolidGroundSupport()
    {
        Collider2D activeBody = m_usesCapsuleCollider ? (Collider2D)m_capsuleCollider : m_boxCollider;
        if (activeBody == null || !activeBody.enabled || activeBody.isTrigger)
            return false;

        ContactFilter2D filter = ContactFilter2D.noFilter;
        filter.useTriggers = false;
        int count = activeBody.GetContacts(filter, m_groundContacts);
        for (int i = 0; i < count; i++)
        {
            ContactPoint2D contact = m_groundContacts[i];
            if (contact.normal.y < 0.65f)
                continue;
            Collider2D support = contact.collider != null && contact.collider.attachedRigidbody == m_body2d
                ? contact.otherCollider : contact.collider;
            if (support == null || support.isTrigger || support.attachedRigidbody == m_body2d ||
                support.GetComponentInParent<HeroKnight>() != null ||
                support.GetComponentInParent<PatrolEnemy2D>() != null ||
                support.GetComponentInParent<BlackKnightBoss>() != null ||
                support.GetComponentInParent<ConversationDialogueTrigger>() != null ||
                support.GetComponentInParent<DialogueTrigger>() != null)
                continue;

            // Contacts describe the last physics step. After a jump they can
            // linger until the next simulation; separating motion is not a landing.
            // Relative velocity also keeps rising/moving platforms usable as ground.
            Vector2 supportVelocity = support.attachedRigidbody != null
                ? support.attachedRigidbody.GetPointVelocity(contact.point) : Vector2.zero;
            Vector2 relativeVelocity = m_body2d.GetPointVelocity(contact.point) - supportVelocity;
            if (Vector2.Dot(relativeVelocity, contact.normal) > 0.1f)
                continue;
            return true;
        }
        return false;
    }

    public void PlayHurt(float duration)
    {
        if (m_dead)
            return;
        bool wasCompact = m_rolling || m_waitingForStand;
        if (m_combat != null)
            m_combat.CancelParry();
        ResumeAnimatorFromCompactPose();
        StopRollTrail();
        m_rolling = false;
        m_rollCurrentTime = 0f;
        m_jumpInProgress = false;
        if (wasCompact)
            KeepCompactIfStandingIsBlocked();
        else
            m_waitingForStand = false;
        m_attackEndsAt = Time.time + duration;
        m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
        m_animator.SetBool("noBlood", false);
        m_animator.SetTrigger("Hurt");
    }

    public void PlaySpecial(float duration)
    {
        if (m_combat != null)
            m_combat.CancelParry();
        ResumeAnimatorFromCompactPose();
        StopRollTrail();
        m_currentAttack = 0;
        m_attackEndsAt = Time.time + duration;
        m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
        m_animator.Play("Attack3", 0, 0f);
    }

    private void UpdateFootsteps(float inputX)
    {
        if (!m_grounded || m_rolling || Time.time < m_attackEndsAt ||
            Mathf.Abs(inputX) <= 0.01f || footstepSfx == null || footstepSfx.Length == 0)
        {
            m_nextFootstepAt = Time.time;
            return;
        }

        if (Time.time < m_nextFootstepAt)
            return;

        int index = m_lastFootstepIndex < 0 || footstepSfx.Length == 1
            ? Random.Range(0, footstepSfx.Length)
            : (m_lastFootstepIndex + 1 + Random.Range(0, footstepSfx.Length - 1)) % footstepSfx.Length;
        m_lastFootstepIndex = index;
        if (footstepSfx[index] != null)
            m_audioSource.PlayOneShot(footstepSfx[index], GameAudio.SfxVolume);
        m_nextFootstepAt = Time.time + footstepInterval;
    }

    public void PlayDeath()
    {
        if (m_dead)
            return;
        if (m_combat != null)
            m_combat.CancelParry();
        ResumeAnimatorFromCompactPose();
        StopRollFeedback(true);
        m_dead = true;
        m_rolling = false;
        m_jumpInProgress = false;
        m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
        m_animator.SetBool("noBlood", m_noBlood);
        m_animator.SetTrigger("Death");
    }

    public void Respawn(Vector3 position)
    {
        if (m_combat != null)
            m_combat.CancelParry();
        ResumeAnimatorFromCompactPose();
        ForceRestoreStandingCollider();
        m_dead = false;
        m_rolling = false;
        m_grounded = false;
        m_currentAttack = 0;
        m_timeSinceAttack = 0f;
        m_attackEndsAt = 0f;
        m_rollCurrentTime = 0f;
        m_jumpInProgress = false;
        m_jumpConsumed = false;
        m_lastGroundedAt = float.NegativeInfinity;
        m_jumpBufferedUntil = float.NegativeInfinity;

        transform.position = position;
        if (m_body2d != null)
        {
            m_body2d.position = position;
            m_body2d.linearVelocity = Vector2.zero;
            m_body2d.angularVelocity = 0f;
        }

        if (m_animator != null)
        {
            m_animator.Rebind();
            m_animator.Update(0f);
            m_animator.SetBool("Grounded", false);
            m_animator.SetBool("WallSlide", false);
            m_animator.SetBool("IdleBlock", false);
            m_animator.SetInteger("AnimState", 0);
        }
    }

    private void CacheStandingCollider()
    {
        m_capsuleCollider = GetComponent<CapsuleCollider2D>();
        m_boxCollider = GetComponent<BoxCollider2D>();
        m_usesCapsuleCollider = m_capsuleCollider != null && m_capsuleCollider.enabled;

        if (m_usesCapsuleCollider)
        {
            m_standingColliderSize = m_capsuleCollider.size;
            m_standingColliderOffset = m_capsuleCollider.offset;
        }
        else if (m_boxCollider != null && m_boxCollider.enabled)
        {
            m_standingColliderSize = m_boxCollider.size;
            m_standingColliderOffset = m_boxCollider.offset;
        }
    }

    private void UseRollingCollider()
    {
        ResumeAnimatorFromCompactPose();
        m_waitingForStand = false;

        Vector2 scale = new Vector2(
            Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x)),
            Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y)));
        Vector2 compactSize = new Vector2(
            Mathf.Min(m_standingColliderSize.x, m_rollColliderWorldSize.x / scale.x),
            Mathf.Min(m_standingColliderSize.y, m_rollColliderWorldSize.y / scale.y));
        Vector2 compactOffset = m_standingColliderOffset;
        float standingBottom = m_standingColliderOffset.y - m_standingColliderSize.y * 0.5f;
        compactOffset.y = standingBottom + compactSize.y * 0.5f;

        SetColliderShape(compactSize, compactOffset);
    }

    private void FinishRoll()
    {
        m_rolling = false;
        m_rollCurrentTime = 0f;
        StopRollTrail();
        if (CanUseStandingCollider())
        {
            RestoreStandingCollider();
            return;
        }

        m_waitingForStand = true;
        m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
        ApplyCompactPose();
    }

    private void BeginRollFeedback()
    {
        if (m_spriteRenderer != null)
            m_spriteRenderer.color = Color.Lerp(m_originalSpriteColor, m_compactTint, 0.45f);
        if (m_audioSource != null && m_rollSfx != null)
            m_audioSource.PlayOneShot(m_rollSfx, m_rollSoundVolume * GameAudio.SfxVolume);
        SpawnRollDust();
        m_nextRollDustAt = Time.time + m_rollDustInterval;
        if (m_rollTrail != null)
        {
            m_rollTrail.Clear();
            m_rollTrail.emitting = true;
        }
    }

    private void UpdateRollFeedback()
    {
        if (Time.time < m_nextRollDustAt) return;
        SpawnRollDust();
        m_nextRollDustAt = Time.time + m_rollDustInterval;
    }

    private void SpawnRollDust()
    {
        if (m_slideDust == null) return;
        Vector3 position = transform.position - Vector3.right * (m_facingDirection * 0.25f);
        Collider2D bodyCollider = m_usesCapsuleCollider ? (Collider2D)m_capsuleCollider : m_boxCollider;
        if (bodyCollider != null) position.y = bodyCollider.bounds.min.y + 0.05f;
        GameObject dust = Instantiate(m_slideDust, position, transform.rotation);
        dust.name = "Roll Dust";
        dust.transform.localScale = new Vector3(m_facingDirection, 1f, 1f);
        Destroy(dust, 2f);
    }

    private void CreateRollTrail()
    {
        GameObject trailObject = new GameObject("Roll Trail");
        trailObject.transform.SetParent(transform, false);
        trailObject.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        m_rollTrail = trailObject.AddComponent<TrailRenderer>();
        m_rollTrail.time = m_rollTrailTime;
        m_rollTrail.startWidth = m_rollTrailWidth;
        m_rollTrail.endWidth = 0.02f;
        m_rollTrail.minVertexDistance = 0.04f;
        m_rollTrail.startColor = new Color(0.72f, 0.88f, 1f, 0.32f);
        m_rollTrail.endColor = new Color(0.72f, 0.88f, 1f, 0f);
        m_rollTrail.textureMode = LineTextureMode.Stretch;
        m_rollTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_rollTrail.receiveShadows = false;
        m_rollTrail.emitting = false;
        if (m_spriteRenderer != null)
        {
            m_rollTrail.sortingLayerID = m_spriteRenderer.sortingLayerID;
            m_rollTrail.sortingOrder = m_spriteRenderer.sortingOrder - 1;
        }
        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            m_rollTrailMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            m_rollTrail.material = m_rollTrailMaterial;
        }
    }

    private void StopRollTrail()
    {
        if (m_rollTrail != null) m_rollTrail.emitting = false;
    }

    private void StopRollFeedback(bool restoreTint)
    {
        StopRollTrail();
        if (restoreTint && m_spriteRenderer != null)
            m_spriteRenderer.color = m_originalSpriteColor;
    }

    private void UpdateCompactMovement(float inputX, bool actionLocked)
    {
        if (actionLocked)
        {
            ResumeAnimatorFromCompactPose();
            m_body2d.linearVelocity = new Vector2(0f, m_body2d.linearVelocity.y);
        }
        else
        {
            ApplyCompactPose();
            if (inputX > 0f)
            {
                m_spriteRenderer.flipX = false;
                m_facingDirection = 1;
            }
            else if (inputX < 0f)
            {
                m_spriteRenderer.flipX = true;
                m_facingDirection = -1;
            }
            m_body2d.linearVelocity = new Vector2(
                inputX * m_speed * m_compactMoveSpeedMultiplier,
                m_body2d.linearVelocity.y);
        }

        m_animator.SetFloat("AirSpeedY", m_body2d.linearVelocity.y);
    }

    private void ApplyCompactPose()
    {
        if (m_compactPoseApplied)
            return;

        m_animator.speed = 1f;
        m_animator.Play("Roll", 0, 0.99f);
        m_animator.Update(0f);
        m_animator.speed = 0f;
        m_compactPoseApplied = true;
    }

    private void ResumeAnimatorFromCompactPose()
    {
        if (m_animator != null)
            m_animator.speed = 1f;
        m_compactPoseApplied = false;
    }

    private void KeepCompactIfStandingIsBlocked()
    {
        if (HasCachedCollider() && !CanUseStandingCollider())
            m_waitingForStand = true;
        else
            RestoreStandingCollider();
    }

    private bool CanUseStandingCollider()
    {
        if (!HasCachedCollider())
            return true;

        Vector2 worldCenter = transform.TransformPoint(m_standingColliderOffset);
        Vector2 scale = new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        Vector2 worldSize = Vector2.Scale(m_standingColliderSize, scale);
        worldSize.x = Mathf.Max(0.01f, worldSize.x - m_standClearanceSkin * 2f);
        worldSize.y = Mathf.Max(0.01f, worldSize.y - m_standClearanceSkin * 2f);
        float angle = transform.eulerAngles.z;

        Collider2D[] overlaps = m_usesCapsuleCollider
            ? Physics2D.OverlapCapsuleAll(worldCenter, worldSize, m_capsuleCollider.direction, angle)
            : Physics2D.OverlapBoxAll(worldCenter, worldSize, angle);

        foreach (Collider2D overlap in overlaps)
        {
            if (overlap == null || overlap.isTrigger || overlap.attachedRigidbody == m_body2d ||
                overlap.transform.IsChildOf(transform) ||
                Physics2D.GetIgnoreLayerCollision(gameObject.layer, overlap.gameObject.layer))
                continue;
            return false;
        }
        return true;
    }

    private void RestoreStandingCollider()
    {
        if (!HasCachedCollider())
            return;
        SetColliderShape(m_standingColliderSize, m_standingColliderOffset);
        m_waitingForStand = false;
        ResumeAnimatorFromCompactPose();
        StopRollFeedback(true);
    }

    private void ForceRestoreStandingCollider()
    {
        if (!HasCachedCollider())
            return;
        SetColliderShape(m_standingColliderSize, m_standingColliderOffset);
        m_waitingForStand = false;
        StopRollFeedback(true);
    }

    private bool HasCachedCollider()
    {
        return m_usesCapsuleCollider ? m_capsuleCollider != null : m_boxCollider != null && m_boxCollider.enabled;
    }

    private void SetColliderShape(Vector2 size, Vector2 offset)
    {
        if (m_usesCapsuleCollider && m_capsuleCollider != null)
        {
            m_capsuleCollider.size = size;
            m_capsuleCollider.offset = offset;
        }
        else if (m_boxCollider != null && m_boxCollider.enabled)
        {
            m_boxCollider.size = size;
            m_boxCollider.offset = offset;
        }
    }

    // Animation Events
    // Called in slide animation.
    void AE_SlideDust()
    {
        Vector3 spawnPosition;

        if (m_facingDirection == 1)
            spawnPosition = m_wallSensorR2.transform.position;
        else
            spawnPosition = m_wallSensorL2.transform.position;

        if (m_slideDust != null)
        {
            // Set correct arrow spawn position
            GameObject dust = Instantiate(m_slideDust, spawnPosition, gameObject.transform.localRotation) as GameObject;
            // Turn arrow in correct direction
            dust.transform.localScale = new Vector3(m_facingDirection, 1, 1);
        }
    }

    private void OnDisable() => StopRollFeedback(true);

    private void OnDestroy()
    {
        if (m_rollTrailMaterial != null)
            Destroy(m_rollTrailMaterial);
    }
}

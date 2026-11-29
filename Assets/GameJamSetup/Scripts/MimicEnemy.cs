using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class MimicEnemy : PatrolEnemy2D
{
    private enum Form { Closed, Opening, Transforming, Active }

    [System.Serializable]
    private class AttackSettings
    {
        public string state;
        [Min(0f)] public float damage = 12f;
        [Tooltip("Maximum expected reach from body center, in world units. Used to START the attack only.")]
        [Min(0.1f)] public float startReach = 1.5f;
        [Tooltip("Mouth/tongue height relative to body collider center.")]
        public float heightOffset = 0.1f;
        [Min(0.01f)] public float hitboxHeight = 0.5f;
        [Range(0f, 1f)] public float damageStartsAt = 0.3f;
        [Range(0f, 1f)] public float damageEndsAt = 0.7f;
        [Min(0.01f)] public float duration = 1f;
    }

    [Header("Chest interaction - E")]
    [SerializeField, Min(0f)] private float interactionRange = 1.5f;
    [SerializeField, Min(0f)] private float openingDamage = 10f;
    [SerializeField, Min(0f)] private float openingHitRange = 1.6f;
    [SerializeField, Min(0.01f)] private float openingDuration = 1f;
    [SerializeField, Min(0.01f)] private float transformationDuration = 1f;
    [Tooltip("Terrain layers for interaction and attacks; characters are excluded automatically.")]
    [SerializeField] private LayerMask terrainLayers = ~0;

    [Header("Animator states - Speed 1, no automatic transitions")]
    [SerializeField] private string chestIdleState = "Mimic_Idle";
    [SerializeField] private string openingState = "Mimic_Opening";
    [SerializeField] private string transformationState = "Mimic_Transformation";
    [SerializeField] private string transformedIdleState = "Mimic_Transformed_Idle";
    [SerializeField] private string transformedWalkState = "Mimic_Transformed_Walk";
    [SerializeField] private string hurtState = "Mimic_Hurt";
    [Tooltip("Optional. If no death animation exists, Hurt plays before removal.")]
    [SerializeField] private string deathState = "Mimic_Death";

    [Header("Attack 1 - Bite")]
    [SerializeField] private AttackSettings bite = new AttackSettings
    {
        state = "Mimic_Attack1", damage = 12f, startReach = 1.3f,
        heightOffset = 0.1f, hitboxHeight = 0.65f
    };

    [Header("Attack 2 - Tongue")]
    [SerializeField] private AttackSettings tongue = new AttackSettings
    {
        state = "Mimic_Attack2", damage = 15f, startReach = 3f,
        heightOffset = 0.1f, hitboxHeight = 0.3f,
        damageStartsAt = 0.25f, damageEndsAt = 0.8f
    };

    private Form form;
    private BoxCollider2D normalBody;
    private float formEndsAt;
    private float combatStartedAt;
    private float hurtTime = 0.35f;
    private float deathTime = 0.5f;
    private int attackFacing = 1;
    private bool preferTongue;
    private bool damageApplied;
    private AttackSettings activeAttack;
    private readonly Dictionary<Sprite, Bounds> frameBounds = new Dictionary<Sprite, Bounds>();

    public override string ArchetypeId => "Mimic";
    public Vector2 InteractionCenter => normalBody != null ? (Vector2)normalBody.bounds.center : (Vector2)transform.position;
    public bool IsTransformed => form == Form.Active;
    public bool CanInteract => enabled && !IsDead && form == Form.Closed &&
        player != null && !player.IsDead &&
        Vector2.Distance(normalBody.bounds.center, PlayerCenter()) <= interactionRange && ClearPath();
    protected override float AttackDuration => activeAttack != null ? activeAttack.duration : bite.duration;
    protected override string AttackAnimation => activeAttack.state;
    protected override float HurtDuration => hurtTime;
    protected override float DeathDuration => deathTime;

    protected override void Start()
    {
        normalBody = GetComponent<BoxCollider2D>();
        if (sprite == null || animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("MimicEnemy needs its Visual SpriteRenderer and Animator controller.", this);
            enabled = false;
            return;
        }
        // Accept the transformation spelling already present in this project's assets.
        if (!HasState(transformationState) && HasState("Mimic_Transforming"))
            transformationState = "Mimic_Transforming";
        if (!HasState(transformedWalkState) && HasState("Mimic_Walk"))
            transformedWalkState = "Mimic_Walk";

        foreach (string name in new[] { chestIdleState, openingState, transformationState,
                     transformedIdleState, transformedWalkState, hurtState, bite.state, tongue.state })
            if (!HasState(name)) Debug.LogWarning("Mimic Animator needs state: " + name, this);

        openingDuration = ClipLength(openingState, openingDuration);
        transformationDuration = ClipLength(transformationState, transformationDuration);
        bite.duration = ClipLength(bite.state, bite.duration);
        tongue.duration = ClipLength(tongue.state, tongue.duration);
        hurtTime = ClipLength(hurtState, hurtTime);
        if (!HasState(deathState)) deathState = hurtState;
        deathTime = ClipLength(deathState, deathTime);
        base.Start();
    }

    protected override void Update()
    {
        if (form == Form.Active) { base.Update(); return; }
        if (player == null) player = FindFirstObjectByType<HeroKnightCombat>();
        if (form == Form.Closed)
        {
            if (!GameSession.InputBlocked && Time.timeScale > 0f && !ChestInteraction.IsClaimed && PressedE() && CanInteract && IsNearestChest()) Interact();
        }
        else if (Time.time >= formEndsAt)
        {
            if (form == Form.Opening)
            {
                if (player != null && !player.IsDead &&
                    Vector2.Distance(normalBody.bounds.center, PlayerCenter()) <= openingHitRange && ClearPath())
                    player.TryTakeDamage(openingDamage, transform.position);
                form = Form.Transforming;
                formEndsAt = Time.time + transformationDuration;
                base.SetAnimation(transformationState);
            }
            else
            {
                form = Form.Active;
                FinishAttack(); // Enter monster idle and allow a brief recovery before attacking.
            }
        }
    }

    public void Interact()
    {
        if (GameSession.InputBlocked || Time.timeScale <= 0f || ChestInteraction.IsClaimed || !CanInteract || !IsNearestChest()) return;
        ChestInteraction.Claim();
        attackFacing = PlayerCenter().x >= transform.position.x ? 1 : -1;
        sprite.flipX = attackFacing < 0;
        form = Form.Opening;
        formEndsAt = Time.time + openingDuration;
        StopHorizontalMovement();
        base.SetAnimation(openingState);
    }

    protected override void FixedUpdate()
    {
        if (form != Form.Active) { StopHorizontalMovement(); return; }
        base.FixedUpdate();
    }

    public void RestoreTransformedForm()
    {
        form = Form.Active;
        FinishAttack();
    }

    // The closed chest and transformation cannot be interrupted by sword damage.
    public override void TakeDamage(float amount)
    {
        if (form == Form.Active) base.TakeDamage(amount);
    }

    protected override bool CanHitPlayer()
    {
        if (player == null || player.IsDead || !ClearPath()) return false;
        int facing = PlayerCenter().x >= transform.position.x ? 1 : -1;
        return PlayerOverlaps(StartBounds(bite, facing)) || PlayerOverlaps(StartBounds(tongue, facing));
    }

    protected override void BeginAttack()
    {
        attackFacing = PlayerCenter().x >= transform.position.x ? 1 : -1;
        bool biteReaches = PlayerOverlaps(StartBounds(bite, attackFacing));
        bool tongueReaches = PlayerOverlaps(StartBounds(tongue, attackFacing));
        activeAttack = tongueReaches && (!biteReaches || preferTongue) ? tongue : bite;
        preferTongue = activeAttack == bite;
        combatStartedAt = Time.time;
        damageApplied = false;
        base.BeginAttack();
    }

    protected override void ApplyAttackHit() { }

    private void LateUpdate()
    {
        if (form != Form.Active || !IsAttacking || activeAttack == null ||
            damageApplied || player == null || player.IsDead) return;
        float progress = (Time.time - combatStartedAt) / activeAttack.duration;
        if (progress < activeAttack.damageStartsAt ||
            progress > Mathf.Max(activeAttack.damageStartsAt, activeAttack.damageEndsAt)) return;
        if (!animator.GetCurrentAnimatorStateInfo(0).IsName(activeAttack.state)) return;
        Bounds area = AnimatedHitBounds(activeAttack);
        if (area.size.x > 0f && area.size.y > 0f && PlayerOverlaps(area) && ClearPath())
            damageApplied = player.TryTakeDamage(activeAttack.damage, transform.position);
    }

    private Bounds StartBounds(AttackSettings attack, int facing)
    {
        Bounds rest = normalBody.bounds;
        return new Bounds(rest.center + new Vector3(facing * attack.startReach * 0.5f, attack.heightOffset),
            new Vector3(attack.startReach, attack.hitboxHeight, 0f));
    }

    private Bounds AnimatedHitBounds(AttackSettings attack)
    {
        Sprite frame = sprite.sprite;
        if (frame == null) return new Bounds();
        if (!frameBounds.TryGetValue(frame, out Bounds local))
        {
            Vector2[] vertices = frame.vertices;
            local = new Bounds(vertices.Length > 0 ? (Vector3)vertices[0] : frame.bounds.center, Vector3.zero);
            foreach (Vector2 vertex in vertices) local.Encapsulate(vertex);
            frameBounds.Add(frame, local);
        }
        Bounds visible = new Bounds(SpritePoint(local.min.x, local.min.y), Vector3.zero);
        visible.Encapsulate(SpritePoint(local.min.x, local.max.y));
        visible.Encapsulate(SpritePoint(local.max.x, local.min.y));
        visible.Encapsulate(SpritePoint(local.max.x, local.max.y));
        Vector3 mouth = normalBody.bounds.center + Vector3.up * attack.heightOffset;
        // Only the FRONT of the animated sprite can bite/strike. Narrow the tongue's vertical band.
        float left = attackFacing > 0 ? mouth.x : visible.min.x;
        float right = attackFacing > 0 ? visible.max.x : mouth.x;
        float bottom = Mathf.Max(visible.min.y, mouth.y - attack.hitboxHeight * 0.5f);
        float top = Mathf.Min(visible.max.y, mouth.y + attack.hitboxHeight * 0.5f);
        return new Bounds(new Vector3((left + right) * 0.5f, (bottom + top) * 0.5f, mouth.z),
            new Vector3(Mathf.Max(0f, right - left), Mathf.Max(0f, top - bottom), 0f));
    }

    private Vector3 SpritePoint(float x, float y) => sprite.transform.TransformPoint(
        new Vector3(sprite.flipX ? -x : x, sprite.flipY ? -y : y, 0f));

    private bool PlayerOverlaps(Bounds bounds)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(bounds.center, bounds.size, 0f))
            if (hit.GetComponentInParent<HeroKnightCombat>() == player) return true;
        return false;
    }

    private Vector2 PlayerCenter()
    {
        Collider2D collider = player.GetComponentInChildren<Collider2D>();
        return collider != null ? (Vector2)collider.bounds.center : (Vector2)player.transform.position + Vector2.up;
    }

    private bool ClearPath()
    {
        if (player == null) return false;
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(normalBody.bounds.center, PlayerCenter(), terrainLayers))
            if (hit.collider != null && !hit.collider.isTrigger &&
                hit.collider.GetComponentInParent<PatrolEnemy2D>() == null &&
                hit.collider.GetComponentInParent<HeroKnightCombat>() == null) return false;
        return true;
    }

    private bool IsNearestChest()
    {
        return ChestInteraction.IsNearest(player, InteractionCenter, GetInstanceID());
    }

    private bool PressedE()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return GameControls.Down(GameAction.Interact);
#else
        return false;
#endif
    }

    protected override void SetAnimation(string animationName)
    {
        switch (animationName)
        {
            case "Idle": animationName = form == Form.Active ? transformedIdleState : chestIdleState; break;
            case "Move": animationName = transformedWalkState; break;
            case "Hurt": animationName = hurtState; break;
            case "Death": animationName = deathState; break;
        }
        base.SetAnimation(animationName);
    }

    private bool HasState(string name) => !string.IsNullOrEmpty(name) &&
        animator.HasState(0, Animator.StringToHash("Base Layer." + name));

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
        if (normalBody == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(normalBody.bounds.center, interactionRange);
        if (!Application.isPlaying || form != Form.Active || !IsAttacking || activeAttack == null || sprite == null) return;
        Gizmos.color = activeAttack == tongue ? Color.magenta : Color.red;
        Bounds area = AnimatedHitBounds(activeAttack);
        Gizmos.DrawWireCube(area.center, area.size);
    }
}

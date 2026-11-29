using UnityEngine;

// Shares patrol, health and player-combat integration with the other ground enemies.
// Attach this component instead of PatrolEnemy2D, never alongside it.
public class MushroomEnemy : PatrolEnemy2D
{
    private WhiteHitFlash2D whiteHitFlash;
    [System.Serializable]
    private class AttackSettings
    {
        public string animationState;
        [Min(0f)] public float damage = 10f;
        [Tooltip("Seconds after the animation starts when damage is checked.")]
        [Min(0f)] public float hitTime = 0.3f;
        [Tooltip("Fallback duration. Matching animation clip length is used at startup.")]
        [Min(0.01f)] public float duration = 0.75f;
        [Tooltip("World-unit offset from the enemy root. Positive X means forward.")]
        public Vector2 hitboxOffset = new Vector2(0.7f, 0.8f);
        [Tooltip("Width and height in world units, independent of Visual scale.")]
        public Vector2 hitboxSize = new Vector2(1f, 0.8f);
    }

    [Header("Mushroom animation states (Base Layer, Speed 1)")]
    [SerializeField] private string idleState = "Mushroom_Idle";
    [SerializeField] private string moveState = "Mushroom_Move";
    [SerializeField] private string hurtState = "Mushroom_Hurt";
    [SerializeField] private string deathState = "Mushroom_Death";

    [Header("Attack 1 - Punch (yellow box)")]
    [SerializeField] private AttackSettings punch = new AttackSettings
    {
        animationState = "Mushroom_Attack1",
        damage = 10f, hitTime = 0.35f, duration = 0.75f,
        hitboxOffset = new Vector2(0.9f, 0.9f),
        hitboxSize = new Vector2(1.1f, 0.75f)
    };

    [Header("Attack 2 - Bite (magenta box)")]
    [SerializeField] private AttackSettings bite = new AttackSettings
    {
        animationState = "Mushroom_Attack2",
        damage = 15f, hitTime = 0.42f, duration = 0.8333333f,
        hitboxOffset = new Vector2(0.6f, 0.7f),
        hitboxSize = new Vector2(0.8f, 0.65f)
    };

    private AttackSettings activeAttack;
    private bool preferBite;
    private int attackFacing = 1;
    private float mushroomHurtDuration = 0.3333333f;
    private float mushroomDeathDuration = 0.4166667f;

    public override string ArchetypeId => "Mushroom";
    protected override float AttackDuration => activeAttack.duration;
    protected override float AttackHitTime => Mathf.Clamp(activeAttack.hitTime, 0f, activeAttack.duration);
    protected override float HurtDuration => mushroomHurtDuration;
    protected override float DeathDuration => mushroomDeathDuration;
    protected override string AttackAnimation => activeAttack.animationState;

    protected override void Start()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("MushroomEnemy needs an Animator with Mushroom_Enemy assigned on its Visual child.", this);
            enabled = false;
            return;
        }

        punch.duration = GetClipLength(punch.animationState, punch.duration);
        bite.duration = GetClipLength(bite.animationState, bite.duration);
        mushroomHurtDuration = GetClipLength(hurtState, mushroomHurtDuration);
        mushroomDeathDuration = GetClipLength(deathState, mushroomDeathDuration);
        foreach (string name in new[] { idleState, moveState, hurtState, deathState,
                     punch.animationState, bite.animationState })
            if (!animator.HasState(0, Animator.StringToHash("Base Layer." + name)))
                Debug.LogError("Mushroom Animator is missing state: " + name, this);

        base.Start();
    }

    private float GetClipLength(string clipName, float fallback)
    {
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name == clipName)
                return Mathf.Max(0.01f, clip.length);
        return fallback;
    }

    protected override void SetAnimation(string animationName)
    {
        switch (animationName)
        {
            case "Idle": animationName = idleState; break;
            case "Move": animationName = moveState; break;
            case "Hurt": animationName = hurtState; break;
            case "Death": animationName = deathState; break;
        }
        if (animationName == hurtState)
        {
            if (whiteHitFlash == null)
            {
                whiteHitFlash = GetComponent<WhiteHitFlash2D>();
                if (whiteHitFlash == null)
                    whiteHitFlash = gameObject.AddComponent<WhiteHitFlash2D>();
            }
            whiteHitFlash.Flash();
        }
        base.SetAnimation(animationName);
    }

    protected override bool CanHitPlayer()
    {
        if (player == null || player.IsDead || !HasClearPathToPlayer())
            return false;
        int facing = player.transform.position.x >= transform.position.x ? 1 : -1;
        return PlayerInBox(punch, facing) || PlayerInBox(bite, facing);
    }

    protected override void BeginAttack()
    {
        attackFacing = player.transform.position.x >= transform.position.x ? 1 : -1;
        bool punchReaches = PlayerInBox(punch, attackFacing);
        bool biteReaches = PlayerInBox(bite, attackFacing);
        // Alternate when both can reach; otherwise use the attack that reaches.
        activeAttack = biteReaches && (!punchReaches || preferBite) ? bite : punch;
        preferBite = activeAttack == punch;
        base.BeginAttack();
    }

    protected override void ApplyAttackHit()
    {
        if (player != null && !player.IsDead && HasClearPathToPlayer() &&
            PlayerInBox(activeAttack, attackFacing))
            player.TryTakeDamage(activeAttack.damage, transform.position);
    }

    private bool PlayerInBox(AttackSettings attack, int facing)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(BoxCenter(attack, facing), BoxSize(attack), 0f))
            if (hit.GetComponentInParent<HeroKnightCombat>() == player)
                return true;
        return false;
    }

    private Vector2 BoxCenter(AttackSettings attack, int facing)
    {
        return (Vector2)transform.position +
            new Vector2(attack.hitboxOffset.x * facing, attack.hitboxOffset.y);
    }

    private Vector2 BoxSize(AttackSettings attack)
    {
        return new Vector2(Mathf.Max(0.01f, attack.hitboxSize.x),
            Mathf.Max(0.01f, attack.hitboxSize.y));
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        SpriteRenderer visual = GetComponentInChildren<SpriteRenderer>();
        int facing = visual != null && visual.flipX ? -1 : 1;
        DrawHitbox(punch, facing, Color.yellow);
        DrawHitbox(bite, facing, Color.magenta);
    }

    private void DrawHitbox(AttackSettings attack, int facing, Color color)
    {
        if (attack == null) return;
        Gizmos.color = color;
        Gizmos.DrawWireCube(BoxCenter(attack, facing), BoxSize(attack));
    }
}

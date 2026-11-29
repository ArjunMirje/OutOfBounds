using System;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[AddComponentMenu("GameJam/Chest")]
public class Chest : MonoBehaviour
{
    [Serializable]
    private class LootDrop
    {
        public GameObject prefab;
        [Min(1)] public int count = 1;
    }

    [Header("Opening animation - one clip is enough")]
    [SerializeField] private Animator animator;
    [Tooltip("Gold_Opening, Silver_Opening, Bronze_Opening, or Wooden_Opening.")]
    [SerializeField] private AnimationClip openingAnimation;
    [Tooltip("The object the clip was recorded on; normally the object with the Animator.")]
    [SerializeField] private Transform animationRoot;
    [SerializeField, Min(0.01f)] private float openingSpeed = 1f;

    [Header("Interaction - E")]
    [SerializeField, Min(0.1f)] private float interactionRange = 1.5f;
    [Tooltip("Optional. Otherwise use the chest collider's center.")]
    [SerializeField] private Transform interactionPoint;
    [SerializeField] private LayerMask obstructionLayers = ~0;

    [Header("Loot - spawned once after opening finishes")]
    [SerializeField] private LootDrop[] loot = new LootDrop[0];
    [Tooltip("Optional. Otherwise spawn above the chest root using Loot Spawn Offset.")]
    [SerializeField] private Transform lootSpawnPoint;
    [SerializeField] private Vector2 lootSpawnOffset = new Vector2(0f, 1f);
    [SerializeField, Min(0f)] private float lootSpacing = 0.25f;
    [Tooltip("Applied only to loot that already has a Dynamic Rigidbody2D.")]
    [SerializeField] private Vector2 lootImpulse = new Vector2(0.75f, 2.5f);
    [SerializeField] private UnityEvent onOpened = new UnityEvent();

    private enum State { Closed, Opening, Opened }
    private State state;
    private HeroKnightCombat player;
    private Collider2D chestCollider;
    private SpriteRenderer chestSprite;
    private float animationTime;
    private bool animationReady;
    private bool lootDropped;

    public bool IsOpened => state == State.Opened;
    public bool IsOpening => state == State.Opening;
    public Vector2 InteractionCenter => interactionPoint != null ? (Vector2)interactionPoint.position :
        chestCollider != null ? (Vector2)chestCollider.bounds.center :
        chestSprite != null ? (Vector2)chestSprite.bounds.center : (Vector2)transform.position;

    private void Reset() => FindReferences();

    private void Awake()
    {
        FindReferences();
        animationReady = openingAnimation != null && !openingAnimation.empty && animationRoot != null;
        if (!animationReady)
        {
            Debug.LogError("Chest needs a non-empty opening clip. Use GameJam > Setup Chests, or assign Opening Animation.", this);
            enabled = false;
            return;
        }

        // Sample the single clip ourselves so its default Animator state cannot auto-open or reset it.
        if (animator != null) animator.enabled = false;
        SamplePose(0f);
    }

    private void FindReferences()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animationRoot == null) animationRoot = animator != null ? animator.transform : transform;
        chestCollider = GetComponent<Collider2D>();
        chestSprite = GetComponentInChildren<SpriteRenderer>(true);
        if (openingAnimation != null || animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip == null || clip.empty) continue;
            if (clip.name.IndexOf("Opening", StringComparison.OrdinalIgnoreCase) >= 0 ||
                clip.name.EndsWith(" - Open", StringComparison.OrdinalIgnoreCase))
            {
                openingAnimation = clip;
                return;
            }
        }
    }

    private void Update()
    {
        if (state == State.Opening)
        {
            animationTime += Time.deltaTime * Mathf.Max(0.01f, openingSpeed);
            SamplePose(animationTime);
            if (animationTime >= openingAnimation.length) CompleteOpening();
            return;
        }
        if (state != State.Closed || GameSession.InputBlocked || Time.timeScale <= 0f || ChestInteraction.IsClaimed || !ChestInteraction.PressedE()) return;
        if (player == null) player = FindFirstObjectByType<HeroKnightCombat>();
        if (CanInteractWith(player) && ChestInteraction.IsNearest(player, InteractionCenter, GetInstanceID())) Open();
    }

    public bool CanInteractWith(HeroKnightCombat actor)
    {
        if (GameSession.InputBlocked || !isActiveAndEnabled || !animationReady || state != State.Closed || actor == null || !actor.isActiveAndEnabled || actor.IsDead)
            return false;
        Vector2 target = ChestInteraction.PlayerCenter(actor);
        if ((target - InteractionCenter).sqrMagnitude > interactionRange * interactionRange) return false;
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(InteractionCenter, target, obstructionLayers))
        {
            Collider2D obstacle = hit.collider;
            if (obstacle == null || obstacle.isTrigger || obstacle.transform.IsChildOf(transform) ||
                obstacle.GetComponentInParent<HeroKnightCombat>() != null ||
                obstacle.GetComponentInParent<PatrolEnemy2D>() != null) continue;
            return false;
        }
        return true;
    }

    // Also callable by a future interaction UI or a scripted event.
    public void Interact()
    {
        if (Time.timeScale <= 0f || ChestInteraction.IsClaimed) return;
        if (player == null) player = FindFirstObjectByType<HeroKnightCombat>();
        if (CanInteractWith(player) && ChestInteraction.IsNearest(player, InteractionCenter, GetInstanceID())) Open();
    }

    public void Open()
    {
        if (!isActiveAndEnabled || !animationReady || state != State.Closed) return;
        state = State.Opening;
        animationTime = 0f;
        ChestInteraction.Claim();
        SamplePose(0f);
    }

    private void SamplePose(float time)
    {
        // Stay just inside the clip's end even if someone later enables Loop Time.
        float finalTime = Mathf.Max(0f, openingAnimation.length - 0.00001f);
        openingAnimation.SampleAnimation(animationRoot.gameObject, Mathf.Clamp(time, 0f, finalTime));
    }

    private void CompleteOpening()
    {
        state = State.Opened;
        SamplePose(openingAnimation.length);
        if (lootDropped) return;
        lootDropped = true;
        DropLoot();
        onOpened.Invoke();
    }

    private void DropLoot()
    {
        if (loot == null) return;
        int total = 0;
        foreach (LootDrop drop in loot)
            if (drop != null && drop.prefab != null) total += Mathf.Max(1, drop.count);
        Vector3 origin = lootSpawnPoint != null ? lootSpawnPoint.position :
            transform.position + (Vector3)lootSpawnOffset;
        int index = 0;
        for (int entry = 0; entry < loot.Length; entry++)
        {
            LootDrop drop = loot[entry];
            if (drop == null || drop.prefab == null) continue;
            for (int i = 0; i < Mathf.Max(1, drop.count); i++)
            {
                float horizontal = (index++ - (total - 1) * 0.5f) * lootSpacing;
                GameObject item = Instantiate(drop.prefab, origin + Vector3.right * horizontal, Quaternion.identity);
                Rigidbody2D itemBody = item.GetComponent<Rigidbody2D>();
                if (itemBody != null && itemBody.bodyType == RigidbodyType2D.Dynamic)
                    itemBody.AddForce(new Vector2(UnityEngine.Random.Range(-Mathf.Abs(lootImpulse.x), Mathf.Abs(lootImpulse.x)),
                        lootImpulse.y), ForceMode2D.Impulse);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (chestCollider == null) chestCollider = GetComponent<Collider2D>();
        if (chestSprite == null) chestSprite = GetComponentInChildren<SpriteRenderer>(true);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(InteractionCenter, interactionRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(lootSpawnPoint != null ? lootSpawnPoint.position :
            transform.position + (Vector3)lootSpawnOffset, 0.12f);
    }
}

// Real chests and mimics share one E press and one nearest-object decision.
internal static class ChestInteraction
{
    private static int claimedFrame = -1;
    public static bool IsClaimed => claimedFrame == Time.frameCount;
    public static void Claim() => claimedFrame = Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetClaim() => claimedFrame = -1;

    public static Vector2 PlayerCenter(HeroKnightCombat player)
    {
        Collider2D body = player.GetComponent<Collider2D>();
        if (body == null) body = player.GetComponentInChildren<Collider2D>();
        return body != null ? (Vector2)body.bounds.center : (Vector2)player.transform.position + Vector2.up;
    }

    public static bool IsNearest(HeroKnightCombat player, Vector2 center, int instanceId)
    {
        Vector2 target = PlayerCenter(player);
        float distance = (center - target).sqrMagnitude;
        foreach (Chest other in UnityEngine.Object.FindObjectsByType<Chest>(FindObjectsSortMode.None))
            if (other.GetInstanceID() != instanceId && other.CanInteractWith(player) &&
                IsCloser((other.InteractionCenter - target).sqrMagnitude, other.GetInstanceID(), distance, instanceId)) return false;
        foreach (MimicEnemy other in UnityEngine.Object.FindObjectsByType<MimicEnemy>(FindObjectsSortMode.None))
            if (other.GetInstanceID() != instanceId && other.CanInteract &&
                IsCloser((other.InteractionCenter - target).sqrMagnitude, other.GetInstanceID(), distance, instanceId)) return false;
        return true;
    }

    private static bool IsCloser(float candidate, int candidateId, float distance, int instanceId) =>
        Mathf.Approximately(candidate, distance) ? candidateId < instanceId : candidate < distance;

    public static bool PressedE()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (GameControls.Down(GameAction.Interact)) return true;
#endif
        return false;
    }
}

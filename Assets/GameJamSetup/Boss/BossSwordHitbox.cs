using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class BossSwordHitbox : MonoBehaviour
{
    private BlackKnightBoss boss;

    private void Awake()
    {
        boss = GetComponentInParent<BlackKnightBoss>();
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (boss != null)
            boss.TrySwordContact(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (boss != null)
            boss.TrySwordContact(other);
    }
}

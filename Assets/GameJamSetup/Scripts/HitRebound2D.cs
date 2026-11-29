using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class HitRebound2D : MonoBehaviour
{
    [Header("Velocity applied away from the attacker")]
    [SerializeField, Min(0f)] private float horizontalSpeed = 3f;
    [SerializeField, Min(0f)] private float upwardSpeed = 1.5f;
    [SerializeField, Min(0f)] private float controlPause = 0.18f;

    private Rigidbody2D body;
    private float activeUntil;

    public bool IsActive => enabled && Time.time < activeUntil;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
    }

    public void ApplyFrom(Vector2 attackerPosition)
    {
        if (!enabled || body == null || !body.simulated)
            return;

        float direction = transform.position.x >= attackerPosition.x ? 1f : -1f;
        body.linearVelocity = new Vector2(direction * horizontalSpeed, upwardSpeed);
        activeUntil = Time.time + controlPause;
    }
}

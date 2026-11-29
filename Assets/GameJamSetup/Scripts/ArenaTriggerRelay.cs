
using UnityEngine;

public class ArenaTriggerRelay : MonoBehaviour
{
    [SerializeField] private ArenaController arenaController;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (arenaController != null)
            arenaController.TryStartArena(other);
    }
}

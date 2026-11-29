
using UnityEngine;

public class ArenaEnemy : MonoBehaviour
{
    private ArenaController arenaController;
    private bool hasReportedDeath;
    private bool initialized;

    public void Initialize(ArenaController controller)
    {
        if (initialized)
            return;

        arenaController = controller;
        initialized = true;
    }

    // Call this from the enemy's existing death logic.
    public void NotifyDeath()
    {
        if (hasReportedDeath)
            return;

        hasReportedDeath = true;

        if (arenaController != null)
        {
            arenaController.NotifyEnemyDefeated(this);
        }
    }
}

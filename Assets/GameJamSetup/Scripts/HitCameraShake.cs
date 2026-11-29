using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CameraFollow))]
public class HitCameraShake : MonoBehaviour
{
    private CameraFollow cameraFollow;
    private HealthSystem playerHealth;
    private float lastPlayerHealth;

    private readonly Dictionary<PatrolEnemy2D, float> enemyHealth = new();
    private readonly List<PatrolEnemy2D> removedEnemies = new();

    private void Awake()
    {
        cameraFollow = GetComponent<CameraFollow>();
    }

    private void Start()
    {
        playerHealth = FindFirstObjectByType<HealthSystem>();
        if (playerHealth != null)
            lastPlayerHealth = playerHealth.hitPoint;

        foreach (var enemy in FindObjectsByType<PatrolEnemy2D>(FindObjectsSortMode.None))
            enemyHealth[enemy] = enemy.Health;
    }

    private void LateUpdate()
    {
        bool hitLanded = false;

        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<HealthSystem>();
            if (playerHealth != null)
                lastPlayerHealth = playerHealth.hitPoint;
        }
        else
        {
            if (playerHealth.hitPoint < lastPlayerHealth)
                hitLanded = true;

            lastPlayerHealth = playerHealth.hitPoint;
        }

        foreach (var enemy in FindObjectsByType<PatrolEnemy2D>(FindObjectsSortMode.None))
        {
            if (enemyHealth.TryGetValue(enemy, out float previousHealth) &&
                enemy.Health < previousHealth)
                hitLanded = true;

            enemyHealth[enemy] = enemy.Health;
        }

        removedEnemies.Clear();
        foreach (var entry in enemyHealth)
            if (entry.Key == null)
                removedEnemies.Add(entry.Key);

        foreach (var enemy in removedEnemies)
            enemyHealth.Remove(enemy);

        if (hitLanded)
            cameraFollow.ShakeCamera();
    }
}
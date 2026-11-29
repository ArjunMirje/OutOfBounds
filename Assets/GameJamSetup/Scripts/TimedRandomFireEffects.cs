using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class TimedRandomFireEffects : MonoBehaviour
{
    [Header("Small fire animations")]
    [SerializeField] private GameObject[] firePrefabs;
    [SerializeField] private Transform[] spawnPoints;

    [Header("Loop")]
    [SerializeField, Min(0f)] private float firstBurstDelayMin = 1f;
    [SerializeField, Min(0f)] private float firstBurstDelayMax = 5f;
    [SerializeField, Min(0f)] private float hiddenInterval = 15f;
    [SerializeField, Min(1)] private int minimumFiresPerBurst = 2;
    [SerializeField, Min(1)] private int maximumFiresPerBurst = 3;

    [Header("Variation")]
    [SerializeField, Min(0.01f)] private float minimumScale = 0.85f;
    [SerializeField, Min(0.01f)] private float maximumScale = 1.2f;
    [SerializeField, Min(0f)] private float horizontalJitter = 0.35f;
    [SerializeField] private bool randomlyFlip = true;
    [SerializeField] private int sortingOrder = 2;

    private Coroutine loop;

    private void OnEnable()
    {
        if (Application.isPlaying && loop == null)
            loop = StartCoroutine(SpawnLoop());
    }

    private void OnDisable()
    {
        if (loop != null)
            StopCoroutine(loop);
        loop = null;
    }

    private IEnumerator SpawnLoop()
    {
        float firstDelay = Random.Range(Mathf.Min(firstBurstDelayMin, firstBurstDelayMax),
            Mathf.Max(firstBurstDelayMin, firstBurstDelayMax));
        if (firstDelay > 0f)
            yield return new WaitForSeconds(firstDelay);

        while (enabled)
        {
            float longestAnimation = SpawnRandomBurst();
            yield return new WaitForSeconds(longestAnimation + hiddenInterval);
        }
    }

    private float SpawnRandomBurst()
    {
        if (firePrefabs == null || firePrefabs.Length == 0 ||
            spawnPoints == null || spawnPoints.Length == 0)
            return 0f;

        List<int> availablePoints = new List<int>();
        for (int i = 0; i < spawnPoints.Length; i++)
            if (spawnPoints[i] != null)
                availablePoints.Add(i);

        int low = Mathf.Min(minimumFiresPerBurst, maximumFiresPerBurst);
        int high = Mathf.Max(minimumFiresPerBurst, maximumFiresPerBurst);
        int count = Mathf.Min(availablePoints.Count, Random.Range(low, high + 1));
        float longestAnimation = 0f;

        for (int i = 0; i < count; i++)
        {
            int listIndex = Random.Range(0, availablePoints.Count);
            Transform point = spawnPoints[availablePoints[listIndex]];
            availablePoints.RemoveAt(listIndex);

            GameObject prefab = GetRandomPrefab();
            if (prefab == null)
                continue;

            Vector3 position = point.position + Vector3.right * Random.Range(-horizontalJitter, horizontalJitter);
            GameObject fire = Instantiate(prefab, position, Quaternion.identity, transform);
            fire.name = "Ambient Fire - " + prefab.name;
            float scale = Random.Range(Mathf.Min(minimumScale, maximumScale),
                Mathf.Max(minimumScale, maximumScale));
            fire.transform.localScale = Vector3.one * scale;

            foreach (Collider2D fireCollider in fire.GetComponentsInChildren<Collider2D>(true))
                fireCollider.enabled = false;
            foreach (SpriteRenderer renderer in fire.GetComponentsInChildren<SpriteRenderer>(true))
            {
                renderer.sortingOrder = sortingOrder;
                if (randomlyFlip)
                    renderer.flipX = Random.value < 0.5f;
            }

            float lifetime = GetOneAnimationDuration(fire);
            longestAnimation = Mathf.Max(longestAnimation, lifetime);
            Destroy(fire, lifetime);
        }

        return longestAnimation;
    }

    private GameObject GetRandomPrefab()
    {
        for (int attempt = 0; attempt < firePrefabs.Length; attempt++)
        {
            GameObject candidate = firePrefabs[Random.Range(0, firePrefabs.Length)];
            if (candidate != null)
                return candidate;
        }
        return null;
    }

    private static float GetOneAnimationDuration(GameObject fire)
    {
        Animator animator = fire.GetComponentInChildren<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null)
            return 1f;

        float duration = 0.1f;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip != null)
                duration = Mathf.Max(duration, clip.length);
        return duration / Mathf.Max(0.01f, animator.speed);
    }

    private void OnDrawGizmosSelected()
    {
        if (spawnPoints == null)
            return;
        Gizmos.color = new Color(1f, 0.35f, 0.05f, 0.9f);
        foreach (Transform point in spawnPoints)
            if (point != null)
            {
                Gizmos.DrawWireSphere(point.position, 0.22f);
                Gizmos.DrawLine(point.position + Vector3.left * horizontalJitter,
                    point.position + Vector3.right * horizontalJitter);
            }
    }
}

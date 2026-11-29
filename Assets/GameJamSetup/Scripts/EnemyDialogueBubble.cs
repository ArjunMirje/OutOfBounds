using TMPro;
using UnityEngine;

[RequireComponent(typeof(PatrolEnemy2D))]
public class EnemyDialogueBubble : MonoBehaviour
{
    [Header("Dialogue UI")]
    public GameObject dialoguePanel;
    public TMP_Text dialogueText;

    [Header("Random dialogue")]
    [Range(0f, 1f)] public float showChance = 0.3f;
    [Min(0.1f)] public float visibleSeconds = 2.5f;
    public string[] lines = { "Who's there?", "Get them!", "An intruder!" };

    private PatrolEnemy2D enemy;
    private bool wasInRange;
    private float hideAt;

    private void Awake()
    {
        enemy = GetComponent<PatrolEnemy2D>();
        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
    }

    private void Update()
    {
        if (dialoguePanel == null || dialogueText == null)
            return;

        bool inRange = enemy.IsPlayerInDetectionRange && !enemy.IsDead;
        if (!inRange)
        {
            wasInRange = false;
            dialoguePanel.SetActive(false);
            return;
        }

        if (!wasInRange)
        {
            wasInRange = true;
            if (lines != null && lines.Length > 0 && Random.value < showChance)
            {
                dialogueText.text = lines[Random.Range(0, lines.Length)];
                dialoguePanel.SetActive(true);
                hideAt = Time.time + visibleSeconds;
            }
        }

        if (dialoguePanel.activeSelf && Time.time >= hideAt)
            dialoguePanel.SetActive(false);
    }

    private void OnDisable()
    {
        wasInRange = false;
        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
    }
}

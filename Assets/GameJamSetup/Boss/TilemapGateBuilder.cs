
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class TilemapGateBuilder : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Tilemap gateTilemap;
    [SerializeField] private ConversationDialogueTrigger trigger;

    [Header("Building Settings")]
    [SerializeField, Min(0f)]
    private float delayBetweenTiles = 0.1f;

    private struct GateTile
    {
        public Vector3Int position;
        public TileBase tile;

        public GateTile(Vector3Int position, TileBase tile)
        {
            this.position = position;
            this.tile = tile;
        }
    }

    private readonly List<GateTile> savedTiles = new();
    private Coroutine buildRoutine;
    private bool hasStartedBuilding;

    private void Awake()
    {
        if (gateTilemap == null)
            gateTilemap = GetComponent<Tilemap>();

        if (gateTilemap == null)
        {
            Debug.LogError(
                "TilemapGateBuilder needs a Tilemap reference.", this);
            enabled = false;
            return;
        }

        // Remember the wall exactly as painted in the Tile Palette.
        BoundsInt bounds = gateTilemap.cellBounds;

        foreach (Vector3Int position in bounds.allPositionsWithin)
        {
            TileBase tile = gateTilemap.GetTile(position);

            if (tile != null)
                savedTiles.Add(new GateTile(position, tile));
        }

        if (savedTiles.Count == 0)
        {
            Debug.LogError(
                "Paint the gate tiles before running the scene.", this);
            enabled = false;
            return;
        }

        // Start with an invisible, empty wall.
        gateTilemap.ClearAllTiles();
    }

    private void OnEnable()
    {
        if (trigger != null)
            trigger.ConversationCompleted += StartBuilding;
    }

    private void Start()
    {
        if (trigger == null)
        {
            Debug.LogError(
                "Assign the Conversation Dialogue Trigger.", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        if (trigger != null)
            trigger.ConversationCompleted -= StartBuilding;

        if (buildRoutine != null)
        {
            StopCoroutine(buildRoutine);
            buildRoutine = null;
        }
    }

    private void StartBuilding()
    {
        if (hasStartedBuilding)
            return;

        hasStartedBuilding = true;
        buildRoutine = StartCoroutine(BuildGate());
    }


    private IEnumerator BuildGate()
    {
        // Sort from the highest row to the lowest row.
        // Within each row, build from left to right.
        savedTiles.Sort((a, b) =>
        {
            int rowComparison =
                b.position.y.CompareTo(a.position.y);

            if (rowComparison != 0)
                return rowComparison;

            return a.position.x.CompareTo(b.position.x);
        });

        foreach (GateTile gateTile in savedTiles)
        {
            gateTilemap.SetTile(
                gateTile.position,
                gateTile.tile
            );

            if (delayBetweenTiles > 0f)
                yield return new WaitForSeconds(delayBetweenTiles);
            else
                yield return null;
        }

        gateTilemap.RefreshAllTiles();
        buildRoutine = null;
    }

}


using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class ArenaGate : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Tilemap gateTilemap;
    [SerializeField] private TilemapCollider2D gateCollider;

    [Header("Animation")]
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
    private Coroutine animationRoutine;
    private bool isClosed;
    private AudioSource gateAudio;
    private AudioClip tileSound;

    // Used by ArenaController to wait for the gate animation.
    public float MoveDuration =>
        savedTiles.Count * delayBetweenTiles;

    private void Awake()
    {
        if (gateTilemap == null)
            gateTilemap = GetComponent<Tilemap>();

        if (gateTilemap == null)
        {
            Debug.LogError(
                $"ArenaGate '{name}' needs a Tilemap.", this);
            enabled = false;
            return;
        }

        if (gateCollider == null)
            gateCollider = GetComponent<TilemapCollider2D>();

        // Save every painted tile before clearing the gate.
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
                $"ArenaGate '{name}' has no painted tiles.", this);
            enabled = false;
            return;
        }

        // Opening and closing order: one row at a time.
        // Higher Y rows are the top rows in a normal Unity Tilemap.
        savedTiles.Sort((a, b) =>
        {
            int row = b.position.y.CompareTo(a.position.y);

            if (row != 0)
                return row;

            return a.position.x.CompareTo(b.position.x);
        });

        // The gate starts open and empty.
        GameUITheme theme = Resources.Load<GameUITheme>("GameMenuTheme");
        tileSound = theme != null ? theme.gateTileSfx : null;
        if (tileSound != null)
        {
            gateAudio = gameObject.AddComponent<AudioSource>();
            gateAudio.playOnAwake = false;
            gateAudio.spatialBlend = 0f;
            gateAudio.pitch = .65f;
        }
        gateTilemap.ClearAllTiles();
        isClosed = false;

        if (gateCollider != null)
            gateCollider.enabled = true;
    }

    public void CloseGate()
    {
        if (!isClosed)
            StartAnimation(true);
    }

    public void OpenGate()
    {
        if (isClosed)
            StartAnimation(false);
    }

    private void StartAnimation(bool close)
    {
        if (animationRoutine != null)
            StopCoroutine(animationRoutine);

        isClosed = close;
        animationRoutine = StartCoroutine(AnimateGate(close));
    }

    private IEnumerator AnimateGate(bool close)
    {
        if (close)
        {
            // Top to bottom: add tiles in saved order.
            foreach (GateTile tile in savedTiles)
            {
                gateTilemap.SetTile(tile.position, tile.tile);
                if (gateAudio != null) gateAudio.PlayOneShot(tileSound, .18f * GameAudio.SfxVolume);

                if (delayBetweenTiles > 0f)
                    yield return new WaitForSeconds(delayBetweenTiles);
                else
                    yield return null;
            }
        }
        else
        {
            // Bottom to top: remove tiles in reverse order.
            for (int i = savedTiles.Count - 1; i >= 0; i--)
            {
                GateTile tile = savedTiles[i];
                gateTilemap.SetTile(tile.position, null);

                if (delayBetweenTiles > 0f)
                    yield return new WaitForSeconds(delayBetweenTiles);
                else
                    yield return null;
            }
        }

        gateTilemap.RefreshAllTiles();
        animationRoutine = null;
    }
}

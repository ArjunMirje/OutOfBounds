using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class GameSaveData
{
    public int version = 1;
    public string scene = string.Empty;
    public bool hasPlayerPosition;
    public Vector3 playerPosition;
    public int facing = 1;
    public bool hasVitals;
    public float health = 100f;
    public float maxHealth = 100f;
    public float mana = 100f;
    public float maxMana = 100f;
    public List<string> completedEvents = new List<string>();
    public List<string> defeatedEnemies = new List<string>();
    public bool hasCheckpoint;
    public string checkpointScene = string.Empty;
    public string currentCheckpointId = string.Empty;
    public Vector3 checkpointPosition;
    public List<string> activatedCheckpoints = new List<string>();
    public List<SavedScene> scenes = new List<SavedScene>();

    public SavedScene ForScene(string sceneName)
    {
        RepairCollections();
        string safeName = sceneName ?? string.Empty;
        SavedScene saved = scenes.Find(value => value != null && value.name == safeName);
        if (saved != null)
        {
            saved.RepairCollections();
            return saved;
        }
        saved = new SavedScene { name = safeName };
        scenes.Add(saved);
        return saved;
    }

    public void RepairCollections()
    {
        completedEvents ??= new List<string>();
        defeatedEnemies ??= new List<string>();
        activatedCheckpoints ??= new List<string>();
        scenes ??= new List<SavedScene>();
        scenes.RemoveAll(value => value == null);
        foreach (SavedScene savedScene in scenes)
            savedScene.RepairCollections();

        if (facing == 0)
            facing = 1;
        if (!GameSaveStore.IsFinite(playerPosition))
        {
            playerPosition = Vector3.zero;
            hasPlayerPosition = false;
        }
        if (!GameSaveStore.IsFinite(checkpointPosition))
        {
            checkpointPosition = Vector3.zero;
            hasCheckpoint = false;
        }
        if (!float.IsFinite(health) || !float.IsFinite(maxHealth) ||
            !float.IsFinite(mana) || !float.IsFinite(maxMana))
        {
            health = maxHealth = mana = maxMana = 100f;
            hasVitals = false;
        }
    }
}

[Serializable]
public sealed class SavedScene
{
    public string name = string.Empty;
    public List<SavedChest> chests = new List<SavedChest>();
    public List<SavedEnemy> enemies = new List<SavedEnemy>();

    public void RepairCollections()
    {
        chests ??= new List<SavedChest>();
        enemies ??= new List<SavedEnemy>();
        chests.RemoveAll(value => value == null);
        enemies.RemoveAll(value => value == null);
        foreach (SavedChest chest in chests)
            chest.remainingLoot ??= new List<SavedChestLoot>();
    }
}

[Serializable]
public sealed class SavedChest
{
    public string id = string.Empty;
    public bool opened;
    public List<SavedChestLoot> remainingLoot = new List<SavedChestLoot>();
}

[Serializable]
public sealed class SavedChestLoot
{
    public int entry;
    public Vector3 position;
}

[Serializable]
public sealed class SavedEnemy
{
    public string id = string.Empty;
    public float health;
    public Vector3 position;
    public bool transformedMimic;
}

public static class GameSaveStore
{
    private const string SaveFileName = "game-save.json";
    private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

    public static bool TryRead(out GameSaveData save)
    {
        save = new GameSaveData();
        try
        {
            if (!File.Exists(SavePath))
                return false;
            string json = File.ReadAllText(SavePath);
            if (string.IsNullOrWhiteSpace(json))
                return false;
            GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(json);
            if (loaded == null)
                return false;
            loaded.RepairCollections();
            save = loaded;
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("The save file could not be read. A new save will be used. " + error.Message);
            return false;
        }
    }

    public static bool Write(GameSaveData save)
    {
        if (save == null)
            return false;
        try
        {
            save.RepairCollections();
            string directory = Path.GetDirectoryName(SavePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            string temporaryPath = SavePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(save, true));
            if (File.Exists(SavePath))
                File.Delete(SavePath);
            File.Move(temporaryPath, SavePath);
            return true;
        }
        catch (Exception error)
        {
            Debug.LogError("The game could not save progress. " + error.Message);
            return false;
        }
    }

    public static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
}

/// <summary>Legacy run-progress container kept for scene and prefab compatibility.</summary>
public sealed class GameSessionProgress
{
    public readonly List<string> completedEvents = new List<string>();
}

public static class WorldSaveKey
{
    public static string For(Transform target, string category)
    {
        if (target == null)
            return (category ?? string.Empty) + "|missing";
        string path = string.Empty;
        for (Transform current = target; current != null; current = current.parent)
            path = current.name + "[" + current.GetSiblingIndex() + "]/" + path;
        return target.gameObject.scene.path + "|" + category + "|" + path;
    }
}

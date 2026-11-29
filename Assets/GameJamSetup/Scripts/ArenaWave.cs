
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ArenaSpawnEntry
{
    public GameObject enemyPrefab;
    public Transform spawnPoint;

    [Min(1)]
    public int count = 1;
}

[Serializable]
public class ArenaWave
{
    public string waveName = "Wave";
    public List<ArenaSpawnEntry> enemies = new List<ArenaSpawnEntry>();
}

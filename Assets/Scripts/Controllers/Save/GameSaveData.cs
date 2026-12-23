using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PlayerSaveData
{
    public int characterIndex;
    public bool hasPosition;
    public float positionX;
    public float positionY;
    public float positionZ;
    public int currentHealth;
    public int maxHealth;
    public float currentMana;
    public float maxMana;
    public int level;
    public float experience;

    public int reviveCoins;
    public int fullHealthPotions;
    public int fullManaPotions;
    public int damageBoostPotions;
    public int hitboxExpandPotions;
    public int invulnerablePotions;
}

[Serializable]
public class SceneWorldSaveData
{
    public string sceneName;
    public List<string> defeatedEnemyIds = new List<string>();
    public List<string> collectedItemIds = new List<string>();
}

[Serializable]
public class VictoryMapSaveData
{
    public string mapKey;
    public int total;
}

[Serializable]
public class GameSaveData
{
    public string sceneName;
    public int playerCount;
    public PlayerSaveData player1 = new PlayerSaveData();
    public PlayerSaveData player2 = new PlayerSaveData();
    public List<SceneWorldSaveData> worldData = new List<SceneWorldSaveData>();
    public List<VictoryMapSaveData> victoryMaps = new List<VictoryMapSaveData>();
}

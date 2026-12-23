using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameSaveManager
{
    public const string SinglePlayerKey = "Save_SinglePlayer";
    public const string TwoPlayersKey = "Save_TwoPlayers";

    private static GameSaveData activeSave;
    private static bool lifecycleCreated;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSaveState()
    {
        activeSave = null;
        lifecycleCreated = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void EnsureLifecycle()
    {
        if (lifecycleCreated)
        {
            return;
        }

        lifecycleCreated = true;
        new GameObject("GameSaveLifecycle").AddComponent<GameSaveLifecycle>();
    }

    public static bool HasSave(int playerCount)
    {
        return PlayerPrefs.HasKey(GetKey(playerCount));
    }

    public static bool HasSavedPlayer(int playerSlot)
    {
        if (activeSave == null)
        {
            return false;
        }

        return playerSlot == 2
            ? activeSave.player2 != null
            : activeSave.player1 != null;
    }

    public static bool TryLoadSave(int playerCount)
    {
        string key = GetKey(playerCount);
        if (!PlayerPrefs.HasKey(key))
        {
            activeSave = null;
            return false;
        }

        try
        {
            string json = PlayerPrefs.GetString(key);
            GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(json);
            if (loaded != null)
            {
                if (loaded.player1 != null && loaded.player1.currentHealth <= 0)
                {
                    loaded.player1 = null;
                }

                if (loaded.player2 != null && loaded.player2.currentHealth <= 0)
                {
                    loaded.player2 = null;
                }
            }

            if (loaded == null ||
                (playerCount <= 1 && loaded.player1 == null) ||
                (playerCount >= 2 && loaded.player1 == null && loaded.player2 == null))
            {
                activeSave = null;
                return false;
            }

            loaded.playerCount = playerCount;
            loaded.worldData ??= new List<SceneWorldSaveData>();
            EnsureWorldDataList(loaded);
            activeSave = loaded;
            EnsureLifecycle();
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError("Save data is invalid: " + exception.Message);
            activeSave = null;
            return false;
        }
    }

    public static void StartNewGame(int playerCount, int player1CharacterIndex, int player2CharacterIndex)
    {
        DeleteSave(playerCount);
        activeSave = new GameSaveData
        {
            sceneName = SceneManager.GetActiveScene().name,
            playerCount = playerCount,
            player1 = new PlayerSaveData
            {
                characterIndex = player1CharacterIndex,
                level = 1,
                experience = 0f
            },
            player2 = playerCount >= 2
                ? new PlayerSaveData
                {
                    characterIndex = player2CharacterIndex,
                    level = 1,
                    experience = 0f
                }
                : null,
            worldData = new List<SceneWorldSaveData>()
        };
        EnsureLifecycle();
    }

    public static void DeleteSave(int playerCount)
    {
        PlayerPrefs.DeleteKey(GetKey(playerCount));
        PlayerPrefs.Save();

        if (activeSave != null && activeSave.playerCount == playerCount)
        {
            activeSave = null;
        }
    }

    public static void DeletePlayerSave(int playerSlot)
    {
        int playerCount = GameSelectionData.HasSelection
            ? GameSelectionData.PlayerCount
            : (activeSave != null ? activeSave.playerCount : 1);

        if (playerCount <= 1)
        {
            DeleteSave(1);
            return;
        }

        EnsureActiveSave(playerCount);
        if (activeSave == null)
        {
            return;
        }

        if (playerSlot == 2)
        {
            activeSave.player2 = null;
        }
        else
        {
            activeSave.player1 = null;
        }

        if (activeSave.player1 == null && activeSave.player2 == null)
        {
            DeleteSave(2);
            return;
        }

        string json = JsonUtility.ToJson(activeSave);
        PlayerPrefs.SetString(TwoPlayersKey, json);
        PlayerPrefs.Save();
    }

    public static void HandlePlayerDeath(PlayerController player)
    {
        if (player == null)
        {
            return;
        }

        if (GameSelectionData.IsPvpModeActive())
        {
            return;
        }

        int playerCount = GameSelectionData.HasSelection
            ? GameSelectionData.PlayerCount
            : 1;

        if (playerCount <= 1)
        {
            DeleteSave(1);
            return;
        }

        SaveCurrentGame();
        DeletePlayerSave(player.isPlayer1 ? 1 : 2);
    }

    private static void EnsureActiveSave(int playerCount)
    {
        if (activeSave != null)
        {
            return;
        }

        if (!TryLoadSave(playerCount))
        {
            activeSave = null;
        }
    }

    public static void SaveCurrentGame()
    {
        PlayerController[] players = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        bool ignoreDeadPlayers = !GameSelectionData.IsPvpModeActive();
        bool hasLivingPlayer = false;
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && (!ignoreDeadPlayers || !players[i].IsDead))
            {
                hasLivingPlayer = true;
                break;
            }
        }

        if (activeSave == null)
        {
            if (!hasLivingPlayer)
            {
                return;
            }

            int count = GameSelectionData.HasSelection ? GameSelectionData.PlayerCount : 1;
            activeSave = new GameSaveData
            {
                playerCount = count,
                player1 = new PlayerSaveData(),
                player2 = count >= 2 ? new PlayerSaveData() : null,
                worldData = new List<SceneWorldSaveData>()
            };
        }

        string activeScene = SceneManager.GetActiveScene().name;
        activeSave.sceneName = activeScene;
        activeSave.playerCount = GameSelectionData.HasSelection
            ? GameSelectionData.PlayerCount
            : activeSave.playerCount;

        for (int i = 0; i < players.Length; i++)
        {
            PlayerController player = players[i];
            if (player == null || (ignoreDeadPlayers && player.IsDead))
            {
                continue;
            }

            PlayerSaveData data = CapturePlayer(player);
            if (player.isPlayer1)
            {
                activeSave.player1 = data;
            }
            else
            {
                activeSave.player2 ??= new PlayerSaveData();
                activeSave.player2 = data;
            }
        }

        EnsureWorldDataList(activeSave);
        string json = JsonUtility.ToJson(activeSave);
        PlayerPrefs.SetString(GetKey(activeSave.playerCount), json);
        PlayerPrefs.Save();
    }

    public static void SaveBeforeSceneChange(string targetSceneName)
    {
        SaveCurrentGame();
        if (activeSave != null)
        {
            activeSave.sceneName = targetSceneName;
            if (activeSave.player1 != null)
            {
                activeSave.player1.hasPosition = false;
            }

            if (activeSave.player2 != null)
            {
                activeSave.player2.hasPosition = false;
            }

            PlayerPrefs.SetString(GetKey(activeSave.playerCount), JsonUtility.ToJson(activeSave));
            PlayerPrefs.Save();
        }
    }

    public static void ApplyPendingStateToPlayer(PlayerController player)
    {
        if (player == null || activeSave == null)
        {
            return;
        }

        PlayerSaveData data = player.isPlayer1 ? activeSave.player1 : activeSave.player2;
        if (data == null)
        {
            return;
        }

        player.ApplySaveState(data);
    }

    public static bool IsEnemyDefeated(string enemyId)
    {
        if (activeSave == null || string.IsNullOrWhiteSpace(enemyId))
        {
            return false;
        }

        string sceneName = SceneManager.GetActiveScene().name;
        SceneWorldSaveData world = GetWorldData(sceneName);
        return world != null && world.defeatedEnemyIds.Contains(enemyId);
    }

    public static List<string> GetDefeatedEnemyIdsForScene(string sceneName)
    {
        if (activeSave == null || string.IsNullOrWhiteSpace(sceneName))
        {
            return new List<string>();
        }

        SceneWorldSaveData world = GetWorldData(sceneName);
        if (world == null || world.defeatedEnemyIds == null)
        {
            return new List<string>();
        }

        return new List<string>(world.defeatedEnemyIds);
    }

    // Chỉ ghi vào bộ nhớ; được lưu xuống đĩa ở lần SaveCurrentGame kế tiếp
    public static void RecordVictoryMapTotal(string mapKey, int total)
    {
        if (activeSave == null) return;

        activeSave.victoryMaps ??= new List<VictoryMapSaveData>();
        if (!activeSave.victoryMaps.Exists(m => m.mapKey == mapKey))
            activeSave.victoryMaps.Add(new VictoryMapSaveData { mapKey = mapKey, total = total });
    }

    public static List<VictoryMapSaveData> GetVictoryMapTotals()
    {
        return activeSave?.victoryMaps ?? new List<VictoryMapSaveData>();
    }

    public static bool IsItemCollected(string itemId)
    {
        if (activeSave == null || string.IsNullOrWhiteSpace(itemId))
        {
            return false;
        }

        SceneWorldSaveData world = GetWorldData(activeSave.sceneName);
        return world != null && world.collectedItemIds.Contains(itemId);
    }

    public static void RecordDefeatedEnemy(string enemyId)
    {
        if (activeSave == null || string.IsNullOrWhiteSpace(enemyId))
        {
            return;
        }

        SceneWorldSaveData world = GetOrCreateWorldData(SceneManager.GetActiveScene().name);
        if (!world.defeatedEnemyIds.Contains(enemyId))
        {
            world.defeatedEnemyIds.Add(enemyId);
            SaveCurrentGame();
        }
    }

    public static void RecordCollectedItem(string itemId)
    {
        if (activeSave == null || string.IsNullOrWhiteSpace(itemId))
        {
            return;
        }

        SceneWorldSaveData world = GetOrCreateWorldData(SceneManager.GetActiveScene().name);
        if (!world.collectedItemIds.Contains(itemId))
        {
            world.collectedItemIds.Add(itemId);
            SaveCurrentGame();
        }
    }

    public static string GetSceneToLoad()
    {
        return activeSave != null && !string.IsNullOrWhiteSpace(activeSave.sceneName)
            ? activeSave.sceneName
            : "SampleScene";
    }

    public static int GetSavedCharacterIndex(int playerSlot)
    {
        if (activeSave == null)
        {
            return playerSlot == 2
                ? GameSelectionData.MineCharacterIndex
                : GameSelectionData.HaneCharacterIndex;
        }

        PlayerSaveData data = playerSlot == 2 ? activeSave.player2 : activeSave.player1;
        return data != null && data.characterIndex > 0
            ? data.characterIndex
            : (playerSlot == 2
                ? GameSelectionData.MineCharacterIndex
                : GameSelectionData.HaneCharacterIndex);
    }

    private static string GetKey(int playerCount)
    {
        return playerCount >= 2 ? TwoPlayersKey : SinglePlayerKey;
    }

    private static PlayerSaveData CapturePlayer(PlayerController player)
    {
        Vector3 position = player.transform.position;
        return new PlayerSaveData
        {
            characterIndex = GameSelectionData.GetCharacterIndex(player.isPlayer1 ? 1 : 2),
            hasPosition = true,
            positionX = position.x,
            positionY = position.y,
            positionZ = position.z,
            currentHealth = player.CurrentHealth,
            maxHealth = player.maxHealth,
            currentMana = player.CurrentMana,
            maxMana = player.MaxMana,
            reviveCoins = player.ReviveCoins,
            fullHealthPotions = player.FullHealthPotions,
            fullManaPotions = player.FullManaPotions,
            damageBoostPotions = player.DamageBoostPotions,
            hitboxExpandPotions = player.HitboxExpandPotions,
            invulnerablePotions = player.InvulnerablePotions
        };
    }

    private static void EnsureWorldDataList(GameSaveData save)
    {
        if (save.worldData == null)
        {
            save.worldData = new List<SceneWorldSaveData>();
        }
    }

    private static SceneWorldSaveData GetWorldData(string sceneName)
    {
        if (activeSave == null || activeSave.worldData == null)
        {
            return null;
        }

        for (int i = 0; i < activeSave.worldData.Count; i++)
        {
            if (activeSave.worldData[i] != null &&
                activeSave.worldData[i].sceneName == sceneName)
            {
                return activeSave.worldData[i];
            }
        }

        return null;
    }

    private static SceneWorldSaveData GetOrCreateWorldData(string sceneName)
    {
        SceneWorldSaveData world = GetWorldData(sceneName);
        if (world != null)
        {
            return world;
        }

        world = new SceneWorldSaveData
        {
            sceneName = sceneName,
            defeatedEnemyIds = new List<string>(),
            collectedItemIds = new List<string>()
        };
        activeSave.worldData.Add(world);
        return world;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (activeSave == null)
        {
            return;
        }

        activeSave.sceneName = scene.name;
    }
}

public sealed class GameSaveLifecycle : MonoBehaviour
{
    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

    private void OnApplicationQuit()
    {
        GameSaveManager.SaveCurrentGame();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            GameSaveManager.SaveCurrentGame();
        }
    }
}

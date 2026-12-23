using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CampaignVictoryTracker : MonoBehaviour
{
    public static CampaignVictoryTracker Instance { get; private set; }

    [Header("Totals Across 3 Maps")]
    public int totalEnemiesAllMaps;
    public int defeatedEnemiesAllMaps;
    public int defeatedSummonedEnemies;

    [Header("Debug")]
    public bool enableDebugLogs = true;

    private readonly HashSet<string> registeredMapKeys = new();
    private readonly HashSet<string> defeatedEnemyIds = new();
    private readonly HashSet<string> defeatedSummonedIds = new();
    private Coroutine pendingRegisterCoroutine;
    private Coroutine pendingVictoryCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoBootstrap()
    {
        EnsureInstance();
    }

    public static CampaignVictoryTracker EnsureInstance()
    {
        if (Instance != null) return Instance;

        CampaignVictoryTracker existing = FindFirstObjectByType<CampaignVictoryTracker>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null)
                existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return existing;
        }

        GameObject go = new GameObject(nameof(CampaignVictoryTracker));
        DontDestroyOnLoad(go);
        return go.AddComponent<CampaignVictoryTracker>();
    }

    public static bool IsCampaignScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName)) return false;
        if (sceneName == "Home Screen") return false;
        if (sceneName == GameSelectionData.PvpArenaSceneName) return false;
        return true;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (enableDebugLogs)
                Debug.Log($"[VictoryTracker] Destroyed duplicate tracker in scene '{gameObject.scene.name}'.");
            Destroy(this); // chỉ xóa component, không xóa nhầm cả GameObject chứa nó
            return;
        }

        Instance = this;
        if (transform.parent != null)
            transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        ScheduleSceneRegistration(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (enableDebugLogs)
            Debug.Log($"[VictoryTracker] Scene loaded: '{scene.name}' | Current total={totalEnemiesAllMaps}, defeated={defeatedEnemiesAllMaps}, summonedDefeated={defeatedSummonedEnemies}");

        // Đổi scene trong lúc đang chờ hiện Victory thì hủy
        if (pendingVictoryCoroutine != null)
        {
            StopCoroutine(pendingVictoryCoroutine);
            pendingVictoryCoroutine = null;
        }

        ScheduleSceneRegistration(scene.name);
    }

    private void ScheduleSceneRegistration(string sceneName)
    {
        if (!IsCampaignScene(sceneName)) return;

        if (pendingRegisterCoroutine != null)
            StopCoroutine(pendingRegisterCoroutine);

        pendingRegisterCoroutine = StartCoroutine(RegisterSceneEnemiesNextFrame(sceneName));
    }

    private IEnumerator RegisterSceneEnemiesNextFrame(string sceneName)
    {
        // Đợi 1 frame để EnemyGroupSpawner.Start() tắt quái đặt tay và spawn xong quái thật
        yield return null;
        pendingRegisterCoroutine = null;

        if (!IsCampaignScene(sceneName) || SceneManager.GetActiveScene().name != sceneName)
            yield break;

        if (registeredMapKeys.Contains(sceneName))
        {
            if (enableDebugLogs)
                Debug.Log($"[VictoryTracker] Map '{sceneName}' already registered. Skipping recount.");
            yield break;
        }

        HashSet<GameObject> uniqueActiveOriginals = new();
        HashSet<string> originalIdsInScene = new();
        int skippedSummoned = 0;

        TryCollectEnemies(FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None),
            e => e.isSummonedEnemy, sceneName, uniqueActiveOriginals, originalIdsInScene, ref skippedSummoned);
        TryCollectEnemies(FindObjectsByType<EnemyAIMap2>(FindObjectsInactive.Exclude, FindObjectsSortMode.None),
            e => e.isSummonedEnemy, sceneName, uniqueActiveOriginals, originalIdsInScene, ref skippedSummoned);
        TryCollectEnemies(FindObjectsByType<RangedEnemyAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None),
            e => e.isSummonedEnemy, sceneName, uniqueActiveOriginals, originalIdsInScene, ref skippedSummoned);
        TryCollectEnemies(FindObjectsByType<WizardHellAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None),
            e => e.isSummonedEnemy, sceneName, uniqueActiveOriginals, originalIdsInScene, ref skippedSummoned);

        int count = uniqueActiveOriginals.Count;

        // Nếu vào qua Load Game, cộng bù & đánh dấu sẵn các quái đã bị hạ lưu trong Save của màn này
        List<string> savedDefeatedIds = GameSaveManager.GetDefeatedEnemyIdsForScene(sceneName);
        int restoredDefeatedCount = 0;
        for (int i = 0; i < savedDefeatedIds.Count; i++)
        {
            string savedId = savedDefeatedIds[i];
            if (string.IsNullOrWhiteSpace(savedId)) continue;

            if (originalIdsInScene.Add(savedId))
                count++;

            if (defeatedEnemyIds.Add(savedId))
            {
                defeatedEnemiesAllMaps++;
                restoredDefeatedCount++;
            }
        }

        RegisterMapEnemies(sceneName, count);

        if (enableDebugLogs)
        {
            Debug.Log($"[VictoryTracker] Scan '{sceneName}': activeOriginals={uniqueActiveOriginals.Count}, restoredDefeatedFromSave={restoredDefeatedCount}, skippedSummoned={skippedSummoned} => totalAllMaps={totalEnemiesAllMaps}, defeatedAllMaps={defeatedEnemiesAllMaps}");
        }
    }

    private static void TryCollectEnemies<T>(
        T[] enemies,
        System.Func<T, bool> isSummonedGetter,
        string sceneName,
        HashSet<GameObject> uniqueActiveOriginals,
        HashSet<string> originalIdsInScene,
        ref int skippedSummoned) where T : Component
    {
        for (int i = 0; i < enemies.Length; i++)
        {
            T enemy = enemies[i];
            if (enemy == null || enemy.gameObject.scene.name != sceneName) continue;

            if (isSummonedGetter(enemy))
            {
                skippedSummoned++;
                continue;
            }

            if (uniqueActiveOriginals.Add(enemy.gameObject))
            {
                originalIdsInScene.Add(VictoryTrackingHelper.BuildEnemyId(enemy, isSummoned: false));
            }
        }
    }

    public void RegisterMapEnemies(string mapKey, int count)
    {
        if (string.IsNullOrWhiteSpace(mapKey)) return;

        if (registeredMapKeys.Add(mapKey))
        {
            int added = Mathf.Max(0, count);
            totalEnemiesAllMaps += added;
            GameSaveManager.RecordVictoryMapTotal(mapKey, added);

            if (enableDebugLogs)
                Debug.Log($"[VictoryTracker] RegisterMapEnemies('{mapKey}', {added}) => totalEnemiesAllMaps={totalEnemiesAllMaps}");
        }
        else if (enableDebugLogs)
        {
            Debug.Log($"[VictoryTracker] RegisterMapEnemies('{mapKey}') ignored (duplicate mapKey).");
        }
    }

    public void RegisterEnemyDefeated(string enemyUniqueId, bool countTowardTotalIfSummoned = false)
    {
        RegisterEnemyDefeated(enemyUniqueId, countTowardTotalIfSummoned, isSummoned: false);
    }

    public void RegisterEnemyDefeated(string enemyUniqueId, bool countTowardTotalIfSummoned, bool isSummoned)
    {
        if (string.IsNullOrWhiteSpace(enemyUniqueId)) return;

        if (isSummoned && !countTowardTotalIfSummoned)
        {
            if (!defeatedSummonedIds.Add(enemyUniqueId)) return;
            defeatedSummonedEnemies++;

            if (enableDebugLogs)
                Debug.Log($"[VictoryTracker] Summoned defeated: '{enemyUniqueId}' | total={totalEnemiesAllMaps}, defeated={defeatedEnemiesAllMaps}, summonedDefeated={defeatedSummonedEnemies}");
            return;
        }

        if (!defeatedEnemyIds.Add(enemyUniqueId)) return;

        defeatedEnemiesAllMaps++;
        if (!countTowardTotalIfSummoned && registeredMapKeys.Count > 0 && defeatedEnemiesAllMaps > totalEnemiesAllMaps)
            Debug.LogWarning($"[VictoryTracker] defeated > total: '{enemyUniqueId}' chưa được đếm lúc đăng ký map.");
        if (countTowardTotalIfSummoned && defeatedEnemiesAllMaps > totalEnemiesAllMaps)
            totalEnemiesAllMaps = defeatedEnemiesAllMaps;

        if (enableDebugLogs)
            Debug.Log($"[VictoryTracker] Enemy defeated: '{enemyUniqueId}' (summoned={isSummoned}) | total={totalEnemiesAllMaps}, defeated={defeatedEnemiesAllMaps}, summonedDefeated={defeatedSummonedEnemies}");
    }

    // Load Game: xóa số của phiên trước rồi dựng lại từ save (không mất số Map 1/2)
    public void RestoreFromSave()
    {
        ResetCampaign();

        foreach (VictoryMapSaveData map in GameSaveManager.GetVictoryMapTotals())
        {
            if (map == null || !registeredMapKeys.Add(map.mapKey)) continue;

            totalEnemiesAllMaps += map.total;
            foreach (string id in GameSaveManager.GetDefeatedEnemyIdsForScene(map.mapKey))
            {
                if (defeatedEnemyIds.Add(id))
                    defeatedEnemiesAllMaps++;
            }
        }

        if (enableDebugLogs)
            Debug.Log($"[VictoryTracker] Restored from save: total={totalEnemiesAllMaps}, defeated={defeatedEnemiesAllMaps}");
    }

    public bool IsVictoryPending => pendingVictoryCoroutine != null;

    public void ScheduleVictoryUI(float delay)
    {
        if (GameOverScreen.IsShowing) return; // đã thua thì không hiện Victory chồng lên

        if (pendingVictoryCoroutine != null)
            StopCoroutine(pendingVictoryCoroutine);

        pendingVictoryCoroutine = StartCoroutine(ShowVictoryAfterDelay(delay));
    }

    private IEnumerator ShowVictoryAfterDelay(float delay)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delay));
        pendingVictoryCoroutine = null;

        VictoryCanvasUI victoryUI = FindFirstObjectByType<VictoryCanvasUI>(FindObjectsInactive.Include);
        if (victoryUI != null)
        {
            victoryUI.ShowVictory();
        }
        else
        {
            Debug.LogError("[VictoryTracker] Could not find VictoryCanvasUI in the active scene (even inactive)!");
        }
    }

    public void ResetCampaign()
    {
        if (pendingRegisterCoroutine != null)
        {
            StopCoroutine(pendingRegisterCoroutine);
            pendingRegisterCoroutine = null;
        }
        if (pendingVictoryCoroutine != null)
        {
            StopCoroutine(pendingVictoryCoroutine);
            pendingVictoryCoroutine = null;
        }

        totalEnemiesAllMaps = 0;
        defeatedEnemiesAllMaps = 0;
        defeatedSummonedEnemies = 0;
        registeredMapKeys.Clear();
        defeatedEnemyIds.Clear();
        defeatedSummonedIds.Clear();

        if (enableDebugLogs)
            Debug.Log("[VictoryTracker] Campaign reset to 0.");
    }
}

public static class VictoryTrackingHelper
{
    // Gọi ở Start() của quái gốc. Trả về false nếu save ghi là quái này đã bị hạ.
    public static bool InitSaveIdentity(Component owner)
    {
        EnemySaveIdentity identity = owner.GetComponent<EnemySaveIdentity>();
        if (identity == null)
            identity = owner.gameObject.AddComponent<EnemySaveIdentity>();

        identity.EnsureId();
        return !GameSaveManager.IsEnemyDefeated(identity.EnemyId);
    }

    public static void RecordDefeatInSave(Component owner)
    {
        GameSaveManager.RecordDefeatedEnemy(BuildEnemyId(owner, isSummoned: false));
    }

    public static string BuildEnemyId(Component owner, bool isSummoned)
    {
        if (owner == null) return string.Empty;

        if (!isSummoned)
        {
            EnemySaveIdentity saveIdentity = owner.GetComponent<EnemySaveIdentity>();
            if (saveIdentity != null)
            {
                saveIdentity.EnsureId();
                if (!string.IsNullOrWhiteSpace(saveIdentity.EnemyId))
                    return saveIdentity.EnemyId;
            }
        }

        return $"{owner.gameObject.scene.name}/inst_{owner.gameObject.GetInstanceID()}";
    }

    public static void NotifyDefeated(
        Component owner,
        ref bool alreadyCounted,
        bool countAsTotalIfSummoned = false,
        bool isSummoned = false)
    {
        if (alreadyCounted || owner == null) return;
        alreadyCounted = true;

        if (!CampaignVictoryTracker.IsCampaignScene(owner.gameObject.scene.name))
            return;

        CampaignVictoryTracker tracker = CampaignVictoryTracker.EnsureInstance();
        string id = BuildEnemyId(owner, isSummoned);
        tracker.RegisterEnemyDefeated(id, countAsTotalIfSummoned, isSummoned);
    }
}
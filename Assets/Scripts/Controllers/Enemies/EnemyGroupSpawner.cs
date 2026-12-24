using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class EnemyGroupSpawner : MonoBehaviour
{
    [Serializable]
    public class EnemySpawnEntry
    {
        public string label;
        public GameObject prefab;
        [Min(0)] public int count = 1;

        [Header("Optional Overrides (leave null to keep prefab values)")]
        public LootTable lootTableOverride;
        public bool overrideDifficultyForTest = false;
        public PvEDifficulty testDifficulty = PvEDifficulty.Easy;
    }

    [Header("Patrol Bounds")]
    public Transform pointA;
    public Transform pointB;

    [Header("Spawn Layout")]
    public List<EnemySpawnEntry> entries = new List<EnemySpawnEntry>();
    
    [Tooltip("Khoảng cách giữa các con quái khi rải theo trục X từ PointA tới PointB.")]
    [Min(0.1f)] public float spacing = 1.6f;
    [Tooltip("Nếu bật: chia đều tất cả quái trong khoảng [PointA, PointB] thay vì dùng spacing cố định.")]
    public bool distributeEvenly = false;
    [Tooltip("Nếu bật: spawn ngay khi vào scene (Awake/Start).")]
    public bool spawnOnStart = true;
    [Tooltip("Nhóm con quái spawn ra vào dưới object này (nếu null sẽ dùng chính transform này).")]
    public Transform spawnedParent;
    [Tooltip("Tự tắt các object quái đang đặt tay sẵn bên trong cụm để tránh trùng.")]
    public bool disableManualChildrenOnStart = true;

    [Header("Gizmos")]
    public bool drawGizmos = true;

    private readonly List<GameObject> spawnedEnemies = new List<GameObject>();

    private void Start()
    {
        if (disableManualChildrenOnStart)
        {
            DisableManualEnemyChildren();
        }

        if (spawnOnStart)
        {
            SpawnAll();
        }
    }

    [ContextMenu("Spawn All Now")]
    public void SpawnAll()
    {
        ClearSpawned();

        if (pointA == null || pointB == null)
        {
            Debug.LogWarning($"[{name}] EnemyGroupSpawner thiếu PointA hoặc PointB.", this);
            return;
        }

        List<EnemySpawnEntry> queue = new List<EnemySpawnEntry>();
        for (int i = 0; i < entries.Count; i++)
        {
            EnemySpawnEntry entry = entries[i];
            if (entry == null || entry.prefab == null || entry.count <= 0) continue;

            for (int c = 0; c < entry.count; c++)
            {
                queue.Add(entry);
            }
        }

        int total = queue.Count;
        if (total == 0) return;

        Transform parent = spawnedParent != null ? spawnedParent : transform;
        Vector3 posA = pointA.position;
        Vector3 posB = pointB.position;
        float dirX = Mathf.Approximately(posB.x, posA.x) ? 1f : Mathf.Sign(posB.x - posA.x);
        float minX = Mathf.Min(posA.x, posB.x);
        float maxX = Mathf.Max(posA.x, posB.x);
        float span = Mathf.Max(0.01f, maxX - minX);

        for (int i = 0; i < total; i++)
        {
            EnemySpawnEntry entry = queue[i];
            float x;

            if (distributeEvenly)
            {
                float t = total == 1 ? 0.5f : (float)i / (total - 1);
                x = Mathf.Lerp(minX, maxX, t);
            }
            else
            {
                float startX = dirX > 0 ? posA.x : posB.x;
                x = Mathf.Clamp(startX + dirX * i * spacing, minX, maxX);
            }

            float y = Mathf.Lerp(posA.y, posB.y, total == 1 ? 0.5f : (float)i / Mathf.Max(1, total - 1));
            Vector3 spawnPos = new Vector3(x, y, posA.z);

            GameObject instance = Instantiate(entry.prefab, spawnPos, Quaternion.identity, parent);
            instance.name = $"{entry.prefab.name}_{i + 1}";
            instance.SetActive(true);

            EnemySaveIdentity saveIdentity = instance.GetComponent<EnemySaveIdentity>();
            if (saveIdentity == null)
            {
                saveIdentity = instance.AddComponent<EnemySaveIdentity>();
            }
            string stableId =
                SceneManager.GetActiveScene().name + "/" +
                EnemySaveIdentity.BuildHierarchyId(transform).Replace(
                    SceneManager.GetActiveScene().name + "/", string.Empty) +
                "/" + (i + 1);
            saveIdentity.AssignId(stableId);

            EnemyAI ai = instance.GetComponent<EnemyAI>();
            if (ai != null)
            {
                ai.pointA = pointA;
                ai.pointB = pointB;
                ai.ConfigureLootDrop(
                    entry.lootTableOverride,
                    entry.overrideDifficultyForTest,
                    entry.testDifficulty);
            }

            EnemyAIMap2 aiMap2 = instance.GetComponent<EnemyAIMap2>();
            if (aiMap2 != null)
            {
                aiMap2.pointA = pointA;
                aiMap2.pointB = pointB;
                aiMap2.ConfigureLootDrop(
                    entry.lootTableOverride,
                    entry.overrideDifficultyForTest,
                    entry.testDifficulty);
            }

            
            RangedEnemyAI rangedAi = instance.GetComponent<RangedEnemyAI>();
            if (rangedAi != null)
            {
                rangedAi.pointA = pointA;
                rangedAi.pointB = pointB;
                rangedAi.ConfigureLootDrop(
                    entry.lootTableOverride,
                    entry.overrideDifficultyForTest,
                    entry.testDifficulty);
            }

            WizardHellAI wizardHell = instance.GetComponent<WizardHellAI>();
            if (wizardHell != null)
            {
                wizardHell.pointA = pointA;
                wizardHell.pointB = pointB;
                wizardHell.ConfigureLootDrop(
                    entry.lootTableOverride,
                    entry.overrideDifficultyForTest,
                    entry.testDifficulty);
            }

            spawnedEnemies.Add(instance);
        }
    }

    [ContextMenu("Clear Spawned")]
    public void ClearSpawned()
    {
        for (int i = spawnedEnemies.Count - 1; i >= 0; i--)
        {
            if (spawnedEnemies[i] != null)
            {
                if (Application.isPlaying)
                    Destroy(spawnedEnemies[i]);
                else
                    DestroyImmediate(spawnedEnemies[i]);
            }
        }
        spawnedEnemies.Clear();
    }

    private void DisableManualEnemyChildren()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null) continue;
            if (child.GetComponent<EnemyAI>() != null || child.GetComponent<EnemyAIMap2>() != null || child.GetComponent<RangedEnemyAI>() != null || child.GetComponent<WizardHellAI>() != null)
            {
                child.gameObject.SetActive(false);
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos || pointA == null || pointB == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(pointA.position, pointB.position);
        Gizmos.DrawSphere(pointA.position, 0.15f);
        Gizmos.DrawSphere(pointB.position, 0.15f);
    }
}
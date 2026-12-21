using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-difficulty drop rates and relative item weights.
/// </summary>
[Serializable]
public class DifficultyDropConfig
{
    [Header("Overall Drop Chance (0 - 1)")]
    [Range(0f, 1f)]
    public float dropChance = 0.7f;

    [Min(1)]
    public int minDropCount = 1;

    [Min(1)]
    public int maxDropCount = 1;

    [Header("Item Weights")]
    [Min(0f)] public float healthOrbWeight = 35f;
    [Min(0f)] public float manaOrbWeight = 25f;
    [Min(0f)] public float reviveCoinWeight = 10f;
    [Min(0f)] public float fullHealthPotionWeight = 10f;
    [Min(0f)] public float fullManaPotionWeight = 10f;
    [Min(0f)] public float randomPotionWeight = 10f;

    public static DifficultyDropConfig CreateDefaultEasy()
    {
        return new DifficultyDropConfig
        {
            dropChance = 0.75f,
            minDropCount = 1,
            maxDropCount = 1,
            healthOrbWeight = 35f,
            manaOrbWeight = 25f,
            reviveCoinWeight = 12f,
            fullHealthPotionWeight = 10f,
            fullManaPotionWeight = 10f,
            randomPotionWeight = 8f
        };
    }

    public static DifficultyDropConfig CreateDefaultHard()
    {
        return new DifficultyDropConfig
        {
            dropChance = 0.55f,
            minDropCount = 1,
            maxDropCount = 1,
            healthOrbWeight = 30f,
            manaOrbWeight = 25f,
            reviveCoinWeight = 10f,
            fullHealthPotionWeight = 12f,
            fullManaPotionWeight = 11f,
            randomPotionWeight = 12f
        };
    }

    public static DifficultyDropConfig CreateDefaultHell()
    {
        return new DifficultyDropConfig
        {
            dropChance = 0.40f,
            minDropCount = 1,
            maxDropCount = 2,
            healthOrbWeight = 25f,
            manaOrbWeight = 22f,
            reviveCoinWeight = 13f,
            fullHealthPotionWeight = 13f,
            fullManaPotionWeight = 12f,
            randomPotionWeight = 15f
        };
    }
}

/// <summary>
/// ScriptableObject loot configuration with separate prefab slots and per-difficulty drop chances.
/// </summary>
[CreateAssetMenu(fileName = "LootTable", menuName = "Dungeon Fighter/Loot Table")]
public class LootTable : ScriptableObject
{
    private struct WeightedDropCandidate
    {
        public GameObject prefab;
        public float weight;
        public RandomPotionBuffType forcedBuffType;
    }

    [Header("Instant Pickups (Nhặt ngay)")]
    [SerializeField] private GameObject healthOrbPrefab;
    [SerializeField] private GameObject manaOrbPrefab;
    [SerializeField] private GameObject reviveCoinPrefab;

    [Header("Pocket Potions (Nhặt bỏ túi)")]
    [SerializeField] private GameObject fullHealthPotionPrefab;
    [SerializeField] private GameObject fullManaPotionPrefab;

    [Header("Random Buff Potions (Kéo 1 prefab chung hoặc 3 prefab riêng)")]
    [SerializeField] private GameObject randomPotionPrefab;
    [SerializeField] private GameObject damageBoostPotionPrefab;
    [SerializeField] private GameObject hitboxExpandPotionPrefab;
    [SerializeField] private GameObject invulnerablePotionPrefab;

    [Header("Drop Config by Difficulty")]
    [SerializeField] private DifficultyDropConfig easyConfig = DifficultyDropConfig.CreateDefaultEasy();
    [SerializeField] private DifficultyDropConfig hardConfig = DifficultyDropConfig.CreateDefaultHard();
    [SerializeField] private DifficultyDropConfig hellConfig = DifficultyDropConfig.CreateDefaultHell();

    [Header("Spawn Offset")]
    [SerializeField, Min(0f)] private float spawnOffsetY = 0.35f;
    [SerializeField, Min(0f)] private float horizontalScatter = 0.25f;

    public GameObject HealthOrbPrefab => healthOrbPrefab;
    public GameObject ManaOrbPrefab => manaOrbPrefab;
    public GameObject ReviveCoinPrefab => reviveCoinPrefab;
    public GameObject FullHealthPotionPrefab => fullHealthPotionPrefab;
    public GameObject FullManaPotionPrefab => fullManaPotionPrefab;
    public GameObject RandomPotionPrefab => randomPotionPrefab;
    public GameObject DamageBoostPotionPrefab => damageBoostPotionPrefab;
    public GameObject HitboxExpandPotionPrefab => hitboxExpandPotionPrefab;
    public GameObject InvulnerablePotionPrefab => invulnerablePotionPrefab;

    public DifficultyDropConfig GetConfig(PvEDifficulty difficulty)
    {
        switch (difficulty)
        {
            case PvEDifficulty.Hard:
                return hardConfig ?? DifficultyDropConfig.CreateDefaultHard();
            case PvEDifficulty.Hell:
                return hellConfig ?? DifficultyDropConfig.CreateDefaultHell();
            default:
                return easyConfig ?? DifficultyDropConfig.CreateDefaultEasy();
        }
    }

    public void TryDropLoot(Vector3 origin, PvEDifficulty difficulty)
    {
        if (GameSelectionData.IsPvpModeActive())
        {
            return;
        }

        DifficultyDropConfig config = GetConfig(difficulty);
        if (config == null || config.dropChance <= 0f)
        {
            return;
        }

        if (UnityEngine.Random.value > config.dropChance)
        {
            return;
        }

        List<WeightedDropCandidate> candidates = BuildCandidates(config);
        if (candidates.Count == 0)
        {
            return;
        }

        int minDrops = Mathf.Max(1, config.minDropCount);
        int maxDrops = Mathf.Max(minDrops, config.maxDropCount);
        int dropCount = UnityEngine.Random.Range(minDrops, maxDrops + 1);

        for (int i = 0; i < dropCount; i++)
        {
            if (!TryPickWeightedCandidate(candidates, out WeightedDropCandidate chosen))
            {
                continue;
            }

            Vector3 spawnPos = origin + new Vector3(
                UnityEngine.Random.Range(-horizontalScatter, horizontalScatter),
                spawnOffsetY,
                0f);

            GameObject droppedObject = Instantiate(chosen.prefab, spawnPos, Quaternion.identity);
            if (droppedObject == null)
            {
                continue;
            }

            WorldItemPickup pickup = droppedObject.GetComponent<WorldItemPickup>();
            if (pickup != null)
            {
                pickup.ConfigureBuffIfUnset(chosen.forcedBuffType);
                pickup.LaunchOnSpawn();
            }
        }
    }

    private List<WeightedDropCandidate> BuildCandidates(DifficultyDropConfig config)
    {
        List<WeightedDropCandidate> candidates = new List<WeightedDropCandidate>(6);

        AddCandidateIfValid(candidates, healthOrbPrefab, config.healthOrbWeight);
        AddCandidateIfValid(candidates, manaOrbPrefab, config.manaOrbWeight);
        AddCandidateIfValid(candidates, reviveCoinPrefab, config.reviveCoinWeight);
        AddCandidateIfValid(candidates, fullHealthPotionPrefab, config.fullHealthPotionWeight);
        AddCandidateIfValid(candidates, fullManaPotionPrefab, config.fullManaPotionWeight);

        (GameObject buffPrefab, RandomPotionBuffType buffType) = ResolveRandomBuffPrefab();
        AddCandidateIfValid(candidates, buffPrefab, config.randomPotionWeight, buffType);

        return candidates;
    }

    private static void AddCandidateIfValid(
        List<WeightedDropCandidate> candidates,
        GameObject prefab,
        float weight,
        RandomPotionBuffType forcedBuffType = RandomPotionBuffType.None)
    {
        if (prefab != null && weight > 0f)
        {
            candidates.Add(new WeightedDropCandidate
            {
                prefab = prefab,
                weight = weight,
                forcedBuffType = forcedBuffType
            });
        }
    }

    private (GameObject prefab, RandomPotionBuffType buffType) ResolveRandomBuffPrefab()
    {
        List<(GameObject prefab, RandomPotionBuffType buffType)> specificPrefabs =
            new List<(GameObject, RandomPotionBuffType)>(3);

        if (damageBoostPotionPrefab != null)
            specificPrefabs.Add((damageBoostPotionPrefab, RandomPotionBuffType.DamageBoost));
        if (hitboxExpandPotionPrefab != null)
            specificPrefabs.Add((hitboxExpandPotionPrefab, RandomPotionBuffType.HitboxExpand));
        if (invulnerablePotionPrefab != null)
            specificPrefabs.Add((invulnerablePotionPrefab, RandomPotionBuffType.Invulnerable));

        // Nếu chưa gán randomPotionPrefab thì fallback sang 3 prefab riêng; ngược lại nếu 3 prefab riêng trống thì dùng randomPotionPrefab.
        if (randomPotionPrefab == null)
        {
            if (specificPrefabs.Count > 0)
            {
                return specificPrefabs[UnityEngine.Random.Range(0, specificPrefabs.Count)];
            }

            return (null, RandomPotionBuffType.None);
        }

        if (specificPrefabs.Count == 0)
        {
            return (randomPotionPrefab, RandomPotionBuffType.None);
        }

        // Nếu cả 2 nhóm đều được gán, chọn ngẫu nhiên giữa các prefab riêng đã gán.
        return specificPrefabs[UnityEngine.Random.Range(0, specificPrefabs.Count)];
    }

    private static bool TryPickWeightedCandidate(
        List<WeightedDropCandidate> candidates,
        out WeightedDropCandidate chosen)
    {
        chosen = default;
        float totalWeight = 0f;
        for (int i = 0; i < candidates.Count; i++)
        {
            totalWeight += candidates[i].weight;
        }

        if (totalWeight <= 0f)
        {
            return false;
        }

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float cumulative = 0f;
        for (int i = 0; i < candidates.Count; i++)
        {
            cumulative += candidates[i].weight;
            if (roll <= cumulative)
            {
                chosen = candidates[i];
                return true;
            }
        }

        chosen = candidates[candidates.Count - 1];
        return true;
    }
}

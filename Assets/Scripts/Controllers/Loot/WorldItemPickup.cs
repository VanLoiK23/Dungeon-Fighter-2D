using UnityEngine;

/// <summary>
/// World item pickup with trigger collider, spawn bounce, player magnet pull, and auto-despawn.
/// Supports instant pickups (HP orb, MP orb, Revive coin) and pocket potions.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class WorldItemPickup : MonoBehaviour
{
    [Header("Item Settings")]
    [SerializeField] private WorldItemType itemType = WorldItemType.HealthOrb;
    [Tooltip("Chỉ dùng khi Item Type là RandomBuffPotion. Để None để tự random 1 trong 3 loại buff.")]
    [SerializeField] private RandomPotionBuffType specificBuffType = RandomPotionBuffType.None;
    [SerializeField, Min(1)] private int healAmount = 20;
    [SerializeField, Min(1f)] private float manaAmount = 20f;
    [SerializeField, Min(1)] private int coinAmount = 1;
    [SerializeField, Min(1)] private int potionCount = 1;
    [Tooltip("Chỉ ghi đè thuốc ngẫu nhiên đang giữ nếu bật trên item hoặc trên PlayerController.")]
    [SerializeField] private bool allowOverwriteHeldPotion = false;

    [Header("Spawn Bounce & Grounding")]
    [SerializeField, Min(0f)] private float bounceForceX = 1.8f;
    [SerializeField, Min(0f)] private float bounceForceY = 4.5f;
    [SerializeField, Min(0.1f)] private float bounceGravity = 14f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField, Min(0f)] private float groundStopOffset = 0.15f;

    [Header("Magnet & Lifetime")]
    [SerializeField, Min(0f)] private float pickupDelay = 0.25f;
    [SerializeField, Min(0f)] private float magnetRange = 2.6f;
    [SerializeField, Min(0f)] private float magnetSpeed = 7.5f;
    [SerializeField, Min(0.5f)] private float lifeTime = 15f;
    [SerializeField] private bool enableIdleBob = true;
    [SerializeField, Min(0f)] private float bobAmplitude = 0.06f;
    [SerializeField, Min(0f)] private float bobFrequency = 3.5f;

    private Collider2D pickupCollider;
    private Vector2 velocity;
    private float spawnOriginY;
    private float settledY;
    private float spawnTime;
    private float destroyAtTime;
    private bool isBouncing;
    private bool isCollected;
    private bool hasLaunched;
    private float lastFullNoticeTime = -999f;
    private int resolvedGroundMask;
    private WorldItemSaveIdentity saveIdentity;

    private void Awake()
    {
        saveIdentity = GetComponent<WorldItemSaveIdentity>();
        if (saveIdentity == null)
        {
            saveIdentity = gameObject.AddComponent<WorldItemSaveIdentity>();
        }
        saveIdentity.EnsureId();

        pickupCollider = GetComponent<Collider2D>();
        if (pickupCollider != null)
        {
            pickupCollider.isTrigger = true;
        }

        Rigidbody2D body = GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.linearVelocity = Vector2.zero;
        }

        resolvedGroundMask = groundLayer != 0 ? groundLayer.value : LayerMask.GetMask("Ground");
    }

    private void Start()
    {
        if (!hasLaunched)
        {
            LaunchOnSpawn();
        }
    }

    private void OnDisable()
    {
        CancelInvoke();
        StopAllCoroutines();
    }

    public void LaunchOnSpawn()
    {
        hasLaunched = true;
        isCollected = false;
        spawnTime = Time.time;
        destroyAtTime = spawnTime + Mathf.Max(0.5f, lifeTime);
        spawnOriginY = transform.position.y;
        settledY = spawnOriginY;

        float dirX = Random.Range(-1f, 1f);
        velocity = new Vector2(
            dirX * bounceForceX,
            Random.Range(bounceForceY * 0.8f, bounceForceY));
        isBouncing = bounceForceY > 0f || bounceForceX > 0f;
    }

    public void ConfigureBuffIfUnset(RandomPotionBuffType buffType)
    {
        if (itemType == WorldItemType.RandomBuffPotion &&
            specificBuffType == RandomPotionBuffType.None &&
            buffType != RandomPotionBuffType.None)
        {
            specificBuffType = buffType;
        }
    }

    private void Update()
    {
        if (isCollected)
        {
            return;
        }

        if (Time.time >= destroyAtTime)
        {
            Destroy(gameObject);
            return;
        }

        bool canInteract = Time.time >= spawnTime + pickupDelay;
        if (canInteract && !GameSelectionData.IsPvpModeActive())
        {
            PlayerController magnetTarget = FindNearestEligiblePlayer();
            if (magnetTarget != null)
            {
                isBouncing = false;
                transform.position = Vector3.MoveTowards(
                    transform.position,
                    magnetTarget.transform.position,
                    magnetSpeed * Time.deltaTime);

                if ((magnetTarget.transform.position - transform.position).sqrMagnitude <= 0.16f)
                {
                    TryCollect(magnetTarget);
                }

                return;
            }
        }

        if (isBouncing)
        {
            UpdateBounce();
        }
        else if (enableIdleBob && bobAmplitude > 0f)
        {
            Vector3 pos = transform.position;
            pos.y = settledY + Mathf.Sin((Time.time - spawnTime) * bobFrequency) * bobAmplitude;
            transform.position = pos;
        }
    }

    private void UpdateBounce()
    {
        velocity.y -= bounceGravity * Time.deltaTime;
        Vector3 delta = (Vector3)(velocity * Time.deltaTime);
        Vector3 nextPos = transform.position + delta;

        if (resolvedGroundMask != 0 && Mathf.Abs(delta.x) > 0.0001f)
        {
            RaycastHit2D wallHit = Physics2D.Raycast(
                transform.position,
                Vector2.right * Mathf.Sign(delta.x),
                Mathf.Abs(delta.x) + 0.1f,
                resolvedGroundMask);
            if (wallHit.collider != null && !wallHit.collider.isTrigger)
            {
                velocity.x = -velocity.x * 0.5f;
                nextPos.x = transform.position.x;
            }
        }

        if (velocity.y <= 0f)
        {
            if (resolvedGroundMask != 0)
            {
                float castDistance = Mathf.Abs(delta.y) + groundStopOffset + 0.05f;
                RaycastHit2D groundHit = Physics2D.Raycast(
                    transform.position,
                    Vector2.down,
                    castDistance,
                    resolvedGroundMask);
                if (groundHit.collider != null && !groundHit.collider.isTrigger)
                {
                    nextPos.y = groundHit.point.y + groundStopOffset;
                    FinishBounce(nextPos);
                    return;
                }
            }

            if (nextPos.y <= spawnOriginY)
            {
                nextPos.y = spawnOriginY;
                FinishBounce(nextPos);
                return;
            }
        }

        transform.position = nextPos;
    }

    private void FinishBounce(Vector3 landedPosition)
    {
        transform.position = landedPosition;
        settledY = landedPosition.y;
        velocity = Vector2.zero;
        isBouncing = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleTriggerCandidate(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        HandleTriggerCandidate(other);
    }

    private void HandleTriggerCandidate(Collider2D other)
    {
        if (isCollected || other == null || Time.time < spawnTime + pickupDelay)
        {
            return;
        }

        if (other.isTrigger || other.GetComponent<HitboxDamage>() != null)
        {
            return;
        }

        PlayerController player = other.GetComponentInParent<PlayerController>();
        TryCollect(player);
    }

    private PlayerController FindNearestEligiblePlayer()
    {
        if (magnetRange <= 0f || magnetSpeed <= 0f)
        {
            return null;
        }

        float maxRangeSqr = magnetRange * magnetRange;
        PlayerController bestPlayer = null;
        float bestDistSqr = maxRangeSqr;

        GameObject[] playerObjects = GameObject.FindGameObjectsWithTag("Player");
        for (int i = 0; i < playerObjects.Length; i++)
        {
            GameObject candidateObj = playerObjects[i];
            if (candidateObj == null || !candidateObj.activeInHierarchy)
            {
                continue;
            }

            PlayerController candidate = candidateObj.GetComponentInParent<PlayerController>();
            if (candidate == null || candidate.IsDead || !CanPlayerCollect(candidate))
            {
                continue;
            }

            float distSqr = (candidate.transform.position - transform.position).sqrMagnitude;
            if (distSqr <= bestDistSqr)
            {
                bestDistSqr = distSqr;
                bestPlayer = candidate;
            }
        }

        if (bestPlayer == null && PlayerController.instance != null && !PlayerController.instance.IsDead)
        {
            PlayerController fallback = PlayerController.instance;
            float distSqr = (fallback.transform.position - transform.position).sqrMagnitude;
            if (distSqr <= maxRangeSqr && CanPlayerCollect(fallback))
            {
                bestPlayer = fallback;
            }
        }

        return bestPlayer;
    }

    private bool CanPlayerCollect(PlayerController player)
    {
        if (player == null || player.IsDead || GameSelectionData.IsPvpModeActive())
        {
            return false;
        }

        if (itemType == WorldItemType.RandomBuffPotion &&
            !allowOverwriteHeldPotion &&
            !player.CanStoreRandomPotion(specificBuffType))
        {
            return false;
        }

        return true;
    }

    private void TryCollect(PlayerController player)
    {
        if (isCollected || player == null || player.IsDead || GameSelectionData.IsPvpModeActive())
        {
            return;
        }

        if (!CanPlayerCollect(player))
        {
            if (itemType == WorldItemType.RandomBuffPotion && Time.time >= lastFullNoticeTime + 1.5f)
            {
                lastFullNoticeTime = Time.time;
                Debug.Log("Ô thuốc ngẫu nhiên đã đầy, không thể nhặt thêm.", this);
            }
            return;
        }

        bool collected = false;
        switch (itemType)
        {
            case WorldItemType.HealthOrb:
                player.RestoreHealth(healAmount);
                collected = true;
                break;

            case WorldItemType.ManaOrb:
                player.RestoreMana(manaAmount);
                collected = true;
                break;

            case WorldItemType.ReviveCoin:
                player.AddReviveCoins(coinAmount);
                collected = true;
                break;

            case WorldItemType.FullHealthPotion:
                player.AddFullHealthPotions(potionCount);
                collected = true;
                break;

            case WorldItemType.FullManaPotion:
                player.AddFullManaPotions(potionCount);
                collected = true;
                break;

            case WorldItemType.RandomBuffPotion:
                RandomPotionBuffType buffToGrant = ResolveBuffToGrant();
                collected = player.TryStoreRandomPotion(buffToGrant, potionCount, allowOverwriteHeldPotion);
                break;
        }

        if (!collected)
        {
            return;
        }

        isCollected = true;
        if (saveIdentity == null)
        {
            saveIdentity = GetComponent<WorldItemSaveIdentity>();
        }
        if (saveIdentity != null)
        {
            saveIdentity.EnsureId();
            GameSaveManager.RecordCollectedItem(saveIdentity.ItemId);
        }

        if (pickupCollider != null)
        {
            pickupCollider.enabled = false;
        }

        Destroy(gameObject);
    }

    private RandomPotionBuffType ResolveBuffToGrant()
    {
        if (specificBuffType != RandomPotionBuffType.None)
        {
            return specificBuffType;
        }

        int roll = Random.Range(1, 4);
        return (RandomPotionBuffType)roll;
    }
}

using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public class RangedEnemyAI : MonoBehaviour
{
    [Header("Stats")]
    public int maxHealth = 50;
    private int currentHealth;
    public int attackDamage = 12;

    [Header("Movement")]
    public float moveSpeed = 2f;
    public float chaseSpeed = 3.5f;

    [Header("Ranged AI")]
    public float detectionRange = 8f;
    public float attackRange = 6f;
    public float preferredDistance = 4f; // Khoảng cách giữ với Player
    public float attackCooldown = 3.0f;
    public float attackWindupDelay = 0.65f; // Fallback nếu không dùng Animation Event
    public bool useAnimationEvent = true;
    private float lastAttackTime = -999f;

    [Header("Projectile")]
    public GameObject firePrefab; 
    public Transform fireSpawnPoint;
    public float fireSpeed = 7f;
    public float fireMaxDistance = 8f;
    public float fireExplosionDestroyDelay = 0.6f;
    public LayerMask groundLayer;

    [Header("Hit Stun")]
    public float hitStunCooldown = 0.3f;
    private float lastHitTime = -999f;

    [Header("Patrol Points")]
    public Transform pointA;
    public Transform pointB;
    private Transform currentTarget;

    private Transform player;
    private PlayerController playerController;
    private Rigidbody2D rb;
    private Animator anim;
    private bool isDead = false;
    private bool isAttacking = false;
    private bool firedInCurrentAttack = false;

    [Header("Health UI")]
    public Canvas healthCanvas;
    public Image healthFill;

    [Header("Loot Drop (PvE Only)")]
    [SerializeField] private LootTable lootTable;
    [SerializeField] private bool overrideDifficultyForTest = false;
    [SerializeField] private PvEDifficulty testDifficulty = PvEDifficulty.Easy;

    // true = quái do Boss triệu hồi: không tính vào tổng, không ghi vào save
    [System.NonSerialized] public bool isSummonedEnemy;
    private bool hasCountedDeath;

    void Start()
    {
        if (!isSummonedEnemy && !VictoryTrackingHelper.InitSaveIdentity(this))
        {
            gameObject.SetActive(false); // đã bị hạ trong save
            return;
        }

        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();

        if (fireSpawnPoint == null)
        {
            Transform childFire = transform.Find("Fire");
            if (childFire != null)
            {
                fireSpawnPoint = childFire;
                if (firePrefab == null) childFire.gameObject.SetActive(false);
            }
        }

        FindNearestPlayer();
        currentTarget = pointB;

        if (healthCanvas != null)
            healthCanvas.enabled = false;
    }

    void Update()
    {
        if (isDead) return;

        FindNearestPlayer();
        if (player == null)
        {
            Patrol();
            return;
        }

        bool isPlayerInBounds = IsPlayerInPatrolBounds();
        float distanceToPlayer = Vector2.Distance(transform.position, player.position);

        if (isAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            anim.SetFloat("Speed", 0f);
            FaceTarget(player.position.x);
        }
        else if (isPlayerInBounds && distanceToPlayer <= attackRange)
        {
            FaceTarget(player.position.x);

            // Nếu quá sát Player thì lùi nhẹ về preferredDistance (nếu còn trong bounds)
            if (distanceToPlayer < preferredDistance * 0.65f)
            {
                float awayDir = transform.position.x < player.position.x ? -1f : 1f;
                float nextX = transform.position.x + awayDir * moveSpeed * Time.deltaTime;
                if (IsXInBounds(nextX))
                {
                    anim.SetFloat("Speed", moveSpeed);
                    rb.linearVelocity = new Vector2(awayDir * moveSpeed, rb.linearVelocity.y);
                }
                else
                {
                    TryStartAttack();
                }
            }
            else
            {
                TryStartAttack();
            }
        }
        else if (isPlayerInBounds && distanceToPlayer <= detectionRange)
        {
            anim.SetFloat("Speed", chaseSpeed);
            MoveTowards(player.position, chaseSpeed);
        }
        else
        {
            Patrol();
        }

        if (healthCanvas != null)
        {
            healthCanvas.transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x), 1f, 1f);
        }
    }

    private bool IsPlayerInPatrolBounds()
    {
        if (pointA == null || pointB == null) return true;
        return IsXInBounds(player.position.x);
    }

    private bool IsXInBounds(float x)
    {
        if (pointA == null || pointB == null) return true;
        float leftBound = Mathf.Min(pointA.position.x, pointB.position.x);
        float rightBound = Mathf.Max(pointA.position.x, pointB.position.x);
        return x >= leftBound && x <= rightBound;
    }

    void Patrol()
    {
        if (isAttacking) return;

        if (pointA == null || pointB == null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            anim.SetFloat("Speed", 0f);
            return;
        }

        anim.SetFloat("Speed", moveSpeed);
        MoveTowards(currentTarget.position, moveSpeed);

        if (Vector2.Distance(transform.position, currentTarget.position) < 0.5f)
        {
            currentTarget = currentTarget == pointA ? pointB : pointA;
        }
    }

    void MoveTowards(Vector2 targetPos, float speed)
    {
        float direction = targetPos.x - transform.position.x;
        rb.linearVelocity = new Vector2(Mathf.Sign(direction) * speed, rb.linearVelocity.y);
        FaceTarget(targetPos.x);
    }

    void FaceTarget(float targetX)
    {
        float direction = targetX - transform.position.x;
        if (Mathf.Abs(direction) < 0.01f) return;

        float sign = direction > 0f ? 1f : -1f;
        transform.localScale = new Vector3(sign * Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
    }

    void TryStartAttack()
    {
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        anim.SetFloat("Speed", 0f);

        if (isAttacking) return;
        if (Time.time < lastAttackTime + attackCooldown) return;

        isAttacking = true;
        firedInCurrentAttack = false;
        lastAttackTime = Time.time;

        anim.ResetTrigger("Attack");
        anim.SetTrigger("Attack");

        CancelInvoke(nameof(FireProjectile));
        CancelInvoke(nameof(FinishAttackState));

        if (!useAnimationEvent)
        {
            Invoke(nameof(FireProjectile), attackWindupDelay);
        }

        // Phòng trường hợp Animation Event bị thiếu trên clip
        Invoke(nameof(FinishAttackState), attackWindupDelay + 0.45f);
    }

    // Gắn hàm này vào Animation Event ở frame cuối clip `attack`
    public void FireProjectile()
    {
        if (isDead || firedInCurrentAttack) return;
        firedInCurrentAttack = true;

        Vector3 spawnPos = fireSpawnPoint != null ? fireSpawnPoint.position : transform.position;
        float dirSign = transform.localScale.x < 0f ? -1f : 1f;

        GameObject projObj = null;
        if (firePrefab != null)
        {
            projObj = Instantiate(firePrefab, spawnPos, Quaternion.identity);
        }
        else if (fireSpawnPoint != null)
        {
            projObj = fireSpawnPoint.gameObject;
            projObj.transform.SetParent(null);
            projObj.transform.position = spawnPos;
            projObj.SetActive(true);
        }

        if (projObj == null)
        {
            FinishAttackState();
            return;
        }

        EnemyFireProjectile proj = projObj.GetComponent<EnemyFireProjectile>();
        if (proj == null) proj = projObj.AddComponent<EnemyFireProjectile>();

        proj.Launch(
            direction: new Vector2(dirSign, 0f),
            speed: fireSpeed,
            maxDistance: fireMaxDistance,
            damage: attackDamage,
            owner: gameObject,
            groundLayer: groundLayer,
            explosionDestroyDelay: fireExplosionDestroyDelay);

        FinishAttackState();
    }

    public void FinishAttackState()
    {
        isAttacking = false;
    }

    void FindNearestPlayer()
    {
        GameObject[] playerObjects = GameObject.FindGameObjectsWithTag("Player");
        float closestDistanceSqr = float.MaxValue;
        Transform closestTransform = null;
        PlayerController closestController = null;

        for (int i = 0; i < playerObjects.Length; i++)
        {
            GameObject candidate = playerObjects[i];
            if (candidate == null || !candidate.activeInHierarchy) continue;

            float distSqr = (candidate.transform.position - transform.position).sqrMagnitude;
            if (distSqr < closestDistanceSqr)
            {
                closestDistanceSqr = distSqr;
                closestTransform = candidate.transform;
                closestController = candidate.GetComponent<PlayerController>();
            }
        }

        player = closestTransform;
        playerController = closestController;
    }

    public void TakeDamage(int damage, GameObject source)
    {
        if (isDead) return;

        currentHealth -= damage;

        if (Time.time >= lastHitTime + hitStunCooldown)
        {
            lastHitTime = Time.time;
            anim.ResetTrigger("Hit");
            anim.SetTrigger("Hit");

            CancelInvoke(nameof(FireProjectile));
            CancelInvoke(nameof(FinishAttackState));
            isAttacking = false;
        }

        if (healthFill != null)
            healthFill.fillAmount = (float)currentHealth / maxHealth;

        if (healthCanvas != null && currentHealth < maxHealth)
            healthCanvas.enabled = true;

        if (source != null)
        {
            float knockbackDir = transform.position.x < source.transform.position.x ? -1f : 1f;
            rb.linearVelocity = new Vector2(knockbackDir * 4f, 5f);
        }

        if (currentHealth <= 0)
            Die();
    }

    void OnDisable()
    {
        CancelInvoke();
        StopAllCoroutines();
    }

    void Die()
    {
        if (isDead) return;

        isDead = true;
        VictoryTrackingHelper.NotifyDefeated(this, ref hasCountedDeath, isSummoned: isSummonedEnemy);
        if (!isSummonedEnemy) VictoryTrackingHelper.RecordDefeatInSave(this);
        CancelInvoke();
        isAttacking = false;

        if (anim != null) anim.SetBool("isDead", true);
        if (rb != null) rb.linearVelocity = Vector2.zero;

        Collider2D enemyCollider = GetComponent<Collider2D>();
        if (enemyCollider != null) enemyCollider.enabled = false;

        if (healthCanvas != null) healthCanvas.enabled = false;

        if (lootTable != null && !GameSelectionData.IsPvpModeActive())
        {
            PvEDifficulty difficulty = overrideDifficultyForTest ? testDifficulty : GameSelectionData.Difficulty;
            lootTable.TryDropLoot(transform.position, difficulty);
        }

        this.enabled = false;
        Destroy(gameObject, 3f);
    }

    public void ConfigureLootDrop(LootTable overrideTable, bool overrideDiff, PvEDifficulty diff)
    {
        if (overrideTable != null) lootTable = overrideTable;
        overrideDifficultyForTest = overrideDiff;
        testDifficulty = diff;
    }
}
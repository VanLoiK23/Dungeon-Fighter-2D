using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public class EnemyAI : MonoBehaviour
{
    [Header("Stats")]
    public int maxHealth = 50;
    private int currentHealth;
    public int attackDamage = 10;

    [Header("Movement")]
    public float moveSpeed = 2f;
    public float chaseSpeed = 4f;

    [Header("AI Ranges")]
    public float detectionRange = 6f; // Tầm nhìn thấy Player
    public float attackRange = 1.5f;  // Tầm vung tay đánh Player
    public float attackCooldown = 3.0f;
    public float attackWindupDelay = 0.65f; // Thời gian chờ để khớp lúc vung tay chém xuống
    private float lastAttackTime = -999f;

    [Header("Hit Stun")]
    public float hitStunCooldown = 0.3f; // Chống spam trigger Hit liên tục làm đơ animation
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

    [Header("Health UI")]
    public Canvas healthCanvas; // Kéo EnemyHealthCanvas vào đây
    public Image healthFill;

    [Header("Loot Drop (PvE Only)")]
    [SerializeField] private LootTable lootTable;
    [SerializeField] private bool overrideDifficultyForTest = false;
    [SerializeField] private PvEDifficulty testDifficulty = PvEDifficulty.Easy;

    [System.Serializable]
    public struct AttackComboStep
    {
        public string triggerName;     // VD: "Attack1", "Attack2", "Attack3" (hoặc để trống dùng "Attack")
        public int damage;             // Dame riêng của đòn này
        public float windupDelay;      // Delay nếu không dùng Animation Event
        public float rangeMultiplier;  // Hệ số tầm đánh (VD: 1f, 1.25f)
    }

    [Header("Combo Attacks")]
    public AttackComboStep[] comboSteps;
    public bool useAnimationEventForCombo = false;
    private int comboIndex = 0;
    private int activeAttackDamage = 10;
    private float activeAttackRange = 1.5f;
    private EnemySaveIdentity saveIdentity;

    void Start()
    {
        saveIdentity = GetComponent<EnemySaveIdentity>();
        if (saveIdentity == null)
        {
            saveIdentity = gameObject.AddComponent<EnemySaveIdentity>();
        }
        saveIdentity.EnsureId();
        if (GameSaveManager.IsEnemyDefeated(saveIdentity.EnemyId))
        {
            gameObject.SetActive(false);
            return;
        }

        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();

        // Tự động tìm Player qua Tag
        FindNearestPlayer();

        currentTarget = pointB;

        if (healthCanvas != null)
        {
            healthCanvas.enabled = false;
        }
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

        float distanceToPlayer = Vector2.Distance(transform.position, player.position);

        // Kiểm tra giới hạn khu vực giữa PointA và PointB
        float leftBound = Mathf.Min(pointA.position.x, pointB.position.x);
        float rightBound = Mathf.Max(pointA.position.x, pointB.position.x);
        bool isPlayerInBounds = player.position.x >= leftBound && player.position.x <= rightBound;

        if (distanceToPlayer <= attackRange && isPlayerInBounds)
        {
            AttackPlayer();
        }
        else if (distanceToPlayer <= detectionRange && isPlayerInBounds)
        {
            ChasePlayer();
        }
        else
        {
            Patrol();
        }

        if (healthCanvas != null)
        {
            healthCanvas.transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x), 1, 1);
        }
    }

    void Patrol()
    {
        if (pointA == null || pointB == null) return;
        if (isAttacking) return;

        anim.SetFloat("Speed", moveSpeed);
        MoveTowards(currentTarget.position, moveSpeed);

        if (Vector2.Distance(transform.position, currentTarget.position) < 0.5f)
        {
            currentTarget = currentTarget == pointA ? pointB : pointA;
        }
    }

    void ChasePlayer()
    {
        if (isAttacking) return;

        anim.SetFloat("Speed", chaseSpeed);
        MoveTowards(player.position, chaseSpeed);
    }

    void MoveTowards(Vector2 targetPos, float speed)
    {
        float direction = targetPos.x - transform.position.x;
        rb.linearVelocity = new Vector2(Mathf.Sign(direction) * speed, rb.linearVelocity.y);

        if (direction > 0)
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        else if (direction < 0)
            transform.localScale = new Vector3(-Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
    }

void AttackPlayer()
{
    rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
    anim.SetFloat("Speed", 0);

    if (isAttacking) return;

    if (Time.time >= lastAttackTime + attackCooldown)
    {
        isAttacking = true;
        lastAttackTime = Time.time;

        if (comboSteps != null && comboSteps.Length > 0)
        {
            AttackComboStep step = comboSteps[comboIndex % comboSteps.Length];
            comboIndex = (comboIndex + 1) % comboSteps.Length;

            activeAttackDamage = step.damage;
            activeAttackRange = attackRange * (step.rangeMultiplier > 0f ? step.rangeMultiplier : 1f);

            string trigger = string.IsNullOrEmpty(step.triggerName) ? "Attack" : step.triggerName;
            anim.ResetTrigger(trigger);
            anim.SetTrigger(trigger);

            if (!useAnimationEventForCombo)
            {
                float delay = step.windupDelay > 0f ? step.windupDelay : attackWindupDelay;
                CancelInvoke(nameof(DealDamageToPlayer));
                Invoke(nameof(DealDamageToPlayer), delay);
            }
        }
        else
        {
            activeAttackDamage = attackDamage;
            activeAttackRange = attackRange;

            anim.ResetTrigger("Attack");
            anim.SetTrigger("Attack");

            CancelInvoke(nameof(DealDamageToPlayer));
            Invoke(nameof(DealDamageToPlayer), attackWindupDelay);
        }
    }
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

    void DealDamageToPlayer()
    {
        if (isDead || player == null)
        {
            isAttacking = false;
            return;
        }

        // Kiểm tra lại xem lúc vung dao xuống, Player có né chạy đi chỗ khác chưa
        float distance = Vector2.Distance(transform.position, player.position);
        if (distance <= attackRange)
        {
            PlayerController targetController = playerController != null
                ? playerController
                : player.GetComponent<PlayerController>();
            if (targetController == null) targetController = PlayerController.instance;

            if (targetController != null)
            {
                targetController.TakeDamage(activeAttackDamage, gameObject);
            }
        }

        isAttacking = false;
    }

    public void TakeDamage(int damage, GameObject source)
    {
        if (isDead) return;

        currentHealth -= damage;

        // Chống spam trigger Hit làm ngắt animation liên tục
        if (Time.time >= lastHitTime + hitStunCooldown)
        {
            lastHitTime = Time.time;
            anim.ResetTrigger("Hit");
            anim.SetTrigger("Hit");

            // Hủy đòn đánh đang chờ nếu bị chém trúng giữa chừng
            CancelInvoke(nameof(DealDamageToPlayer));
            isAttacking = false;
        }

        // Cập nhật thanh máu
        if (healthFill != null)
        {
            healthFill.fillAmount = (float)currentHealth / maxHealth;
        }

        // Bật hiển thị Canvas thanh máu khi bị đánh mất máu
        if (healthCanvas != null && currentHealth < maxHealth)
        {
            healthCanvas.enabled = true;
        }

        // Lực văng (kiểm tra null cho source để tránh lỗi)
        if (source != null)
        {
            float knockbackDir = transform.position.x < source.transform.position.x ? -1f : 1f;
            rb.linearVelocity = new Vector2(knockbackDir * 4f, 5f);
        }

        if (currentHealth <= 0)
        {
            Die();
        }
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
        CancelInvoke(nameof(DealDamageToPlayer));
        isAttacking = false;

        if (anim != null) anim.SetBool("isDead", true);
        if (rb != null) rb.linearVelocity = Vector2.zero;

        Collider2D enemyCollider = GetComponent<Collider2D>();
        if (enemyCollider != null) enemyCollider.enabled = false;

        if (healthCanvas != null) healthCanvas.enabled = false;

        if (saveIdentity == null)
        {
            saveIdentity = GetComponent<EnemySaveIdentity>();
        }
        if (saveIdentity != null)
        {
            saveIdentity.EnsureId();
            GameSaveManager.RecordDefeatedEnemy(saveIdentity.EnemyId);
        }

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
    if (overrideTable != null)
    {
        lootTable = overrideTable;
    }
    overrideDifficultyForTest = overrideDiff;
    testDifficulty = diff;
}
}
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public class WizardHellAI : MonoBehaviour
{
    [Header("Stats")]
    public int maxHealth = 120;
    protected int currentHealth;
    public int attackDamage = 14;

    [Header("Movement")]
    public float moveSpeed = 2.2f;
    public float chaseSpeed = 4.2f;
    public bool lockVerticalPosition = true;

    [Header("AI Ranges")]
    public float detectionRange = 8f;
    public float attackRange = 1.8f;
    public float attackCooldown = 2.6f;
    public float attackWindupDelay = 0.65f;
    protected float lastAttackTime = -999f;

    [Header("Combo Attacks")]
    public AttackComboStep[] comboSteps;
    public bool useAnimationEventForCombo = false;
    protected int comboIndex = 0;
    protected int activeAttackDamage = 14;
    protected float activeAttackRange = 1.8f;

    [Header("Nova 6 Fireballs (Every 10s)")]
    public GameObject firePrefab;
    public Transform fireSpawnPoint;
    public int novaCount = 6;
    public float novaCooldown = 10f;
    public float novaSpeed = 6.5f;
    public float novaMaxDistance = 8f;
    public float novaExplosionDestroyDelay = 0.6f;
    public LayerMask groundLayer;
    public bool alignFireSpriteToDirection = true;
    [Tooltip("Bu goc neu sprite Fire ve lech 90 do.")]
    public float fireAngleOffset = 0f;
    protected float lastNovaTime = -999f;

    [Header("Blink / Teleport (15s Cooldown)")]
    public bool enableBlink = true;
    public float blinkTriggerDistance = 2.2f;
    public float blinkCooldown = 15f;
    public float blinkFadeDuration = 0.25f;
    public float blinkBehindOffset = 3.0f;
    protected float lastBlinkTime = -999f;
    protected bool isBlinking = false;

    [Header("Soul Shield (50% Reduction)")]
    public bool enableSoulShield = true;
    public float shieldInterval = 12f;
    public float shieldDuration = 5f;
    [Range(0f, 1f)] public float shieldDamageReduction = 0.5f;
    public float shieldRadius = 1.25f;
    public Color shieldColor = new Color(0.15f, 0.95f, 1f, 0.85f);
    protected bool hasSoulShield = false;
    protected float nextShieldTime;
    protected LineRenderer shieldRing;

    [Header("Low HP Enrage (< 30%)")]
    [Range(0.05f, 0.9f)] public float enrageHpThreshold = 0.3f;
    public float enrageDamageMultiplier = 1.5f;
    public float redFlashSpeed = 10f;
    protected bool isEnraged = false;

    [Header("Hit Stun")]
    public float hitStunCooldown = 0.3f;
    protected float lastHitTime = -999f;

    [Header("Patrol Points")]
    public Transform pointA;
    public Transform pointB;
    protected Transform currentTarget;

    [Header("Health UI")]
    public Canvas healthCanvas;
    public Image healthFill;

    [Header("Loot Drop (PvE Only)")]
    [SerializeField] private LootTable lootTable;
    [SerializeField] private bool overrideDifficultyForTest = false;
    [SerializeField] private PvEDifficulty testDifficulty = PvEDifficulty.Easy;

    protected Transform player;
    protected PlayerController playerController;
    protected Rigidbody2D rb;
    protected Animator anim;
    protected SpriteRenderer spriteRenderer;
    protected Color baseSpriteColor = Color.white;
    protected bool isDead = false;
    protected bool isAttacking = false;

    protected float lockedY;
    protected bool hasLockedY;

    [Header("Sprite & Shield Alignment")]
    public bool spriteFacesLeftByDefault = false;
    public Vector2 shieldOffset = new Vector2(0f, 0.9f);

    [Header("Debug")]
    public bool logMovementDebug = false;

    protected enum AIState { Patrol, Chase, Attack, Blink }
    protected AIState currentState = AIState.Patrol;

    // true = quái do Boss triệu hồi: không tính vào tổng, không ghi vào save
    [System.NonSerialized] public bool isSummonedEnemy;
    private bool hasCountedDeath;

    // Boss override = false để Load Game vẫn đánh lại được Boss và hiện Victory
    protected virtual bool RecordDefeatInSave => true;

    // Gọi sau khi quái triệu hồi trồi lên xong, tránh bị khóa Y dưới đất
    public void SetLockedY(float y)
    {
        lockedY = y;
        hasLockedY = true;
    }

    [System.Serializable]
    public struct AttackComboStep
    {
        public string triggerName;
        public int damage;
        public float windupDelay;
        public float rangeMultiplier;
    }

    protected virtual void Start()
    {
        if (!isSummonedEnemy && !VictoryTrackingHelper.InitSaveIdentity(this))
        {
            gameObject.SetActive(false); // đã bị hạ trong save
            return;
        }

        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) baseSpriteColor = spriteRenderer.color;

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.angularVelocity = 0f;
        }

        if (anim != null)
        {
            anim.applyRootMotion = false;
        }

        lockedY = transform.position.y;
        hasLockedY = true;

        if (fireSpawnPoint == null)
        {
            Transform found = transform.Find("Fire Spawn Point");
            if (found != null) fireSpawnPoint = found;
        }

        FindNearestPlayer();
        currentTarget = pointB;

        if (healthCanvas != null) healthCanvas.enabled = false;

        nextShieldTime = Time.time + 3f;
        if (enableSoulShield)
        {
            CreateShieldRing();
            SetShieldActive(false);
        }
    }

    protected virtual void Update()
    {
        if (isDead) return;

        UpdateEnrageState();
        UpdateSoulShieldCycle();

        FindNearestPlayer();
        if (player == null)
        {
            currentState = AIState.Patrol;
            Patrol();
            return;
        }

        float distanceToPlayer = Vector2.Distance(transform.position, player.position);
        bool isPlayerInBounds = IsPlayerInBounds();

        if (firePrefab != null && isPlayerInBounds && distanceToPlayer <= detectionRange + 2f)
        {
            if (Time.time >= lastNovaTime + novaCooldown)
            {
                CastFireNova();
            }
        }

        if (enableBlink && !isBlinking && !isAttacking && isPlayerInBounds)
        {
            if (distanceToPlayer <= blinkTriggerDistance && Time.time >= lastBlinkTime + blinkCooldown)
            {
                StartCoroutine(BlinkRoutine());
                return;
            }
        }

        if (isBlinking)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            anim.SetFloat("Speed", 0f);
            currentState = AIState.Blink;
            return;
        }

        bool canEngagePlayer = player != null && (pointA == null || pointB == null || IsPlayerInBounds());

        if (canEngagePlayer && distanceToPlayer <= activeAttackRange)
        {
            currentState = AIState.Attack;
            AttackPlayer();
        }
        else if (canEngagePlayer && distanceToPlayer <= detectionRange)
        {
            currentState = AIState.Chase;
            ChasePlayer();
        }
        else
        {
            currentState = AIState.Patrol;
            Patrol();
        }

        if (!isAttacking && !isBlinking && Mathf.Abs(rb.linearVelocity.x) > 0.1f)
        {
            FaceTarget(rb.linearVelocity.x);
        }

        if (healthCanvas != null)
        {
            healthCanvas.transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x), 1f, 1f);
        }
    }

    protected virtual void LateUpdate()
    {
        if (isDead || !lockVerticalPosition || !hasLockedY) return;

        if (Mathf.Abs(transform.position.y - lockedY) > 0.01f)
        {
            transform.position = new Vector3(transform.position.x, lockedY, transform.position.z);
            if (rb != null)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
                rb.angularVelocity = 0f;
            }
        }
    }

    protected bool IsPlayerInBounds()
    {
        if (pointA == null || pointB == null) return true;
        float leftBound = Mathf.Min(pointA.position.x, pointB.position.x);
        float rightBound = Mathf.Max(pointA.position.x, pointB.position.x);
        return player.position.x >= leftBound && player.position.x <= rightBound;
    }

    protected virtual void Patrol()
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
            currentTarget = currentTarget == pointA ? pointB : pointA;
    }

    protected virtual void ChasePlayer()
    {
        if (isAttacking) return;
        anim.SetFloat("Speed", chaseSpeed);
        MoveTowards(player.position, chaseSpeed);
    }

    protected void MoveTowards(Vector2 targetPos, float speed)
    {
        float dx = targetPos.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.05f)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float moveDir = Mathf.Sign(dx);
        rb.linearVelocity = new Vector2(moveDir * speed, rb.linearVelocity.y);

        if (logMovementDebug)
        {
            Debug.Log($"[{name}] state={currentState} dx={dx:F2} moveDir={moveDir} velX={rb.linearVelocity.x:F2} scaleX={transform.localScale.x:F2}");
        }

        FaceTarget(moveDir);
    }

    protected void FaceTarget(float direction)
    {
        if (Mathf.Abs(direction) < 0.01f) return;

        float sign = direction > 0f ? 1f : -1f;
        if (spriteFacesLeftByDefault) sign *= -1f;

        if (spriteRenderer != null) spriteRenderer.flipX = false;

        Vector3 scale = transform.localScale;
        scale.x = sign * Mathf.Abs(scale.x);
        transform.localScale = scale;
    }

    protected virtual void AttackPlayer()
    {
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        anim.SetFloat("Speed", 0f);

        if (isAttacking) return;
        if (Time.time < lastAttackTime + attackCooldown) return;

        isAttacking = true;
        lastAttackTime = Time.time;
        FaceTarget(player.position.x - transform.position.x);

        float dmgMult = isEnraged ? enrageDamageMultiplier : 1f;

        if (comboSteps != null && comboSteps.Length > 0)
        {
            AttackComboStep step = comboSteps[comboIndex % comboSteps.Length];
            comboIndex = (comboIndex + 1) % comboSteps.Length;

            int baseDmg = step.damage > 0 ? step.damage : attackDamage;
            activeAttackDamage = Mathf.RoundToInt(baseDmg * dmgMult);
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
            activeAttackDamage = Mathf.RoundToInt(attackDamage * dmgMult);
            activeAttackRange = attackRange;

            anim.ResetTrigger("Attack");
            anim.SetTrigger("Attack");

            CancelInvoke(nameof(DealDamageToPlayer));
            Invoke(nameof(DealDamageToPlayer), attackWindupDelay);
        }
    }

    public void TriggerComboHit() => DealDamageToPlayer();
    public void EndComboAttack() => isAttacking = false;

    protected void DealDamageToPlayer()
    {
        if (isDead || player == null)
        {
            isAttacking = false;
            return;
        }

        float distance = Vector2.Distance(transform.position, player.position);
        if (distance <= activeAttackRange)
        {
            PlayerController targetController = playerController != null
                ? playerController
                : player.GetComponent<PlayerController>();
            if (targetController == null) targetController = PlayerController.instance;

            if (targetController != null)
                targetController.TakeDamage(activeAttackDamage, gameObject);
        }

        isAttacking = false;
    }

    public virtual void CastFireNova()
    {
        if (firePrefab == null || isDead) return;
        lastNovaTime = Time.time;

        Vector3 spawnPos = fireSpawnPoint != null ? fireSpawnPoint.position : transform.position;
        int count = Mathf.Max(1, novaCount);
        float dmgMult = isEnraged ? enrageDamageMultiplier : 1f;
        int novaDamage = Mathf.RoundToInt(attackDamage * dmgMult);

        for (int i = 0; i < count; i++)
        {
            float angleDeg = (360f / count) * i;
            float angleRad = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad)).normalized;

            GameObject projObj = Instantiate(firePrefab, spawnPos, Quaternion.identity);
            projObj.SetActive(true);

            if (alignFireSpriteToDirection)
            {
                float zRot = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + fireAngleOffset;
                projObj.transform.localScale = new Vector3(
                    Mathf.Abs(projObj.transform.localScale.x),
                    Mathf.Abs(projObj.transform.localScale.y),
                    projObj.transform.localScale.z);
                projObj.transform.rotation = Quaternion.Euler(0f, 0f, zRot);
            }
            else
            {
                projObj.transform.rotation = Quaternion.identity;
            }

            Rigidbody2D projRb = projObj.GetComponent<Rigidbody2D>();
            if (projRb != null)
            {
                projRb.constraints = RigidbodyConstraints2D.FreezeRotation;
                projRb.angularVelocity = 0f;
            }

            EnemyFireProjectile proj = projObj.GetComponent<EnemyFireProjectile>();
            if (proj == null) proj = projObj.AddComponent<EnemyFireProjectile>();

            proj.Launch(
                direction: dir,
                speed: novaSpeed,
                maxDistance: novaMaxDistance,
                damage: novaDamage,
                owner: gameObject,
                groundLayer: groundLayer,
                explosionDestroyDelay: novaExplosionDestroyDelay);
        }
    }

    protected IEnumerator BlinkRoutine()
    {
        isBlinking = true;
        lastBlinkTime = Time.time;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
        if (healthCanvas != null) healthCanvas.enabled = false;

        yield return FadeAlpha(1f, 0f, blinkFadeDuration);

        float awayOrBehindSign = transform.position.x < player.position.x ? 1f : -1f;
        float targetX = player.position.x + awayOrBehindSign * blinkBehindOffset;

        if (pointA != null && pointB != null)
        {
            float minX = Mathf.Min(pointA.position.x, pointB.position.x);
            float maxX = Mathf.Max(pointA.position.x, pointB.position.x);
            targetX = Mathf.Clamp(targetX, minX + 0.5f, maxX - 0.5f);
        }

        float targetY = hasLockedY ? lockedY : transform.position.y;
        transform.position = new Vector3(targetX, targetY, transform.position.z);
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        FaceTarget(player.position.x - transform.position.x);

        yield return FadeAlpha(0f, 1f, blinkFadeDuration);

        if (col != null) col.enabled = true;
        if (healthCanvas != null && currentHealth < maxHealth) healthCanvas.enabled = true;
        isBlinking = false;
    }

    protected IEnumerator FadeAlpha(float from, float to, float duration)
    {
        if (spriteRenderer == null) yield break;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float a = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            Color c = spriteRenderer.color;
            c.a = a;
            spriteRenderer.color = c;
            yield return null;
        }
        Color finalColor = spriteRenderer.color;
        finalColor.a = to;
        spriteRenderer.color = finalColor;
    }

    protected void UpdateSoulShieldCycle()
    {
        if (!enableSoulShield) return;

        if (!hasSoulShield && Time.time >= nextShieldTime)
        {
            StartCoroutine(SoulShieldRoutine());
        }
    }

    protected IEnumerator SoulShieldRoutine()
    {
        hasSoulShield = true;
        SetShieldActive(true);
        yield return new WaitForSeconds(shieldDuration);
        SetShieldActive(false);
        hasSoulShield = false;
        nextShieldTime = Time.time + shieldInterval;
    }

    protected void CreateShieldRing()
    {
        GameObject ringObj = new GameObject("SoulShieldRing");
        ringObj.transform.SetParent(transform);
        ringObj.transform.localPosition = new Vector3(shieldOffset.x, shieldOffset.y, 0f);

        shieldRing = ringObj.AddComponent<LineRenderer>();
        shieldRing.useWorldSpace = false;
        shieldRing.loop = true;
        shieldRing.startWidth = 0.07f;
        shieldRing.endWidth = 0.07f;
        shieldRing.material = new Material(Shader.Find("Sprites/Default"));
        shieldRing.startColor = shieldColor;
        shieldRing.endColor = shieldColor;
        shieldRing.sortingOrder = spriteRenderer != null ? spriteRenderer.sortingOrder + 2 : 10;

        const int segments = 40;
        shieldRing.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            shieldRing.SetPosition(i, new Vector3(Mathf.Cos(angle) * shieldRadius, Mathf.Sin(angle) * shieldRadius, 0f));
        }
    }

    protected void SetShieldActive(bool active)
    {
        if (shieldRing != null) shieldRing.enabled = active;
    }

    protected void UpdateEnrageState()
    {
        if (!isEnraged && currentHealth <= maxHealth * enrageHpThreshold)
        {
            isEnraged = true;
        }

        if (isEnraged && !isBlinking && spriteRenderer != null)
        {
            float pulse = (Mathf.Sin(Time.time * redFlashSpeed) + 1f) * 0.5f;
            Color targetColor = Color.Lerp(baseSpriteColor, new Color(1f, 0.2f, 0.2f, 1f), pulse);
            targetColor.a = spriteRenderer.color.a;
            spriteRenderer.color = targetColor;
        }
    }

    protected void FindNearestPlayer()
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

    public virtual void TakeDamage(int damage, GameObject source)
    {
        if (isDead) return;

        int finalDamage = damage;
        if (hasSoulShield && finalDamage > 0)
        {
            finalDamage = Mathf.Max(1, Mathf.RoundToInt(finalDamage * (1f - shieldDamageReduction)));
        }

        currentHealth -= finalDamage;

        if (Time.time >= lastHitTime + hitStunCooldown)
        {
            lastHitTime = Time.time;
            anim.ResetTrigger("Hit");
            anim.SetTrigger("Hit");
            CancelInvoke(nameof(DealDamageToPlayer));
            isAttacking = false;
        }

        if (healthFill != null)
            healthFill.fillAmount = (float)currentHealth / maxHealth;

        if (healthCanvas != null && currentHealth < maxHealth && !isBlinking)
            healthCanvas.enabled = true;

        if (source != null)
        {
            float knockbackDir = transform.position.x < source.transform.position.x ? -1f : 1f;
            float knockbackY = (rb != null && rb.gravityScale > 0.05f && !lockVerticalPosition) ? 3f : 0f;
            rb.linearVelocity = new Vector2(knockbackDir * 3.5f, knockbackY);
            rb.angularVelocity = 0f;
        }

        if (currentHealth <= 0)
            Die();
    }

    protected virtual void OnDisable()
    {
        CancelInvoke();
        StopAllCoroutines();
        SetShieldActive(false);
    }

    protected virtual void Die()
    {
        if (isDead) return;
        isDead = true;
        VictoryTrackingHelper.NotifyDefeated(this, ref hasCountedDeath, isSummoned: isSummonedEnemy);
        if (!isSummonedEnemy && RecordDefeatInSave) VictoryTrackingHelper.RecordDefeatInSave(this);
        CancelInvoke();
        StopAllCoroutines();
        SetShieldActive(false);
        isAttacking = false;

        if (spriteRenderer != null) spriteRenderer.color = baseSpriteColor;
        if (anim != null) anim.SetBool("isDead", true);
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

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
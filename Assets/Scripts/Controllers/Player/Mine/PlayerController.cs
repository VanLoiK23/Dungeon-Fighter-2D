using UnityEngine;
using UnityEngine.UI; // Bắt buộc phải có để điều khiển Thanh Máu

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public class PlayerController : MonoBehaviour
{
    public enum DamageHitResult
    {
        Ignored,
        Blocked,
        Hit
    }

    public enum PvpAttackSource
    {
        BasicAttack,
        Skill1,
        Skill2,
        Skill3,
        OtherSkill
    }

    public event System.Action<PlayerController> Died;

    [Header("Player Settings")]
    public bool isPlayer1 = true;

    public static PlayerController instance;

    [Header("Health & UI")]
    public int maxHealth = 100;
    private int currentHealth;
    public Image healthBarFill;
    private Image healthBarDamageFill;
    private float healthBarFullWidth;
    private RectTransform healthBarRoot;
    private Vector2 healthBarRootPosition;
    private Color healthBarFillColor;
    private Coroutine healthBarDamageTrailCoroutine;
    private Coroutine healthBarShakeCoroutine;
    private Coroutine healthBarFlashCoroutine;

    [Header("PvP Mana & Skill Cooldown")]
    [SerializeField] private float maxMana = 100f;
    [SerializeField] private float startingMana = 100f;
    private float currentMana;
    public Image manaBarFill;
    private Image manaBarDamageFill;
    private float manaBarFullWidth;
    private RectTransform manaBarRoot;
    private Vector2 manaBarRootPosition;
    private Color manaBarFillColor;
    private Coroutine manaBarDamageTrailCoroutine;
    private Coroutine manaBarShakeCoroutine;
    private Coroutine manaBarFlashCoroutine;

    [Header("PvP Mana Gain (Combo)")]
    [SerializeField] private float baseBasicAttackManaGain = 6f;
    [SerializeField] private float comboBonusPerHit = 0.5f;
    [SerializeField] private float maxComboBonusMultiplier = 1.0f;
    [SerializeField] private float comboResetTime = 1.6f;
    [SerializeField, Range(0f, 1f)] private float blockedManaMultiplier = 0.4f;
    [SerializeField] private float skill1ManaGain = 0f;
    [SerializeField] private float skill2ManaGain = 0f;
    [SerializeField] private float skill3ManaGain = 0f;
    private int comboHitCount;
    private float lastComboHitTime = -999f;

    [Header("PvP Skill Costs & Cooldowns")]
    [SerializeField] private float skill1ManaCost = 20f;
    [SerializeField] private float skill2ManaCost = 30f;
    [SerializeField] private float skill3ManaCost = 45f;
    [SerializeField] private float skill1Cooldown = 2.0f;
    [SerializeField] private float skill2Cooldown = 3.5f;
    [SerializeField] private float skill3Cooldown = 5.0f;
    [SerializeField] private float globalSkillCooldown = 1.0f;
    private float nextSkill1ReadyTime;
    private float nextSkill2ReadyTime;
    private float nextSkill3ReadyTime;
    private float nextAnySkillReadyTime;

    public bool IsDead => anim != null && anim.GetBool("isDead");
    public bool IsBlocking => isBlocking;
    public bool IsInvulnerable => invulTimer > 0f;
    public bool IsPvpManaEnabled => GameSelectionData.IsPvpSceneActive();
    public float CurrentMana => currentMana;
    public float MaxMana => maxMana;

    [Header("Damage Settings")]
    public int trapDamage = 20; // Số máu bị trừ khi đụng bẫy
    public float invulnerableTime = 1f; // Thời gian bất tử chớp nháy sau khi bị thương
    private float invulTimer = 0f;

    private float knockbackTimer = 0f;

    [Header("Combo System (Video Method)")]
    public bool canReceiveInput = true;
    public bool inputReceived = false;

    [Header("Movement Stats")]
    public float walkSpeed = 3f;
    public float runSpeed = 5f;
    public float dashSpeed = 8f;
    public float jumpForce = 8.5f;

    [Header("Skill Lunge")]
    [Min(0f)]
    public float skillLungeSpeed = 8f;
    [Min(0f)]
    public float skillLungeDuration = 0.25f;
    private float skillLungeEndTime;
    private float skillLungeDirection = 1f;

    [Header("Shared Skill Teleport")]
    [Min(0f)]
    public float skillTeleportDistance = 5f;
    [Min(0f)]
    public float skillTeleportSpeed = 20f;

    [Header("Skill 3 Teleport")]
    [Min(0f)]
    public float skill3TeleportDistance = 5f;
    [Min(0f)]
    public float skill3TeleportSpeed = 20f;

    [Header("Double Jump Settings")]
    public int maxJumps = 2;
    private int jumpCount = 0;
    [Min(0f)]
    public float jumpBufferTime = 0.15f;
    private float jumpBufferCounter;

    [Header("Ground Detection")]
    public Transform groundCheck;
    public LayerMask groundLayer;
    public float groundCheckRadius = 0.2f;

    private Rigidbody2D rb;
    private Animator anim;
    private Vector3 originalScale;

    private SpriteRenderer spriteRend;

    private bool isGrounded;
    private bool isBlocking;
    private bool isDashing;
    private bool isAttacking;
    private bool isTeleporting;
    private bool spriteWasEnabledBeforeTeleport;
    private Coroutine teleportCoroutine;

    private KeyCode jumpKey, downKey, leftKey, rightKey;
    private KeyCode attackKey, skill1Key, skill2Key, skill3Key, raseganKey, dashKey;

    void Awake()
    {
        if (instance == null || isPlayer1)
        {
            instance = this;
        }
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRend = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        originalScale = transform.localScale;
        AssignInputs();

        // Khởi tạo máu
        currentHealth = maxHealth;
        if (healthBarFill != null)
        {
            healthBarFullWidth = healthBarFill.rectTransform.sizeDelta.x;
            healthBarFillColor = healthBarFill.color;

            Transform healthBarContainer = healthBarFill.rectTransform.parent;
            if (healthBarContainer != null)
            {
                Transform damageFill = healthBarContainer.Find("HealthBarDamageFill");
                if (damageFill != null)
                {
                    healthBarDamageFill = damageFill.GetComponent<Image>();
                    if (healthBarDamageFill != null)
                    {
                        RectTransform damageFillRect = healthBarDamageFill.rectTransform;
                        RectTransform healthFillRect = healthBarFill.rectTransform;
                        damageFillRect.anchoredPosition = healthFillRect.anchoredPosition;
                        damageFillRect.SetSizeWithCurrentAnchors(
                            RectTransform.Axis.Vertical,
                            healthFillRect.rect.height);
                    }
                }

                healthBarRoot = healthBarContainer.parent as RectTransform;
                if (healthBarRoot != null)
                    healthBarRootPosition = healthBarRoot.anchoredPosition;
            }
        }
        UpdateHealthUI(false);

        // Khởi tạo mana (chỉ dùng cho map PvP)
        currentMana = IsPvpManaEnabled ? Mathf.Clamp(startingMana, 0f, maxMana) : maxMana;
        InitializeManaBarReferences();
        UpdateManaUI(false);
    }

    void AssignInputs()
    {
        if (isPlayer1)
        {
            jumpKey = KeyCode.Space;
            downKey = KeyCode.S;
            leftKey = KeyCode.A;
            rightKey = KeyCode.D;
            attackKey = KeyCode.J;
            skill1Key = KeyCode.U;
            skill2Key = KeyCode.I;
            skill3Key = KeyCode.O;
            raseganKey = KeyCode.K;
            dashKey = KeyCode.L;
        }
        else
        {
            jumpKey = KeyCode.UpArrow;
            downKey = KeyCode.DownArrow;
            leftKey = KeyCode.LeftArrow;
            rightKey = KeyCode.RightArrow;
            attackKey = KeyCode.Keypad1;
            skill1Key = KeyCode.Keypad4;
            skill2Key = KeyCode.Keypad5;
            skill3Key = KeyCode.Keypad6;
            raseganKey = KeyCode.Keypad2;
            dashKey = KeyCode.Keypad3;
        }
    }

    void Update()
    {
        if (anim.GetBool("isDead")) return;
        if (isTeleporting) return;

        if (Input.GetKeyDown(jumpKey))
        {
            jumpBufferCounter = jumpBufferTime;
        }
        else if (knockbackTimer <= 0f)
        {
            jumpBufferCounter = Mathf.Max(0f, jumpBufferCounter - Time.deltaTime);
        }

        // Giảm thời gian đếm ngược
        if (invulTimer > 0) invulTimer -= Time.deltaTime;
        if (knockbackTimer > 0) knockbackTimer -= Time.deltaTime;
        if (comboHitCount > 0 && Time.time - lastComboHitTime > comboResetTime)
        {
            comboHitCount = 0;
        }

        CheckGroundStatus();
        HandleDefense();

        if (isBlocking) return;

        // KHÓA ĐIỀU KHIỂN: Nếu đang bị văng, ngắt toàn bộ code bên dưới để vật lý tự lo
        if (knockbackTimer > 0) return;

        AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);
        bool isInTransition = anim.IsInTransition(0);
        AnimatorStateInfo nextStateInfo = isInTransition
            ? anim.GetNextAnimatorStateInfo(0)
            : stateInfo;
        isAttacking = IsAttackOrSkillState(stateInfo) ||
                      (isInTransition && IsAttackOrSkillState(nextStateInfo));
        bool isLunging = Time.time < skillLungeEndTime;

        if (!isAttacking && !isLunging)
        {
            HandleCombatAndSkills();
            HandleMovement();
            HandleJump();
        }
        else
        {
            if (isLunging)
            {
                rb.linearVelocity = new Vector2(skillLungeDirection * skillLungeSpeed, rb.linearVelocity.y);
            }
            else
            {
                float smoothDeceleration = Mathf.Lerp(rb.linearVelocity.x, 0f, 10f * Time.deltaTime);
                rb.linearVelocity = new Vector2(smoothDeceleration, rb.linearVelocity.y);
            }

            if (isAttacking && Input.GetKeyDown(attackKey) && canReceiveInput)
            {
                inputReceived = true;
                canReceiveInput = false;
            }
        }
    }

    private bool IsSkill3State(AnimatorStateInfo stateInfo)
    {
        return stateInfo.IsName("Skill 3");
    }

    private bool IsAttackOrSkillState(AnimatorStateInfo stateInfo)
    {
        return stateInfo.IsTag("Attack") || stateInfo.IsName("Skill 1") ||
               stateInfo.IsName("Skill 2") || IsSkill3State(stateInfo) ||
               stateInfo.IsName("Rasegan");
    }

    public void StartSkillLunge()
    {
        skillLungeDirection = Mathf.Sign(transform.localScale.x);
        skillLungeEndTime = Time.time + skillLungeDuration;
    }

    public void StartSkill3Lunge()
    {
        StartSkill3Teleport();
    }

    public void StartSkillTeleport()
    {
        StartTeleport(skillTeleportDistance, skillTeleportSpeed);
    }

    public void StartSkill3Teleport()
    {
        StartTeleport(skill3TeleportDistance, skill3TeleportSpeed);
    }

    private void StartTeleport(float distance, float speed)
    {
        if (isTeleporting) return;

        if (distance <= 0f || speed <= 0f)
        {
            Debug.LogWarning("Teleport distance and speed must be greater than zero.", this);
            return;
        }

        skillLungeEndTime = 0f;
        teleportCoroutine = StartCoroutine(TeleportRoutine(distance, speed));
    }

    private System.Collections.IEnumerator TeleportRoutine(float distance, float speed)
    {
        isTeleporting = true;
        spriteWasEnabledBeforeTeleport = spriteRend != null && spriteRend.enabled;
        if (spriteRend != null) spriteRend.enabled = false;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        float directionSign = transform.localScale.x < 0f ? -1f : 1f;
        Vector2 direction = Vector2.right * directionSign;
        float travelDistance = distance;

        ContactFilter2D contactFilter = new ContactFilter2D();
        contactFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        contactFilter.useTriggers = false;
        RaycastHit2D[] hits = new RaycastHit2D[16];
        int hitCount = rb.Cast(direction, contactFilter, hits, travelDistance);
        for (int i = 0; i < hitCount; i++)
        {
            if (hits[i].collider != null && Mathf.Abs(hits[i].normal.x) > 0.5f)
            {
                travelDistance = Mathf.Min(travelDistance, Mathf.Max(0f, hits[i].distance - 0.02f));
            }
        }

        float distanceMoved = 0f;
        WaitForFixedUpdate waitForFixedUpdate = new WaitForFixedUpdate();
        while (distanceMoved < travelDistance)
        {
            float stepDistance = Mathf.Min(speed * Time.fixedDeltaTime, travelDistance - distanceMoved);
            rb.position += direction * stepDistance;
            distanceMoved += stepDistance;
            yield return waitForFixedUpdate;
        }

        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        FinishTeleport();
    }

    private void FinishTeleport()
    {
        isTeleporting = false;
        if (spriteRend != null) spriteRend.enabled = spriteWasEnabledBeforeTeleport;
        teleportCoroutine = null;
    }

    private void CancelTeleport()
    {
        if (teleportCoroutine != null)
        {
            StopCoroutine(teleportCoroutine);
        }

        FinishTeleport();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Trap") && invulTimer <= 0f)
        {
            TakeDamage(trapDamage, collision.gameObject);
        }
    }

    public void TakeDamage(int damage, GameObject damageSource = null)
    {
        TryTakeDamage(damage, damageSource);
    }

    public DamageHitResult TryTakeDamage(int damage, GameObject damageSource = null)
    {
        // Nếu nguồn sát thương là chính bản thân mình (hoặc con cái của mình), thì từ chối nhận sát thương!
        if (damageSource != null && (damageSource == gameObject || damageSource.transform.IsChildOf(transform)))
        {
            return DamageHitResult.Ignored;
        }

        // Chặn friendly fire: ở map PvE (không phải PvP), người chơi không thể gây sát thương cho đồng đội.
        if (!IsPvpManaEnabled && damageSource != null && damageSource.GetComponentInParent<PlayerController>() != null)
        {
            return DamageHitResult.Ignored;
        }

        if (anim.GetBool("isDead")) return DamageHitResult.Ignored;
        if (invulTimer > 0f) return DamageHitResult.Ignored;
        if (isBlocking) return DamageHitResult.Blocked;
        if (isTeleporting) CancelTeleport();

        currentHealth -= damage;
        invulTimer = invulnerableTime;
        UpdateHealthUI();
        TriggerHealthBarHitEffects();

        StartCoroutine(FlashRoutine());
        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Die();
        }
        else
        {
            anim.SetTrigger("Hit");

            // CẤP QUYỀN CHO VẬT LÝ HOẠT ĐỘNG TRONG 0.3 GIÂY
            knockbackTimer = 0.3f;

            // --- XỬ LÝ HƯỚNG VĂNG THỰC TẾ ---
            if (damageSource != null)
            {
                if (damageSource.name.ToLower().Contains("spike"))
                {
                    rb.linearVelocity = new Vector2(0f, 9f);
                }
                else
                {
                    float knockbackDir = transform.position.x < damageSource.transform.position.x ? -1f : 1f;
                    rb.linearVelocity = new Vector2(knockbackDir * 5f, 6f);
                }
            }
            else
            {
                rb.linearVelocity = new Vector2(-Mathf.Sign(transform.localScale.x) * 3f, 5f);
            }
        }

        return DamageHitResult.Hit;
    }

    private System.Collections.IEnumerator FlashRoutine()
    {
        // Vòng lặp chạy chừng nào thời gian bất tử (invulTimer) vẫn còn
        while (invulTimer > 0f)
        {
            // Đổi màu nhân vật thành Đỏ (pha thêm chút trong suốt)
            spriteRend.color = new Color(1f, 0f, 0f, 0.7f);
            // Đợi 0.1 giây
            yield return new WaitForSeconds(0.1f);

            // Trả lại màu gốc của nhân vật (Màu Trắng trong Unity nghĩa là giữ nguyên màu ảnh gốc)
            spriteRend.color = Color.white;
            // Đợi 0.1 giây
            yield return new WaitForSeconds(0.1f);
        }

        // Đảm bảo chắc chắn nhân vật về lại màu bình thường khi vòng lặp kết thúc
        spriteRend.color = Color.white;
    }

    private void UpdateHealthUI(bool animateDamageTrail = true)
    {
        if (healthBarFill == null)
            return;

        float healthRatio = maxHealth > 0
            ? Mathf.Clamp01((float)currentHealth / maxHealth)
            : 0f;
        float targetWidth = healthBarFullWidth * healthRatio;
        healthBarFill.rectTransform.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Horizontal,
            targetWidth);

        if (healthBarDamageFill == null)
            return;

        RectTransform damageFillRect = healthBarDamageFill.rectTransform;
        float damageFillWidth = damageFillRect.sizeDelta.x;
        if (!animateDamageTrail || targetWidth >= damageFillWidth)
        {
            if (healthBarDamageTrailCoroutine != null)
            {
                StopCoroutine(healthBarDamageTrailCoroutine);
                healthBarDamageTrailCoroutine = null;
            }

            damageFillRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
            return;
        }

        if (healthBarDamageTrailCoroutine != null)
            StopCoroutine(healthBarDamageTrailCoroutine);

        healthBarDamageTrailCoroutine = StartCoroutine(AnimateHealthBarDamageTrail(targetWidth));
    }

    private System.Collections.IEnumerator AnimateHealthBarDamageTrail(float targetWidth)
    {
        yield return new WaitForSeconds(0.45f);

        RectTransform damageFillRect = healthBarDamageFill.rectTransform;
        float width = damageFillRect.sizeDelta.x;
        while (Mathf.Abs(width - targetWidth) > 0.1f)
        {
            width = Mathf.Lerp(width, targetWidth, 5f * Time.deltaTime);
            damageFillRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            yield return null;
        }

        damageFillRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
        healthBarDamageTrailCoroutine = null;
    }

    private void TriggerHealthBarHitEffects()
    {
        if (healthBarRoot != null)
        {
            if (healthBarShakeCoroutine != null)
                StopCoroutine(healthBarShakeCoroutine);

            healthBarShakeCoroutine = StartCoroutine(ShakeHealthBar());
        }

        if (healthBarFill != null)
        {
            if (healthBarFlashCoroutine != null)
                StopCoroutine(healthBarFlashCoroutine);

            healthBarFlashCoroutine = StartCoroutine(FlashHealthBar());
        }
    }

    private System.Collections.IEnumerator ShakeHealthBar()
    {
        const float duration = 0.2f;
        const float magnitude = 12f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float strength = 1f - elapsed / duration;
            healthBarRoot.anchoredPosition = healthBarRootPosition
                + Random.insideUnitCircle * magnitude * strength;
            elapsed += Time.deltaTime;
            yield return null;
        }

        healthBarRoot.anchoredPosition = healthBarRootPosition;
        healthBarShakeCoroutine = null;
    }

    private System.Collections.IEnumerator FlashHealthBar()
    {
        healthBarFill.color = Color.white;
        yield return new WaitForSeconds(0.08f);
        healthBarFill.color = healthBarFillColor;
        healthBarFlashCoroutine = null;
    }

    public void InitializeManaBarReferences()
    {
        if (manaBarFill == null)
        {
            return;
        }

        manaBarFullWidth = manaBarFill.rectTransform.rect.width > 0f
            ? manaBarFill.rectTransform.rect.width
            : manaBarFill.rectTransform.sizeDelta.x;
        manaBarFillColor = manaBarFill.color;

        Transform manaBarContainer = manaBarFill.rectTransform.parent;
        if (manaBarContainer != null)
        {
            Transform damageFill = manaBarContainer.Find("ManaBarDamageFill");
            if (damageFill != null)
            {
                manaBarDamageFill = damageFill.GetComponent<Image>();
            }

            manaBarRoot = manaBarContainer.parent as RectTransform;
            if (manaBarRoot != null)
            {
                manaBarRootPosition = manaBarRoot.anchoredPosition;
            }
        }
    }

    public PvpAttackSource GetCurrentPvpAttackSource()
    {
        if (anim == null)
        {
            return PvpAttackSource.BasicAttack;
        }

        AnimatorStateInfo currentState = anim.GetCurrentAnimatorStateInfo(0);
        if (TryMapStateToAttackSource(currentState, out PvpAttackSource currentSource))
        {
            return currentSource;
        }

        if (anim.IsInTransition(0))
        {
            AnimatorStateInfo nextState = anim.GetNextAnimatorStateInfo(0);
            if (TryMapStateToAttackSource(nextState, out PvpAttackSource nextSource))
            {
                return nextSource;
            }
        }

        return PvpAttackSource.BasicAttack;
    }

    private static bool TryMapStateToAttackSource(AnimatorStateInfo stateInfo, out PvpAttackSource source)
    {
        if (stateInfo.IsName("Skill 1") || stateInfo.IsName("Skill1"))
        {
            source = PvpAttackSource.Skill1;
            return true;
        }

        if (stateInfo.IsName("Skill 2") || stateInfo.IsName("Skill2"))
        {
            source = PvpAttackSource.Skill2;
            return true;
        }

        if (stateInfo.IsName("Skill 3") || stateInfo.IsName("Skill3"))
        {
            source = PvpAttackSource.Skill3;
            return true;
        }

        if (stateInfo.IsName("Rasegan"))
        {
            source = PvpAttackSource.OtherSkill;
            return true;
        }

        if (stateInfo.IsTag("Attack"))
        {
            source = PvpAttackSource.BasicAttack;
            return true;
        }

        source = PvpAttackSource.BasicAttack;
        return false;
    }

    public void RegisterPvpHitForMana(PvpAttackSource source, bool wasBlocked)
    {
        if (!IsPvpManaEnabled || IsDead)
        {
            return;
        }

        float manaToGain = 0f;
        if (source == PvpAttackSource.BasicAttack)
        {
            if (Time.time - lastComboHitTime > comboResetTime)
            {
                comboHitCount = 0;
            }

            float bonusMultiplier = Mathf.Min(comboHitCount * comboBonusPerHit, maxComboBonusMultiplier);
            manaToGain = baseBasicAttackManaGain * (1f + bonusMultiplier);

            if (!wasBlocked)
            {
                comboHitCount++;
            }

            lastComboHitTime = Time.time;
        }
        else if (source == PvpAttackSource.Skill1)
        {
            manaToGain = skill1ManaGain;
        }
        else if (source == PvpAttackSource.Skill2)
        {
            manaToGain = skill2ManaGain;
        }
        else if (source == PvpAttackSource.Skill3)
        {
            manaToGain = skill3ManaGain;
        }

        if (wasBlocked)
        {
            manaToGain *= blockedManaMultiplier;
        }

        if (manaToGain > 0f)
        {
            GainMana(manaToGain);
        }
    }

    private void GainMana(float amount)
    {
        if (amount <= 0f || maxMana <= 0f)
        {
            return;
        }

        currentMana = Mathf.Clamp(currentMana + amount, 0f, maxMana);
        UpdateManaUI(false);
    }

    private bool SpendMana(float amount)
    {
        if (amount <= 0f)
        {
            return true;
        }

        if (currentMana < amount)
        {
            return false;
        }

        currentMana = Mathf.Clamp(currentMana - amount, 0f, maxMana);
        UpdateManaUI(true);
        return true;
    }

    private void UpdateManaUI(bool animateSpendTrail = true)
    {
        if (manaBarFill == null)
        {
            return;
        }

        float manaRatio = maxMana > 0f
            ? Mathf.Clamp01(currentMana / maxMana)
            : 0f;

        if (manaBarFill.type == Image.Type.Filled)
        {
            manaBarFill.fillAmount = manaRatio;
            if (manaBarDamageFill != null)
            {
                manaBarDamageFill.fillAmount = manaRatio;
            }
            return;
        }

        if (manaBarFullWidth <= 0f)
        {
            manaBarFullWidth = manaBarFill.rectTransform.rect.width > 0f
                ? manaBarFill.rectTransform.rect.width
                : manaBarFill.rectTransform.sizeDelta.x;
        }

        float targetWidth = manaBarFullWidth * manaRatio;
        manaBarFill.rectTransform.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Horizontal,
            targetWidth);

        if (manaBarDamageFill == null)
        {
            return;
        }

        RectTransform damageFillRect = manaBarDamageFill.rectTransform;
        float damageFillWidth = damageFillRect.sizeDelta.x;
        if (!animateSpendTrail || targetWidth >= damageFillWidth)
        {
            if (manaBarDamageTrailCoroutine != null)
            {
                StopCoroutine(manaBarDamageTrailCoroutine);
                manaBarDamageTrailCoroutine = null;
            }

            damageFillRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
            return;
        }

        if (manaBarDamageTrailCoroutine != null)
        {
            StopCoroutine(manaBarDamageTrailCoroutine);
        }

        manaBarDamageTrailCoroutine = StartCoroutine(AnimateManaBarSpendTrail(targetWidth));
    }

    private System.Collections.IEnumerator AnimateManaBarSpendTrail(float targetWidth)
    {
        yield return new WaitForSeconds(0.25f);

        RectTransform damageFillRect = manaBarDamageFill.rectTransform;
        float width = damageFillRect.sizeDelta.x;
        while (Mathf.Abs(width - targetWidth) > 0.1f)
        {
            width = Mathf.Lerp(width, targetWidth, 6f * Time.deltaTime);
            damageFillRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            yield return null;
        }

        damageFillRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
        manaBarDamageTrailCoroutine = null;
    }

    private void TriggerManaInsufficientFeedback()
    {
        if (manaBarRoot != null)
        {
            if (manaBarShakeCoroutine != null)
            {
                StopCoroutine(manaBarShakeCoroutine);
            }

            manaBarShakeCoroutine = StartCoroutine(ShakeManaBar());
        }

        if (manaBarFill != null)
        {
            if (manaBarFlashCoroutine != null)
            {
                StopCoroutine(manaBarFlashCoroutine);
            }

            manaBarFlashCoroutine = StartCoroutine(FlashManaBar());
        }
    }

    private System.Collections.IEnumerator ShakeManaBar()
    {
        const float duration = 0.15f;
        const float magnitude = 6f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float strength = 1f - elapsed / duration;
            manaBarRoot.anchoredPosition = manaBarRootPosition
                + Random.insideUnitCircle * magnitude * strength;
            elapsed += Time.deltaTime;
            yield return null;
        }

        manaBarRoot.anchoredPosition = manaBarRootPosition;
        manaBarShakeCoroutine = null;
    }

    private System.Collections.IEnumerator FlashManaBar()
    {
        manaBarFill.color = new Color(1f, 0.35f, 0.35f, 1f);
        yield return new WaitForSeconds(0.1f);
        manaBarFill.color = manaBarFillColor;
        manaBarFlashCoroutine = null;
    }

    void CheckGroundStatus()
    {
        isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        anim.SetBool("isGrounded", isGrounded);
        anim.SetFloat("yVelocity", rb.linearVelocity.y);

        if (isGrounded && rb.linearVelocity.y <= 0.1f)
        {
            jumpCount = 0;
        }
    }

    void HandleJump()
    {
        if (jumpBufferCounter <= 0f || jumpCount >= maxJumps)
            return;

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        jumpCount++;
        jumpBufferCounter = 0f;
        anim.SetTrigger("JumpTrigger");
    }

    void HandleDefense()
    {
        if (Input.GetKey(downKey) && isGrounded)
        {
            isBlocking = true;
            anim.SetBool("isBlocking", true);
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
        }
        else
        {
            isBlocking = false;
            anim.SetBool("isBlocking", false);
        }
    }

    void HandleCombatAndSkills()
    {
        if (Input.GetKeyDown(skill1Key))
        {
            TryActivateSkill("Skill1", skill1ManaCost, skill1Cooldown, ref nextSkill1ReadyTime);
            return;
        }

        if (Input.GetKeyDown(skill2Key))
        {
            TryActivateSkill("Skill2", skill2ManaCost, skill2Cooldown, ref nextSkill2ReadyTime);
            return;
        }

        if (Input.GetKeyDown(skill3Key))
        {
            TryActivateSkill("Skill3", skill3ManaCost, skill3Cooldown, ref nextSkill3ReadyTime);
            return;
        }

        // if (Input.GetKeyDown(raseganKey))
        // {
        //     anim.SetTrigger("Rasegan");
        //     rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
        //     return;
        // }

        if (Input.GetKeyDown(attackKey))
        {
            // Bấm nhát đầu tiên (khi đang không đánh đòn nào)
            if (!isAttacking)
            {
                anim.SetTrigger("AttackOne");
            }
            // Bấm nhát tiếp theo (để nối combo)
            else if (canReceiveInput)
            {
                inputReceived = true;
                canReceiveInput = false;
            }
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
        }
    }

    private void TryActivateSkill(
        string triggerName,
        float manaCost,
        float skillCooldown,
        ref float nextSkillReadyTime)
    {
        if (IsPvpManaEnabled)
        {
            if (Time.time < nextAnySkillReadyTime || Time.time < nextSkillReadyTime)
            {
                return;
            }

            if (!SpendMana(manaCost))
            {
                TriggerManaInsufficientFeedback();
                return;
            }

            nextSkillReadyTime = Time.time + skillCooldown;
            nextAnySkillReadyTime = Time.time + globalSkillCooldown;
        }

        anim.SetTrigger(triggerName);
        rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
    }

    void HandleMovement()
    {
        float moveDir = 0f;
        if (Input.GetKey(leftKey)) moveDir = -1f;
        if (Input.GetKey(rightKey)) moveDir = 1f;

        isDashing = Input.GetKey(dashKey);

        float currentSpeed = 0f;
        if (moveDir != 0)
        {
            currentSpeed = isDashing ? dashSpeed : runSpeed;
            transform.localScale = new Vector3(Mathf.Sign(moveDir) * Mathf.Abs(originalScale.x), originalScale.y, originalScale.z);
        }

        rb.linearVelocity = new Vector2(moveDir * currentSpeed, rb.linearVelocity.y);
        anim.SetFloat("Speed", currentSpeed);
    }

    // GỌI BẰNG ANIMATION EVENT: Mở cửa sổ cho phép người chơi bấm phím đòn tiếp theo
    public void OpenInputWindow()
    {
        canReceiveInput = true;
        inputReceived = false;
    }

    // GỌI BẰNG ANIMATION EVENT: Kiểm tra xem người chơi có bấm phím kịp không
    // Hàm này gọi ở gần cuối hoạt ảnh Attack1
    public void CheckAttack2()
    {
        if (inputReceived)
        {
            anim.SetTrigger("AttackTwo"); // Kích hoạt mũi tên nối sang Attack2
            inputReceived = false; // Reset lại
            canReceiveInput = false;
        }
    }

    // Hàm này gọi ở gần cuối hoạt ảnh Attack2
    public void CheckAttack3()
    {
        if (inputReceived)
        {
            anim.SetTrigger("AttackThree"); // Kích hoạt mũi tên nối sang Attack3
            inputReceived = false;
            canReceiveInput = false;
        }
    }

    public void Die()
    {
        if (isTeleporting) CancelTeleport();
        anim.SetBool("isDead", true);
        rb.linearVelocity = Vector2.zero;
        this.enabled = false; // Tắt script 
        Died?.Invoke(this);

        Destroy(gameObject, 2f);
    }
}
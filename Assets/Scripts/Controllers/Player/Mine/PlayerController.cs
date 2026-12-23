using System.Collections.Generic;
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
    public event System.Action InventoryOrBuffChanged;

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

    [Header("Mana & Skill Cooldown")]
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

    [Header("Skill Costs & Cooldowns")]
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
    public bool IsInvulnerable => invulTimer > 0f || potionInvulTimer > 0f;
    public bool IsPvpManaEnabled => GameSelectionData.IsPvpSceneActive();
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public float CurrentMana => currentMana;
    public float MaxMana => maxMana;
    public RandomPotionBuffType HeldRandomPotion =>
        selectedBuffSlot != RandomPotionBuffType.None ? selectedBuffSlot : GetFirstAvailableBuffSlot();
    public RandomPotionBuffType SelectedBuffSlot => selectedBuffSlot;
    public float BuffActivateCountdown => pendingBuffActivateTimer;
    public float BuffActivateDelay => Mathf.Max(0.1f, buffAutoActivateDelay);
    public bool IsBuffSelectionPending => selectedBuffSlot != RandomPotionBuffType.None && pendingBuffActivateTimer > 0f;
    public int DamageBoostPotions => damageBoostPotions;
    public int HitboxExpandPotions => hitboxExpandPotions;
    public int InvulnerablePotions => invulnerablePotions;
    public int TotalBuffPotions => damageBoostPotions + hitboxExpandPotions + invulnerablePotions;
    public float DamageBoostRemaining => damageBoostTimer;
    public float HitboxExpandRemaining => hitboxExpandTimer;
    public float PotionInvulRemaining => potionInvulTimer;
    public int FullHealthPotions => fullHealthPotions;
    public int FullManaPotions => fullManaPotions;
    public int ReviveCoins => reviveCoins;
    public int RevivesUsedThisStage => revivesUsedThisStage;
    public int RemainingRevives => Mathf.Max(0, maxRevivesPerStage - revivesUsedThisStage);
    public bool IsDamageBoostActive => damageBoostTimer > 0f;
    public bool IsHitboxExpandActive => hitboxExpandTimer > 0f;
    public bool IsPotionInvulnerableActive => potionInvulTimer > 0f;
    public float DamageMultiplier => IsDamageBoostActive ? Mathf.Max(1f, damageBoostMultiplier) : 1f;
    public KeyCode UseRandomPotionKey => useRandomPotionKey;
    public KeyCode UseFullHpKey => useFullHpKey;
    public KeyCode UseFullMpKey => useFullMpKey;
    public KeyCode ReviveKey => reviveKey;

    [Header("Damage Settings")]
    public int trapDamage = 20; // Số máu bị trừ khi đụng bẫy
    public float invulnerableTime = 1f; // Thời gian bất tử chớp nháy sau khi bị thương
    private float invulTimer = 0f;
    private float potionInvulTimer = 0f;

    private float knockbackTimer = 0f;

    [Header("PvE Loot Inventory & Keybinds")]
    [Tooltip("Bật để giữ nguyên 4 phím item bên dưới theo Inspector, không tự đổi theo P1/P2.")]
    [SerializeField] private bool overrideItemKeybinds = false;
    [SerializeField] private KeyCode useRandomPotionKey = KeyCode.Q;
    [SerializeField] private KeyCode useFullHpKey = KeyCode.E;
    [SerializeField] private KeyCode useFullMpKey = KeyCode.F;
    [SerializeField] private KeyCode reviveKey = KeyCode.R;

    [Header("Player 2 Item Keybind Defaults (Không trùng Keypad1..6)")]
    [SerializeField] private KeyCode p2UseRandomPotionKey = KeyCode.Alpha0;
    [SerializeField] private KeyCode p2UseFullHpKey = KeyCode.Alpha2;
    [SerializeField] private KeyCode p2UseFullMpKey = KeyCode.Alpha3;
    [SerializeField] private KeyCode p2ReviveKey = KeyCode.Alpha9;

    [Header("Inventory Settings")]
    [SerializeField] private bool overwriteHeldPotion = false;
    [SerializeField, Min(1)] private int maxBuffPotionsPerType = 99;
    [SerializeField, Min(0)] private int startingReviveCoins = 0;
    [SerializeField, Min(1)] private int maxFullPotions = 99;
    [SerializeField] private bool allowUsePotionAtFull = false;

    [Header("PvE Buff Cycle & Auto-Activate")]
    [Tooltip("Thời gian dừng trên ô buff trước khi tự động kích hoạt (giây).")]
    [SerializeField, Min(0.1f)] private float buffAutoActivateDelay = 3f;

    [Header("PvE Buff Settings")]
    [SerializeField, Min(1f)] private float damageBoostMultiplier = 2f;
    [SerializeField, Min(0.5f)] private float damageBoostDuration = 10f;
    [SerializeField] private Vector2 hitboxExpandScale = new Vector2(1.6f, 1.35f);
    [SerializeField] private float hitboxExpandForwardOffset = 0f;
    [SerializeField, Min(0.5f)] private float hitboxExpandDuration = 10f;
    [SerializeField, Min(0.5f)] private float invulnerableBuffDuration = 6f;
    [SerializeField] private BoxCollider2D[] combatHitboxColliders;

    [Header("PvE Revive Storage (Dành cho bước hồi sinh sau)")]
    [SerializeField, Min(0)] private int maxRevivesPerStage = 3;

    private struct HitboxOriginalState
    {
        public BoxCollider2D collider;
        public Vector2 originalSize;
        public Vector2 originalOffset;
    }

    private static readonly string[] DefaultCombatHitboxNames =
    {
        "Hitbox_Attack1",
        "Hitbox_Attack2",
        "Hitbox_Attack3",
        "Hitbox_Skill1",
        "Hitbox_Skill2",
        "Hitbox_Skill3"
    };

    private readonly List<HitboxOriginalState> hitboxCache = new List<HitboxOriginalState>(6);
    private int damageBoostPotions;
    private int hitboxExpandPotions;
    private int invulnerablePotions;
    private RandomPotionBuffType selectedBuffSlot = RandomPotionBuffType.None;
    private float pendingBuffActivateTimer;
    private int fullHealthPotions;
    private int fullManaPotions;
    private int reviveCoins;
    private int revivesUsedThisStage;
    private float damageBoostTimer;
    private float hitboxExpandTimer;
    private bool isHitboxExpanded;
    private Coroutine flashCoroutine;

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

    void OnDisable()
    {
        CancelInvoke();
        StopAllCoroutines();
        ClearCoroutineReferences();
        ResetActiveBuffsAndHitboxes();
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

        // Khởi tạo mana (PvP dùng startingMana, PvE bắt đầu với maxMana)
        currentMana = IsPvpManaEnabled ? Mathf.Clamp(startingMana, 0f, maxMana) : maxMana;
        InitializeManaBarReferences();
        UpdateManaUI(false);

        CacheCombatHitboxes();
        reviveCoins = GameSelectionData.IsPvpModeActive() ? 0 : Mathf.Max(0, startingReviveCoins);
        revivesUsedThisStage = 0;
        NotifyInventoryOrBuffChanged();
        GameSaveManager.ApplyPendingStateToPlayer(this);
    }

    public void SetPlayerSlot(int playerSlot)
    {
        isPlayer1 = playerSlot != 2;
        AssignInputs();
        NotifyInventoryOrBuffChanged();
    }

    public void ApplySaveState(PlayerSaveData data)
    {
        if (data == null)
        {
            return;
        }

        if (data.hasPosition)
        {
            transform.position = new Vector3(
                data.positionX,
                data.positionY,
                data.positionZ);
        }

        if (data.maxHealth > 0)
        {
            maxHealth = data.maxHealth;
            currentHealth = Mathf.Clamp(data.currentHealth, 0, maxHealth);
        }
        if (data.maxMana > 0f)
        {
            maxMana = data.maxMana;
            currentMana = Mathf.Clamp(data.currentMana, 0f, maxMana);
        }

        reviveCoins = Mathf.Max(0, data.reviveCoins);
        fullHealthPotions = Mathf.Max(0, data.fullHealthPotions);
        fullManaPotions = Mathf.Max(0, data.fullManaPotions);
        SetBuffPotionCount(RandomPotionBuffType.DamageBoost, data.damageBoostPotions);
        SetBuffPotionCount(RandomPotionBuffType.HitboxExpand, data.hitboxExpandPotions);
        SetBuffPotionCount(RandomPotionBuffType.Invulnerable, data.invulnerablePotions);

        UpdateHealthUI(false);
        UpdateManaUI(false);
        NotifyInventoryOrBuffChanged();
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

        AssignItemKeybinds();
    }

    private void AssignItemKeybinds()
    {
        if (overrideItemKeybinds)
        {
            return;
        }

        if (isPlayer1)
        {
            if (useRandomPotionKey == KeyCode.None) useRandomPotionKey = KeyCode.Q;
            if (useFullHpKey == KeyCode.None) useFullHpKey = KeyCode.E;
            if (useFullMpKey == KeyCode.None) useFullMpKey = KeyCode.F;
            if (reviveKey == KeyCode.None) reviveKey = KeyCode.R;
            return;
        }

        // Chỉ đổi sang phím mặc định của P2 khi đang để None hoặc đang là mặc định P1 từ prefab,
        // giữ nguyên nếu người dùng đã chỉnh tay trong Inspector.
        if (useRandomPotionKey == KeyCode.None || useRandomPotionKey == KeyCode.Q)
            useRandomPotionKey = p2UseRandomPotionKey;
        if (useFullHpKey == KeyCode.None || useFullHpKey == KeyCode.E)
            useFullHpKey = p2UseFullHpKey;
        if (useFullMpKey == KeyCode.None || useFullMpKey == KeyCode.F)
            useFullMpKey = p2UseFullMpKey;
        if (reviveKey == KeyCode.None || reviveKey == KeyCode.R)
            reviveKey = p2ReviveKey;
    }

    void Update()
    {
        if (anim == null || anim.GetBool("isDead")) return;

        UpdateBuffTimers();
        HandleLootAndPotionInputs();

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
        if (collision != null && collision.CompareTag("Trap") && !IsInvulnerable)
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

        if (anim == null || anim.GetBool("isDead")) return DamageHitResult.Ignored;
        if (IsInvulnerable) return DamageHitResult.Ignored;
        if (isBlocking) return DamageHitResult.Blocked;
        if (isTeleporting) CancelTeleport();

        currentHealth -= damage;
        invulTimer = invulnerableTime;
        UpdateHealthUI();
        TriggerHealthBarHitEffects();

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }
        flashCoroutine = StartCoroutine(FlashRoutine());
        if (currentHealth <= 0)
        {
            currentHealth = 0;
            UpdateHealthUI(false);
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
        if (spriteRend == null)
        {
            flashCoroutine = null;
            yield break;
        }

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
        flashCoroutine = null;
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

    public int GetModifiedDamage(int baseDamage)
    {
        if (baseDamage <= 0)
        {
            return 0;
        }

        return Mathf.Max(1, Mathf.RoundToInt(baseDamage * DamageMultiplier));
    }

    public void RestoreHealth(int amount)
    {
        if (amount <= 0 || IsDead)
        {
            return;
        }

        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        UpdateHealthUI(false);
    }

    public void RestoreMana(float amount)
    {
        if (amount <= 0f || IsDead)
        {
            return;
        }

        GainMana(amount);
    }

    public void AddReviveCoins(int amount)
    {
        if (amount <= 0 || IsDead || GameSelectionData.IsPvpModeActive())
        {
            return;
        }

        reviveCoins += amount;
        NotifyInventoryOrBuffChanged();
    }

    public void AddFullHealthPotions(int amount)
    {
        if (amount <= 0 || IsDead || GameSelectionData.IsPvpModeActive())
        {
            return;
        }

        fullHealthPotions = Mathf.Clamp(fullHealthPotions + amount, 0, maxFullPotions);
        NotifyInventoryOrBuffChanged();
    }

    public void AddFullManaPotions(int amount)
    {
        if (amount <= 0 || IsDead || GameSelectionData.IsPvpModeActive())
        {
            return;
        }

        fullManaPotions = Mathf.Clamp(fullManaPotions + amount, 0, maxFullPotions);
        NotifyInventoryOrBuffChanged();
    }

    private static readonly RandomPotionBuffType[] BuffCycleOrder =
    {
        RandomPotionBuffType.DamageBoost,
        RandomPotionBuffType.HitboxExpand,
        RandomPotionBuffType.Invulnerable
    };

    public int GetBuffPotionCount(RandomPotionBuffType buffType)
    {
        switch (buffType)
        {
            case RandomPotionBuffType.DamageBoost:
                return damageBoostPotions;
            case RandomPotionBuffType.HitboxExpand:
                return hitboxExpandPotions;
            case RandomPotionBuffType.Invulnerable:
                return invulnerablePotions;
            default:
                return 0;
        }
    }

    private void SetBuffPotionCount(RandomPotionBuffType buffType, int value)
    {
        int clamped = Mathf.Clamp(value, 0, Mathf.Max(1, maxBuffPotionsPerType));
        switch (buffType)
        {
            case RandomPotionBuffType.DamageBoost:
                damageBoostPotions = clamped;
                break;
            case RandomPotionBuffType.HitboxExpand:
                hitboxExpandPotions = clamped;
                break;
            case RandomPotionBuffType.Invulnerable:
                invulnerablePotions = clamped;
                break;
        }
    }

    private RandomPotionBuffType GetFirstAvailableBuffSlot()
    {
        for (int i = 0; i < BuffCycleOrder.Length; i++)
        {
            if (GetBuffPotionCount(BuffCycleOrder[i]) > 0)
            {
                return BuffCycleOrder[i];
            }
        }

        return RandomPotionBuffType.None;
    }

    public bool CanStoreRandomPotion(RandomPotionBuffType buffType = RandomPotionBuffType.None)
    {
        int maxCount = Mathf.Max(1, maxBuffPotionsPerType);
        if (buffType != RandomPotionBuffType.None)
        {
            return overwriteHeldPotion || GetBuffPotionCount(buffType) < maxCount;
        }

        return overwriteHeldPotion ||
               damageBoostPotions < maxCount ||
               hitboxExpandPotions < maxCount ||
               invulnerablePotions < maxCount;
    }

    public bool TryStoreRandomPotion(RandomPotionBuffType buffType, bool forceOverwrite = false)
    {
        return TryStoreRandomPotion(buffType, 1, forceOverwrite);
    }

    public bool TryStoreRandomPotion(RandomPotionBuffType buffType, int amount, bool forceOverwrite = false)
    {
        if (buffType == RandomPotionBuffType.None || amount <= 0 || IsDead || GameSelectionData.IsPvpModeActive())
        {
            return false;
        }

        int current = GetBuffPotionCount(buffType);
        int maxCount = Mathf.Max(1, maxBuffPotionsPerType);
        if (current >= maxCount && !overwriteHeldPotion && !forceOverwrite)
        {
            return false;
        }

        SetBuffPotionCount(buffType, current + amount);
        NotifyInventoryOrBuffChanged();
        return true;
    }

    public bool TryCycleOrStartBuffSelection()
    {
        if (IsDead || isTeleporting || GameSelectionData.IsPvpModeActive())
        {
            return false;
        }

        if (TotalBuffPotions <= 0)
        {
            if (selectedBuffSlot != RandomPotionBuffType.None || pendingBuffActivateTimer > 0f)
            {
                selectedBuffSlot = RandomPotionBuffType.None;
                pendingBuffActivateTimer = 0f;
                NotifyInventoryOrBuffChanged();
            }
            return false;
        }

        int currentIndex = System.Array.IndexOf(BuffCycleOrder, selectedBuffSlot);
        RandomPotionBuffType nextSlot = RandomPotionBuffType.None;

        for (int offset = 1; offset <= BuffCycleOrder.Length; offset++)
        {
            int idx = currentIndex < 0
                ? (offset - 1) % BuffCycleOrder.Length
                : (currentIndex + offset) % BuffCycleOrder.Length;

            RandomPotionBuffType candidate = BuffCycleOrder[idx];
            if (GetBuffPotionCount(candidate) > 0)
            {
                nextSlot = candidate;
                break;
            }
        }

        if (nextSlot == RandomPotionBuffType.None)
        {
            return false;
        }

        selectedBuffSlot = nextSlot;
        pendingBuffActivateTimer = BuffActivateDelay;
        NotifyInventoryOrBuffChanged();
        return true;
    }

    public bool TryUseHeldRandomPotion()
    {
        if (IsDead || isTeleporting || GameSelectionData.IsPvpModeActive())
        {
            return false;
        }

        RandomPotionBuffType buffToActivate =
            selectedBuffSlot != RandomPotionBuffType.None && GetBuffPotionCount(selectedBuffSlot) > 0
                ? selectedBuffSlot
                : GetFirstAvailableBuffSlot();

        if (buffToActivate == RandomPotionBuffType.None)
        {
            return false;
        }

        SetBuffPotionCount(buffToActivate, GetBuffPotionCount(buffToActivate) - 1);
        selectedBuffSlot = RandomPotionBuffType.None;
        pendingBuffActivateTimer = 0f;
        ActivateRandomBuff(buffToActivate);
        NotifyInventoryOrBuffChanged();
        return true;
    }

    public bool TryUseFullHealthPotion()
    {
        if (IsDead || isTeleporting || GameSelectionData.IsPvpModeActive())
        {
            return false;
        }

        if (fullHealthPotions <= 0)
        {
            return false;
        }

        if (!allowUsePotionAtFull && currentHealth >= maxHealth)
        {
            return false;
        }

        fullHealthPotions--;
        currentHealth = maxHealth;
        UpdateHealthUI(false);
        NotifyInventoryOrBuffChanged();
        return true;
    }

    public bool TryUseFullManaPotion()
    {
        if (IsDead || isTeleporting || GameSelectionData.IsPvpModeActive())
        {
            return false;
        }

        if (fullManaPotions <= 0)
        {
            return false;
        }

        if (!allowUsePotionAtFull && currentMana >= maxMana)
        {
            return false;
        }

        fullManaPotions--;
        currentMana = maxMana;
        UpdateManaUI(false);
        NotifyInventoryOrBuffChanged();
        return true;
    }

    public string GetActiveBuffSummary()
    {
        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        if (damageBoostTimer > 0f)
        {
            builder.Append($"DMG x{DamageMultiplier:0.#} ({damageBoostTimer:0.0}s)");
        }

        if (hitboxExpandTimer > 0f)
        {
            if (builder.Length > 0) builder.Append(" | ");
            builder.Append($"RANGE+ ({hitboxExpandTimer:0.0}s)");
        }

        if (potionInvulTimer > 0f)
        {
            if (builder.Length > 0) builder.Append(" | ");
            builder.Append($"SHIELD ({potionInvulTimer:0.0}s)");
        }

        return builder.ToString();
    }

    private void HandleLootAndPotionInputs()
    {
        if (GameSelectionData.IsPvpModeActive())
        {
            return;
        }

        if (Input.GetKeyDown(useRandomPotionKey))
        {
            TryCycleOrStartBuffSelection();
        }

        if (Input.GetKeyDown(useFullHpKey))
        {
            TryUseFullHealthPotion();
        }

        if (Input.GetKeyDown(useFullMpKey))
        {
            TryUseFullManaPotion();
        }
    }

    private void ActivateRandomBuff(RandomPotionBuffType buffType)
    {
        switch (buffType)
        {
            case RandomPotionBuffType.DamageBoost:
                damageBoostTimer = Mathf.Max(damageBoostTimer, damageBoostDuration);
                break;

            case RandomPotionBuffType.HitboxExpand:
                ActivateHitboxExpand(hitboxExpandDuration);
                break;

            case RandomPotionBuffType.Invulnerable:
                potionInvulTimer = Mathf.Max(potionInvulTimer, invulnerableBuffDuration);
                break;
        }

        UpdateBuffVisuals();
    }

    private void UpdateBuffTimers()
    {
        bool changed = false;

        if (selectedBuffSlot != RandomPotionBuffType.None)
        {
            if (GetBuffPotionCount(selectedBuffSlot) <= 0)
            {
                selectedBuffSlot = RandomPotionBuffType.None;
                pendingBuffActivateTimer = 0f;
                changed = true;
            }
            else if (pendingBuffActivateTimer > 0f)
            {
                pendingBuffActivateTimer = Mathf.Max(0f, pendingBuffActivateTimer - Time.deltaTime);
                if (pendingBuffActivateTimer <= 0f)
                {
                    RandomPotionBuffType buffToActivate = selectedBuffSlot;
                    SetBuffPotionCount(buffToActivate, GetBuffPotionCount(buffToActivate) - 1);
                    selectedBuffSlot = RandomPotionBuffType.None;
                    pendingBuffActivateTimer = 0f;
                    ActivateRandomBuff(buffToActivate);
                    changed = true;
                }
            }
        }

        if (damageBoostTimer > 0f)
        {
            damageBoostTimer = Mathf.Max(0f, damageBoostTimer - Time.deltaTime);
            if (damageBoostTimer <= 0f)
            {
                changed = true;
            }
        }

        if (hitboxExpandTimer > 0f)
        {
            hitboxExpandTimer = Mathf.Max(0f, hitboxExpandTimer - Time.deltaTime);
            if (hitboxExpandTimer <= 0f)
            {
                RestoreHitboxes();
                changed = true;
            }
        }

        if (potionInvulTimer > 0f)
        {
            potionInvulTimer = Mathf.Max(0f, potionInvulTimer - Time.deltaTime);
            if (potionInvulTimer <= 0f)
            {
                changed = true;
            }
        }

        UpdateBuffVisuals();
        if (changed)
        {
            NotifyInventoryOrBuffChanged();
        }
    }

    private void UpdateBuffVisuals()
    {
        if (spriteRend == null || invulTimer > 0f)
        {
            return;
        }

        if (potionInvulTimer > 0f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
            spriteRend.color = Color.Lerp(new Color(0.55f, 0.9f, 1f, 0.85f), Color.white, pulse);
        }
        else if (damageBoostTimer > 0f)
        {
            spriteRend.color = new Color(1f, 0.85f, 0.65f, 1f);
        }
        else
        {
            spriteRend.color = Color.white;
        }
    }

    private void CacheCombatHitboxes()
    {
        hitboxCache.Clear();
        HashSet<BoxCollider2D> seen = new HashSet<BoxCollider2D>();

        if (combatHitboxColliders != null && combatHitboxColliders.Length > 0)
        {
            for (int i = 0; i < combatHitboxColliders.Length; i++)
            {
                AddHitboxToCache(combatHitboxColliders[i], seen);
            }
            return;
        }

        BoxCollider2D[] allChildBoxes = GetComponentsInChildren<BoxCollider2D>(true);
        for (int nameIdx = 0; nameIdx < DefaultCombatHitboxNames.Length; nameIdx++)
        {
            string expectedName = DefaultCombatHitboxNames[nameIdx];
            for (int i = 0; i < allChildBoxes.Length; i++)
            {
                BoxCollider2D box = allChildBoxes[i];
                if (box != null && string.Equals(box.gameObject.name, expectedName, System.StringComparison.OrdinalIgnoreCase))
                {
                    AddHitboxToCache(box, seen);
                }
            }
        }

        if (hitboxCache.Count == 0)
        {
            HitboxDamage[] damageHitboxes = GetComponentsInChildren<HitboxDamage>(true);
            for (int i = 0; i < damageHitboxes.Length; i++)
            {
                if (damageHitboxes[i] != null)
                {
                    AddHitboxToCache(damageHitboxes[i].GetComponent<BoxCollider2D>(), seen);
                }
            }
        }
    }

    private void AddHitboxToCache(BoxCollider2D box, HashSet<BoxCollider2D> seen)
    {
        if (box == null || !seen.Add(box))
        {
            return;
        }

        hitboxCache.Add(new HitboxOriginalState
        {
            collider = box,
            originalSize = box.size,
            originalOffset = box.offset
        });
    }

    private void ActivateHitboxExpand(float duration)
    {
        if (hitboxCache.Count == 0)
        {
            CacheCombatHitboxes();
        }

        hitboxExpandTimer = Mathf.Max(hitboxExpandTimer, duration);
        if (!isHitboxExpanded)
        {
            isHitboxExpanded = true;
            ApplyExpandedHitboxes();
        }
    }

    private void ApplyExpandedHitboxes()
    {
        float facing = transform.localScale.x < 0f ? -1f : 1f;

        for (int i = 0; i < hitboxCache.Count; i++)
        {
            HitboxOriginalState entry = hitboxCache[i];
            if (entry.collider == null)
            {
                continue;
            }

            float scaleX = Mathf.Max(0.1f, hitboxExpandScale.x);
            float scaleY = Mathf.Max(0.1f, hitboxExpandScale.y);

            entry.collider.size = new Vector2(
                entry.originalSize.x * scaleX,
                entry.originalSize.y * scaleY);

            // BoxCollider2D.offset nằm trong local space nên tự lật theo localScale.x của Player.
            // Giữ đúng dấu của originalOffset.x (chỉ bù chiều nếu child không lật theo localScale.x).
            float childWorldSign = entry.collider.transform.lossyScale.x < 0f ? -1f : 1f;
            float facingCompensation = (childWorldSign * facing) >= 0f ? 1f : facing;
            float localForwardSign = Mathf.Abs(entry.originalOffset.x) > 0.001f
                ? Mathf.Sign(entry.originalOffset.x)
                : 1f;
            float expandedOffsetX =
                (entry.originalOffset.x * scaleX + hitboxExpandForwardOffset * localForwardSign) * facingCompensation;

            entry.collider.offset = new Vector2(expandedOffsetX, entry.originalOffset.y);
        }
    }

    private void RestoreHitboxes()
    {
        for (int i = 0; i < hitboxCache.Count; i++)
        {
            HitboxOriginalState entry = hitboxCache[i];
            if (entry.collider != null)
            {
                entry.collider.size = entry.originalSize;
                entry.collider.offset = entry.originalOffset;
            }
        }

        isHitboxExpanded = false;
    }

    private void ResetActiveBuffsAndHitboxes()
    {
        selectedBuffSlot = RandomPotionBuffType.None;
        pendingBuffActivateTimer = 0f;
        damageBoostTimer = 0f;
        hitboxExpandTimer = 0f;
        potionInvulTimer = 0f;
        invulTimer = 0f;

        if (hitboxCache.Count > 0)
        {
            RestoreHitboxes();
        }

        if (spriteRend != null)
        {
            spriteRend.color = Color.white;
        }
    }

    private void ClearCoroutineReferences()
    {
        teleportCoroutine = null;
        flashCoroutine = null;
        healthBarDamageTrailCoroutine = null;
        healthBarShakeCoroutine = null;
        healthBarFlashCoroutine = null;
        manaBarDamageTrailCoroutine = null;
        manaBarShakeCoroutine = null;
        manaBarFlashCoroutine = null;
    }

    private void NotifyInventoryOrBuffChanged()
    {
        InventoryOrBuffChanged?.Invoke();
    }

    public void Die()
    {
        FinalizeDeath();
    }

    private void FinalizeDeath()
    {
        if (isTeleporting) CancelTeleport();

        CancelInvoke();
        StopAllCoroutines();
        ClearCoroutineReferences();
        ResetActiveBuffsAndHitboxes();

        if (anim != null) anim.SetBool("isDead", true);
        if (rb != null) rb.linearVelocity = Vector2.zero;

        GameSaveManager.HandlePlayerDeath(this);

        this.enabled = false; // Tắt script 
        Died?.Invoke(this);

        // Hết người sống (PvE) => hiện "BẠN ĐÃ THUA" rồi về Home Screen
        GameOverScreen.NotifyPlayerDied(this);

        Destroy(gameObject, 2f);
    }
}
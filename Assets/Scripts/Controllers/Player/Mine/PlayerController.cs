using UnityEngine;
using UnityEngine.UI; // Bắt buộc phải có để điều khiển Thanh Máu

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public class PlayerController : MonoBehaviour
{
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
                    healthBarDamageFill = damageFill.GetComponent<Image>();

                healthBarRoot = healthBarContainer.parent as RectTransform;
                if (healthBarRoot != null)
                    healthBarRootPosition = healthBarRoot.anchoredPosition;
            }
        }
        UpdateHealthUI(false);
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

        // Nếu nguồn sát thương là chính bản thân mình (hoặc con cái của mình), thì từ chối nhận sát thương!
        if (damageSource != null && (damageSource == gameObject || damageSource.transform.IsChildOf(transform)))
        {
            return;
        }

        if (anim.GetBool("isDead")) return;
        if (invulTimer > 0f) return;
        if (isBlocking) return;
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
            anim.SetTrigger("Skill1");
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            return;
        }

        if (Input.GetKeyDown(skill2Key))
        {
            anim.SetTrigger("Skill2");
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            return;
        }

        if (Input.GetKeyDown(skill3Key))
        {
            anim.SetTrigger("Skill3");
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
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
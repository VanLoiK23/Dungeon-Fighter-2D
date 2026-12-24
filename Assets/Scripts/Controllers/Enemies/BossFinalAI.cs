using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class BossFinalAI : WizardHellAI
{

    [Header("Boss Final - Shield Alignment")]
    public bool autoFitShieldToBoss = true;
    public float shieldRadiusMultiplier = 1.15f;
    public Vector2 bossShieldOffset = new Vector2(0.3f, 1.45f);

    [Header("Boss Final - Run & Animator")]
    public float runSpeed = 5.2f;
    public float runAnimThreshold = 3.5f;
    public string speedParamName = "Speed";
    public string dashTriggerName = "Dash";
    public string[] comboTriggers = { "Attack1", "Attack2", "Attack3" };
    public bool forceFlameWaveOnCombo3 = true;

    [Header("Boss Final - Combo 3 Shockwave & Knockback")]
    public bool enableCombo3Shockwave = true;
    public float shockwaveRadius = 3.4f;
    public float shockwaveKnockbackForce = 11f;
    public float shockwaveKnockbackUp = 3.2f;
    public float shockwaveDamageMultiplier = 1.15f;
    public bool shockwaveSpawnDualWaves = true;

    [Header("Boss Final - Soul Cleave / Flame Wave")]
    public bool enableFlameWave = true;
    public GameObject flameWavePrefab;
    public float flameWaveCooldown = 9f;
    public float flameWaveMinDistance = 5.0f;
    public float flameWaveSpeed = 9.0f;
    public float flameWaveMaxDistance = 14f;
    public float flameWaveAngleOffset = 0f;
    public float flameWaveDamageMultiplier = 1.25f;
    private float lastFlameWaveTime = -999f;

    [Header("Boss Final - Execution Rush")]
    public bool enableExecutionRush = true;
    public float rushMinDistance = 2.5f;
    public float rushMaxDistance = 8.5f;
    public float rushCooldown = 11f;
    public float rushTelegraphDuration = 0.65f;
    public float rushDistance = 8.5f;
    public float rushTelegraphExtraReach = 1.2f;
    public float rushDuration = 0.35f;
    public float rushPostDelay = 0.45f;
    public float rushDamageMultiplier = 1.4f;
    public float rushHitRadius = 2.4f;
    public float rushKnockbackForce = 9.5f;
    public bool useAnimationEventForRushDash = true;
    public GameObject fireTrailPrefab;
    public float fireTrailInterval = 0.14f;
    public float fireTrailLifetime = 2.5f;
    public Color telegraphColor = new Color(0.15f, 0.95f, 1f, 0.9f);
    public float telegraphWidth = 0.14f;
    private float lastRushTime = -999f;

    [Header("Boss Final - Animation Event Dash")]
    public float animEventDashDistance = 3.5f;
    public float animEventDashDuration = 0.18f;
    public float animEventDefaultBurstSpeed = 16f;

    private LineRenderer telegraphLine;
    private bool isExecutingBossSkill = false;
    private bool isAnimDashing = false;
    private float activeRushDir = 1f;
    private int bossComboStepCounter = 0;


    [System.Serializable]
    public struct SummonPhase
    {
        public string phaseName;
        public GameObject[] enemyPrefabs;
        public Transform[] spawnPoints;
        public float[] yOffsets; // Tùy chọn: bù độ cao riêng cho từng con trong phase (vd con xanh để 0.8f nếu cần)
    }
    [Header("Boss Final - 3 Health Bars")]
    public bool useThreeHealthBars = true;
    public int healthBarsCount = 3;
    public Image[] healthBarFills; // Gán 3 thanh theo thứ tự từ dưới lên (hoặc từ thấp đến cao)
    public Color[] healthBarColors =
    {
        new Color(0.85f, 0.15f, 0.15f, 1f),
        new Color(0.95f, 0.55f, 0.1f, 1f),
        new Color(0.15f, 0.85f, 0.95f, 1f)
    };

    [Header("Boss Final - Ultimate Summon (30s After First Detection)")]
    public bool enableUltimateSummon = true;
    public string ultimateTriggerName = "Ultimate";
    public float ultimateCooldown = 30f;
    public SummonPhase[] summonPhases = new SummonPhase[3];
    public float summonSpacing = 1.6f;
    public float emergeDepth = 1.4f;
    public float emergeDuration = 0.65f;
    public int maxAliveSummons = 8;

    private bool hasDetectedPlayerOnce = false;
    private float nextUltimateTime = -1f;
    private int ultimatePhaseIndex = 0;
    private readonly System.Collections.Generic.List<GameObject> activeSummons = new();

    protected override bool RecordDefeatInSave => false;

    protected override void Start()
    {
        base.Start();
        CreateTelegraphLine();
        FitShieldRingToBoss();
    }

    protected override void Update()
    {
        if (isDead) return;

        if (isExecutingBossSkill)
        {
            UpdateEnrageState();
            UpdateSoulShieldCycle();
            SyncHealthCanvasScale();
            return;
        }

        FindNearestPlayer();
        if (player == null)
        {
            Patrol();
            SyncHealthCanvasScale();
            return;
        }

        float dist = Vector2.Distance(transform.position, player.position);
        bool inBounds = IsPlayerInBounds();

        if (enableExecutionRush && inBounds && !isAttacking && !isBlinking &&
        dist >= rushMinDistance && dist <= rushMaxDistance &&
        Time.time >= lastRushTime + rushCooldown && CanStartBossSkill())
        {
            StartCoroutine(ExecutionRushRoutine());
            return;
        }

        if (enableFlameWave && inBounds && !isAttacking && !isBlinking &&
        dist >= flameWaveMinDistance && dist <= detectionRange + 5f &&
        Time.time >= lastFlameWaveTime + flameWaveCooldown && CanStartBossSkill())
        {
            CastFlameWave();
        }

        base.Update();

        if (!isAttacking && !isBlinking && !isAnimDashing && inBounds &&
        dist > activeAttackRange && dist <= detectionRange && anim != null)
        {
            float targetRunSpeed = Mathf.Max(runSpeed, runAnimThreshold + 0.5f);
            anim.SetFloat(speedParamName, targetRunSpeed);
        }

        if (!hasDetectedPlayerOnce && inBounds && dist <= detectionRange)
        {
            hasDetectedPlayerOnce = true;
            nextUltimateTime = Time.time + ultimateCooldown;
        }

        if (enableUltimateSummon && hasDetectedPlayerOnce && !isExecutingBossSkill && !isAttacking && !isBlinking &&
        Time.time >= nextUltimateTime && CanStartBossSkill())
        {
            nextUltimateTime = Time.time + ultimateCooldown;
            StartCoroutine(UltimateSummonRoutine());
            return;
        }

        UpdateThreeHealthBarsUI();
    }


    private IEnumerator UltimateSummonRoutine()
    {
        if (summonPhases == null || summonPhases.Length == 0) yield break;

        isExecutingBossSkill = true;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
        if (anim != null)
        {
            anim.SetFloat(speedParamName, 0f);
            if (!string.IsNullOrEmpty(ultimateTriggerName))
            {
                anim.ResetTrigger(ultimateTriggerName);
                anim.SetTrigger(ultimateTriggerName);
            }
        }

        int phaseIdx = ultimatePhaseIndex % summonPhases.Length;
        ultimatePhaseIndex = (ultimatePhaseIndex + 1) % summonPhases.Length;
        SummonPhase phase = summonPhases[phaseIdx];

        activeSummons.RemoveAll(go => go == null);

        if (phase.enemyPrefabs != null && phase.enemyPrefabs.Length > 0)
        {
            float groundY = hasLockedY ? lockedY : transform.position.y;
            float minX = pointA != null && pointB != null ? Mathf.Min(pointA.position.x, pointB.position.x) + 0.8f : transform.position.x - 8f;
            float maxX = pointA != null && pointB != null ? Mathf.Max(pointA.position.x, pointB.position.x) - 0.8f : transform.position.x + 8f;

            for (int i = 0; i < phase.enemyPrefabs.Length; i++)
            {
                if (activeSummons.Count >= maxAliveSummons) break;
                GameObject prefab = phase.enemyPrefabs[i];
                if (prefab == null) continue;

                Vector3 spawnPos;
                if (phase.spawnPoints != null && phase.spawnPoints.Length > 0)
                {
                    Transform sp = phase.spawnPoints[i % phase.spawnPoints.Length];
                    spawnPos = sp != null ? new Vector3(sp.position.x, groundY, transform.position.z) : transform.position;
                }
                else
                {
                    float offset = (i - (phase.enemyPrefabs.Length - 1) * 0.5f) * summonSpacing;
                    float x = Mathf.Clamp(transform.position.x + offset, minX, maxX);
                    spawnPos = new Vector3(x, groundY, transform.position.z);
                }

                float yOffset = (phase.yOffsets != null && i < phase.yOffsets.Length) ? phase.yOffsets[i] : 0f;
                Vector3 targetPos = spawnPos + Vector3.up * yOffset;

                GameObject minion = Instantiate(prefab, targetPos - Vector3.up * emergeDepth, Quaternion.identity);
                MarkAsSummoned(minion); // phải gọi trước khi Start() của minion chạy
                minion.SetActive(true);

                var map2AI = minion.GetComponent<EnemyAIMap2>();
                if (map2AI != null)
                {
                    map2AI.pointA = this.pointA;
                    map2AI.pointB = this.pointB;
                }

                var rangedAI = minion.GetComponent<RangedEnemyAI>();
                if (rangedAI != null)
                {
                    rangedAI.pointA = this.pointA;
                    rangedAI.pointB = this.pointB;
                }

                var enemyAI = minion.GetComponent<EnemyAI>();
                if (enemyAI != null)
                {
                    enemyAI.pointA = this.pointA;
                    enemyAI.pointB = this.pointB;
                }

                var wizardAI = minion.GetComponent<WizardHellAI>();
                if (wizardAI != null)
                {
                    wizardAI.pointA = this.pointA;
                    wizardAI.pointB = this.pointB;
                }

                activeSummons.Add(minion);
                StartCoroutine(EmergeFromGroundRoutine(minion, targetPos));

            }
        }

        yield return new WaitForSeconds(emergeDuration + 0.35f);
        isExecutingBossSkill = false;
    }

    private IEnumerator EmergeFromGroundRoutine(GameObject minion, Vector3 targetGroundPos)
    {
        if (minion == null) yield break;

        Collider2D[] cols = minion.GetComponentsInChildren<Collider2D>();
        foreach (var c in cols) c.enabled = false;

        Rigidbody2D mRb = minion.GetComponent<Rigidbody2D>();
        RigidbodyType2D oldType = RigidbodyType2D.Dynamic;
        if (mRb != null)
        {
            oldType = mRb.bodyType;
            mRb.linearVelocity = Vector2.zero;
            mRb.bodyType = RigidbodyType2D.Kinematic;
        }

        Vector3 startPos = targetGroundPos - Vector3.up * emergeDepth;
        float elapsed = 0f;
        while (elapsed < emergeDuration && minion != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / emergeDuration));
            minion.transform.position = Vector3.Lerp(startPos, targetGroundPos, t);
            yield return null;
        }

        if (minion != null)
        {
            minion.transform.position = targetGroundPos;
            if (mRb != null) mRb.bodyType = oldType;
            foreach (var c in cols) if (c != null) c.enabled = true;

            WizardHellAI minionWizard = minion.GetComponent<WizardHellAI>();
            if (minionWizard != null) minionWizard.SetLockedY(targetGroundPos.y);
        }
    }

    private static void MarkAsSummoned(GameObject minion)
    {
        foreach (var e in minion.GetComponentsInChildren<EnemyAI>(true)) e.isSummonedEnemy = true;
        foreach (var e in minion.GetComponentsInChildren<EnemyAIMap2>(true)) e.isSummonedEnemy = true;
        foreach (var e in minion.GetComponentsInChildren<RangedEnemyAI>(true)) e.isSummonedEnemy = true;
        foreach (var e in minion.GetComponentsInChildren<WizardHellAI>(true)) e.isSummonedEnemy = true;
    }

    private void UpdateThreeHealthBarsUI()
    {
        if (!useThreeHealthBars || healthBarFills == null || healthBarFills.Length == 0) return;

        int bars = Mathf.Max(1, healthBarsCount);
        float perBarMax = Mathf.Max(1f, (float)maxHealth / bars);
        float hp = Mathf.Clamp(currentHealth, 0f, maxHealth);

        for (int i = 0; i < healthBarFills.Length; i++)
        {
            Image bar = healthBarFills[i];
            if (bar == null) continue;

            float barStart = i * perBarMax;
            float fill = Mathf.Clamp01((hp - barStart) / perBarMax);
            bar.fillAmount = fill;
            bar.gameObject.SetActive(fill > 0f || i == 0);

            if (healthBarColors != null && i < healthBarColors.Length)
            bar.color = healthBarColors[i];
        }
    }

    private void FitShieldRingToBoss()
    {
        if (shieldRing == null) return;

        float radius = shieldRadius;
        Vector3 offset = new Vector3(bossShieldOffset.x, bossShieldOffset.y, 0f);

        if (autoFitShieldToBoss && spriteRenderer != null)
        {
            // Quy đổi bounds từ world sang local theo scale hiện tại
            float worldHeight = spriteRenderer.bounds.size.y;
            float worldWidth = spriteRenderer.bounds.size.x;
            float scaleY = Mathf.Max(0.01f, Mathf.Abs(transform.localScale.y));
            float scaleX = Mathf.Max(0.01f, Mathf.Abs(transform.localScale.x));

            float localRadius = Mathf.Max(worldHeight * 0.55f / scaleY, worldWidth * 0.42f / scaleX) * shieldRadiusMultiplier;
            radius = Mathf.Clamp(localRadius, 1.4f, 4.5f);

            Vector3 localCenter = transform.InverseTransformPoint(spriteRenderer.bounds.center);
            offset = new Vector3(localCenter.x * 0.5f, localCenter.y, 0f);
        }

        shieldRing.transform.localPosition = offset;
        shieldRing.startWidth = 0.11f;
        shieldRing.endWidth = 0.11f;

        const int segments = 48;
        shieldRing.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            shieldRing.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
        }
    }

    private bool CanStartBossSkill()
    {
        if (isExecutingBossSkill) return false;
        if (Time.time < lastBlinkTime + 1.2f) return false;
        if (Time.time < lastNovaTime + 1.0f) return false;
        return true;
    }

    protected override void ChasePlayer()
    {
        if (isAttacking || isExecutingBossSkill) return;

        float speed = Mathf.Max(chaseSpeed, runSpeed);
        if (anim != null) anim.SetFloat(speedParamName, Mathf.Max(speed, runAnimThreshold + 0.5f));
        MoveTowards(player.position, speed);
    }

    protected override void AttackPlayer()
    {
        if (isExecutingBossSkill || isDead || player == null) return;

        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        anim.SetFloat(speedParamName, 0f);

        if (isAttacking) return;
        if (Time.time < lastAttackTime + attackCooldown) return;

        isAttacking = true;
        lastAttackTime = Time.time;
        FaceTarget(player.position.x - transform.position.x);

        float dmgMult = isEnraged ? enrageDamageMultiplier : 1f;
        int stepSlot = bossComboStepCounter % 3;
        string triggerToFire = "Attack1";
        float delay = attackWindupDelay;

        if (comboSteps != null && comboSteps.Length > 0)
        {
            AttackComboStep step = comboSteps[comboIndex % comboSteps.Length];
            int baseDmg = step.damage > 0 ? step.damage : attackDamage;
            activeAttackDamage = Mathf.RoundToInt(baseDmg * dmgMult);
            activeAttackRange = attackRange * (step.rangeMultiplier > 0f ? step.rangeMultiplier : 1f);
            delay = step.windupDelay > 0f ? step.windupDelay : attackWindupDelay;

            if (comboTriggers != null && comboTriggers.Length > 0)
            triggerToFire = comboTriggers[stepSlot % comboTriggers.Length];
            else if (!string.IsNullOrEmpty(step.triggerName))
            triggerToFire = step.triggerName;

            comboIndex = (comboIndex + 1) % comboSteps.Length;
        }
        else
        {
            activeAttackDamage = Mathf.RoundToInt(attackDamage * dmgMult);
            activeAttackRange = attackRange;
            if (comboTriggers != null && comboTriggers.Length > 0)
            triggerToFire = comboTriggers[stepSlot % comboTriggers.Length];
        }

        anim.ResetTrigger("Attack");
        if (comboTriggers != null)
        {
            for (int i = 0; i < comboTriggers.Length; i++)
            {
                if (!string.IsNullOrEmpty(comboTriggers[i]))
                anim.ResetTrigger(comboTriggers[i]);
            }
        }
        anim.SetTrigger(triggerToFire);

        bossComboStepCounter++;

        if (!useAnimationEventForCombo)
        {
            CancelInvoke(nameof(DealDamageToPlayer));
            Invoke(nameof(DealDamageToPlayer), delay);
        }

        if (stepSlot == 2)
        {
            if (enableCombo3Shockwave)
            Invoke(nameof(CastCombo3Shockwave), Mathf.Max(0.12f, delay));

            if (forceFlameWaveOnCombo3 && Time.time >= lastFlameWaveTime + flameWaveCooldown)
            Invoke(nameof(CastFlameWave), Mathf.Max(0.22f, delay + 0.1f));
        }
    }

    public void CastCombo3Shockwave()
    {
        if (!enableCombo3Shockwave || isDead) return;

        float dirX = GetFacingSign();
        float groundY = hasLockedY ? lockedY : transform.position.y;
        Vector3 origin = new Vector3(transform.position.x, groundY, transform.position.z);

        float dmgMult = (isEnraged ? enrageDamageMultiplier : 1f) * shockwaveDamageMultiplier;
        int shockDamage = Mathf.RoundToInt(attackDamage * dmgMult);

        // Sóng năng lượng lan sát mặt đất
        GameObject prefabToUse = flameWavePrefab != null ? flameWavePrefab : firePrefab;
        if (prefabToUse != null)
        {
            if (shockwaveSpawnDualWaves)
            {
                SpawnWaveProjectile(prefabToUse, origin + Vector3.right * (dirX * 0.8f), new Vector2(dirX, 0f), shockDamage, flameWaveSpeed * 0.9f, flameWaveMaxDistance * 0.7f);
                SpawnWaveProjectile(prefabToUse, origin - Vector3.right * (dirX * 0.8f), new Vector2(-dirX, 0f), Mathf.RoundToInt(shockDamage * 0.75f), flameWaveSpeed * 0.75f, flameWaveMaxDistance * 0.5f);
            }
            else
            {
                SpawnWaveProjectile(prefabToUse, origin + Vector3.right * (dirX * 0.8f), new Vector2(dirX, 0f), shockDamage, flameWaveSpeed * 0.9f, flameWaveMaxDistance * 0.7f);
            }
        }

        // Đẩy lùi + sát thương vùng quanh cú chém xuống đất
        if (player != null)
        {
            float dist = Vector2.Distance(origin, player.position);
            if (dist <= shockwaveRadius)
            {
                PlayerController targetController = playerController != null
                ? playerController
                : player.GetComponent<PlayerController>();
                if (targetController == null) targetController = PlayerController.instance;

                if (targetController != null)
                targetController.TakeDamage(shockDamage, gameObject);

                Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();
                if (playerRb != null)
                {
                    float pushDir = Mathf.Sign(player.position.x - transform.position.x);
                    if (Mathf.Abs(pushDir) < 0.01f) pushDir = dirX;
                    playerRb.linearVelocity = new Vector2(pushDir * shockwaveKnockbackForce, Mathf.Max(playerRb.linearVelocity.y, shockwaveKnockbackUp));
                }
            }
        }
    }

    public void CastFlameWave()
    {
        if (!enableFlameWave || isDead) return;

        GameObject prefabToUse = flameWavePrefab != null ? flameWavePrefab : firePrefab;
        if (prefabToUse == null) return;

        lastFlameWaveTime = Time.time;

        float dirX = GetFacingSign();
        if (player != null)
        {
            float dx = player.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
            {
                dirX = Mathf.Sign(dx);
                FaceTarget(dx);
            }
        }

        float groundY = hasLockedY ? lockedY : transform.position.y;
        Vector3 spawnPos = fireSpawnPoint != null
        ? new Vector3(fireSpawnPoint.position.x, groundY, transform.position.z)
        : new Vector3(transform.position.x + dirX * 0.9f, groundY, transform.position.z);

        float dmgMult = (isEnraged ? enrageDamageMultiplier : 1f) * flameWaveDamageMultiplier;
        int waveDamage = Mathf.RoundToInt(attackDamage * dmgMult);

        SpawnWaveProjectile(prefabToUse, spawnPos, new Vector2(dirX, 0f), waveDamage, flameWaveSpeed, flameWaveMaxDistance);
    }

    private void SpawnWaveProjectile(GameObject prefab, Vector3 spawnPos, Vector2 dir, int damage, float speed, float maxDistance)
    {
        GameObject waveObj = Instantiate(prefab, spawnPos, Quaternion.identity);
        waveObj.SetActive(true);

        if (alignFireSpriteToDirection)
        {
            float zRot = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + flameWaveAngleOffset;
            waveObj.transform.localScale = new Vector3(
            Mathf.Abs(waveObj.transform.localScale.x),
            Mathf.Abs(waveObj.transform.localScale.y),
            waveObj.transform.localScale.z);
            waveObj.transform.rotation = Quaternion.Euler(0f, 0f, zRot);
        }

        Rigidbody2D waveRb = waveObj.GetComponent<Rigidbody2D>();
        if (waveRb != null)
        {
            waveRb.constraints = RigidbodyConstraints2D.FreezeRotation;
            waveRb.angularVelocity = 0f;
        }

        EnemyFireProjectile proj = waveObj.GetComponent<EnemyFireProjectile>();
        if (proj == null) proj = waveObj.AddComponent<EnemyFireProjectile>();

        proj.Launch(
        direction: dir.normalized,
        speed: speed,
        maxDistance: maxDistance,
        damage: damage,
        owner: gameObject,
        groundLayer: groundLayer,
        explosionDestroyDelay: novaExplosionDestroyDelay);
    }

    private IEnumerator ExecutionRushRoutine()
    {
        isExecutingBossSkill = true;
        lastRushTime = Time.time;
        lastNovaTime = Mathf.Max(lastNovaTime, Time.time - novaCooldown + 1.2f);
        lastBlinkTime = Mathf.Max(lastBlinkTime, Time.time - blinkCooldown + 1.5f);

        float dir = GetFacingSign();
        if (player != null)
        {
            float dx = player.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f) dir = Mathf.Sign(dx);
        }
        activeRushDir = dir;

        FaceTarget(dir);
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
        if (anim != null) anim.SetFloat(speedParamName, 0f);

        float groundY = hasLockedY ? lockedY : transform.position.y;
        Vector3 startPos = new Vector3(transform.position.x, groundY, transform.position.z);

        float minX = float.NegativeInfinity;
        float maxX = float.PositiveInfinity;
        if (pointA != null && pointB != null)
        {
            minX = Mathf.Min(pointA.position.x, pointB.position.x) + 0.5f;
            maxX = Mathf.Max(pointA.position.x, pointB.position.x) - 0.5f;
        }

        float rushTargetX = Mathf.Clamp(startPos.x + dir * rushDistance, minX, maxX);
        float telegraphTargetX = Mathf.Clamp(startPos.x + dir * (rushDistance + rushTelegraphExtraReach), minX, maxX);

        Vector3 rushEndPos = new Vector3(rushTargetX, groundY, transform.position.z);
        Vector3 telegraphEndPos = new Vector3(telegraphTargetX, groundY, transform.position.z);

        // 1. Cảnh báo xa hơn trước khi lao
        ShowTelegraph(startPos, telegraphEndPos);
        float teleTimer = 0f;
        while (teleTimer < rushTelegraphDuration)
        {
            if (isDead) { HideTelegraph(); yield break; }
            teleTimer += Time.deltaTime;
            yield return null;
        }
        HideTelegraph();

        // 2. Kích hoạt clip Dash (có sẵn chuẩn bị + chém)
        if (anim != null && !string.IsNullOrEmpty(dashTriggerName))
        {
            anim.ResetTrigger(dashTriggerName);
            anim.SetTrigger(dashTriggerName);
        }

        float actualDist = Mathf.Abs(rushEndPos.x - startPos.x);
        float speed = actualDist / Mathf.Max(0.08f, rushDuration);
        float elapsed = 0f;
        float nextTrailTime = 0f;
        bool dealtRushHit = false;

        int prevActiveDamage = activeAttackDamage;
        float prevActiveRange = activeAttackRange;
        float dmgMult = (isEnraged ? enrageDamageMultiplier : 1f) * rushDamageMultiplier;
        activeAttackDamage = Mathf.RoundToInt(attackDamage * dmgMult);
        activeAttackRange = rushHitRadius;

        while (elapsed < rushDuration)
        {
            if (isDead) break;
            elapsed += Time.deltaTime;

            if (!useAnimationEventForRushDash && rb != null)
            {
                rb.linearVelocity = new Vector2(dir * speed, 0f);
                rb.angularVelocity = 0f;
            }

            if (Time.time >= nextTrailTime)
            {
                nextTrailTime = Time.time + fireTrailInterval;
                SpawnFireTrail(new Vector3(transform.position.x, groundY, transform.position.z));
            }

            if (CheckAndHitPlayerOnRush(dir, !dealtRushHit))
            {
                dealtRushHit = true;
            }

            yield return null;
        }

        activeAttackDamage = prevActiveDamage;
        activeAttackRange = prevActiveRange;

        if (!useAnimationEventForRushDash && rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        yield return new WaitForSeconds(rushPostDelay);
        isExecutingBossSkill = false;
    }

    private bool CheckAndHitPlayerOnRush(float dir, bool applyDamage)
    {
        if (player == null) return false;

        Vector2 bossPos = transform.position;
        Vector2 playerPos = player.position;

        // Kiểm tra theo khoảng cách X dọc đường lướt + chênh lệch Y hợp lý
        float dx = (playerPos.x - bossPos.x) * dir;
        float dy = Mathf.Abs(playerPos.y - bossPos.y);
        bool inRushPath = dx >= -1.0f && dx <= rushHitRadius + 1.8f && dy <= 2.2f;
        bool nearCenter = Vector2.Distance(bossPos, playerPos) <= rushHitRadius;

        if (!inRushPath && !nearCenter) return false;

        if (applyDamage)
        {
            PlayerController targetController = playerController != null
            ? playerController
            : player.GetComponent<PlayerController>();
            if (targetController == null) targetController = PlayerController.instance;

            if (targetController != null)
            targetController.TakeDamage(activeAttackDamage, gameObject);
        }

        Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();
        if (playerRb != null)
        {
            playerRb.linearVelocity = new Vector2(dir * rushKnockbackForce, Mathf.Max(playerRb.linearVelocity.y, 2.2f));
        }
        return true;
    }

    private void SpawnFireTrail(Vector3 pos)
    {
        if (fireTrailPrefab == null) return;
        GameObject trail = Instantiate(fireTrailPrefab, pos, Quaternion.identity);
        trail.SetActive(true);
        Destroy(trail, fireTrailLifetime);
    }

    // --- Animation Events gắn trực tiếp vào clip dash / attack3 ---
    public void AnimEvent_Combo3Shockwave() => CastCombo3Shockwave();

    public void AnimEvent_RushTriggerHit() => CheckAndHitPlayerOnRush(activeRushDir, true);

    public void AnimEvent_DashStart(float distance)
    {
        if (isDead) return;
        float dir = GetFacingSign();
        float dist = distance > 0.05f ? distance : animEventDashDistance;
        StartCoroutine(DashStepRoutine(dir, dist, animEventDashDuration));
    }

    public void AnimEvent_DashStep()
    {
        if (isDead) return;
        float dir = GetFacingSign();
        StartCoroutine(DashStepRoutine(dir, animEventDashDistance, animEventDashDuration));
    }

    public void AnimEvent_DashMove(float speed) => AnimEvent_DashBurst(speed);

    public void AnimEvent_DashBurst(float speed)
    {
        if (isDead || rb == null) return;
        float dir = GetFacingSign();
        isAnimDashing = true;
        float burstSpeed = speed > 0.05f ? speed : animEventDefaultBurstSpeed;
        rb.linearVelocity = new Vector2(dir * burstSpeed, 0f);
        rb.angularVelocity = 0f;
    }

    public void AnimEvent_DashStop()
    {
        isAnimDashing = false;
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            rb.angularVelocity = 0f;
        }
    }

    private IEnumerator DashStepRoutine(float dir, float dist, float duration)
    {
        if (rb == null) yield break;
        isAnimDashing = true;

        float safeDuration = Mathf.Max(0.05f, duration);
        float speed = dist / safeDuration;
        float elapsed = 0f;

        while (elapsed < safeDuration && !isDead)
        {
            elapsed += Time.deltaTime;
            rb.linearVelocity = new Vector2(dir * speed, 0f);
            rb.angularVelocity = 0f;
            CheckAndHitPlayerOnRush(dir, false);
            yield return null;
        }

        AnimEvent_DashStop();
    }

    private float GetFacingSign()
    {
        float sign = transform.localScale.x >= 0f ? 1f : -1f;
        if (spriteFacesLeftByDefault) sign *= -1f;
        return sign;
    }

    private void CreateTelegraphLine()
    {
        GameObject lineObj = new GameObject("ExecutionRushTelegraph");
        lineObj.transform.SetParent(transform);
        lineObj.transform.localPosition = Vector3.zero;

        telegraphLine = lineObj.AddComponent<LineRenderer>();
        telegraphLine.useWorldSpace = true;
        telegraphLine.positionCount = 2;
        telegraphLine.startWidth = telegraphWidth;
        telegraphLine.endWidth = telegraphWidth;
        telegraphLine.material = new Material(Shader.Find("Sprites/Default"));
        telegraphLine.startColor = telegraphColor;
        telegraphLine.endColor = telegraphColor;
        telegraphLine.sortingOrder = spriteRenderer != null ? spriteRenderer.sortingOrder + 3 : 12;
        telegraphLine.enabled = false;
    }

    private void ShowTelegraph(Vector3 start, Vector3 end)
    {
        if (telegraphLine == null) return;
        telegraphLine.SetPosition(0, start + Vector3.up * 0.35f);
        telegraphLine.SetPosition(1, end + Vector3.up * 0.35f);
        telegraphLine.enabled = true;
    }

    private void HideTelegraph()
    {
        if (telegraphLine != null) telegraphLine.enabled = false;
    }

    private void SyncHealthCanvasScale()
    {
        if (healthCanvas != null)
        {
            healthCanvas.transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x), 1f, 1f);
        }
    }

    protected override void Die()
    {
        if (isDead) return;
        base.Die(); // đếm kill nằm trong base.Die()

        Debug.Log("[BossFinalAI] Boss defeated => schedule Victory UI.", this);
        CampaignVictoryTracker.EnsureInstance().ScheduleVictoryUI(1.8f);
    }

    protected override void OnDisable()
    {
        isExecutingBossSkill = false;
        isAnimDashing = false;
        HideTelegraph();
        base.OnDisable();
    }
}
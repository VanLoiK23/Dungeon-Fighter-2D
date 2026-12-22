using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class HitboxDamage : MonoBehaviour
{
    public enum AttackSourceOverride
    {
        AutoDetectFromAnimator,
        BasicAttack,
        Skill1,
        Skill2,
        Skill3,
        OtherSkill
    }

    public int damage = 20;
    public LayerMask enemyLayer;

    [Header("PvP Mana Settings")]
    [SerializeField] private AttackSourceOverride attackSourceOverride = AttackSourceOverride.AutoDetectFromAnimator;

    [SerializeField] private bool canDamage = false;
    private readonly List<Collider2D> hitEnemies = new List<Collider2D>();
    private readonly HashSet<GameObject> hitPvpTargets = new HashSet<GameObject>();
    private PlayerController ownerPlayer;
    private int playerHitboxLayer = -1;
    private Coroutine clearMemoryCoroutine;
    private bool wasCanDamage;

    private void Awake()
    {
        // Layer 7 là Enemy. Fallback này tránh hitbox Attack2/Attack3
        // tắc dame nếu prefab/scene quên cấu hình enemyLayer.
        if (enemyLayer == 0)
            enemyLayer = 1 << 7;

        ownerPlayer = GetComponentInParent<PlayerController>();
        playerHitboxLayer = LayerMask.NameToLayer("PlayerHitbox");
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        OnTriggerStay2D(collision);
    }

    // Giữ OnTriggerStay2D của bạn để bắt va chạm chuẩn hơn khi hitbox bật
    private void OnTriggerStay2D(Collider2D collision)
    {
        if (!canDamage)
            return;

        if (!wasCanDamage)
        {
            ClearHitBuffers();
            wasCanDamage = true;
        }

        // Chống gây sát thương nhiều lần lên cùng 1 mục tiêu trong 1 đòn đánh
        if (hitEnemies.Contains(collision))
            return;

        GameObject sourceObject = ownerPlayer != null
            ? ownerPlayer.gameObject
            : (transform.parent != null ? transform.parent.gameObject : gameObject);

        // 1. Xử lý chế độ đối kháng (PvP)
        if (GameSelectionData.IsPvpSceneActive())
        {
            if (IsIgnoredPvpCollider(collision))
                return;

            PlayerController attacker = ownerPlayer != null
                ? ownerPlayer
                : GetComponentInParent<PlayerController>();
            PlayerController otherPlayer = collision.GetComponentInParent<PlayerController>();

            if (attacker != null &&
                otherPlayer != null &&
                otherPlayer != attacker &&
                otherPlayer.gameObject != attacker.gameObject &&
                otherPlayer.isPlayer1 != attacker.isPlayer1 &&
                !otherPlayer.IsDead)
            {
                if (hitPvpTargets.Contains(otherPlayer.gameObject))
                    return;

                int effectiveDamage = GetEffectiveDamage();
                PlayerController.DamageHitResult hitResult = otherPlayer.TryTakeDamage(effectiveDamage, sourceObject);
                hitEnemies.Add(collision);
                hitPvpTargets.Add(otherPlayer.gameObject);
                RestartClearMemoryRoutine();

                if (hitResult == PlayerController.DamageHitResult.Hit ||
                    hitResult == PlayerController.DamageHitResult.Blocked)
                {
                    PlayerController.PvpAttackSource attackSource = ResolvePvpAttackSource(attacker);
                    attacker.RegisterPvpHitForMana(
                        attackSource,
                        hitResult == PlayerController.DamageHitResult.Blocked);
                }

                return;
            }
        }
        else if (collision.GetComponentInParent<PlayerController>() != null)
        {
            // Ở chế độ PvE (không phải map PvP), không bao giờ đánh trúng đồng đội
            return;
        }

        // 2. Xử lý đánh quái (PvE)
        if (((1 << collision.gameObject.layer) & enemyLayer) != 0)
        {
            // Quái Map 2 từ Git
            EnemyAIMap2 map2Enemy = collision.GetComponentInParent<EnemyAIMap2>();
            if (map2Enemy != null)
            {
                map2Enemy.TakeDamage(GetEffectiveDamage(), sourceObject);
                hitEnemies.Add(collision);
                RestartClearMemoryRoutine();
                return;
            }

            // Quái thường (đã sửa lỗi trùng biến enemy)
            EnemyAI enemy = collision.GetComponentInParent<EnemyAI>();
            if (enemy != null)
            {
                enemy.TakeDamage(GetEffectiveDamage(), sourceObject);
                hitEnemies.Add(collision);
                RestartClearMemoryRoutine();
                return;
            }

            // Quái đánh xa 
            RangedEnemyAI rangedEnemy = collision.GetComponentInParent<RangedEnemyAI>();
            if (rangedEnemy != null)
            {
                rangedEnemy.TakeDamage(GetEffectiveDamage(), sourceObject);
                hitEnemies.Add(collision);
                RestartClearMemoryRoutine();
                return;
            }

            //Wizard
            WizardHellAI wizard = collision.GetComponentInParent<WizardHellAI>(); 
            if (wizard != null) 
            { 
                wizard.TakeDamage(GetEffectiveDamage(), sourceObject);
                hitEnemies.Add(collision);
                RestartClearMemoryRoutine();
                return;
            }
        }
    }

    private bool IsIgnoredPvpCollider(Collider2D collision)
    {
        if (collision.GetComponent<HitboxDamage>() != null)
            return true;

        return playerHitboxLayer >= 0 && collision.gameObject.layer == playerHitboxLayer;
    }

    private PlayerController.PvpAttackSource ResolvePvpAttackSource(PlayerController attacker)
    {
        switch (attackSourceOverride)
        {
            case AttackSourceOverride.BasicAttack:
                return PlayerController.PvpAttackSource.BasicAttack;
            case AttackSourceOverride.Skill1:
                return PlayerController.PvpAttackSource.Skill1;
            case AttackSourceOverride.Skill2:
                return PlayerController.PvpAttackSource.Skill2;
            case AttackSourceOverride.Skill3:
                return PlayerController.PvpAttackSource.Skill3;
            case AttackSourceOverride.OtherSkill:
                return PlayerController.PvpAttackSource.OtherSkill;
        }

        PlayerController.PvpAttackSource animatorSource = attacker.GetCurrentPvpAttackSource();
        if (animatorSource != PlayerController.PvpAttackSource.BasicAttack)
        {
            return animatorSource;
        }

        string lowerName = gameObject.name.ToLowerInvariant();
        if (lowerName.Contains("skill1") || lowerName.Contains("skill 1"))
            return PlayerController.PvpAttackSource.Skill1;
        if (lowerName.Contains("skill2") || lowerName.Contains("skill 2"))
            return PlayerController.PvpAttackSource.Skill2;
        if (lowerName.Contains("skill3") || lowerName.Contains("skill 3"))
            return PlayerController.PvpAttackSource.Skill3;
        if (lowerName.Contains("rasegan"))
            return PlayerController.PvpAttackSource.OtherSkill;

        return PlayerController.PvpAttackSource.BasicAttack;
    }

    private int GetEffectiveDamage()
    {
        if (ownerPlayer == null)
        {
            ownerPlayer = GetComponentInParent<PlayerController>();
        }

        return ownerPlayer != null ? ownerPlayer.GetModifiedDamage(damage) : damage;
    }

    private void OnDisable()
    {
        if (clearMemoryCoroutine != null)
        {
            StopCoroutine(clearMemoryCoroutine);
            clearMemoryCoroutine = null;
        }

        ClearHitBuffers();
        wasCanDamage = false;
    }

    private void RestartClearMemoryRoutine()
    {
        if (clearMemoryCoroutine != null)
        {
            StopCoroutine(clearMemoryCoroutine);
        }

        clearMemoryCoroutine = StartCoroutine(ClearMemoryRoutine());
    }

    // Coroutine này đợi nửa giây rồi xóa trắng danh sách
    private IEnumerator ClearMemoryRoutine()
    {
        yield return new WaitForSeconds(0.5f);
        ClearHitBuffers();
        clearMemoryCoroutine = null;
    }

    private void ClearHitBuffers()
    {
        hitEnemies.Clear();
        hitPvpTargets.Clear();
    }

    // Phòng hờ trường hợp Animation gạt công tắc canDamage về False, ta cũng dọn dẹp luôn
    private void Update()
    {
        if (!canDamage)
        {
            wasCanDamage = false;
            if (hitEnemies.Count > 0 || hitPvpTargets.Count > 0)
            {
                if (clearMemoryCoroutine != null)
                {
                    StopCoroutine(clearMemoryCoroutine);
                    clearMemoryCoroutine = null;
                }

                ClearHitBuffers();
            }
        }
        else if (!wasCanDamage)
        {
            ClearHitBuffers();
            wasCanDamage = true;
        }
    }
}

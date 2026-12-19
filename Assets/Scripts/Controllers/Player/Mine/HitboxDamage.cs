using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class HitboxDamage : MonoBehaviour
{
    public int damage = 20;
    public LayerMask enemyLayer;
    
    [SerializeField] private bool canDamage = false;
    private List<Collider2D> hitEnemies = new List<Collider2D>();

    private void Awake()
    {
        // Layer 7 là Enemy. Fallback này tránh hitbox Attack2/Attack3
        // tắc dame nếu prefab/scene quên cấu hình enemyLayer.
        if (enemyLayer == 0)
            enemyLayer = 1 << 7;
    }

    // Giữ OnTriggerStay2D của bạn để bắt va chạm chuẩn hơn khi hitbox bật
    private void OnTriggerStay2D(Collider2D collision)
    {
        if (!canDamage)
            return;

        // Chống gây sát thương nhiều lần lên cùng 1 mục tiêu trong 1 đòn đánh
        if (hitEnemies.Contains(collision))
            return;

        // 1. Xử lý chế độ đối kháng (PvP) từ Git
        if (GameSelectionData.IsVersusMode)
        {
            PlayerController otherPlayer = collision.GetComponentInParent<PlayerController>();
            if (otherPlayer != null && otherPlayer.gameObject != transform.parent.gameObject)
            {
                otherPlayer.TakeDamage(damage, transform.parent.gameObject);
                hitEnemies.Add(collision);
                StartCoroutine(ClearMemoryRoutine());
                return;
            }
        }

        // 2. Xử lý đánh quái (PvE)
        if (((1 << collision.gameObject.layer) & enemyLayer) != 0)
        {
            // Quái Map 2 từ Git
            EnemyAIMap2 map2Enemy = collision.GetComponentInParent<EnemyAIMap2>();
            if (map2Enemy != null)
            {
                map2Enemy.TakeDamage(damage, transform.parent.gameObject);
                hitEnemies.Add(collision);
                StartCoroutine(ClearMemoryRoutine());
                return;
            }

            // Quái thường (đã sửa lỗi trùng biến enemy)
            EnemyAI enemy = collision.GetComponentInParent<EnemyAI>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage, transform.parent.gameObject);
                hitEnemies.Add(collision);
                StartCoroutine(ClearMemoryRoutine());
            }
        }
    }

    // Coroutine này đợi nửa giây rồi xóa trắng danh sách
    private IEnumerator ClearMemoryRoutine()
    {
        yield return new WaitForSeconds(0.5f);
        hitEnemies.Clear();
    }

    // Phòng hờ trường hợp Animation gạt công tắc canDamage về False, ta cũng dọn dẹp luôn
    private void Update()
    {
        if (!canDamage && hitEnemies.Count > 0)
        {
            hitEnemies.Clear();
        }
    }
}

using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class HitboxDamage : MonoBehaviour
{
    public int damage = 20;
    public LayerMask enemyLayer;
    
    [SerializeField] private bool canDamage = false;
    private List<Collider2D> hitEnemies = new List<Collider2D>();

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (canDamage && ((1 << collision.gameObject.layer & enemyLayer) != 0))
        {
            if (!hitEnemies.Contains(collision))
            {
                EnemyAI enemy = collision.GetComponent<EnemyAI>();
                if (enemy != null)
                {
                    enemy.TakeDamage(damage, transform.parent.gameObject);
                    hitEnemies.Add(collision); 
                    
                    // Bắt đầu đếm ngược để tự động xóa trí nhớ
                    StartCoroutine(ClearMemoryRoutine());
                }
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
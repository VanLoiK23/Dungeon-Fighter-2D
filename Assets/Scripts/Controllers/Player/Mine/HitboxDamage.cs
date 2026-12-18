using UnityEngine;

public class HitboxDamage : MonoBehaviour
{
    public int damage = 20;
    public LayerMask enemyLayer;
    
    // Thẻ này giúp biến canDamage hiện ra ngoài bảng Inspector để Record được
    [SerializeField] private bool canDamage = false;

    private void Awake()
    {
        // Layer 7 là Enemy. Fallback này tránh hitbox Attack2/Attack3
        // tắc dame nếu prefab/scene quên cấu hình enemyLayer.
        if (enemyLayer == 0)
            enemyLayer = 1 << 7;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!canDamage)
            return;

        if (GameSelectionData.IsVersusMode)
        {
            PlayerController otherPlayer = collision.GetComponentInParent<PlayerController>();
            if (otherPlayer != null && otherPlayer.gameObject != transform.parent.gameObject)
            {
                otherPlayer.TakeDamage(damage, transform.parent.gameObject);
                canDamage = false;
                return;
            }
        }

        if (((1 << collision.gameObject.layer) & enemyLayer) != 0)
        {
            EnemyAIMap2 map2Enemy = collision.GetComponentInParent<EnemyAIMap2>();
            if (map2Enemy != null)
            {
                map2Enemy.TakeDamage(damage, transform.parent.gameObject);
                canDamage = false;
                return;
            }

            EnemyAI enemy = collision.GetComponentInParent<EnemyAI>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage, transform.parent.gameObject);
                canDamage = false; 
            }
        }
    }
}
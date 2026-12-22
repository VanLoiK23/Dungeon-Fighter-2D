using UnityEngine;

public class EnemyFireProjectile : MonoBehaviour
{
    [Header("Animator Triggers")]
    [SerializeField] private string explodeTriggerName = "Explosion";

    private Vector2 moveDirection = Vector2.right;
    private float speed = 7f;
    private float maxDistance = 8f;
    private int damage = 12;
    private float explosionDestroyDelay = 0.6f;
    private LayerMask groundLayer;
    private GameObject owner;

    private Vector3 startPos;
    private Animator anim;
    private Collider2D col;
    private bool launched = false;
    private bool exploded = false;

    public void Launch(
        Vector2 direction,
        float speed,
        float maxDistance,
        int damage,
        GameObject owner,
        LayerMask groundLayer,
        float explosionDestroyDelay)
    {
        this.moveDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
        this.speed = Mathf.Max(0.1f, speed);
        this.maxDistance = Mathf.Max(0.1f, maxDistance);
        this.damage = damage;
        this.owner = owner;
        this.groundLayer = groundLayer;
        this.explosionDestroyDelay = Mathf.Max(0.1f, explosionDestroyDelay);

        startPos = transform.position;
        anim = GetComponent<Animator>();
        col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        // Lật sprite theo hướng bắn
        Vector3 scale = transform.localScale;
        // scale.x = Mathf.Abs(scale.x) * (this.moveDirection.x < 0f ? -1f : 1f);
        transform.localScale = scale;

        launched = true;
        exploded = false;
    }

    void Update()
    {
        if (!launched || exploded) return;

        transform.position += (Vector3)(moveDirection * speed * Time.deltaTime);

        if (Vector3.Distance(startPos, transform.position) >= maxDistance)
        {
            Explode();
        }
    }

  private void OnTriggerEnter2D(Collider2D other)
{
    if (!launched || exploded || other == null) return;

    // Bỏ qua chính chủ / con của quái
    if (owner != null && (other.gameObject == owner || other.transform.IsChildOf(owner.transform)))
        return;

    // Bỏ qua loot rớt trên sàn và đạn khác
    if (other.GetComponentInParent<WorldItemPickup>() != null ||
        other.GetComponentInParent<EnemyFireProjectile>() != null)
        return;

    // Bỏ qua vùng hitbox đòn đánh của Player (nếu không muốn đạn va vào hitbox)
    if (other.gameObject.layer == LayerMask.NameToLayer("PlayerHitbox"))
        return;

    // Check Player (ưu tiên parent có PlayerController)
    PlayerController pc = other.GetComponentInParent<PlayerController>();
    if (pc != null && (other.CompareTag("Player") || pc.CompareTag("Player")))
    {
        pc.TakeDamage(damage, owner);
        Explode();
        return;
    }

    // Bỏ qua CameraLimit, chỉ nổ khi chạm Ground thật
    if (other.name.Contains("CameraLimit"))
        return;

    if (groundLayer.value != 0 && ((1 << other.gameObject.layer) & groundLayer.value) != 0)
    {
        Explode();
    }
}

    private void Explode()
    {
        if (exploded) return;
        exploded = true;

        if (col != null) col.enabled = false;
        if (anim != null && !string.IsNullOrEmpty(explodeTriggerName))
        {
            anim.SetTrigger(explodeTriggerName);
        }

        Destroy(gameObject, explosionDestroyDelay);
    }
}
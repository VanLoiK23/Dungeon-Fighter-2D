using UnityEngine;

public sealed class VersusHitboxDamageBridge : MonoBehaviour
{
    private HitboxDamage hitboxDamage;

    private void Awake()
    {
        hitboxDamage = GetComponent<HitboxDamage>();
        Collider2D hitboxCollider = GetComponent<Collider2D>();
        if (hitboxCollider != null)
        {
            hitboxCollider.enabled = true;
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (hitboxDamage != null)
        {
            hitboxDamage.SendMessage(
                "OnTriggerEnter2D",
                collision,
                SendMessageOptions.DontRequireReceiver);
        }
    }
}

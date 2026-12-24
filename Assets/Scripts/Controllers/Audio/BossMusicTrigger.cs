using UnityEngine;

public class BossMusicTrigger : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private bool triggerOnce = true;

    private bool hasTriggered = false;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered && triggerOnce) return;

        if (other.CompareTag(playerTag))
        {
            hasTriggered = true;
            if (SceneBGMManager.Instance != null)
            {
                SceneBGMManager.Instance.PlayBossMusic();
            }
        }
    }
}
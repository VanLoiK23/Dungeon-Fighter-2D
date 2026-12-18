using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Loads a target scene after the required players have entered this trigger.
/// </summary>
public sealed class ScenePortal : MonoBehaviour
{
    [SerializeField] private string targetSceneName = "Map_2_Dark";

    private readonly HashSet<PlayerController> playersInPortal = new HashSet<PlayerController>();
    private int requiredPlayerCount;
    private bool isLoading;

    private void Awake()
    {
        requiredPlayerCount = GameSelectionData.HasSelection
            ? Mathf.Clamp(GameSelectionData.PlayerCount, 1, 2)
            : 1;

        Collider2D portalCollider = GetComponent<Collider2D>();
        if (portalCollider == null)
        {
            Debug.LogError("ScenePortal requires a Collider2D component.", this);
            return;
        }

        portalCollider.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null || isLoading)
        {
            return;
        }

        playersInPortal.Add(player);
        if (playersInPortal.Count >= requiredPlayerCount)
        {
            LoadTargetScene();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player != null)
        {
            playersInPortal.Remove(player);
        }
    }

    private void LoadTargetScene()
    {
        if (isLoading)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            Debug.LogError("ScenePortal target scene name is empty.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(targetSceneName))
        {
            Debug.LogError(
                $"Target scene '{targetSceneName}' is not enabled in Build Settings.",
                this);
            return;
        }

        isLoading = true;
        SceneManager.LoadScene(targetSceneName);
    }
}

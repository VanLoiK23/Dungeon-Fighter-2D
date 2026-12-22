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
    private bool isLoading;

    private void Awake()
    {
        Collider2D portalCollider = GetComponent<Collider2D>();
        if (portalCollider == null)
        {
            Debug.LogError("ScenePortal requires a Collider2D component.", this);
            return;
        }

        portalCollider.isTrigger = true;
    }

    private void Update()
    {
        if (!isLoading && playersInPortal.Count > 0)
        {
            TryLoadTargetSceneWhenAllLivingPlayersAreInside();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null || isLoading)
        {
            return;
        }

        playersInPortal.Add(player);
        TryLoadTargetSceneWhenAllLivingPlayersAreInside();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player != null)
        {
            playersInPortal.Remove(player);
        }
    }

    private void TryLoadTargetSceneWhenAllLivingPlayersAreInside()
    {
        playersInPortal.RemoveWhere(player => player == null || player.IsDead);

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        int livingPlayerCount = 0;
        int livingPlayersInPortal = 0;
        for (int i = 0; i < players.Length; i++)
        {
            PlayerController player = players[i];
            if (player == null || player.IsDead)
            {
                continue;
            }

            livingPlayerCount++;
            if (playersInPortal.Contains(player))
            {
                livingPlayersInPortal++;
            }
        }

        if (livingPlayerCount > 0 && livingPlayersInPortal >= livingPlayerCount)
        {
            LoadTargetScene();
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
        GameSaveManager.SaveBeforeSceneChange(targetSceneName);
        SceneManager.LoadScene(targetSceneName);
    }
}

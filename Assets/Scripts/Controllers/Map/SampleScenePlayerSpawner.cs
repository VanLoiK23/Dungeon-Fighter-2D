using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Spawns the selected character(s) from GameSelectionData when SampleScene loads
/// and wires camera tracking and health bars.
/// </summary>
public class SampleScenePlayerSpawner : MonoBehaviour
{
    [Header("Character Prefabs")]
    [SerializeField] private GameObject hanePrefab;
    [SerializeField] private GameObject minePrefab;
    [SerializeField] private GameObject characterThreePrefab;

    [Header("Spawn Settings")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Vector3 player2SpawnOffset = new Vector3(1.5f, 0f, 0f);
    [SerializeField] private int defaultCharacterIndex = GameSelectionData.MineCharacterIndex;

    [Header("Scene References")]
    [SerializeField] private CinemachineCamera cinemachineCamera;
    [SerializeField] private Image player1HealthBarFill;
    [SerializeField] private Image player2HealthBarFill;
    [SerializeField] private Image player1ManaBarFill;
    [SerializeField] private Image player2ManaBarFill;
    [SerializeField] private GameObject existingScenePlayer;

    private void Awake()
    {
        ResolveSceneReferences();
        DisablePlaceholderPlayer();

        int playerCount = GameSelectionData.HasSelection ? GameSelectionData.PlayerCount : 1;
        int player1CharacterIndex = GameSelectionData.HasSelection
            ? GameSelectionData.Player1CharacterIndex
            : defaultCharacterIndex;
        int player2CharacterIndex = GameSelectionData.HasSelection
            ? GameSelectionData.Player2CharacterIndex
            : GameSelectionData.MineCharacterIndex;

        Vector3 baseSpawnPosition = spawnPoint != null
            ? spawnPoint.position
            : new Vector3(5.8f, -4.05f, 0f);

        bool isPvpMode = GameSelectionData.IsPvpSceneActive();
        Image p1ManaFill = isPvpMode ? player1ManaBarFill : null;

        PlayerController player1 = SpawnPlayer(
            player1CharacterIndex,
            baseSpawnPosition,
            true,
            player1HealthBarFill,
            p1ManaFill);

        PlayerController player2 = null;
        if (playerCount >= 2)
        {
            GameObject player2BarRoot = null;
            Image p2HealthFill = ResolveOrCreatePlayer2Bar(
                player1HealthBarFill,
                ref player2HealthBarFill,
                ref player2BarRoot,
                "HealthBarFill",
                "HealthBarBG/HealthBarFill");
            Image p2ManaFill = isPvpMode
                ? ResolveOrCreatePlayer2Bar(
                    player1ManaBarFill,
                    ref player2ManaBarFill,
                    ref player2BarRoot,
                    "ManaBarFill",
                    "HealthBarBG/ManaBarFill")
                : null;
            player2 = SpawnPlayer(
                player2CharacterIndex,
                baseSpawnPosition + player2SpawnOffset,
                false,
                p2HealthFill,
                p2ManaFill);
        }

        if (player1 != null)
        {
            PlayerController.instance = player1;
        }

        ConfigureCameraTracking(player1, player2);
        ConfigureVersusHitboxes(player1, player2);
        ConfigureVersusMatch(player1, player2);
    }

    private void ResolveSceneReferences()
    {
        if (cinemachineCamera == null)
        {
            cinemachineCamera = FindFirstObjectByType<CinemachineCamera>();
        }

        if (player1HealthBarFill == null)
        {
            GameObject healthFillObj = GameObject.Find("HealthBarFill");
            if (healthFillObj != null)
            {
                player1HealthBarFill = healthFillObj.GetComponent<Image>();
            }
        }

        if (GameSelectionData.IsPvpSceneActive() && player1ManaBarFill == null)
        {
            GameObject manaFillObj = GameObject.Find("ManaBarFill");
            if (manaFillObj != null)
            {
                player1ManaBarFill = manaFillObj.GetComponent<Image>();
            }
        }
    }

    private void DisablePlaceholderPlayer()
    {
        if (existingScenePlayer != null && existingScenePlayer.activeSelf)
        {
            existingScenePlayer.SetActive(false);
        }

        if (spawnPoint != null &&
            spawnPoint.gameObject != existingScenePlayer &&
            spawnPoint.GetComponent<PlayerController>() != null &&
            spawnPoint.gameObject.activeSelf)
        {
            spawnPoint.gameObject.SetActive(false);
        }
    }

    private PlayerController SpawnPlayer(
        int characterIndex,
        Vector3 position,
        bool isPlayer1,
        Image healthBarFill,
        Image manaBarFill)
    {
        GameObject prefab = ResolveCharacterPrefab(characterIndex);
        if (prefab == null)
        {
            Debug.LogError(
                $"No character prefab assigned for character index {characterIndex}.",
                this);
            return null;
        }

        GameObject playerObj = Instantiate(prefab, position, Quaternion.identity);
        playerObj.name = isPlayer1 ? $"{prefab.name}_P1" : $"{prefab.name}_P2";
        playerObj.SetActive(true);

        PlayerController controller = playerObj.GetComponent<PlayerController>();
        if (controller != null)
        {
            controller.isPlayer1 = isPlayer1;
            controller.healthBarFill = healthBarFill;
            controller.manaBarFill = manaBarFill;
        }

        return controller;
    }

    private GameObject ResolveCharacterPrefab(int characterIndex)
    {
        switch (characterIndex)
        {
            case GameSelectionData.HaneCharacterIndex:
                if (hanePrefab != null) return hanePrefab;
                break;

            case GameSelectionData.MineCharacterIndex:
                if (minePrefab != null) return minePrefab;
                break;

            case GameSelectionData.ThirdCharacterIndex:
                if (characterThreePrefab != null) return characterThreePrefab;
                Debug.LogWarning(
                    "Character 3 prefab is not assigned on SampleScenePlayerSpawner. Falling back to available character.",
                    this);
                break;

            default:
                Debug.LogWarning(
                    $"Unknown character index {characterIndex}. Falling back to available character.",
                    this);
                break;
        }

        return minePrefab != null ? minePrefab : hanePrefab;
    }

    private static Image ResolveOrCreatePlayer2Bar(
        Image player1BarFill,
        ref Image player2BarFill,
        ref GameObject player2BarRoot,
        string fillObjectName,
        string relativeFillPath)
    {
        if (player2BarFill != null)
        {
            return player2BarFill;
        }

        if (player2BarRoot == null && player1BarFill == null)
        {
            return null;
        }

        if (player2BarRoot == null)
        {
            Transform barContainer = player1BarFill.transform.parent;
            Transform barRoot = barContainer != null ? barContainer.parent : null;
            if (barRoot == null || barRoot.parent == null)
            {
                return null;
            }

            player2BarRoot = Instantiate(barRoot.gameObject, barRoot.parent);
            player2BarRoot.name = $"{barRoot.name}_P2";

            if (barRoot is RectTransform p1Rect &&
                player2BarRoot.transform is RectTransform p2Rect)
            {
                Vector2 pos = p1Rect.anchoredPosition;
                pos.x = pos.x < 0f ? -pos.x : pos.x + p1Rect.sizeDelta.x + 20f;
                p2Rect.anchoredPosition = pos;
            }
        }

        Transform p2FillTransform = player2BarRoot.transform.Find(relativeFillPath);
        if (p2FillTransform != null)
        {
            player2BarFill = p2FillTransform.GetComponent<Image>();
        }
        else
        {
            player2BarFill = FindChildImageByName(player2BarRoot.transform, fillObjectName);
        }

        return player2BarFill;
    }

    private static Image FindChildImageByName(Transform root, string targetName)
    {
        Image[] images = root.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i].name == targetName)
            {
                return images[i];
            }
        }

        return null;
    }

    private void ConfigureCameraTracking(PlayerController player1, PlayerController player2)
    {
        if (cinemachineCamera == null)
        {
            return;
        }

        if (player1 != null && player2 == null)
        {
            cinemachineCamera.Target.TrackingTarget = player1.transform;
            return;
        }

        if (player1 == null && player2 != null)
        {
            cinemachineCamera.Target.TrackingTarget = player2.transform;
            return;
        }

        if (player1 != null && player2 != null)
        {
            GameObject targetObj = new GameObject("PlayersCameraTarget");
            TwoPlayerCameraTarget cameraTarget = targetObj.AddComponent<TwoPlayerCameraTarget>();
            cameraTarget.Initialize(player1.transform, player2.transform);
            cinemachineCamera.Target.TrackingTarget = targetObj.transform;
        }
    }

    private void ConfigureVersusMatch(PlayerController player1, PlayerController player2)
    {
        if (!GameSelectionData.IsPvpSceneActive() || player1 == null || player2 == null)
        {
            return;
        }

        VersusMatchManager matchManager = gameObject.AddComponent<VersusMatchManager>();
        matchManager.Initialize(player1, player2);
    }

    private static void ConfigureVersusHitboxes(PlayerController player1, PlayerController player2)
    {
        int playerLayer = LayerMask.NameToLayer("Player");
        int hitboxLayer = LayerMask.NameToLayer("PlayerHitbox");
        bool isPvpScene = GameSelectionData.IsPvpSceneActive();
        if (playerLayer >= 0 && hitboxLayer >= 0)
        {
            Physics2D.IgnoreLayerCollision(playerLayer, hitboxLayer, !isPvpScene);
        }

        if (!isPvpScene)
        {
            return;
        }

        ConfigureVersusHitboxes(player1);
        ConfigureVersusHitboxes(player2);
    }

    private static void ConfigureVersusHitboxes(PlayerController player)
    {
        if (player == null)
        {
            return;
        }

        HitboxDamage[] hitboxes = player.GetComponentsInChildren<HitboxDamage>(true);
        for (int i = 0; i < hitboxes.Length; i++)
        {
            if (hitboxes[i].GetComponent<VersusHitboxDamageBridge>() == null)
            {
                hitboxes[i].gameObject.AddComponent<VersusHitboxDamageBridge>();
            }
        }
    }

    private sealed class TwoPlayerCameraTarget : MonoBehaviour
    {
        private Transform firstTarget;
        private Transform secondTarget;

        public void Initialize(Transform first, Transform second)
        {
            firstTarget = first;
            secondTarget = second;
            UpdatePosition();
        }

        private void LateUpdate()
        {
            UpdatePosition();
        }

        private void UpdatePosition()
        {
            bool hasFirst = firstTarget != null && firstTarget.gameObject.activeInHierarchy;
            bool hasSecond = secondTarget != null && secondTarget.gameObject.activeInHierarchy;

            if (hasFirst && hasSecond)
            {
                transform.position = (firstTarget.position + secondTarget.position) * 0.5f;
            }
            else if (hasFirst)
            {
                transform.position = firstTarget.position;
            }
            else if (hasSecond)
            {
                transform.position = secondTarget.position;
            }
        }
    }
}

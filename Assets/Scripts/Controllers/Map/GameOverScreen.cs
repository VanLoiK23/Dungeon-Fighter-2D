using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Màn hình thua PvE. Tự tạo UI bằng code, không cần kéo thả trong Inspector.
public sealed class GameOverScreen : MonoBehaviour
{
    private const string HomeSceneName = "Home Screen";
    private const float ReturnDelay = 3f;

    private static GameOverScreen instance;

    public static bool IsShowing => instance != null;

    public static void NotifyPlayerDied(PlayerController deadPlayer)
    {
        if (GameSelectionData.IsPvpModeActive() || IsShowing) return;

        // Boss đã bị hạ thì ưu tiên màn hình Victory
        CampaignVictoryTracker tracker = CampaignVictoryTracker.Instance;
        if (VictoryCanvasUI.IsShowing || (tracker != null && tracker.IsVictoryPending)) return;

        // 2 người chơi: còn 1 người sống thì chưa thua
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player != null && player != deadPlayer && !player.IsDead) return;
        }

        instance = new GameObject("Game Over Screen").AddComponent<GameOverScreen>();
        Debug.Log("[GameOver] Tất cả người chơi đã chết => về Home Screen sau 3 giây.");
    }

    private void Awake()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3000;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject textObject = new GameObject("Game Over Text");
        textObject.transform.SetParent(transform, false);

        TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
        label.text = "BẠN ĐÃ THUA";
        label.fontSize = 110f;
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;

        RectTransform rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(ReturnDelay);
        Time.timeScale = 1f;
        SceneManager.LoadScene(HomeSceneName);
    }
}

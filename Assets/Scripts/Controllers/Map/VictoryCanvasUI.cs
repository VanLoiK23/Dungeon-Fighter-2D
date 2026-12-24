using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class VictoryCanvasUI : MonoBehaviour
{
    private const string VictoryClipResourcePath = "Audio/game win";

    [Header("UI Refs")]
    public GameObject victoryPanel;
    public TMP_Text titleText;
    public TMP_Text totalEnemiesText;
    public TMP_Text defeatedEnemiesText;

    [Header("Audio")]
    public AudioClip victoryClip;
    [Range(0f, 1f)] public float victoryVolume = 1f;
    public bool stopBgmOnVictory = true;

    [Header("Navigation")]
    public string mainMenuSceneName = "Home Screen";

    public static bool IsShowing { get; private set; }

    private bool hasShownVictory;
    private AudioSource victoryAudioSource;

    private void OnDestroy()
    {
        IsShowing = false;
    }

    private void Awake()
    {
        if (victoryPanel != null) victoryPanel.SetActive(false);

        victoryAudioSource = GetComponent<AudioSource>();
        if (victoryAudioSource == null)
            victoryAudioSource = gameObject.AddComponent<AudioSource>();

        victoryAudioSource.playOnAwake = false;
        victoryAudioSource.loop = false;
        victoryAudioSource.spatialBlend = 0f;
        victoryAudioSource.ignoreListenerPause = true;
    }

    public void ShowVictory()
    {
        if (hasShownVictory) return;
        hasShownVictory = true;
        IsShowing = true;

        // Bật cả chuỗi cha, kể cả khi script nằm trong object đang tắt
        for (Transform t = transform; t != null; t = t.parent)
            t.gameObject.SetActive(true);

        Canvas parentCanvas = GetComponentInParent<Canvas>(true);
        if (parentCanvas != null)
        {
            if (!parentCanvas.gameObject.activeSelf)
                parentCanvas.gameObject.SetActive(true);
            parentCanvas.enabled = true;
            if (parentCanvas.sortingOrder < 2000)
                parentCanvas.sortingOrder = 2000;
        }

        if (victoryPanel != null)
        {
            Transform current = victoryPanel.transform;
            while (current != null)
            {
                if (!current.gameObject.activeSelf)
                    current.gameObject.SetActive(true);
                current = current.parent;
            }
        }
        else
        {
            Debug.LogWarning("[VictoryCanvasUI] victoryPanel reference is null!", this);
        }

        CampaignVictoryTracker tracker = CampaignVictoryTracker.EnsureInstance();
        int total = tracker != null ? tracker.totalEnemiesAllMaps : 0;
        int defeated = tracker != null ? tracker.defeatedEnemiesAllMaps : 0;
        int summonedDefeated = tracker != null ? tracker.defeatedSummonedEnemies : 0;

        if (titleText != null) titleText.text = "CHIẾN THẮNG";
        if (totalEnemiesText != null) totalEnemiesText.text = $"Tổng quái: {total}";
        if (defeatedEnemiesText != null) defeatedEnemiesText.text = $"Đã hạ (3 màn): {defeated}";

        if (totalEnemiesText == null || defeatedEnemiesText == null)
            Debug.LogWarning("[VictoryCanvasUI] Chưa gán totalEnemiesText / defeatedEnemiesText trong Inspector!", this);

        Debug.Log($"[VictoryCanvasUI] ShowVictory => total={total}, defeated={defeated}, summonedDefeated={summonedDefeated}", this);

        PlayVictoryAudio();
        Time.timeScale = 0f;
    }

    private void PlayVictoryAudio()
    {
        AudioClip clipToPlay = victoryClip != null
            ? victoryClip
            : Resources.Load<AudioClip>(VictoryClipResourcePath);

        if (clipToPlay == null)
        {
            Debug.LogWarning($"[VictoryCanvasUI] Chưa gán victoryClip và không tìm thấy Resources/{VictoryClipResourcePath}", this);
            return;
        }

        if (stopBgmOnVictory && SceneBGMManager.Instance != null)
            SceneBGMManager.Instance.StopMusic();

        if (victoryAudioSource == null)
        {
            victoryAudioSource = gameObject.AddComponent<AudioSource>();
            victoryAudioSource.playOnAwake = false;
            victoryAudioSource.loop = false;
            victoryAudioSource.spatialBlend = 0f;
            victoryAudioSource.ignoreListenerPause = true;
        }

        victoryAudioSource.Stop();
        victoryAudioSource.PlayOneShot(clipToPlay, victoryVolume);
    }

    public void OnBackToMenu()
    {
        Time.timeScale = 1f;
        hasShownVictory = false;
        IsShowing = false;
        if (victoryAudioSource != null)
            victoryAudioSource.Stop();
        if (CampaignVictoryTracker.Instance != null)
            CampaignVictoryTracker.Instance.ResetCampaign();
        SceneManager.LoadScene(mainMenuSceneName);
    }
}
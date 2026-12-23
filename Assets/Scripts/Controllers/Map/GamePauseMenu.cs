using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GamePauseMenu : MonoBehaviour
{
    [SerializeField] private string homeSceneName = "Home Screen";

    private Canvas canvas;
    private GameObject panel;
    private Button settingsButton;
    private float previousTimeScale = 1f;
    private bool isPaused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneListener()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "Home Screen")
        {
            Time.timeScale = 1f;
            GamePauseMenu existingMenu = FindAnyObjectByType<GamePauseMenu>();
            if (existingMenu != null)
            {
                Destroy(existingMenu.gameObject);
            }
            return;
        }

        if (FindAnyObjectByType<GamePauseMenu>() == null)
        {
            new GameObject("Game Pause Menu").AddComponent<GamePauseMenu>();
        }
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        CreateMenu();
    }

    private void OnDestroy()
    {
        if (isPaused)
        {
            Time.timeScale = previousTimeScale;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused)
            {
                ContinueGame();
            }
            else
            {
                OpenMenu();
            }
        }
    }

    private void CreateMenu()
    {
        EnsureEventSystem();

        canvas = new GameObject("Pause Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        canvas.transform.SetParent(transform);

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        settingsButton = CreateButton(
            canvas.transform,
            "Settings",
            "SETTINGS",
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-115f, -70f),
            new Vector2(190f, 64f),
            new Color(0.12f, 0.12f, 0.16f, 0.95f));
        settingsButton.onClick.AddListener(OpenMenu);

        panel = new GameObject("Settings Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

        GameObject window = new GameObject("Settings Window", typeof(RectTransform), typeof(Image));
        window.transform.SetParent(panel.transform, false);
        RectTransform windowRect = window.GetComponent<RectTransform>();
        windowRect.sizeDelta = new Vector2(520f, 360f);
        windowRect.anchoredPosition = Vector2.zero;
        window.GetComponent<Image>().color = new Color(0.11f, 0.11f, 0.15f, 1f);

        CreateText(window.transform, "Settings Title", "SETTINGS", 44, FontStyles.Bold,
            new Vector2(0f, 105f), new Vector2(420f, 70f), Color.white);

        Button continueButton = CreateButton(
            window.transform,
            "Continue Game",
            "CONTINUE GAME",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 20f),
            new Vector2(390f, 72f),
            new Color(0.18f, 0.48f, 0.32f, 1f));
        continueButton.onClick.AddListener(ContinueGame);

        Button homeButton = CreateButton(
            window.transform,
            "Back to Home",
            "BACK TO HOME",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -80f),
            new Vector2(390f, 72f),
            new Color(0.55f, 0.18f, 0.18f, 1f));
        homeButton.onClick.AddListener(BackToHome);

        panel.SetActive(false);
    }

    private void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }
    }

    private Button CreateButton(
        Transform parent,
        string objectName,
        string label,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 position,
        Vector2 size,
        Color color)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = anchorMin;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        buttonObject.GetComponent<Image>().color = color;

        Button button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.82f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.selectedColor = Color.white;
        button.colors = colors;

        CreateText(buttonObject.transform, objectName + " Text", label, 30, FontStyles.Bold,
            Vector2.zero, size, Color.white);

        return button;
    }

    private static void CreateText(
        Transform parent,
        string objectName,
        string text,
        float fontSize,
        FontStyles style,
        Vector2 position,
        Vector2 size,
        Color color)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TMP_Text tmpText = textObject.GetComponent<TextMeshProUGUI>();
        tmpText.text = text;
        tmpText.fontSize = fontSize;
        tmpText.fontStyle = style;
        tmpText.color = color;
        tmpText.alignment = TextAlignmentOptions.Center;
        tmpText.raycastTarget = false;
    }

    public void OpenMenu()
    {
        if (panel == null || isPaused || VictoryCanvasUI.IsShowing || GameOverScreen.IsShowing)
        {
            return;
        }

        previousTimeScale = Time.timeScale;
        isPaused = true;
        Time.timeScale = 0f;
        panel.SetActive(true);

        if (settingsButton != null)
        {
            settingsButton.interactable = false;
        }
    }

    public void ContinueGame()
    {
        if (panel == null)
        {
            return;
        }

        panel.SetActive(false);
        isPaused = false;
        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;

        if (settingsButton != null)
        {
            settingsButton.interactable = true;
        }
    }

    public void BackToHome()
    {
        Time.timeScale = 1f;
        isPaused = false;

        if (Application.CanStreamedLevelBeLoaded(homeSceneName))
        {
            if (!GameSelectionData.IsPvpModeActive())
            {
                GameSaveManager.SaveCurrentGame();
            }

            SceneManager.LoadScene(homeSceneName);
        }
        else
        {
            Debug.LogError(
                $"Cannot load home scene '{homeSceneName}'. Add it to File > Build Settings > Scenes In Build.",
                this);
        }
    }
}
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class HomeSceneController : MonoBehaviour
{
    [SerializeField] private GameObject[] modePanels;
    [SerializeField] private GameObject playerCountPanel;
    [SerializeField] private GameObject saveMenuPanel;
    [SerializeField] private GameObject characterSelectionPanel;
    [SerializeField] private TextMeshProUGUI characterSelectionTitle;
    [SerializeField] private TextMeshProUGUI saveStatusText;
    [SerializeField] private string sampleSceneName = "SampleScene";
    [SerializeField] private string versusSceneName = "Arena_Map";

    private int currentModeIndex;
    private int selectedPlayerCount;
    private int selectedCharacterCount;
    private readonly int[] selectedCharacters = new int[2];
    private bool isVersusSelection;
    private bool isLoadGame;

    private void Start()
    {
        
        if (modePanels == null || modePanels.Length == 0)
        {
            Debug.LogError("Assign the mode panels in the HomeSceneController Inspector.", this);
            enabled = false;
            return;
        }

        ShowCurrentMode();
    }

    public void NextMode()
    {
        ChangeMode(1);
    }

    public void PreviousMode()
    {
        ChangeMode(-1);
    }

    public void SelectCurrentMode()
    {
        if (currentModeIndex == 0)
        {
            ShowPlayerCountPanel();
            return;
        }

        if (currentModeIndex == 1)
        {
            StartVersusCharacterSelection();
        }
    }

    public void ShowPlayModeSelectionPanel()
    {
        SelectCurrentMode();
    }

    public void ShowPlayerCountPanel()
    {
        if (playerCountPanel == null)
        {
            Debug.LogError("Player count panel is not assigned.", this);
            return;
        }

        HideSubPanels();
        playerCountPanel.SetActive(true);
        playerCountPanel.transform.SetAsLastSibling();
    }

    public void SelectOnePlayer()
    {
        SelectPlayerCount(1);
    }

    public void SelectTwoPlayers()
    {
        SelectPlayerCount(2);
    }

    public void SelectNewGame()
    {
        isLoadGame = false;
        StartDungeonCharacterSelection();
    }

    public void SelectLoadGame()
    {
        isLoadGame = true;
        isVersusSelection = false;

        if (selectedPlayerCount <= 0)
        {
            Debug.LogError("Select a player count before loading a game.", this);
            return;
        }

        if (!GameSaveManager.TryLoadSave(selectedPlayerCount))
        {
            ShowSaveStatus("Không tìm thấy bản lưu phù hợp hoặc dữ liệu lưu bị lỗi.");
            Debug.LogWarning(
                $"No valid {selectedPlayerCount}-player save exists.",
                this);
            return;
        }

        int player1Character = GameSaveManager.GetSavedCharacterIndex(1);
        int player2Character = selectedPlayerCount > 1
            ? GameSaveManager.GetSavedCharacterIndex(2)
            : 0;

        GameSelectionData.SetSelection(
            selectedPlayerCount,
            false,
            true,
            player1Character,
            player2Character);

        CampaignVictoryTracker.EnsureInstance().RestoreFromSave();

        LoadSelectedScene();
    }

    public void SelectCharacterOne()
    {
        SelectCharacter(1);
    }

    public void SelectCharacterTwo()
    {
        SelectCharacter(2);
    }

    public void SelectCharacterThree()
    {
        SelectCharacter(3);
    }

    private void ChangeMode(int direction)
    {
        if (modePanels == null || modePanels.Length == 0)
        {
            Debug.LogError("No mode panels are assigned to HomeSceneController.", this);
            return;
        }

        currentModeIndex = (currentModeIndex + direction + modePanels.Length) % modePanels.Length;
        HideSubPanels();
        ShowCurrentMode();
    }

    private void ShowCurrentMode()
    {
        for (int i = 0; i < modePanels.Length; i++)
        {
            if (modePanels[i] == null)
            {
                Debug.LogError($"Mode panel at index {i} is not assigned.", this);
                continue;
            }

            modePanels[i].SetActive(i == currentModeIndex);
        }
    }

    private void SelectPlayerCount(int playerCount)
    {
        selectedPlayerCount = playerCount;

        if (saveMenuPanel == null)
        {
            Debug.LogError("Save menu panel is not assigned.", this);
            return;
        }

        HideSubPanels();
        saveMenuPanel.SetActive(true);
        saveMenuPanel.transform.SetAsLastSibling();
    }

    private void StartDungeonCharacterSelection()
    {
        isVersusSelection = false;
        StartCharacterSelection();
    }

    private void StartVersusCharacterSelection()
    {
        isVersusSelection = true;
        isLoadGame = false;
        selectedPlayerCount = 2;
        StartCharacterSelection();
    }

    private void StartCharacterSelection()
    {
        if (characterSelectionPanel == null)
        {
            Debug.LogError("Character selection panel is not assigned.", this);
            return;
        }

        selectedCharacterCount = 0;
        System.Array.Clear(selectedCharacters, 0, selectedCharacters.Length);
        HideSubPanels();
        characterSelectionPanel.SetActive(true);
        characterSelectionPanel.transform.SetAsLastSibling();
        UpdateCharacterSelectionTitle();
    }

    private void SelectCharacter(int characterIndex)
    {
        if (selectedPlayerCount <= 0)
        {
            selectedPlayerCount = 1;
        }

        selectedCharacters[selectedCharacterCount] = characterIndex;
        selectedCharacterCount++;
        Debug.Log($"Player {selectedCharacterCount} selected character {characterIndex}.", this);

        if (selectedCharacterCount < selectedPlayerCount)
        {
            UpdateCharacterSelectionTitle();
            return;
        }

        characterSelectionPanel.SetActive(false);

        int player1Character = selectedCharacters[0];
        int player2Character = selectedPlayerCount > 1 ? selectedCharacters[1] : 0;

        if (!isLoadGame && !isVersusSelection)
        {
            CampaignVictoryTracker.EnsureInstance().ResetCampaign();
        }

        GameSaveManager.StartNewGame(
            selectedPlayerCount,
            player1Character,
            player2Character);

        GameSelectionData.SetSelection(
            selectedPlayerCount,
            isVersusSelection,
            isLoadGame,
            player1Character,
            player2Character);

        if (isVersusSelection)
        {
            Debug.Log(
                $"Entering Versus mode with P1 character {player1Character} and P2 character {player2Character}.",
                this);
        }
        else if (selectedPlayerCount == 1)
        {
            Debug.Log($"Starting dungeon game with character {player1Character}.", this);
        }
        else
        {
            Debug.Log(
                $"Starting dungeon game with P1 character {player1Character} and P2 character {player2Character}.",
                this);
        }

        LoadSelectedScene();
    }

    private void LoadSelectedScene()
    {
        string sceneName = isVersusSelection
            ? versusSceneName
            : (isLoadGame ? GameSaveManager.GetSceneToLoad() : sampleSceneName);
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("The selected scene name is not configured on HomeSceneController.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                $"Scene '{sceneName}' cannot be loaded. Add it to File > Build Settings > Scenes In Build.",
                this);
            return;
        }

        SceneManager.LoadScene(sceneName);
    }

    private void UpdateCharacterSelectionTitle()
    {
        if (characterSelectionTitle == null)
        {
            return;
        }

        if (selectedPlayerCount == 1)
        {
            characterSelectionTitle.text = "CHỌN NHÂN VẬT";
            return;
        }

        characterSelectionTitle.text =
            $"CHỌN NHÂN VẬT - P{selectedCharacterCount + 1}";
    }

    private void ShowSaveStatus(string message)
    {
        if (saveStatusText != null)
        {
            saveStatusText.text = message;
            saveStatusText.gameObject.SetActive(true);
        }
    }

    private void HideSubPanels()
    {
        if (playerCountPanel != null)
        {
            playerCountPanel.SetActive(false);
        }

        if (saveMenuPanel != null)
        {
            saveMenuPanel.SetActive(false);
        }

        if (characterSelectionPanel != null)
        {
            characterSelectionPanel.SetActive(false);
        }
    }
}
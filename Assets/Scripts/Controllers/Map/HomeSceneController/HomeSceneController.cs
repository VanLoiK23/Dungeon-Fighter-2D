using UnityEngine;
using TMPro;

public class HomeSceneController : MonoBehaviour
{
    [SerializeField] private GameObject[] modePanels;
    [SerializeField] private GameObject playerCountPanel;
    [SerializeField] private GameObject saveMenuPanel;
    [SerializeField] private GameObject characterSelectionPanel;
    [SerializeField] private TextMeshProUGUI characterSelectionTitle;

    private int currentModeIndex;
    private int selectedPlayerCount;
    private int selectedCharacterCount;
    private readonly int[] selectedCharacters = new int[2];
    private bool isVersusSelection;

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
        StartDungeonCharacterSelection();
    }

    public void SelectLoadGame()
    {
        StartDungeonCharacterSelection();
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
        HideSubPanels();
        characterSelectionPanel.SetActive(true);
        characterSelectionPanel.transform.SetAsLastSibling();
        UpdateCharacterSelectionTitle();
    }

    private void SelectCharacter(int characterIndex)
    {
        selectedCharacters[selectedCharacterCount] = characterIndex;
        selectedCharacterCount++;
        Debug.Log($"Player {selectedCharacterCount} selected character {characterIndex}.", this);

        if (selectedCharacterCount < selectedPlayerCount)
        {
            UpdateCharacterSelectionTitle();
            return;
        }

        characterSelectionPanel.SetActive(false);

        if (isVersusSelection)
        {
            Debug.Log(
                $"Entering Versus mode with P1 character {selectedCharacters[0]} and P2 character {selectedCharacters[1]}.",
                this);
            return;
        }

        if (selectedPlayerCount == 1)
        {
            Debug.Log($"Starting dungeon game with character {selectedCharacters[0]}.", this);
            return;
        }

        Debug.Log(
            $"Starting dungeon game with P1 character {selectedCharacters[0]} and P2 character {selectedCharacters[1]}.",
            this);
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

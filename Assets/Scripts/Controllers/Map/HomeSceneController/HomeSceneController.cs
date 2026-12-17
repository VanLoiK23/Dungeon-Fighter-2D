using UnityEngine;

public class HomeSceneController : MonoBehaviour
{
    [SerializeField] private GameObject[] modePanels;

    private int currentModeIndex;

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

    private void ChangeMode(int direction)
    {
        if (modePanels == null || modePanels.Length == 0)
        {
            Debug.LogError("No mode panels are assigned to HomeSceneController.", this);
            return;
        }

        currentModeIndex = (currentModeIndex + direction + modePanels.Length) % modePanels.Length;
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
}

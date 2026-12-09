using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class AccusationManager : MonoBehaviour
{
    private GameManager gameManager;

    [Header("Scene UI")]
    [SerializeField] private GameObject selectionPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TextMeshProUGUI resultText;
    [SerializeField] private TextMeshProUGUI dayLabel;
    [SerializeField] private Button[] suspectButtons;
    [SerializeField] private TextMeshProUGUI[] suspectNames;

    private void Start()
    {
        if (GameManager.Instance == null)
            new GameObject("GameManager").AddComponent<GameManager>();
        gameManager = GameManager.Instance;
        if (gameManager.CaseStory == null || selectionPanel == null || resultPanel == null ||
            resultText == null || dayLabel == null || suspectButtons == null || suspectNames == null ||
            suspectButtons.Length != gameManager.CaseStory.characters.Count ||
            suspectNames.Length != suspectButtons.Length)
        {
            Debug.LogError("Accusation: configure the scene panels, labels, and one button per suspect.", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < gameManager.CaseStory.characters.Count; i++)
        {
            if (suspectButtons[i] == null || suspectNames[i] == null)
            {
                Debug.LogError("Accusation: a suspect button or name label is not assigned.", this);
                enabled = false;
                return;
            }
            suspectNames[i].text = gameManager.CaseStory.characters[i].characterName;
        }
        dayLabel.text = "Day " + gameManager.DayCycle;
        selectionPanel.SetActive(true);
        resultPanel.SetActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void SelectSuspect(int index)
    {
        if (!enabled || gameManager == null)
            return;
        if (index < 0 || index >= gameManager.CaseStory.characters.Count)
        {
            Debug.LogError("Accusation: suspect button index is outside the case roster.", this);
            return;
        }
        MakeAccusation(gameManager.CaseStory.characters[index]);
    }

    public void PassAccusation()
    {
        if (enabled && gameManager != null)
            gameManager.PassAccusation();
    }

    public void MakeAccusation(Character suspect)
    {
        if (suspect == null || !gameManager.CaseStory.characters.Contains(suspect))
        {
            Debug.LogError("Accusation: the selected suspect is not part of this case.", this);
            return;
        }

        resultText.text = suspect == gameManager.CaseStory.killer
            ? "Correct! " + suspect.characterName + " was the killer.\nGrade: " + gameManager.GetGrade()
            : "Incorrect. " + suspect.characterName + " was not the killer.\nThe killer was " +
              gameManager.CaseStory.killer.characterName + ".";
        selectionPanel.SetActive(false);
        resultPanel.SetActive(true);
    }

    public void ReturnToMainMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded("menu-main"))
        {
            Debug.LogError("Accusation: main menu is not available in Build Settings.", this);
            return;
        }
        SceneManager.LoadScene("menu-main");
    }
}

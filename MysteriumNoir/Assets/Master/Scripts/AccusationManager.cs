using System.Collections;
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
    [Tooltip("The Pass button. Found by name (\"Pass\") under the selection panel if left empty.")]
    [SerializeField] private RectTransform passButton;

    [Header("Next Day Transition")]
    [SerializeField, Min(0.01f)] private float slideDuration = 0.6f;
    [Tooltip("Delay between each row of suspects starting to slide.")]
    [SerializeField, Min(0f)] private float rowStagger = 0.08f;
    [SerializeField] private float passSlideDistance = 300f;
    [SerializeField, Min(0.01f)] private float dayFadeDuration = 0.8f;
    [Tooltip("How long the new day stays on screen before the next scene loads.")]
    [SerializeField, Min(0f)] private float dayHoldDuration = 1f;

    private bool transitioning;

    private void Start()
    {
        gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.IsCaseReady)
        {
            enabled = false;
            GameManager.ReturnToMenuForCase(this);
            return;
        }
        if (selectionPanel == null || resultPanel == null ||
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
        if (!enabled || gameManager == null || transitioning)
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
        if (!enabled || gameManager == null || transitioning)
            return;
        transitioning = true;
        StartCoroutine(NextDayTransition());
    }

    // Suspects 1/3/5 slide left, 2/4/6 slide right, Pass slides up and fades,
    // then the next day's label fades in before the scene changes.
    private IEnumerator NextDayTransition()
    {
        foreach (Button button in suspectButtons)
            button.interactable = false;

        if (passButton == null)
        {
            Transform found = selectionPanel.transform.Find("Pass");
            passButton = found != null ? (RectTransform)found : null;
        }
        CanvasGroup passGroup = null;
        if (passButton != null)
        {
            Button pass = passButton.GetComponent<Button>();
            if (pass != null)
                pass.interactable = false;
            passGroup = passButton.GetComponent<CanvasGroup>();
            if (passGroup == null)
                passGroup = passButton.gameObject.AddComponent<CanvasGroup>();
        }

        // Far enough to clear the screen from either column.
        float slideDistance = ((RectTransform)selectionPanel.transform).rect.width;
        int count = suspectButtons.Length;
        RectTransform[] suspects = new RectTransform[count];
        Vector2[] suspectStarts = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            suspects[i] = (RectTransform)suspectButtons[i].transform;
            suspectStarts[i] = suspects[i].anchoredPosition;
        }
        Vector2 passStart = passButton != null ? passButton.anchoredPosition : Vector2.zero;
        float dayStartAlpha = dayLabel.alpha;

        int rows = (count + 1) / 2;
        float slideTotal = slideDuration + rowStagger * Mathf.Max(0, rows - 1);
        for (float t = 0f; t < slideTotal; t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < count; i++)
            {
                float p = EaseInCubic(Mathf.Clamp01((t - rowStagger * (i / 2)) / slideDuration));
                float direction = i % 2 == 0 ? -1f : 1f;
                suspects[i].anchoredPosition = suspectStarts[i] + new Vector2(direction * slideDistance * p, 0f);
            }

            float k = Mathf.Clamp01(t / slideDuration);
            if (passButton != null)
            {
                passButton.anchoredPosition = passStart + new Vector2(0f, passSlideDistance * EaseInCubic(k));
                passGroup.alpha = 1f - k;
            }
            dayLabel.alpha = dayStartAlpha * (1f - k);
            yield return null;
        }
        for (int i = 0; i < count; i++)
            suspects[i].gameObject.SetActive(false);
        if (passButton != null)
            passButton.gameObject.SetActive(false);

        dayLabel.text = "Day " + (gameManager.DayCycle + 1);
        for (float t = 0f; t < dayFadeDuration; t += Time.unscaledDeltaTime)
        {
            dayLabel.alpha = Mathf.SmoothStep(0f, 1f, t / dayFadeDuration);
            yield return null;
        }
        dayLabel.alpha = 1f;

        yield return new WaitForSecondsRealtime(dayHoldDuration);
        gameManager.PassAccusation();
    }

    private static float EaseInCubic(float x) => x * x * x;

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

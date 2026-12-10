using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ConversationManager : MonoBehaviour
{
    // VARIABLES =====================================================================
    #region Variables
    [Header("Menu Objects")]
    [SerializeField] private GameObject selectionMenu;
    [SerializeField] private GameObject conversationMenu;

    [Header("Portraits")]
    [SerializeField] private List<CharacterJumble> selectionPortraits = new List<CharacterJumble>();
    [SerializeField] private CharacterJumble conversationPortrait;

    [Header("Conversation")]
    [SerializeField] private Transform scrollViewContent;
    [SerializeField] private GameObject messagePrefab;
    [SerializeField] private ScrollRect scrollView;
    [SerializeField] private TMP_InputField inputField;

    [Header("Story")]
    [SerializeField] private Story story;
    [SerializeField] private TextMeshProUGUI statusLabel;
    [Header("balancing variables")]
    [SerializeField] public float questions = 20;
    private bool isAwaitingResponse;
    private bool storyReady;
    private TextMeshProUGUI questionsLabel;
    private int selectedCharacter;
    public bool CanEndInterrogation => storyReady && questions <= 0 && !isAwaitingResponse;
    #endregion

    // START AND UPDATE =====================================================================
    #region Start & Update
    private void Start()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || !manager.IsCaseReady)
        {
            GameManager.ReturnToMenuForCase(this);
            return;
        }

        if (selectionMenu == null || conversationMenu == null || statusLabel == null)
        {
            Debug.LogError("ConversationManager: configure the interrogation menus and status label.", this);
            return;
        }

        manager.BindConversation(this);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        CreateAccusationButton();
        storyReady = true;
        statusLabel.text = "SELECT A CHARACTER";
        SetCharacterButtonsInteractable(true);
        CreateCharacterNames();
        OpenCharacterSelectionMenu();
    }

    private void CreateAccusationButton()
    {
        RectTransform template = PauseMenu.GetButtonTemplate();
        if (template == null) return;
        TextMeshProUGUI label;
        Button button = MainMenu.CreateStyledButton(template, (RectTransform)transform, Vector2.zero,
            600, SkipToAccusation, out label);
        button.name = "Skip to Accusation";
        label.text = "Skip to Accusation";
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0, 0);
        rect.anchoredPosition = new Vector2(350, 35);

        questionsLabel = Instantiate(template.Find("Text (TMP)").GetComponent<TextMeshProUGUI>(), transform);
        questionsLabel.name = "Questions Remaining";
        questionsLabel.fontSize = 28;
        questionsLabel.enableAutoSizing = false;
        questionsLabel.raycastTarget = false;
        RectTransform labelRect = questionsLabel.rectTransform;
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(1, 1);
        labelRect.anchoredPosition = new Vector2(-210, -50);
        labelRect.sizeDelta = new Vector2(400, 50);
        UpdateQuestionLabel();
    }

    private void UpdateQuestionLabel()
    {
        if (questionsLabel != null)
            questionsLabel.text = "Questions remaining: " + questions;
    }

    public void SetStory(Story caseStory)
    {
        story = caseStory;
    }

    private void SetCharacterButtonsInteractable(bool interactable)
    {
        foreach (CharacterJumble portrait in selectionPortraits)
        {
            Button button = portrait.GetComponentInParent<Button>();
            if (button != null)
                button.interactable = interactable;
        }
    }

    private void CreateCharacterNames()
    {
        for (int i = 0; i < selectionPortraits.Count && i < story.characters.Count; i++)
        {
            Button button = selectionPortraits[i].GetComponentInParent<Button>();
            if (button == null) continue;
            RectTransform buttonRect = (RectTransform)button.transform;
            TextMeshProUGUI label = Instantiate(statusLabel, selectionMenu.transform);
            label.name = "Character Name";
            label.text = story.characters[i].characterName;
            label.fontSize = 28;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 28;
            label.raycastTarget = false;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = buttonRect.anchorMin;
            rect.anchorMax = buttonRect.anchorMax;
            rect.anchoredPosition = buttonRect.anchoredPosition + new Vector2(0, -buttonRect.rect.height / 2 - 22);
            rect.sizeDelta = new Vector2(350, 40);
        }
    }

    private void Update()
    {
        if (!storyReady || PauseMenu.InputBlocked)
            return;

        if(Input.GetKeyDown(KeyCode.Return) && 
            conversationMenu.activeInHierarchy &&  
            !String.IsNullOrWhiteSpace(inputField.text))
        {
            AskQuestion();
        }
    }
    #endregion

    // MENU VISIBILITY =====================================================================
    #region Menu Visibility
    public void OpenCharacterSelectionMenu()
    {
        selectionMenu.SetActive(true);
        conversationMenu.SetActive(false);

        for(int i = 0; i < selectionPortraits.Count; i++)
        {
            if (i < story.characters.Count)
            {
                Character character = story.characters[i];
                selectionPortraits[i].Generate(character.faceSeed);
                //selectionPortraits[i].gameObject.SetActive(true);
            }
            else
            {
                //selectionPortraits[i].gameObject.SetActive(false);
            }
        }

        for(int i = scrollViewContent.childCount - 1; i >= 0; i--)
        {
            Destroy(scrollViewContent.GetChild(i).gameObject);
        }
        UpdateScrollView();
    }

    public void OpenCharacterConversationMenu(int selection)
    {
        if (!storyReady || selection < 0 || selection >= story.characters.Count)
            return;

        selectionMenu.SetActive(false);
        conversationMenu.SetActive(true);

        selectedCharacter = selection;
        Character character = story.characters[selectedCharacter];
        conversationPortrait.Generate(character.faceSeed);

        foreach (ChatMessage previous in character.memory)
        {
            if (previous.role != "user" && previous.role != "assistant") continue;
            TextMeshProUGUI message = Instantiate(messagePrefab, scrollViewContent).GetComponent<TextMeshProUGUI>();
            message.text = (previous.role == "user" ? "You" : character.characterName) + ": " + previous.content;
        }
        UpdateScrollView();
        inputField.ActivateInputField();
        inputField.Select();
    }
    #endregion

    // QUESTION AND RESPONSE ============================================================
    #region Question and Response
    public void AskQuestion()
    {
        if (!storyReady || questions <= 0 || isAwaitingResponse || String.IsNullOrWhiteSpace(inputField.text))
        {
            return;
        }
        questions--;
        UpdateQuestionLabel();
        string question = inputField.text;
        TextMeshProUGUI message = Instantiate(messagePrefab, scrollViewContent).GetComponent<TextMeshProUGUI>();
        message.text = "You: " + question;
        UpdateScrollView();
        StartCoroutine(GetResponse(question));
        inputField.text = "";

        inputField.ActivateInputField();
        inputField.Select();        
    }

    public void SkipToAccusation()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("ConversationManager: no GameManager is available to open accusation.", this);
            return;
        }
        GameManager.Instance.Accuse();
    }

    private IEnumerator GetResponse(string input)
    {
        isAwaitingResponse = true;

        Character character = null;
        if (story != null && selectedCharacter >= 0 && selectedCharacter < story.characters.Count)
        {
            character = story.characters[selectedCharacter];
        }

        bool hasCharacter = character != null;
        string speaker = hasCharacter && !string.IsNullOrEmpty(character.characterName)
            ? character.characterName
            : "ChatGPT";

        TextMeshProUGUI message = Instantiate(messagePrefab, scrollViewContent).GetComponent<TextMeshProUGUI>();
        message.text = speaker + " is thinking...";
        message.fontStyle = FontStyles.Italic;
        UpdateScrollView();
        
        Task<string> responseTask = hasCharacter
            ? character.AnswerDetective(input)
            : AIManager.Instance.GenerateResponse(input);
        while (!responseTask.IsCompleted)
            yield return null;

        string response = null;
        if (responseTask.IsFaulted)
            Debug.LogException(responseTask.Exception, this);
        else if (responseTask.IsCanceled)
            Debug.LogError("ConversationManager: the suspect's response was canceled.", this);
        else
            response = responseTask.Result;

        if (string.IsNullOrWhiteSpace(response) && !responseTask.IsFaulted && !responseTask.IsCanceled)
            Debug.LogError("ConversationManager: the suspect did not return a response.", this);
        if (message != null)
        {
            message.text = string.IsNullOrWhiteSpace(response)
                ? "Unable to get a response."
                : speaker + ": " + response;
            message.fontStyle = FontStyles.Normal;
            UpdateScrollView();
        }
        isAwaitingResponse = false;
    }

    private void UpdateScrollView()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollViewContent.GetComponent<RectTransform>());
        Canvas.ForceUpdateCanvases();
        scrollView.verticalNormalizedPosition = 0f;
    }
    #endregion
}

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public class GameManager : MonoBehaviour
{
    #region attributes
    public static GameManager Instance {get; private set;}
    [Header("Scenes")]
    [SerializeField] public string Interogation = "level-conversation";
    [SerializeField] public string Investigation = "Appartments";
    [SerializeField] public string Accusation = "level-accusation";

    [Header("Grade thresholds (day cycles)")]
    [Min(1)] public int gradeSMaxCycle = 1;
    [Min(1)] public int gradeAMaxCycle = 2;
    [Min(1)] public int gradeBMaxCycle = 3;
    [Min(1)] public int gradeCMaxCycle = 4;
    [Min(1)] public int gradeDMaxCycle = 5;
    [Min(1)] public int gradeFStartCycle = 6;

    [Header("Investigation fade in")]
    [Min(0f)] public float investigationFadeDuration = 1f;
    public Color investigationFadeColor = Color.black;

    public Story CaseStory { get; private set; }
    public int DayCycle { get; private set; } = 1;

    [Header("Objects")]
    [SerializeField] public GameObject Player;
    [SerializeField] public ConversationManager ConversationManager;
    [SerializeField] public GameObject OutOfMoves;
    [SerializeField] public GameObject OutOfQuestions;
    [Header("Murder weapon objects")]
    public GameObject Knife;
    public GameObject Boombox;
    public GameObject FireExtinguisher;
    public GameObject Mug;
    public GameObject Wrench;
    public GameObject LeadPipe;
    private bool outOfMovesSetupFailed;
    private bool outOfQuestionsSetupFailed;
    private bool loadingScene;
    private enum GameState
    {
        Interogation,
        Investigation,
        Accusation
    }
    private GameState currentState;

    #endregion

    #region methods
    // Start is called before the first frame update
    void Start()
    {
        RefreshSceneReferences(SceneManager.GetActiveScene());
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A duplicate GameManager in the loaded scene is still subscribed until it is destroyed.
        if (Instance != this)
            return;
        RefreshSceneReferences(scene);
        if (scene.name == Investigation && investigationFadeDuration > 0f)
            StartCoroutine(FadeInScene(scene));
    }

    private IEnumerator FadeInScene(Scene scene)
    {
        // Created during sceneLoaded, before the first frame renders, so the scene never flashes.
        GameObject overlay = new GameObject("SceneFadeIn", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasGroup));
        SceneManager.MoveGameObjectToScene(overlay, scene);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        CanvasGroup group = overlay.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        RectTransform fillRect = (RectTransform)fill.transform;
        fillRect.SetParent(overlay.transform, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        Image image = fill.GetComponent<Image>();
        image.color = investigationFadeColor;
        image.raycastTarget = false;

        // The first frames after a load report the whole load time as their delta, which would
        // finish the fade instantly. Hold the cover for them and cap each step afterwards.
        group.alpha = 1f;
        yield return null;
        yield return null;
        for (float t = 0f; t < investigationFadeDuration; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            if (overlay == null)
                yield break;
            group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / investigationFadeDuration);
            yield return null;
        }
        if (overlay != null)
            Destroy(overlay);
    }

    private void RefreshSceneReferences(Scene scene)
    {
        Player = GameObject.Find("Player");
        Knife = FindWeaponObject(scene, "Knife");
        Boombox = FindWeaponObject(scene, "Boombox");
        FireExtinguisher = FindWeaponObject(scene, "Fire Extinguisher");
        Mug = FindWeaponObject(scene, "Mug");
        Wrench = FindWeaponObject(scene, "Wrench");
        LeadPipe = FindWeaponObject(scene, "Lead Pipe");

        string weapon = CaseStory != null ? CaseStory.weapon : null;
        UpdateWeaponFlag(Knife, "Knife", weapon);
        UpdateWeaponFlag(Boombox, "Boombox", weapon);
        UpdateWeaponFlag(FireExtinguisher, "Fire Extinguisher", weapon);
        UpdateWeaponFlag(Mug, "Mug", weapon);
        UpdateWeaponFlag(Wrench, "Wrench", weapon);
        UpdateWeaponFlag(LeadPipe, "Lead Pipe", weapon);

        if (scene.name == Investigation && !string.IsNullOrWhiteSpace(weapon))
        {
            GameObject selected = null;
            bool supported = true;
            if (WeaponNameMatches(weapon, "Knife")) selected = Knife;
            else if (WeaponNameMatches(weapon, "Boombox")) selected = Boombox;
            else if (WeaponNameMatches(weapon, "Fire Extinguisher")) selected = FireExtinguisher;
            else if (WeaponNameMatches(weapon, "Mug")) selected = Mug;
            else if (WeaponNameMatches(weapon, "Wrench")) selected = Wrench;
            else if (WeaponNameMatches(weapon, "Lead Pipe")) selected = LeadPipe;
            else supported = false;

            if (!supported)
                Debug.LogWarning("GameManager: unsupported murder weapon '" + weapon + "'.", this);
            else if (selected == null)
                Debug.LogWarning("GameManager: no scene object was found for murder weapon '" + weapon + "'.", this);
            else if (selected.GetComponent<InteractableObject>() == null)
                Debug.LogWarning("GameManager: murder weapon '" + weapon + "' has no InteractableObject component.", selected);
        }

        outOfMovesSetupFailed = false;
        outOfQuestionsSetupFailed = false;
        ConversationManager = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (ConversationManager conversation in root.GetComponentsInChildren<ConversationManager>(true))
            {
                if (conversation.isActiveAndEnabled)
                {
                    BindConversation(conversation);
                    break;
                }
            }
            if (ConversationManager != null)
                break;
        }
        if (OutOfMoves == null || OutOfMoves.scene != scene)
        {
            OutOfMoves = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "OutOfMoves")
                    {
                        OutOfMoves = child.gameObject;
                        break;
                    }
                }
                if (OutOfMoves != null)
                    break;
            }
        }
        if (OutOfMoves != null)
            OutOfMoves.SetActive(false);
        if (OutOfQuestions == null || OutOfQuestions.scene != scene)
        {
            OutOfQuestions = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "OutOfQuestions")
                    {
                        OutOfQuestions = child.gameObject;
                        break;
                    }
                }
                if (OutOfQuestions != null)
                    break;
            }
        }
        if (OutOfQuestions != null)
            OutOfQuestions.SetActive(false);
    }

    private GameObject FindWeaponObject(Scene scene, string weaponName)
    {
        GameObject namedObject = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                InteractableObject interactable = child.GetComponent<InteractableObject>();
                if (interactable != null && WeaponNameMatches(interactable.objectName, weaponName))
                    return child.gameObject;
                if (namedObject == null && WeaponNameMatches(child.name, weaponName))
                    namedObject = child.gameObject;
            }
        }
        return namedObject;
    }

    private bool WeaponNameMatches(string objectName, string weaponName)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(weaponName))
            return false;
        objectName = objectName.Trim();
        weaponName = weaponName.Trim();
        return string.Equals(objectName, weaponName, System.StringComparison.OrdinalIgnoreCase) ||
            (string.Equals(weaponName, "Lead Pipe", System.StringComparison.OrdinalIgnoreCase) &&
             string.Equals(objectName, "Pipe", System.StringComparison.OrdinalIgnoreCase));
    }

    private void UpdateWeaponFlag(GameObject obj, string weaponName, string selectedWeapon)
    {
        if (obj == null)
            return;
        InteractableObject interactable = obj.GetComponent<InteractableObject>();
        if (interactable != null)
            interactable.isMurderWeapon = WeaponNameMatches(selectedWeapon, weaponName);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        CaseStory = GetComponent<Story>();
        if (CaseStory == null)
            CaseStory = gameObject.AddComponent<Story>();
        if (SceneManager.GetActiveScene().name != "menu-main")
            CaseStory.ResetCase();
    }

    public void BindConversation(ConversationManager conversation)
    {
        ConversationManager = conversation;
        conversation.SetStory(CaseStory);
    }

    public void ShowOutOfMoves(Player player)
    {
        player.LockMovement();
        if (OutOfMoves == null && !outOfMovesSetupFailed)
        {
            OutOfMoves = CreateTransitionMenu("OutOfMoves", "Out of Moves",
                "Press Enter to begin interrogation");
            outOfMovesSetupFailed = OutOfMoves == null;
        }
        if (OutOfMoves != null)
            OutOfMoves.SetActive(true);
    }

    private GameObject CreateTransitionMenu(string objectName, string heading, string instruction)
    {
        RectTransform template = PauseMenu.GetButtonTemplate();
        if (template == null)
        {
            Debug.LogError("GameManager: cannot create " + objectName + " without the menu template.", this);
            return null;
        }

        GameObject overlay = new GameObject(objectName, typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        GameObject background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        RectTransform backgroundRect = (RectTransform)background.transform;
        backgroundRect.SetParent(overlay.transform, false);
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.88f);

        TextMeshProUGUI title = Instantiate(template.Find("Text (TMP)").GetComponent<TextMeshProUGUI>(), overlay.transform);
        title.name = objectName + " Title";
        title.text = heading;
        title.fontSize = 80;
        title.enableAutoSizing = false;
        title.raycastTarget = false;
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(0, 100);
        title.rectTransform.sizeDelta = new Vector2(900, 120);

        TextMeshProUGUI hint = Instantiate(title, overlay.transform);
        hint.name = objectName + " Hint";
        hint.text = instruction;
        hint.fontSize = 36;
        hint.rectTransform.anchoredPosition = new Vector2(0, -20);
        return overlay;
    }

    public void StartNewCase(bool startWithInterrogation = false)
    {
        LoadScene(startWithInterrogation ? Interogation : Investigation,
            startWithInterrogation ? GameState.Interogation : GameState.Investigation, newCase: true);
    }

    public void Interogate()
    {
        LoadScene(Interogation, GameState.Interogation);
    }
    public void Investigate()
    {
        LoadScene(Investigation, GameState.Investigation);
    }
    public void Accuse()
    {
        LoadScene(Accusation, GameState.Accusation);
    }

    public void PassAccusation()
    {
        LoadScene(Investigation, GameState.Investigation, true);
    }

    public string GetGrade()
    {
        if (DayCycle >= gradeFStartCycle) return "F";
        if (DayCycle <= gradeSMaxCycle) return "S";
        if (DayCycle <= gradeAMaxCycle) return "A";
        if (DayCycle <= gradeBMaxCycle) return "B";
        if (DayCycle <= gradeCMaxCycle) return "C";
        if (DayCycle <= gradeDMaxCycle) return "D";
        return "F";
    }

    private void LoadScene(string sceneName, GameState state, bool nextDay = false, bool newCase = false)
    {
        if (loadingScene)
            return;
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("GameManager: no scene is configured for " + state + ".", this);
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("GameManager: scene '" + sceneName + "' is not available in Build Settings.", this);
            return;
        }

        if (newCase)
        {
            CaseStory.ResetCase();
            DayCycle = 1;
        }
        StartCoroutine(LoadPreparedScene(sceneName, state, nextDay));
    }

    private IEnumerator LoadPreparedScene(string sceneName, GameState state, bool nextDay)
    {
        if (CaseStory == null || CaseStory.GenerationTask == null)
        {
            Debug.LogError("GameManager: the case has not been initialized.", this);
            yield break;
        }

        loadingScene = true;
        Scene sourceScene = SceneManager.GetActiveScene();
        System.Threading.Tasks.Task generation = CaseStory.GenerationTask;
        GameObject loading = null;
        if (!generation.IsCompleted || generation.IsFaulted || generation.IsCanceled)
        {
            loading = CreateTransitionMenu("CaseLoading", "Preparing Case",
                "Loading story and characters...");
            if (loading == null)
            {
                loadingScene = false;
                yield break;
            }
            loading.GetComponent<Canvas>().sortingOrder = 600;
        }
        while (!generation.IsCompleted && SceneManager.GetActiveScene() == sourceScene)
            yield return null;

        if (SceneManager.GetActiveScene() != sourceScene)
        {
            if (loading != null)
                Destroy(loading);
            loadingScene = false;
            yield break;
        }

        if (generation.IsFaulted || generation.IsCanceled)
        {
            string error = generation.IsFaulted
                ? generation.Exception.GetBaseException().Message
                : "Case generation was canceled.";
            if (generation.IsFaulted)
                Debug.LogException(generation.Exception, this);
            else
                Debug.LogError("GameManager: " + error, this);
            loading.transform.Find("CaseLoading Title").GetComponent<TextMeshProUGUI>().text = "Case Loading Failed";
            TextMeshProUGUI hint = loading.transform.Find("CaseLoading Hint").GetComponent<TextMeshProUGUI>();
            hint.text = error + "\nPress Enter to return";
            hint.rectTransform.sizeDelta = new Vector2(1400, 240);
            do
            {
                yield return null;
            }
            while (SceneManager.GetActiveScene() == sourceScene &&
                (PauseMenu.InputBlocked ||
                (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter))));
            if (loading != null)
                Destroy(loading);
            loadingScene = false;
            yield break;
        }

        if (loading != null)
            Destroy(loading);
        currentState = state;
        if (nextDay)
            DayCycle++;
        SceneManager.LoadScene(sceneName);
        loadingScene = false;
    }

    // Update is called once per frame
    void Update()
    {
        if (PauseMenu.InputBlocked || loadingScene)
            return;

        Player player = Player != null ? Player.GetComponent<Player>() : null;
        if (player != null && player.GetMoveCount() <= 0)
        {
            if (OutOfMoves == null || !OutOfMoves.activeSelf)
                ShowOutOfMoves(player);
        }
        else if (ConversationManager != null && ConversationManager.CanEndInterrogation)
        {
            if (OutOfQuestions == null && !outOfQuestionsSetupFailed)
            {
                OutOfQuestions = CreateTransitionMenu("OutOfQuestions", "Out of Questions",
                    "Press Enter to begin accusation");
                outOfQuestionsSetupFailed = OutOfQuestions == null;
                if (OutOfQuestions != null)
                    return;
            }
            if (OutOfQuestions != null && !OutOfQuestions.activeSelf)
            {
                OutOfQuestions.SetActive(true);
                return;
            }
        }

        if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            return;
        }

        if (OutOfMoves != null && OutOfMoves.activeSelf)
        {
            Interogate();
            return;
        }
        if (OutOfQuestions != null && OutOfQuestions.activeSelf)
        {
            Accuse();
        }
    }
    #endregion
}

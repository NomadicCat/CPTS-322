using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public class PauseMenu : MonoBehaviour
{
    [SerializeField] private RectTransform buttonTemplate;
    [SerializeField] private string interrogationScene;

    private static PauseMenu instance;
    private static int resumedFrame = -1;

    public static bool IsPaused { get; private set; }
    public static bool InputBlocked => IsPaused || Time.frameCount == resumedFrame;

    public static RectTransform GetButtonTemplate()
    {
        GameObject prefab = Resources.Load<GameObject>("PauseMenu");
        PauseMenu pause = prefab != null ? prefab.GetComponent<PauseMenu>() : null;
        if (pause == null || pause.buttonTemplate == null)
        {
            Debug.LogError("Pause menu: main menu button template is not configured.");
            return null;
        }
        return pause.buttonTemplate;
    }

    private GameObject overlay;
    private MainMenu menu;
    private Button skipInvestigationButton;
    private GameObject previousSelection;
    private GameObject temporaryEventSystem;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private float previousTimeScale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreatePauseMenu()
    {
        if (instance != null)
            return;

        GameObject prefab = Resources.Load<GameObject>("PauseMenu");
        if (prefab == null)
        {
            Debug.LogError("Pause menu prefab was not found in Resources.");
            return;
        }

        Instantiate(prefab);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        if (buttonTemplate == null)
        {
            Debug.LogError("Pause menu requires the main menu button template.", this);
            enabled = false;
            return;
        }

        BuildOverlay();
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    private void BuildOverlay()
    {
        overlay = new GameObject("Pause Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(MainMenu));
        overlay.transform.SetParent(transform, false);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        GameObject background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.SetParent(overlay.transform, false);
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.88f);

        TextMeshProUGUI title = Instantiate(buttonTemplate.Find("Text (TMP)").GetComponent<TextMeshProUGUI>(), overlay.transform);
        title.name = "Pause Title";
        title.text = "Paused";
        title.fontSize = 80;
        title.enableAutoSizing = false;
        title.raycastTarget = false;
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0, 200);
        titleRect.sizeDelta = new Vector2(700, 100);

        menu = overlay.GetComponent<MainMenu>();
        skipInvestigationButton = menu.InitializePauseMenu(buttonTemplate, title, Resume, QuitToMainMenu, SkipInvestigation);
        overlay.SetActive(false);
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == GameManager.MainMenuScene || !Input.GetKeyDown(KeyCode.Escape))
            return;

        if (!IsPaused)
            Pause();
        else if (menu.SettingsOpen)
            menu.CloseSettings();
        else
            Resume();
    }

    private void Pause()
    {
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        IsPaused = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        bool isInvestigation = false;
        foreach (Player player in FindObjectsOfType<Player>(true))
        {
            if (player.gameObject.scene == SceneManager.GetActiveScene())
            {
                isInvestigation = true;
                break;
            }
        }
        skipInvestigationButton.gameObject.SetActive(isInvestigation);
        overlay.SetActive(true);
        if (EventSystem.current == null)
        {
            temporaryEventSystem = new GameObject("Pause EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            temporaryEventSystem.transform.SetParent(overlay.transform, false);
        }
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(overlay.GetComponentInChildren<Button>().gameObject);
    }

    private void Resume()
    {
        if (!IsPaused)
            return;

        if (menu.SettingsOpen)
            menu.CloseSettings();
        overlay.SetActive(false);
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        IsPaused = false;
        resumedFrame = Time.frameCount;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                ? previousSelection : null);
        if (temporaryEventSystem != null)
        {
            Destroy(temporaryEventSystem);
            temporaryEventSystem = null;
        }
        previousSelection = null;
    }

    private void QuitToMainMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded(GameManager.MainMenuScene))
        {
            Debug.LogError("Pause menu: main menu scene is not available in Build Settings.", this);
            return;
        }

        Resume();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(GameManager.MainMenuScene);
    }

    private void SkipInvestigation()
    {
        if (string.IsNullOrWhiteSpace(interrogationScene) || !Application.CanStreamedLevelBeLoaded(interrogationScene))
        {
            Debug.LogError("Pause menu: interrogation scene is not available in Build Settings.", this);
            return;
        }

        GameManager manager = GameManager.Instance;
        if (manager == null || !manager.IsCaseReady)
        {
            Debug.LogError("Pause menu: cannot skip investigation without a prepared case.", this);
            return;
        }

        Resume();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        manager.Interogation = interrogationScene;
        manager.Interogate();
    }

    private void OnActiveSceneChanged(Scene previous, Scene next)
    {
        if (IsPaused)
            Resume();
        if (next.name == GameManager.MainMenuScene)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnDestroy()
    {
        if (instance != this)
            return;

        if (IsPaused)
            Resume();
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        instance = null;
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private string investigationScene;
    [SerializeField] private string interrogationScene;
    [SerializeField] private RectTransform settingsButton;
    [SerializeField] private TextMeshProUGUI title;

    private const string VolumeKey = "settings.masterVolume";
    private const string FullscreenKey = "settings.fullscreen";
    private const string QualityKey = "settings.quality";
    private const string VSyncKey = "settings.vSync";
    private const string SensitivityKey = "sensitivity";
    private const float DefaultSensitivity = 5f;

    private readonly List<GameObject> menuButtons = new List<GameObject>();
    private GameObject settingsPanel;
    private TextMeshProUGUI volumeLabel;
    private TextMeshProUGUI sensitivityLabel;
    private TextMeshProUGUI fullscreenLabel;
    private TextMeshProUGUI qualityLabel;
    private TextMeshProUGUI vSyncLabel;
    private Slider volumeSlider;
    private Slider sensitivitySlider;
    private string menuTitle;
    private bool titleDecorationWasActive;
    private bool isPauseMenu;

    public bool SettingsOpen => settingsPanel != null && settingsPanel.activeSelf;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedSettings()
    {
        if (PlayerPrefs.HasKey(VolumeKey))
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey));
        if (PlayerPrefs.HasKey(QualityKey))
            QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1));
        if (PlayerPrefs.HasKey(VSyncKey))
            QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey) != 0 ? 1 : 0;
        if (PlayerPrefs.HasKey(FullscreenKey))
            Screen.fullScreen = PlayerPrefs.GetInt(FullscreenKey) != 0;
    }

    private void Start()
    {
        if (!isPauseMenu)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void Update()
    {
        if (!isPauseMenu && SettingsOpen && Input.GetKeyDown(KeyCode.Escape))
            CloseSettings();
    }

    public Button InitializePauseMenu(RectTransform buttonTemplate, TextMeshProUGUI pauseTitle,
        UnityAction continueAction, UnityAction quitAction, UnityAction skipInvestigationAction)
    {
        isPauseMenu = true;
        settingsButton = buttonTemplate;
        title = pauseTitle;

        TextMeshProUGUI label;
        CreateSettingButton((RectTransform)transform, 20, continueAction, out label);
        label.text = "Continue";
        Button settings = CreateSettingButton((RectTransform)transform, -90, GoToSettings, out label);
        label.text = "Settings";
        settingsButton = (RectTransform)settings.transform;
        CreateSettingButton((RectTransform)transform, -200, quitAction, out label);
        label.text = "Quit to Main Menu";
        Button skip = CreateSettingButton((RectTransform)transform, -310, skipInvestigationAction, out label);
        label.text = "Skip Investigation";
        return skip;
    }

    public void StartGame()
    {
        Debug.Log("Starting game...");
    }

    public void StartInvestigation()
    {
        if (GameManager.Instance == null)
            new GameObject("GameManager").AddComponent<GameManager>();
        GameManager.Instance.Investigation = investigationScene;
        GameManager.Instance.StartNewCase();
    }

    public void StartInterrogation()
    {
        if (GameManager.Instance == null)
            new GameObject("GameManager").AddComponent<GameManager>();
        GameManager.Instance.Interogation = interrogationScene;
        GameManager.Instance.StartNewCase(true);
    }

    public void GoToSettings()
    {
        if (settingsButton == null || title == null)
        {
            Debug.LogError("Main menu settings requires a button template and title.", this);
            return;
        }

        if (settingsPanel == null)
            CreateSettingsPanel();

        menuButtons.Clear();
        foreach (Transform child in transform)
        {
            if (child.GetComponent<Button>() != null && child.gameObject.activeSelf)
                menuButtons.Add(child.gameObject);
        }
        foreach (GameObject button in menuButtons)
            button.SetActive(false);
        title.text = "Settings";
        if (title.transform.childCount > 0)
        {
            titleDecorationWasActive = title.transform.GetChild(0).gameObject.activeSelf;
            title.transform.GetChild(0).gameObject.SetActive(false);
        }
        settingsPanel.SetActive(true);
        RefreshSettings();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(volumeSlider.gameObject);
    }

    public void ExitGame()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
        Debug.LogWarning("This platform does not support quitting the application.");
#else
        Application.Quit();
#endif
    }

    private void CreateSettingsPanel()
    {
        menuTitle = title.text;
        settingsPanel = new GameObject("Settings Panel", typeof(RectTransform));
        RectTransform panel = settingsPanel.GetComponent<RectTransform>();
        panel.SetParent(transform, false);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        panel.SetSiblingIndex(settingsButton.GetSiblingIndex());

        volumeSlider = CreateSettingSlider(panel, 90, 0f, 1f, ChangeVolume, out volumeLabel);
        float savedSensitivity = PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity);
        sensitivitySlider = CreateSettingSlider(panel, 20, Mathf.Min(1f, savedSensitivity),
            Mathf.Max(10f, savedSensitivity), ChangeSensitivity, out sensitivityLabel);
        CreateSettingButton(panel, -50, ChangeFullscreen, out fullscreenLabel);
        CreateSettingButton(panel, -120, ChangeQuality, out qualityLabel);
        CreateSettingButton(panel, -190, ChangeVSync, out vSyncLabel);
        TextMeshProUGUI hint = Instantiate(volumeLabel, panel);
        hint.name = "Settings Hint";
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = new Vector2(0.5f, 0.5f);
        hintRect.anchoredPosition = new Vector2(0, -240);
        hintRect.sizeDelta = new Vector2(700, 35);
        hint.enableAutoSizing = false;
        hint.fontSize = 22;
        hint.raycastTarget = false;
        hint.text = "Drag sliders or select an option";
        TextMeshProUGUI backLabel;
        CreateSettingButton(panel, -290, CloseSettings, out backLabel);
        backLabel.text = "Back";
    }

    private Slider CreateSettingSlider(RectTransform panel, float y, float min, float max,
        UnityAction<float> action, out TextMeshProUGUI label)
    {
        GameObject row = new GameObject("Settings Slider Row", typeof(RectTransform));
        RectTransform rowRect = row.GetComponent<RectTransform>();
        rowRect.SetParent(panel, false);
        rowRect.anchorMin = rowRect.anchorMax = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = new Vector2(0, y);
        rowRect.sizeDelta = new Vector2(700, 55);

        label = Instantiate(settingsButton.Find("Text (TMP)").GetComponent<TextMeshProUGUI>(), rowRect);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        label.rectTransform.anchoredPosition = new Vector2(-175, 0);
        label.rectTransform.sizeDelta = new Vector2(350, 55);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.fontSize = 34;
        label.enableAutoSizing = true;
        label.fontSizeMin = 20;
        label.fontSizeMax = 34;
        label.raycastTarget = false;

        GameObject sliderObject = new GameObject("Slider", typeof(RectTransform), typeof(Image), typeof(Slider));
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.SetParent(rowRect, false);
        sliderRect.anchorMin = sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.anchoredPosition = new Vector2(185, 0);
        sliderRect.sizeDelta = new Vector2(330, 44);
        sliderObject.GetComponent<Image>().color = Color.clear;

        RectTransform track = CreateSliderPart("Track", sliderRect, new Color(1f, 1f, 1f, 0.3f));
        track.offsetMin = new Vector2(12, 19);
        track.offsetMax = new Vector2(-12, -19);
        RectTransform fill = CreateSliderPart("Fill", track, Color.white);
        fill.offsetMin = fill.offsetMax = Vector2.zero;

        GameObject handleArea = new GameObject("Handle Area", typeof(RectTransform));
        RectTransform areaRect = handleArea.GetComponent<RectTransform>();
        areaRect.SetParent(sliderRect, false);
        areaRect.anchorMin = Vector2.zero;
        areaRect.anchorMax = Vector2.one;
        areaRect.offsetMin = new Vector2(12, 0);
        areaRect.offsetMax = new Vector2(-12, 0);
        RectTransform handle = CreateSliderPart("Handle", areaRect, Color.white);
        handle.anchorMin = handle.anchorMax = new Vector2(0, 0.5f);
        handle.sizeDelta = new Vector2(8, 24);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.onValueChanged.AddListener(action);
        return slider;
    }

    private RectTransform CreateSliderPart(string name, RectTransform parent, Color color)
    {
        GameObject part = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = part.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        Image image = part.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private Button CreateSettingButton(RectTransform panel, float y, UnityAction action, out TextMeshProUGUI label)
    {
        return CreateStyledButton(settingsButton, panel, new Vector2(0, y), 700, action, out label);
    }

    public static Button CreateStyledButton(RectTransform template, RectTransform panel, Vector2 position,
        float width, UnityAction action, out TextMeshProUGUI label)
    {
        RectTransform row = Instantiate(template, panel);
        row.gameObject.SetActive(true);
        row.name = "Settings Option";
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
        row.anchoredPosition = position;
        row.sizeDelta = new Vector2(width, 55);
        row.localScale = Vector3.one;

        RectTransform leftDecoration = (RectTransform)row.Find("Text Decoration (1)");
        RectTransform rightDecoration = (RectTransform)row.Find("Text Decoration");
        leftDecoration.anchoredPosition = new Vector2(-width / 2 - 10, -1.5f);
        rightDecoration.anchoredPosition = new Vector2(width / 2 + 10, -1.5f);
        label = row.Find("Text (TMP)").GetComponent<TextMeshProUGUI>();
        label.fontSize = 34;
        label.enableAutoSizing = true;
        label.fontSizeMin = 20;
        label.fontSizeMax = 34;
        Button button = row.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
        return button;
    }

    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
        title.text = menuTitle;
        if (title.transform.childCount > 0)
            title.transform.GetChild(0).gameObject.SetActive(titleDecorationWasActive);
        foreach (GameObject button in menuButtons)
            button.SetActive(true);
        PlayerPrefs.Save();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(settingsButton.gameObject);
    }

    private void RefreshSettings()
    {
        volumeSlider.SetValueWithoutNotify(AudioListener.volume);
        float sensitivity = PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity);
        sensitivitySlider.SetValueWithoutNotify(sensitivity);
        volumeLabel.text = "Master Volume: " + Mathf.RoundToInt(AudioListener.volume * 100) + "%";
        sensitivityLabel.text = "Mouse Sensitivity: " + sensitivity.ToString("0.#");
        fullscreenLabel.text = "Fullscreen: " + (Screen.fullScreen ? "On" : "Off");
        qualityLabel.text = "Graphics: " + QualitySettings.names[QualitySettings.GetQualityLevel()];
        vSyncLabel.text = "VSync: " + (QualitySettings.vSyncCount > 0 ? "On" : "Off");
    }

    private void ChangeVolume(float volume)
    {
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
        volumeLabel.text = "Master Volume: " + Mathf.RoundToInt(volume * 100) + "%";
    }

    private void ChangeSensitivity(float sensitivity)
    {
        sensitivity = Mathf.Round(sensitivity * 10f) / 10f;
        sensitivitySlider.SetValueWithoutNotify(sensitivity);
        PlayerPrefs.SetFloat(SensitivityKey, sensitivity);
        sensitivityLabel.text = "Mouse Sensitivity: " + sensitivity.ToString("0.#");
    }

    private void ChangeFullscreen()
    {
        bool fullscreen = !Screen.fullScreen;
        Screen.fullScreen = fullscreen;
        PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
        fullscreenLabel.text = "Fullscreen: " + (fullscreen ? "On" : "Off");
    }

    private void ChangeQuality()
    {
        int quality = (QualitySettings.GetQualityLevel() + 1) % QualitySettings.names.Length;
        QualitySettings.SetQualityLevel(quality);
        PlayerPrefs.SetInt(QualityKey, quality);
        if (PlayerPrefs.HasKey(VSyncKey))
            QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey) != 0 ? 1 : 0;
        RefreshSettings();
    }

    private void ChangeVSync()
    {
        QualitySettings.vSyncCount = QualitySettings.vSyncCount > 0 ? 0 : 1;
        PlayerPrefs.SetInt(VSyncKey, QualitySettings.vSyncCount);
        RefreshSettings();
    }
}

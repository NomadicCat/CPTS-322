using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    #region attributes
    public static GameManager Instance {get; private set;}
    [Header("Scenes")]
    [SerializeField] public string Interogation;
    [SerializeField] public string Investigation;
    [SerializeField] public string Accusation;

    [Header("Objects")]
    [SerializeField] public GameObject Player;
    [SerializeField] public ConversationManager ConversationManager;
    [SerializeField] public GameObject OutOfMoves;
    [SerializeField] public GameObject OutOfQuestions;
    private enum GameState
    {
        Interogation,
        Investigation,
        Accusation
    }
    private GameState currentState;
    private int days;

    #endregion

    #region methods
    // Start is called before the first frame update
    void Start()
    {
        RefreshSceneReferences();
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
        RefreshSceneReferences();
    }

    private void RefreshSceneReferences()
    {
        Player = GameObject.Find("Player");
        if (ConversationManager == null)
        {
            ConversationManager = FindObjectOfType<ConversationManager>();
        }
        if (OutOfMoves == null)
        {
            OutOfMoves = GameObject.Find("OutOfMoves");
        }
        if (OutOfQuestions == null)
        {
            OutOfQuestions = GameObject.Find("OutOfQuestions");
        }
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

    private void LoadScene(string sceneName, GameState state)
    {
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

        currentState = state;
        SceneManager.LoadScene(sceneName);
    }

    // Update is called once per frame
    void Update()
    {
        if (PauseMenu.InputBlocked)
            return;

        Player player = Player != null ? Player.GetComponent<Player>() : null;
        if (player != null && player.GetMoveCount() <= 0 && OutOfMoves != null)
        {
            OutOfMoves.SetActive(true);
            Player.SetActive(false);
        }
        else if (ConversationManager != null && ConversationManager.questions <= 0 && OutOfQuestions != null)
        {
            OutOfQuestions.SetActive(true);
            if (Player != null)
            {
                Player.SetActive(false);
            }
        }

        if (!Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            return;
        }

        if (OutOfMoves != null && OutOfMoves.activeSelf)
        {
            OutOfMoves.SetActive(false);
            Interogate();
            return;
        }
        if (OutOfQuestions != null && OutOfQuestions.activeSelf)
        {
            OutOfQuestions.SetActive(false);
            Accuse();
        }
    }
    #endregion
}

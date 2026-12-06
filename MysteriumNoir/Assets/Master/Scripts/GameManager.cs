using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    #region attributes
    public static GameManager Instance {get; private set;}
    [Header("Scenes")]
    [SerializeField] public Scene Interogation;
    [SerializeField] public Scene Investigation;
    [SerializeField] public Scene Accusation;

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
        Player = GameObject.Find("Player");
        ConversationManager = this.GetComponent<ConversationManager>();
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
        currentState = GameState.Interogation;
        SceneManager.LoadScene(Interogation.name);
    }
    public void Investigate()
    {
        currentState = GameState.Investigation;
        SceneManager.LoadScene(Investigation.name);
        Player = GameObject.Find("Player");
    }
    public void Accuse()
    {
        currentState = GameState.Accusation;
        SceneManager.LoadScene(Accusation.name);

    }
    // Update is called once per frame
    void Update()
    {
        if(Player.GetComponent<Player>().GetMoveCount() <= 0)
        {
            OutOfMoves.SetActive(true);
            Player.SetActive(false);
            
        }
        if(ConversationManager != null)
        {
            if(ConversationManager.questions <= 0)
            {
                OutOfQuestions.SetActive(true);
                Player.SetActive(false);
            }
        }
        if(OutOfMoves.activeSelf && Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            OutOfMoves.SetActive(false);
           currentState = GameState.Interogation;
           Interogate();
        }
        if(OutOfQuestions.activeSelf && Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            OutOfQuestions.SetActive(false);
           currentState = GameState.Accusation;
           Accuse();
        }
    }
    #endregion
}

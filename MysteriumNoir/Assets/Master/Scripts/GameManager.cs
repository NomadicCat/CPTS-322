using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public Scene Interogation;
    public Scene Investigation;
    public Scene Accusation;
    private enum GameState
    {
        Interogation,
        Investigation,
        Accusation
    }
    private GameState currentState;
    private int days;


    // Start is called before the first frame update
    void Start()
    {
        currentState = GameState.Interogation;
    }

    // Update is called once per frame
    void Update()
    {
        if(currentState == GameState.Interogation)
        {
            SceneManager.LoadScene(Interogation.name);
        }
        else if(currentState == GameState.Investigation)
        {
            SceneManager.LoadScene(Investigation.name);
        }
        else if(currentState == GameState.Accusation)
        {
            SceneManager.LoadScene(Accusation.name);
        }
    }
}

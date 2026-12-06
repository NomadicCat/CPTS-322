using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class AccusationManager : MonoBehaviour
{
    #region win/lose methods
    public void win(){winMenu.SetActive(true);}

    public void lose(){loseMenu.SetActive(true);}
    #endregion
    #region attributes
    [Header("Accusation Menu")]
    [SerializeField] public GameObject AccusationMenu;
    [SerializeField] public GameObject winMenu;
    [SerializeField] public GameObject loseMenu;

    [Header("Buttons")]
    [SerializeField] public Button AccuseButton;
    [SerializeField] public Button BackButton;
    [SerializeField] public Button ConfirmButton;
    [SerializeField] public List<Button> CharacterButtons;
    [Header("values")]
    [SerializeField] public List<Character> Characters;
    [SerializeField] public Character killer;
    [SerializeField] public Character accused;
    #endregion
    
    #region methods
    void Start()
    {
        AccusationMenu.SetActive(true);
        findKiller();
    }

    public void findKiller()
    {
        foreach(Character guy in Characters)
        {
            if(guy.isKiller == true)
            {
                killer = guy;
                return;
            }
        }
    }

    public void OnClickCharacter(Character character)
    {
        accused = character;
        if(makeAccusation(accused)==true) win();
        else lose();
        
    }
    public bool makeAccusation(Character accused)
    {
        if(accused == killer) return true;
        return false;
    }
    // Update is called once per frame
    void Update()
    {
        
    }
    #endregion
}

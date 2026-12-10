using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;

public class Story : MonoBehaviour
{
    public List<Character> characters = new List<Character>();
    public Character victim;
    public Character killer;
    public List<string> weapons = new List<string> { "Knife", "Boombox", "FireExtinguisher", "Mug", "Wrench", "Lead Pipe"};
    public string weapon;
    public string storyText;
    public Task GenerationTask { get; private set; }
    private int generationVersion;

    //The GameManager starts owned cases; standalone Story components initialize themselves.
    public void Awake()
    {
        GameManager owner = GetComponent<GameManager>();
        if (owner != null)
            return;

        ResetCase();
    }

    public void ResetCase()
    {
        generationVersion++;
        HashSet<Character> previousCharacters = new HashSet<Character>(characters);
        previousCharacters.Add(victim);
        foreach (Character character in previousCharacters)
        {
            if (character == null)
                continue;
            if (Application.isPlaying)
                Destroy(character.gameObject);
            else
                DestroyImmediate(character.gameObject);
        }
        characters.Clear();
        victim = null;
        killer = null;
        weapon = null;
        storyText = null;
        CaseFile.Reset();
        Character.ResetIdentityPools();
        for(int i = 0; i < 6; i++) characters.Add(CreateCharacter(i));
        victim = CreateCharacter(characters.Count);
        victim.isDead = true;
        victim.gameObject.name = "Victim - " + victim.characterName;
        AssignKiller();
        AssignWeapon();
        GenerationTask = GenerateStory(generationVersion);
    }

    //Creates a real GameObject with a Character component, parented under
    //this Story, so the character shows up in the Hierarchy and Inspector.
    private Character CreateCharacter(int index)
    {
        GameObject characterObject = new GameObject("Character " + (index + 1));
        characterObject.transform.SetParent(transform);
        return characterObject.AddComponent<Character>();
    }

    //Guarantees exactly one killer: clears any stale flags, then picks one.
    private void AssignKiller()
    {
        foreach(Character character in characters) character.isKiller = false;
        killer = characters[Random.Range(0, characters.Count)];
        killer.isKiller = true;
    }

    private void AssignWeapon()
    {
        List<string> candidates = weapons?.FindAll(candidate => !string.IsNullOrWhiteSpace(candidate));
        weapon = candidates != null && candidates.Count > 0
            ? candidates[Random.Range(0, candidates.Count)].Trim()
            : null;
    }

    //Builds the ground truth of the case, then gives every character their
    //own partial knowledge (clues they glimpsed, things they know about
    //their neighbors) before they write their personal retelling.
    private async Task GenerateStory(int version)
    {
        string generatedStory = await GenerateStoryText();
        if (this == null || version != generationVersion) return;
        storyText = generatedStory;
        if (string.IsNullOrEmpty(storyText))
            throw new InvalidOperationException("The case story could not be generated.");

        string roster = BuildRoster();
        List<Task> knowledgeTasks = new List<Task>();
        foreach(Character character in characters)
        {
            character.actualStory = storyText;
            character.victimProfile = BuildVictimProfile();
            knowledgeTasks.Add(character.GenerateKeyInfo(roster));
        }
        await Task.WhenAll(knowledgeTasks);

        if (this == null || version != generationVersion) return;

        List<Task> backstoryTasks = new List<Task>();
        foreach(Character character in characters)
            backstoryTasks.Add(character.GenerateBackStory());
        await Task.WhenAll(backstoryTasks);
    }

    //The true account of the murder. Includes the method and concrete
    //verifiable details but never names which suspect did it, so no
    //innocent character can quote the culprit from it.
    public async Task<string> GenerateStoryText()
    {
        int version = generationVersion;
        string caseWeapon = weapon;
        if (string.IsNullOrWhiteSpace(caseWeapon))
        {
            Debug.LogError("Story: configure at least one non-blank weapon before generating a case.", this);
            return null;
        }
        if (victim == null)
            throw new InvalidOperationException("The case victim has not been initialized.");

        List<ChatMessage> messages = new List<ChatMessage>
        {
            new ChatMessage("system", "You are a mystery writer creating the hidden truth of a murder case for a detective game."),
            new ChatMessage("user",
                "Write the true account (under 300 words) of a murder involving these suspects:\n" + BuildRoster() +
                "\nThe murder weapon is \"" + caseWeapon + "\". Name it exactly as written, make it the actual murder weapon, and include a clue tied to it. Do not substitute another weapon." +
                "\n" + BuildVictimProfile() +
                "\nUse this exact victim's name; do not invent a different victim. All six suspects knew the victim before the murder. Establish how each suspect knew the victim, using their names, so their later accounts share the same relationships." +
                "\nThe victim is NOT one of the suspects. Describe the crime and include concrete details a detective could verify: approximate times, places, sounds, objects, and small incidents before and during the crime. Spread the events across different parts of the property (kitchen, garden, upstairs, study, garage, living room, porch, basement) so that people in different places would each have noticed different fragments. Do NOT reveal which suspect is the killer.")
        };

        string result = await AIManager.Instance.GenerateResponse(messages);
        // A previous case may finish its request after a new game has already started.
        if (this == null || version != generationVersion)
            return null;
        if (string.IsNullOrWhiteSpace(result) ||
            !Regex.IsMatch(result, @"(?<!\w)" + Regex.Escape(caseWeapon) + @"(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
            !Regex.IsMatch(result, @"(?<!\w)" + Regex.Escape(victim.characterName) + @"(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            Debug.LogWarning("Story: no usable account included the selected murder weapon and victim. Using the fallback story.", this);
            result = victim.characterName + ", a " + victim.singleWordPersonality + " " + victim.job +
                ", was found dead after the lights went out at 9pm. The object found beside the victim was the murder weapon: " + caseWeapon +
                ". A window stood open when the lights came back on. Everyone claims they were alone at the time.";
            foreach (Character character in characters)
                result += " " + character.characterName + " knew " + victim.characterName + " as a neighbor.";
        }
        storyText = result;
        return storyText;
    }

    private string BuildRoster()
    {
        string roster = "";
        foreach(Character character in characters)
        {
            roster += "- " + character.characterName + ", " + character.age + ", " + character.gender +
                      ", " + character.singleWordPersonality + " " + character.job + "\n";
        }
        return roster;
    }

    private string BuildVictimProfile()
    {
        return "The murder victim is " + victim.characterName + ", " + victim.age + ", " + victim.gender +
            ", a " + victim.singleWordPersonality + " " + victim.job +
            ". The victim is dead and cannot be questioned or selected as a suspect.";
    }
}

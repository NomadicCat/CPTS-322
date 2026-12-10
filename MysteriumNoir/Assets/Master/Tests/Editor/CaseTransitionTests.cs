using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class CaseTransitionTests
{
    private readonly List<GameObject> objects = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject obj in objects)
        {
            if (obj != null)
                UnityEngine.Object.DestroyImmediate(obj);
        }
        objects.Clear();
        CaseFile.Reset();
        Character.ResetIdentityPools();
    }

    [Test]
    public void APIKeyConfigurationTrimsTheConfiguredValue()
    {
        AIManager manager = CreateObject("Test AI Manager").AddComponent<AIManager>();

        Invoke(manager, "ApplyAPIKeyConfiguration", "{\"apiKey\":\"  example-value  \"}");

        Assert.That(typeof(AIManager).GetField("apiKey", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(manager), Is.EqualTo("example-value"));
    }

    [TestCase("http://proxy.example")]
    [TestCase("https://proxy.example/chat")]
    [TestCase("https://user:password@proxy.example")]
    [TestCase("https://proxy.example/?key=value")]
    public void WebGLConfigurationRejectsUnsafeProxyAddresses(string url)
    {
        AIManager manager = CreateObject("Test AI Manager").AddComponent<AIManager>();

        TargetInvocationException error = Assert.Throws<TargetInvocationException>(() =>
            Invoke(manager, "ApplyWebConfiguration",
                "{\"proxyUrl\":\"" + url + "\",\"turnstileSiteKey\":\"public-site-key\"}"));

        Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
    }

    [Test]
    public void WebGLConfigurationUsesOnlyPublicProxySettings()
    {
        AIManager manager = CreateObject("Test AI Manager").AddComponent<AIManager>();

        Invoke(manager, "ApplyWebConfiguration",
            "{\"proxyUrl\":\"https://proxy.example/\",\"turnstileSiteKey\":\" public-site-key \"}");

        Assert.That(typeof(AIManager).GetField("proxyUrl", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(manager), Is.EqualTo("https://proxy.example"));
        Assert.That(typeof(AIManager).GetField("turnstileSiteKey", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(manager), Is.EqualTo("public-site-key"));
    }

    [TestCase("{}")]
    [TestCase("{\"apiKey\":\" \"}")]
    public void MissingAPIKeyFailsBeforeSendingAnAIRequest(string json)
    {
        AIManager manager = CreateObject("Test AI Manager").AddComponent<AIManager>();
        LogAssert.Expect(LogType.Error, "The OpenAI API key file must contain a non-empty apiKey field.");

        Invoke(manager, "ApplyAPIKeyConfiguration", json);
        Task<string> response = manager.GenerateResponse("Test question");

        Assert.That(response.IsFaulted, Is.True);
        StringAssert.Contains("non-empty apiKey", response.Exception.GetBaseException().Message);
    }

    [UnityTest]
    public IEnumerator AIRequestsWaitForConfigurationLoading()
    {
        AIManager manager = CreateObject("Test AI Manager").AddComponent<AIManager>();
        TaskCompletionSource<bool> loading = new TaskCompletionSource<bool>();
        SetField(manager, "apiKeyLoading", loading.Task);

        Task<string> response = manager.GenerateResponse("Test question");

        Assert.That(response.IsCompleted, Is.False);
        loading.SetCanceled();
        while (!response.IsCompleted)
            yield return null;
        Assert.That(response.IsCanceled, Is.True);
    }

    [Test]
    public void ResetCaseReplacesCastAndClearsPreviousCaseData()
    {
        Story story = CreateObject("Test Story").AddComponent<Story>();
        Character previousSuspect = CreateObject("Previous Suspect").AddComponent<Character>();
        Character previousVictim = CreateObject("Previous Victim").AddComponent<Character>();
        story.characters.Add(previousSuspect);
        story.victim = previousVictim;
        story.killer = previousSuspect;
        story.storyText = "Previous case";
        previousSuspect.memory.Add(new ChatMessage("user", "Previous question"));
        CaseFile.Record("Previous Suspect", "Question", "Old testimony", false, false);
        Task previousGeneration = Task.FromResult(true);
        SetField(story, "<GenerationTask>k__BackingField", previousGeneration);
        story.weapons.Clear();
        LogAssert.Expect(LogType.Error, "Story: configure at least one non-blank weapon before generating a case.");

        story.ResetCase();

        Assert.That(previousSuspect == null, Is.True);
        Assert.That(previousVictim == null, Is.True);
        Assert.That(story.characters.Count, Is.EqualTo(6));
        CollectionAssert.DoesNotContain(story.characters, story.victim);
        Assert.That(story.victim.isDead, Is.True);
        CollectionAssert.Contains(story.characters, story.killer);
        Assert.That(story.storyText, Is.Null.Or.Empty);
        Assert.That(CaseFile.Testimonies, Is.Empty);
        Assert.That(story.GenerationTask, Is.Not.SameAs(previousGeneration));
        Assert.That(story.GenerationTask.IsFaulted, Is.True);
        Assert.That(story.GenerationTask.Exception.GetBaseException(), Is.TypeOf<InvalidOperationException>());
        string roster = (string)Invoke(story, "BuildRoster");
        foreach (Character character in story.characters)
        {
            Assert.That(character.memory, Is.Empty);
            StringAssert.Contains(character.characterName + ", " + character.age + ", " + character.gender +
                ", " + character.singleWordPersonality + " " + character.job +
                ". Family background: " + character.familyBackground + ".", roster);
        }
        StringAssert.Contains("Family background: " + story.victim.familyBackground + ".",
            (string)Invoke(story, "BuildVictimProfile"));
    }

    [Test]
    public void GeneratedNamesMatchGenderAndFamilyBackground()
    {
        Array pools = (Array)typeof(Character).GetField("namePools", BindingFlags.Static | BindingFlags.NonPublic)
            .GetValue(null);
        Dictionary<string, object> poolsByBackground = new Dictionary<string, object>();
        foreach (object pool in pools)
            poolsByBackground.Add((string)pool.GetType().GetField("Background").GetValue(pool), pool);

        HashSet<(string, string)> sampledIdentities = new HashSet<(string, string)>();
        UnityEngine.Random.State previousState = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(322);
            Character character = CreateObject("Test Character").AddComponent<Character>();
            for (int i = 0; i < 128; i++)
            {
                Character.ResetIdentityPools();
                Invoke(character, "Awake");

                object pool = poolsByBackground[character.familyBackground];
                sampledIdentities.Add((character.familyBackground, character.gender));
                string firstNamesField = character.gender == "Male" ? "MaleNames" : "FemaleNames";
                string[] firstNames = (string[])pool.GetType().GetField(firstNamesField).GetValue(pool);
                string[] surnames = (string[])pool.GetType().GetField("Surnames").GetValue(pool);
                string[] fullName = character.characterName.Split(' ');
                Assert.That(fullName.Length, Is.EqualTo(2));
                CollectionAssert.Contains(firstNames, fullName[0]);
                CollectionAssert.Contains(surnames, fullName[1]);
                StringAssert.Contains("Family background: " + character.familyBackground + ".", character.AIArchetype);
            }
            Assert.That(sampledIdentities.Count, Is.EqualTo(poolsByBackground.Count * 2));
        }
        finally
        {
            UnityEngine.Random.state = previousState;
        }
    }

    [Test]
    public void RepeatedCasesDoNotExhaustCharacterIdentityPools()
    {
        for (int run = 0; run < 4; run++)
        {
            Character.ResetIdentityPools();
            HashSet<string> names = new HashSet<string>();
            HashSet<string> jobs = new HashSet<string>();
            HashSet<string> vantagePoints = new HashSet<string>();
            for (int i = 0; i < 7; i++)
            {
                Character character = CreateObject("Test Character").AddComponent<Character>();
                Invoke(character, "Awake");
                Assert.That(names.Add(character.characterName), Is.True);
                Assert.That(jobs.Add(character.job), Is.True);
                Assert.That(vantagePoints.Add(character.vantagePoint), Is.True);
                StringAssert.DoesNotStartWith("Job ", character.job);
                StringAssert.DoesNotStartWith("somewhere on their own", character.vantagePoint);
            }
        }
    }

    [Test]
    public void DeadVictimCannotAnswerQuestions()
    {
        Character victim = CreateObject("Test Victim").AddComponent<Character>();
        victim.isDead = true;

        Task<string> response = victim.AnswerDetective("Where were you?");

        Assert.That(response.IsFaulted, Is.True);
        Exception error = response.Exception.GetBaseException();
        Assert.That(error, Is.TypeOf<InvalidOperationException>());
        StringAssert.Contains("dead", error.Message);
        Assert.That(victim.memory, Is.Empty);
    }

    [Test]
    public void VictimKnowledgeSurvivesSuspectContextRebuilds()
    {
        Character suspect = CreateObject("Test Suspect").AddComponent<Character>();
        suspect.victimProfile = "The murder victim is Alex Example, 50, a Reserved Teacher. The victim is dead.";
        suspect.relationships.Add("Alex Example - my longtime neighbor");

        Invoke(suspect, "ApplyQuestionStress", "How did you know the victim?");

        StringAssert.Contains(suspect.victimProfile, suspect.AIArchetype);
        StringAssert.Contains("Alex Example - my longtime neighbor", suspect.AIArchetype);
    }

    [Test]
    public void ExhaustingQuestionsWaitsForFinalResponseBeforeShowingTransition()
    {
        GameManager manager = CreateObject("Test Manager").AddComponent<GameManager>();
        ConversationManager conversation = CreateObject("Test Conversation").AddComponent<ConversationManager>();
        manager.ConversationManager = conversation;
        SetField(conversation, "storyReady", true);
        conversation.questions = 1;
        Invoke(manager, "Update");
        Assert.That(manager.OutOfQuestions, Is.Null);

        conversation.questions = 0;
        SetField(conversation, "isAwaitingResponse", true);
        Invoke(manager, "Update");
        Assert.That(manager.OutOfQuestions, Is.Null, "The final answer must finish first.");

        SetField(conversation, "isAwaitingResponse", false);
        Invoke(manager, "Update");
        objects.Add(manager.OutOfQuestions);
        Assert.That(manager.OutOfQuestions, Is.Not.Null);
        Assert.That(manager.OutOfQuestions.activeSelf, Is.True);
        Assert.That(manager.OutOfQuestions.GetComponent<Canvas>().sortingOrder, Is.EqualTo(500));
        StringAssert.Contains("Press Enter", manager.OutOfQuestions.GetComponentInChildren<TextMeshProUGUI>().text +
            manager.OutOfQuestions.transform.Find("OutOfQuestions Hint").GetComponent<TextMeshProUGUI>().text);
    }

    [Test]
    public void RefreshFindsInactiveOutOfQuestionsPanel()
    {
        GameManager manager = CreateObject("Test Manager").AddComponent<GameManager>();
        GameObject panel = CreateObject("OutOfQuestions");
        panel.SetActive(false);

        Invoke(manager, "RefreshSceneReferences", SceneManager.GetActiveScene());

        Assert.That(manager.OutOfQuestions, Is.SameAs(panel));
        Assert.That(panel.activeSelf, Is.False);
    }

    [Test]
    public void RefreshPrefersPlainWeaponNamesAndShowsOnlyTheSelectedObjectsDecal()
    {
        GameObject managerObject = CreateObject("Test Manager");
        GameManager manager = managerObject.AddComponent<GameManager>();
        Story story = managerObject.AddComponent<Story>();
        SetField(manager, "<CaseStory>k__BackingField", story);
        Scene scene = EditorSceneManager.NewPreviewScene();
        string[] names = { "Knife", "Boombox", "Lead Pipe", "Book", "Wrench", "Mug", "FireExtinguisher", "Letter Opener" };
        string[] sceneNames = { "object-knife", "boombox", "pipe", "BOOK", "wrench",
            "Legacy model", "fire-extinguisher", "letter opener" };
        InteractableObject[] weapons = new InteractableObject[names.Length];
        GameObject[] decals = new GameObject[names.Length];

        try
        {
            GameObject legacyBoombox = CreateObject("object-boombox");
            SceneManager.MoveGameObjectToScene(legacyBoombox, scene);
            InteractableObject legacy = legacyBoombox.AddComponent<InteractableObject>();
            legacy.objectName = "Boombox";
            GameObject legacyDecal = AddWeaponDecal(legacy);
            legacy.IsMurderWeapon = true;

            GameObject props = CreateObject("Props");
            SceneManager.MoveGameObjectToScene(props, scene);
            for (int i = 0; i < names.Length; i++)
            {
                GameObject obj = CreateObject(sceneNames[i]);
                SceneManager.MoveGameObjectToScene(obj, scene);
                obj.transform.SetParent(props.transform);
                weapons[i] = obj.AddComponent<InteractableObject>();
                if (i < names.Length - 1)
                    decals[i] = AddWeaponDecal(weapons[i]);
                weapons[i].IsMurderWeapon = true;
            }
            weapons[5].objectName = "Mug";
            weapons[2].gameObject.SetActive(false);

            for (int selected = 0; selected < names.Length; selected++)
            {
                story.weapon = names[selected];
                Invoke(manager, "RefreshSceneReferences", scene);
                GameObject[] found = { manager.Knife, manager.Boombox, manager.LeadPipe, manager.Book,
                    manager.Wrench, manager.Mug, manager.FireExtinguisher };
                for (int i = 0; i < found.Length; i++)
                    Assert.That(found[i], Is.SameAs(weapons[i].gameObject), names[i]);
                for (int i = 0; i < names.Length; i++)
                {
                    Assert.That(weapons[i].IsMurderWeapon, Is.EqualTo(i == selected), names[i]);
                    if (decals[i] != null)
                        Assert.That(decals[i].activeSelf, Is.EqualTo(i == selected), names[i]);
                }
                Assert.That(legacy.IsMurderWeapon, Is.False);
                Assert.That(legacyDecal.activeSelf, Is.False);
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void InteractableStartsWithDecalMatchingItsSerializedWeaponFlag(bool isMurderWeapon)
    {
        InteractableObject prop = CreateObject("Test Prop").AddComponent<InteractableObject>();
        GameObject decal = AddWeaponDecal(prop);
        decal.SetActive(!isMurderWeapon);
        SetField(prop, "isMurderWeapon", isMurderWeapon);

        Invoke(prop, "Start");

        Assert.That(decal.activeSelf, Is.EqualTo(isMurderWeapon));
    }

    [Test]
    public void RefreshFindsNamedObjectWithoutInteractableAndWarns()
    {
        GameObject managerObject = CreateObject("Test Manager");
        GameManager manager = managerObject.AddComponent<GameManager>();
        Story story = managerObject.AddComponent<Story>();
        SetField(manager, "<CaseStory>k__BackingField", story);
        Scene scene = EditorSceneManager.NewPreviewScene();
        manager.Investigation = scene.name;
        story.weapon = "Mug";

        try
        {
            GameObject mug = CreateObject("mug");
            SceneManager.MoveGameObjectToScene(mug, scene);
            LogAssert.Expect(LogType.Warning, "GameManager: murder weapon 'Mug' has no InteractableObject component.");

            Invoke(manager, "RefreshSceneReferences", scene);

            Assert.That(manager.Mug, Is.SameAs(mug));
            story.weapon = "Knife";
            LogAssert.Expect(LogType.Warning, "GameManager: no scene object was found for murder weapon 'Knife'.");
            Invoke(manager, "RefreshSceneReferences", scene);
            Assert.That(manager.Knife, Is.Null);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [TestCase("missing")]
    [TestCase("pending")]
    [TestCase("failed")]
    [TestCase("canceled")]
    public void InterrogationCannotStartOrWaitForCasePreparation(string taskState)
    {
        GameObject root = CreateObject("Test Manager");
        GameManager manager = root.AddComponent<GameManager>();
        Story story = root.AddComponent<Story>();
        SetField(manager, "<CaseStory>k__BackingField", story);
        Task generation = null;
        if (taskState == "pending")
            generation = new TaskCompletionSource<bool>().Task;
        else if (taskState == "failed")
        {
            generation = Task.FromException(new InvalidOperationException("Test generation failure"));
            Assert.That(generation.Exception, Is.Not.Null);
        }
        else if (taskState == "canceled")
            generation = Task.FromCanceled(new System.Threading.CancellationToken(true));
        SetField(story, "<GenerationTask>k__BackingField", generation);
        Scene originalScene = SceneManager.GetActiveScene();

        LogAssert.Expect(LogType.Error, "GameManager: cannot open Interogation without a prepared case. Start a case from the main menu.");
        manager.Interogate();

        Assert.That(story.GenerationTask, Is.SameAs(generation));
        Assert.That(GameObject.Find("CaseLoading"), Is.Null);
        Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(originalScene));
    }

    [TestCase("Investigation")]
    [TestCase("Interogation")]
    public void StartingANewCaseShowsLoadingBeforeReplacingTheCase(string state)
    {
        GameObject root = CreateObject("Test Manager");
        GameManager manager = root.AddComponent<GameManager>();
        Story story = root.AddComponent<Story>();
        SetField(manager, "<CaseStory>k__BackingField", story);
        Task previousGeneration = Task.CompletedTask;
        SetField(story, "<GenerationTask>k__BackingField", previousGeneration);
        story.weapons.Clear();
        Scene sourceScene = SceneManager.GetActiveScene();
        Type stateType = typeof(GameManager).GetNestedType("GameState", BindingFlags.NonPublic);
        string destination = state == "Investigation" ? manager.Investigation : manager.Interogation;
        IEnumerator load = (IEnumerator)Invoke(manager, "PrepareCaseAndLoadScene", destination,
            Enum.Parse(stateType, state));

        Assert.That(load.MoveNext(), Is.True);
        GameObject overlay = GameObject.Find("CaseLoading");
        objects.Add(overlay);
        Assert.That(overlay, Is.Not.Null);
        TextMeshProUGUI title = overlay.transform.Find("CaseLoading Title").GetComponent<TextMeshProUGUI>();
        Assert.That(title.text, Is.EqualTo("Preparing Case"));
        Assert.That(story.GenerationTask, Is.SameAs(previousGeneration));
        Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(sourceScene));

        LogAssert.Expect(LogType.Error, "Story: configure at least one non-blank weapon before generating a case.");
        LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("The case story could not be generated."));
        Assert.That(load.MoveNext(), Is.True);
        Assert.That(story.GenerationTask, Is.Not.SameAs(previousGeneration));
        Assert.That(title.text, Is.EqualTo("Case Loading Failed"));
        Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(sourceScene));
    }

    [Test]
    public void InterrogationWithAPreparedCaseImmediatelyShowsSuspectSelection()
    {
        GameObject managerObject = CreateObject("Test Manager");
        GameManager manager = managerObject.AddComponent<GameManager>();
        Story story = managerObject.AddComponent<Story>();
        SetField(manager, "<CaseStory>k__BackingField", story);
        Task generation = Task.CompletedTask;
        SetField(story, "<GenerationTask>k__BackingField", generation);
        GameObject root = CreateObject("Test Conversation", typeof(RectTransform), typeof(ScrollRect));
        ConversationManager conversation = root.AddComponent<ConversationManager>();
        GameObject selection = CreateObject("Suspect Selection");
        selection.SetActive(false);
        GameObject dialogue = CreateObject("Dialogue");
        TextMeshProUGUI label = CreateObject("Status", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        SetField(conversation, "selectionMenu", selection);
        SetField(conversation, "conversationMenu", dialogue);
        SetField(conversation, "statusLabel", label);
        ScrollRect scroll = root.GetComponent<ScrollRect>();
        scroll.content = CreateObject("Messages", typeof(RectTransform)).GetComponent<RectTransform>();
        scroll.content.SetParent(scroll.transform, false);
        SetField(conversation, "scrollViewContent", scroll.content);
        SetField(conversation, "scrollView", scroll);
        PropertyInfo instance = typeof(GameManager).GetProperty(nameof(GameManager.Instance));
        object previous = instance.GetValue(null);

        try
        {
            instance.SetValue(null, manager);
            Invoke(conversation, "Start");

            Assert.That(selection.activeSelf, Is.True);
            Assert.That(dialogue.activeSelf, Is.False);
            Assert.That(label.text, Is.EqualTo("SELECT A CHARACTER"));
            Assert.That(story.GenerationTask, Is.SameAs(generation));
        }
        finally
        {
            instance.SetValue(null, previous);
        }
    }

    private GameObject AddWeaponDecal(InteractableObject prop)
    {
        GameObject decal = CreateObject("Blood Decal");
        if (decal.scene != prop.gameObject.scene)
            SceneManager.MoveGameObjectToScene(decal, prop.gameObject.scene);
        decal.transform.SetParent(prop.transform, false);
        SetField(prop, "bloodSplatter", decal);
        return decal;
    }

    private GameObject CreateObject(string name, params Type[] components)
    {
        GameObject obj = new GameObject(name, components);
        objects.Add(obj);
        return obj;
    }

    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    private static object Invoke(object target, string name, params object[] arguments)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, arguments);
    }
}

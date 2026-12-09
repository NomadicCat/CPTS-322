using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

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

    [TestCase(false)]
    [TestCase(true)]
    public void SceneLoadingWaitsForGenerationAndReportsFailureWithoutAdvancing(bool canceled)
    {
        GameObject root = CreateObject("Test Manager");
        GameManager manager = root.AddComponent<GameManager>();
        Story story = root.AddComponent<Story>();
        SetField(manager, "<CaseStory>k__BackingField", story);
        TaskCompletionSource<bool> generation = new TaskCompletionSource<bool>();
        SetField(story, "<GenerationTask>k__BackingField", generation.Task);
        Scene originalScene = SceneManager.GetActiveScene();
        Type stateType = typeof(GameManager).GetNestedType("GameState", BindingFlags.NonPublic);
        IEnumerator load = (IEnumerator)Invoke(manager, "LoadPreparedScene", manager.Investigation,
            Enum.Parse(stateType, "Investigation"), true);

        Assert.That(load.MoveNext(), Is.True);
        GameObject overlay = GameObject.Find("CaseLoading");
        objects.Add(overlay);
        Assert.That(overlay, Is.Not.Null);
        Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(originalScene));
        Assert.That(manager.DayCycle, Is.EqualTo(1));
        Assert.That(load.MoveNext(), Is.True, "An incomplete case must keep waiting.");

        if (canceled)
        {
            generation.SetCanceled();
            LogAssert.Expect(LogType.Error, "GameManager: Case generation was canceled.");
        }
        else
        {
            generation.SetException(new InvalidOperationException("Test generation failure"));
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("Test generation failure"));
        }

        Assert.That(load.MoveNext(), Is.True);
        Assert.That(overlay.transform.Find("CaseLoading Title").GetComponent<TextMeshProUGUI>().text,
            Is.EqualTo("Case Loading Failed"));
        Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(originalScene));
        Assert.That(manager.DayCycle, Is.EqualTo(1), "A failed load must not advance the day.");
    }

    private GameObject CreateObject(string name)
    {
        GameObject obj = new GameObject(name);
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

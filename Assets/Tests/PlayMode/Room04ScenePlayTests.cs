using System.Collections;
using System.Linq;
using System.Reflection;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Story v2 phase 7: the Room04 scene loads with all three companions, the
/// wall clock opens the truth board and the old door chain is gone.
/// </summary>
public class Room04ScenePlayTests
{
    private bool originalPersistence, originalTitle, originalIntro;

    [UnitySetUp]
    public IEnumerator Setup()
    {
        originalPersistence = SaveSystem.PersistenceEnabled; SaveSystem.PersistenceEnabled = false;
        originalTitle = TitleMenu.IsOpen; originalIntro = IntroSequence.IsPlaying;
        KnowledgeLibrary.ClearCache(); RoomTransitionManager.CloseRoomOverlays();
        yield return SceneManager.LoadSceneAsync("Room04"); yield return null;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, false);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, false);
        RoomTransitionManager.CloseRoomOverlays();
        foreach (var item in Object.FindObjectsOfType<NpcEventController>()) item.enabled = false;
    }

    [TearDown]
    public void Cleanup()
    {
        SaveSystem.PersistenceEnabled = originalPersistence;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, originalTitle);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, originalIntro);
    }

    private static InteractionData DataOn(string objectName)
    {
        var go = GameObject.Find(objectName);
        Assert.That(go, Is.Not.Null, objectName);
        var interaction = go.GetComponent<ObjectInteraction>();
        return (InteractionData)typeof(ObjectInteraction).GetField("interactionData", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(interaction);
    }

    [UnityTest]
    public IEnumerator Room04HasItsCompanionsAndTheTruthBoard()
    {
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Room04"));
        Assert.That(GameState.Instance.GetCurrentScene(), Is.EqualTo("Room04"));
        foreach (string npc in new[] { "Alice", "Rina", "Stelle" })
            Assert.That(GameObject.Find(npc), Is.Not.Null, npc);
        Assert.That(GameObject.Find("DoorChain"), Is.Null, "the chain is already open at 02:59");
        Assert.That(DataOn("WallClock").deductionBoard, Is.Not.Null);
        Assert.That(DataOn("Drawer").interactionId, Is.EqualTo("open_drawer_r4"));
        Assert.That(DataOn("TallyMarks").interactionId, Is.EqualTo("inspect_tally_r4"));
        Assert.That(GameState.Instance.HasFlag("room04_entered"), Is.True);
        Assert.That(RoomTransitionManager.CanLoadRoom("Room04"), Is.True);
    }
}

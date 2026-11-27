using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/// <summary>
/// Runs the test suites inside an open Editor and writes NUnit XML, for
/// machines where batch-mode runs cannot get a license (an Editor opened
/// from Unity Hub can). Request a run by writing "EditMode" or "PlayMode"
/// to Logs/TestRequests/run.request, or use Tools > Tests. Every finished
/// run, including ones started from the Test Runner window, is saved to
/// Logs/TestRequests/&lt;mode&gt;.xml with a one-line &lt;mode&gt;.status summary.
/// </summary>
[InitializeOnLoad]
public static class TestRequestRunner
{
    private const string Folder = "Logs/TestRequests";
    private const string RequestFile = Folder + "/run.request";
    private const string ModeKey = "MysteryGame.TestRequestRunner.Mode";
    private static double nextPoll;
    private static TestRunnerApi api;

    static TestRequestRunner()
    {
        // Registered on every domain load, so a PlayMode run that reloads
        // the domain still reports when it finishes.
        api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.RegisterCallbacks(new Callbacks());
        EditorApplication.update += Poll;
    }

    [MenuItem("Tools/Tests/Run EditMode (save XML)")]
    private static void RunEditMode() { Run(TestMode.EditMode); }

    [MenuItem("Tools/Tests/Run PlayMode (save XML)")]
    private static void RunPlayMode() { Run(TestMode.PlayMode); }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 2.0;
        if (!File.Exists(RequestFile) || EditorApplication.isCompiling ||
            EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating) return;
        // Pick up edited scripts first: a recompile in the middle of a run
        // reloads the domain and silently ends it. Try again after reload.
        AssetDatabase.Refresh();
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string request = File.ReadAllText(RequestFile).Trim();
        File.Delete(RequestFile);
        Run(request == "PlayMode" ? TestMode.PlayMode : TestMode.EditMode);
    }

    private static void Run(TestMode mode)
    {
        Directory.CreateDirectory(Folder);
        SessionState.SetString(ModeKey, mode.ToString());
        File.WriteAllText(Path.Combine(Folder, mode + ".status"), "running");
        api.Execute(new ExecutionSettings(new Filter { testMode = mode }));
    }

    private sealed class Callbacks : ICallbacks
    {
        public void RunStarted(ITestAdaptor testsToRun) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }

        public void RunFinished(ITestResultAdaptor result)
        {
            string mode = SessionState.GetString(ModeKey, "Manual");
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, mode + ".xml"), result.ToXml().OuterXml);
            File.WriteAllText(Path.Combine(Folder, mode + ".status"),
                "done passed=" + result.PassCount + " failed=" + result.FailCount +
                " skipped=" + result.SkipCount + " inconclusive=" + result.InconclusiveCount +
                " result=" + result.ResultState);
            SessionState.SetString(ModeKey, "Manual");
        }
    }
}

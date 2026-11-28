using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace CreatureGame.EditorTools
{
    /// <summary>
    /// Runs the test suites from code and writes a plain-text summary next to the project
    /// (TestSummary-EditMode.txt / TestSummary-PlayMode.txt), so an agent driving the editor
    /// through MCP can start a run and read the outcome without watching the Test Runner window.
    /// The callbacks are registered on every domain load, because a PlayMode run reloads the
    /// domain on the way in and out, and the request in flight is kept in SessionState for the
    /// same reason.
    /// </summary>
    [InitializeOnLoad]
    public static class TestRunHelper
    {
        const string ModeKey = "CreatureGame.TestRunHelper.Mode";

        static TestRunHelper()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Callbacks());
        }

        [MenuItem("Creature Game/Tests/Run EditMode")]
        public static void RunEditMode() => Run(TestMode.EditMode);

        [MenuItem("Creature Game/Tests/Run PlayMode")]
        public static void RunPlayMode() => Run(TestMode.PlayMode);

        public static string SummaryPath(TestMode mode) =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath), $"TestSummary-{mode}.txt");

        static void Run(TestMode mode)
        {
            if (EditorApplication.isPlaying)
            {
                // EditMode tests silently don't run during Play, and PlayMode needs to enter it fresh.
                File.WriteAllText(SummaryPath(mode), "NOT RUN: editor is in Play Mode. Exit Play Mode first.\n");
                return;
            }

            SessionState.SetString(ModeKey, mode.ToString());
            File.WriteAllText(SummaryPath(mode), "RUNNING\n");
            Application.runInBackground = true;

            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.Execute(new ExecutionSettings(new Filter { testMode = mode }));
        }

        class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                string requested = SessionState.GetString(ModeKey, "");
                if (string.IsNullOrEmpty(requested) || !System.Enum.TryParse(requested, out TestMode mode))
                    return; // a run started from the Test Runner window; leave it be
                SessionState.EraseString(ModeKey);

                var text = new StringBuilder();
                int ran = result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount;
                // An empty run isn't a pass: back-to-back PlayMode runs without a domain reload can find no tests.
                text.AppendLine(ran == 0 ? "EMPTY (no tests ran; request a script reload and run again)"
                    : result.FailCount == 0 ? "PASSED" : "FAILED");
                text.AppendLine($"passed {result.PassCount}, failed {result.FailCount}, skipped {result.SkipCount}, inconclusive {result.InconclusiveCount}");
                AppendFailures(result, text);
                File.WriteAllText(SummaryPath(mode), text.ToString());
            }

            static void AppendFailures(ITestResultAdaptor result, StringBuilder text)
            {
                if (result.HasChildren)
                {
                    foreach (var child in result.Children)
                        AppendFailures(child, text);
                    return;
                }

                if (result.TestStatus != TestStatus.Failed)
                    return;
                text.AppendLine();
                text.AppendLine($"FAIL {result.Test.FullName}");
                if (!string.IsNullOrEmpty(result.Message))
                    text.AppendLine("  " + result.Message.Trim().Replace("\n", "\n  "));
                if (!string.IsNullOrEmpty(result.StackTrace))
                    text.AppendLine("  " + result.StackTrace.Trim().Split('\n')[0]);
            }
        }
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ringmaster.EditorTools
{
    /// Command-line play test: opens an empty scene, adds an auto-piloted RingmasterGame,
    /// enters play mode and waits for the "RESULT" log line (or 90 seconds), then quits.
    /// Run: Unity.exe -batchmode -projectPath <path> -executeMethod Ringmaster.EditorTools.AutoPilotTest.Run -logFile <file>
    [InitializeOnLoad]
    public static class AutoPilotTest
    {
        const string ActiveKey = "Ringmaster.AutoPilotTest.Active";
        const string StartKey = "Ringmaster.AutoPilotTest.Start";
        const string ErrorsKey = "Ringmaster.AutoPilotTest.Errors";
        const double TimeoutSeconds = 90.0;
        static bool finished;

        // Entering play mode reloads scripts, so hook back in after every reload while a test is running.
        static AutoPilotTest()
        {
            if (SessionState.GetBool(ActiveKey, false)) Hook();
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            SessionState.SetInt(ErrorsKey, 0);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Set autoPilot in edit mode: it is serialized, so it is already true when Awake runs in play mode,
            // and the game's Boot() sees this object and does not add a second one.
            var go = new GameObject("Ringmaster");
            go.SetActive(false);
            go.AddComponent<RingmasterGame>().autoPilot = true;
            go.SetActive(true);

            Hook();
            Debug.Log("AUTOPILOT entering play mode");
            EditorApplication.EnterPlaymode();
        }

        static void Hook()
        {
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (finished) return;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                SessionState.SetInt(ErrorsKey, SessionState.GetInt(ErrorsKey, 0) + 1);
            if (msg.StartsWith("RESULT"))
                Done(0, "AUTOPILOT finished: " + msg);
        }

        static void Tick()
        {
            if (finished) return;
            double elapsed = EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f);
            if (elapsed > TimeoutSeconds)
                Done(1, "AUTOPILOT timed out after " + TimeoutSeconds + " seconds without a RESULT line");
        }

        static void Done(int code, string message)
        {
            finished = true;
            int errors = SessionState.GetInt(ErrorsKey, 0);
            SessionState.EraseBool(ActiveKey);
            Debug.Log(message + " (errors/exceptions logged during run: " + errors + ")");
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }
    }
}

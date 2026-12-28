using PlayerPrefs = LumenPreferences;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The guide speaks first. When the app opens, Adam introduces Embodied AI beside the front page;
/// on arrival in a world, its host (Maya, Aurelius, Professor Hassan, Omar...) greets the visitor
/// out loud, and the same words open the conversation panel. Later visits get a shorter
/// welcome back. Lines are written here, so they are instant and need no language model.
/// </summary>
public sealed class GuideArrivalGreeting : MonoBehaviour
{
    private const string PendingExhibitScenarioKey = "Lumen.PendingExhibitScenario";
    private static GuideArrivalGreeting instance;
    private static bool introducedThisSession;
    private Coroutine pending;
    private Scene handledScene;

    /// <summary>The last greeting spoken, for checks and diagnostics.</summary>
    public static string LastGreeting { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (instance != null || Automated()) return;
        var go = new GameObject("Guide arrival greeting");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        instance = go.AddComponent<GuideArrivalGreeting>();
        SceneManager.sceneLoaded += instance.OnSceneLoaded;
    }

    /// <summary>The first scene, in case it finished loading before the subscription above.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CatchFirstScene()
    {
        if (instance != null) instance.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    /// <summary>The automated suites check exact speech and timing, so they run without greetings.</summary>
    private static bool Automated()
    {
        foreach (string arg in Environment.GetCommandLineArgs())
        {
            if (!arg.StartsWith("-lumen-", StringComparison.OrdinalIgnoreCase)) continue;
            if (arg.EndsWith("-dir", StringComparison.OrdinalIgnoreCase) || arg == "-lumen-voice-smoke" || arg == "-lumen-travel-only") return true;
        }
        return false;
    }

    private void OnDestroy()
    {
        if (instance == this) { SceneManager.sceneLoaded -= OnSceneLoaded; instance = null; }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene == handledScene) return;
        handledScene = scene;
        if (pending != null) StopCoroutine(pending);
        string scenario = scene.name.StartsWith("Home") ? "home" : ScenarioRuntimeManager.GetScenarioForScene(scene.name);
        if (scenario == "general_assistant") return;
        pending = StartCoroutine(Greet(scenario));
    }

    /// <summary>The words a guide says on arrival. Public so the line can be checked without playing it.</summary>
    public static string Line(string scenario, string guide, bool returning)
    {
        if (string.IsNullOrWhiteSpace(guide)) guide = "your guide";
        switch (scenario)
        {
            case "home":
                return returning ? "Welcome back! Where would you like to go next?"
                    : "Hi! I'm " + guide + ", your guide. Here you can walk into a museum, a science classroom, Ancient Rome or a café, and talk with the people you meet. Where shall we go first?";
            case "cafe":
                return returning ? "Welcome back to the café! Say hello whenever you're ready."
                    : "Hi, welcome to the café! I'm " + guide + ". Chat with the guests, practise ordering at the counter, or just ask me anything.";
            case "ancient_rome":
                return returning ? "Welcome back to Rome! Where shall we walk today?"
                    : "Salve, and welcome to Ancient Rome! I'm " + guide + ". Walk the forum, browse the market, or ask me about any building you see.";
            case "classroom":
                return returning ? "Welcome back to class! Which exhibit shall we look at today?"
                    : "Hello, and welcome to the science classroom! I'm " + guide + ". Pick any exhibit and ask me how it works, and we'll explore it together.";
            case "museum":
                return returning ? "Welcome back to the museum! Which piece would you like to see?"
                    : "Welcome to the Museum of Human Ideas! I'm " + guide + ". Walk up to any painting or artifact and ask me its story.";
            default:
                return "";
        }
    }

    private IEnumerator Greet(string scenario)
    {
        // Let the world finish building and its guide take their place.
        yield return new WaitForSecondsRealtime(scenario == "home" ? 1.2f : 1.6f);
        ScenarioCharacterIdentity guide = null;
        float until = Time.realtimeSinceStartup + 8f;
        while ((guide = FindAnyObjectByType<ScenarioCharacterIdentity>()) == null && Time.realtimeSinceStartup < until)
            yield return new WaitForSecondsRealtime(.25f);
        pending = null;
        if (guide == null) { Debug.Log("[Greeting] " + scenario + ": no guide found"); yield break; }

        // Adam introduces the project once per session; after that home only says welcome back.
        bool returning;
        if (scenario == "home") { returning = introducedThisSession; introducedThisSession = true; }
        else
        {
            string key = "Lumen.Greeted." + scenario;
            returning = PlayerPrefs.GetInt(key, 0) > 0;
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
            PlayerPrefs.Save();
        }
        string line = Line(scenario, guide.DisplayName, returning);
        if (string.IsNullOrEmpty(line)) yield break;

        // The opening words read as the guide's first message, whether or not they are spoken.
        FindAnyObjectByType<ChatUIManager>()?.SetOpeningLine(guide.DisplayName + ": " + line);

        // Never talk over the visitor or an answer already on its way (a question asked before travelling).
        var output = FindAnyObjectByType<SpeechOutputController>();
        var handler = FindAnyObjectByType<AgentResponseHandler>();
        string skip = output == null || handler == null ? "no voice"
            : PlayerPrefs.GetInt("Lumen.MuteVoice", 0) != 0 ? "voice muted"
            : output.IsSpeaking || output.IsSpeechPending ? "already speaking"
            : PlayerPrefs.GetString(PendingExhibitScenarioKey, "") == scenario ? "an exhibit was requested on the way"
            : FindAnyObjectByType<ChatUIManager>()?.IsWaitingForResponse == true ? "an answer is on its way"
            : SpeechInputController.Instance != null && (SpeechInputController.Instance.State == "Hearing you" || SpeechInputController.Instance.State == "Understanding your words") ? "the visitor is talking"
            : "";
        if (skip.Length > 0) { Debug.Log("[Greeting] " + scenario + ": not spoken (" + skip + ")"); yield break; }

        LastGreeting = line;
        Debug.Log("[Greeting] " + scenario + " by " + guide.DisplayName + ": " + line);
        handler.SpeakIncremental(line);
    }
}

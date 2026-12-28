using UnityEngine;

/// <summary>
/// The local language model, the Kokoro voice, speech recognition and the 3D world share one small
/// PC. While a local answer is being generated or a neural voice synthesised, the world renders at
/// 30 fps instead of 60, so more of the GPU goes to the answer and the voice.
/// Answers came back in about 1 s with the player closed and 3 to 11 s with it rendering at 60 fps
/// on the development PC's NVIDIA T500 (2026-12-27).
/// On that GPU the world is GPU-bound and Unity's waits for the GPU show as CPU load: in the café
/// the player used 5.9 of 8 cores, and speech recognition beside it took 27 to 31 s for a 4 s
/// sentence against 2 s with the player closed (2026-12-28). So the world also steps back while the
/// visitor's words are recognised, and whenever its window is in the background.
/// </summary>
public sealed class LumenInferenceFrameBudget : MonoBehaviour
{
    private const int FullFrameRate = 60;
    private const int ThinkingFrameRate = 30;
    // Only until a reply's first sound: a 5-word clause took 0.7 s with the player closed and
    // about 4.8 s beside the world at 30 fps (2026-12-28). The visitor is usually standing still, listening.
    private const int FirstSoundFrameRate = 15;
    // Behind another window the world keeps running (conversation, audio) but nobody is watching it.
    private const int BackgroundFrameRate = 15;
    private const float SafetySeconds = 45f;
    private static LumenInferenceFrameBudget instance;
    private static bool automated;
    private int active;
    private float until;
    private bool waitingForFirstSound, recognizing;

    public static bool Active => instance != null && instance.active > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        // Unity starts a job worker per spare core and they spin while waiting: two workers used
        // 1.8 fewer cores in the café at the same 21.7 ms frame (2026-12-28).
        int wanted = Mathf.Max(2, SystemInfo.processorCount / 4);
        if (Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount > wanted)
            Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount = wanted;
        // The automated suites run unattended behind other windows and measure timing: no background rate there.
        foreach (string arg in System.Environment.GetCommandLineArgs())
            if (arg.StartsWith("-lumen-") && arg.EndsWith("-dir")) automated = true;
        EnsureInstance();
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;
        var go = new GameObject("Inference frame budget");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        instance = go.AddComponent<LumenInferenceFrameBudget>();
    }

    public static void Begin()
    {
        EnsureInstance();
        instance.active++;
        instance.until = Time.realtimeSinceStartup + SafetySeconds;
        instance.Apply();
    }

    public static void End()
    {
        if (instance == null || instance.active == 0) return;
        if (--instance.active == 0) { instance.waitingForFirstSound = false; instance.recognizing = false; }
        instance.Apply();
    }

    /// <summary>True while a reply's first clause is being synthesised and nothing is playing yet.
    /// Has effect only inside a Begin/End pair.</summary>
    public static void SetWaitingForFirstSound(bool waiting)
    {
        if (instance == null || instance.waitingForFirstSound == waiting) return;
        instance.waitingForFirstSound = waiting;
        instance.Apply();
    }

    /// <summary>While the visitor's words are being recognised the world drops to the first-sound rate:
    /// they have just spoken and are waiting for the guide.</summary>
    public static void SetRecognizing(bool value)
    {
        if (value)
        {
            if (instance != null && instance.recognizing) { instance.until = Time.realtimeSinceStartup + SafetySeconds; return; }
            Begin();
            instance.recognizing = true;
            instance.Apply();
        }
        else if (instance != null && instance.recognizing)
        {
            instance.recognizing = false;
            End();
        }
    }

    private void Apply()
    {
        int rate = FullFrameRate;
        if (active > 0) rate = waitingForFirstSound || recognizing ? FirstSoundFrameRate : ThinkingFrameRate;
        if (!automated && !Application.isFocused) rate = Mathf.Min(rate, BackgroundFrameRate);
        if (Application.targetFrameRate != rate) Application.targetFrameRate = rate;
    }

    private void Update()
    {
        // A request abandoned without End (its owner destroyed mid-answer) must not keep the world slow.
        if (active > 0 && Time.realtimeSinceStartup > until) { active = 0; waitingForFirstSound = false; recognizing = false; }
        Apply();
    }
}

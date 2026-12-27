using UnityEngine;

/// <summary>
/// The local language model, the Kokoro voice and the 3D world share one GPU. While a local
/// answer is being generated or a neural voice synthesised, the world renders at 30 fps instead
/// of 60, so more of the GPU goes to the answer and the voice.
/// Answers came back in about 1 s with the player closed and 3 to 11 s with it rendering at 60 fps
/// on the development PC's NVIDIA T500 (2026-12-27).
/// </summary>
public sealed class LumenInferenceFrameBudget : MonoBehaviour
{
    private const int ThinkingFrameRate = 30;
    // Only until a reply's first sound: a 5-word clause took 0.7 s with the player closed and
    // about 4.8 s beside the world at 30 fps (2026-12-28). The visitor is usually standing still, listening.
    private const int FirstSoundFrameRate = 15;
    private const float SafetySeconds = 45f;
    private static LumenInferenceFrameBudget instance;
    private int active;
    private int restore = 60;
    private float until;
    private bool waitingForFirstSound;

    public static bool Active => instance != null && instance.active > 0;

    public static void Begin()
    {
        if (instance == null)
        {
            var go = new GameObject("Inference frame budget");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            instance = go.AddComponent<LumenInferenceFrameBudget>();
        }
        if (instance.active++ == 0)
            instance.restore = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
        instance.Apply();
        instance.until = Time.realtimeSinceStartup + SafetySeconds;
    }

    public static void End()
    {
        if (instance == null || instance.active == 0) return;
        if (--instance.active == 0) instance.Release();
    }

    /// <summary>True while a reply's first clause is being synthesised and nothing is playing yet.
    /// Has effect only inside a Begin/End pair.</summary>
    public static void SetWaitingForFirstSound(bool waiting)
    {
        if (instance == null || instance.waitingForFirstSound == waiting) return;
        instance.waitingForFirstSound = waiting;
        instance.Apply();
    }

    private void Apply()
    {
        if (active > 0)
            Application.targetFrameRate = Mathf.Min(restore, waitingForFirstSound ? FirstSoundFrameRate : ThinkingFrameRate);
    }

    private void Release()
    {
        active = 0;
        waitingForFirstSound = false;
        Application.targetFrameRate = restore;
    }

    private void Update()
    {
        // A request abandoned without End (its owner destroyed mid-answer) must not keep the world at 30 fps.
        if (active > 0 && Time.realtimeSinceStartup > until) Release();
    }
}

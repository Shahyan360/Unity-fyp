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
    private const float SafetySeconds = 45f;
    private static LumenInferenceFrameBudget instance;
    private int active;
    private int restore = 60;
    private float until;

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
        {
            instance.restore = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
            Application.targetFrameRate = Mathf.Min(instance.restore, ThinkingFrameRate);
        }
        instance.until = Time.realtimeSinceStartup + SafetySeconds;
    }

    public static void End()
    {
        if (instance == null || instance.active == 0) return;
        if (--instance.active == 0) Application.targetFrameRate = instance.restore;
    }

    private void Update()
    {
        // A request abandoned without End (its owner destroyed mid-answer) must not keep the world at 30 fps.
        if (active > 0 && Time.realtimeSinceStartup > until)
        {
            active = 0;
            Application.targetFrameRate = restore;
        }
    }
}

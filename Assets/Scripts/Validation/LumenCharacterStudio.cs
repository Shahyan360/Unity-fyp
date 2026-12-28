using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Review mode for character and sky work: <c>-lumen-studio-dir DIR</c> photographs every guide's
/// head and body from four sides, the people of each world close up, and each world's sky.
/// Nothing is checked or scored; the pictures are for a person to look at.
/// Optional <c>-lumen-studio-only guides,rome,cafe,classroom,home</c> limits the tour.
/// </summary>
public sealed class LumenCharacterStudio : MonoBehaviour
{
    private string output;
    private string[] only;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartIfRequested()
    {
        if (Application.isEditor) return;
        string[] args = Environment.GetCommandLineArgs();
        int flag = Array.IndexOf(args, "-lumen-studio-dir");
        if (flag < 0 || flag + 1 >= args.Length) return;
        var go = new GameObject("Character studio");
        DontDestroyOnLoad(go);
        var studio = go.AddComponent<LumenCharacterStudio>();
        studio.output = Path.GetFullPath(args[flag + 1]);
        int filter = Array.IndexOf(args, "-lumen-studio-only");
        studio.only = filter >= 0 && filter + 1 < args.Length ? args[filter + 1].Split(',') : null;
        Directory.CreateDirectory(studio.output);
        Application.runInBackground = true;
        studio.StartCoroutine(studio.Tour());
    }

    private bool Wanted(string part) => only == null || only.Contains(part);

    private IEnumerator Tour()
    {
        Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
        PlayerPrefs.SetInt("Lumen.VoiceChoiceSeen", 1);
        yield return new WaitForSecondsRealtime(5);
        if (Wanted("home"))
        {
            yield return Shot("home-front", false);
            yield return Shot("home-front-clean", true);
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 p = cam.transform.position;
                SetView(p, Quaternion.Euler(-18, cam.transform.eulerAngles.y, 0));
                yield return Shot("home-sky-up", true);
            }
        }
        if (Wanted("guides"))
        {
            ScenarioTransitionService.LoadScenario("museum");
            yield return WaitScene("Classroom");
            var guide = FindAnyObjectByType<ScenarioCharacterIdentity>();
            if (guide != null)
            {
                var nav = guide.GetComponent<NavMeshAgent>();
                if (nav != null && nav.enabled && nav.isOnNavMesh) nav.isStopped = true;
                var companion = guide.GetComponent<AgentCompanionController>();
                if (companion != null) companion.enabled = false;
                foreach (string style in CharacterWardrobe.Styles)
                {
                    guide.ApplyAppearance(style);
                    guide.transform.SetPositionAndRotation(new Vector3(84, .08f, 61), Quaternion.Euler(0, 180, 0));
                    yield return new WaitForSecondsRealtime(.8f);
                    string label = guide.DisplayName.Replace(" ", "-");
                    yield return Portraits(guide.transform, "guide-" + label);
                    var actor = guide.GetComponent<AgentAnimator>();
                    var speech = FindAnyObjectByType<SpeechOutputController>();
                    if (actor != null && speech != null)
                    {
                        speech.SpeakAs("Hello there! Rome was not built in a day, you know. Shall we look around together?", guide.VoiceName, guide.DisplayName, actor, guide.SpeechRate, guide.VoicePitch);
                        float timeout = Time.realtimeSinceStartup + 25;
                        while (!speech.IsSpeaking && Time.realtimeSinceStartup < timeout) yield return null;
                        Face(guide.transform, .62f, 0);
                        for (int i = 0; i < 4; i++) { yield return new WaitForSecondsRealtime(.45f); yield return Shot("guide-" + label + "-talk" + i, true); }
                        Body(guide.transform, 2.1f, 0);
                        yield return new WaitForSecondsRealtime(.4f);
                        yield return Shot("guide-" + label + "-talk-body", true);
                        speech.CancelSpeech();
                        yield return new WaitForSecondsRealtime(.5f);
                    }
                }
            }
        }
        if (Wanted("rome"))
        {
            ScenarioTransitionService.LoadScenario("ancient_rome");
            yield return WaitScene("HistoricalPlace");
            SetView(new Vector3(0, 1.8f, -28), Quaternion.identity);
            yield return Shot("rome-street", true);
            SetView(new Vector3(0, 1.8f, -28), Quaternion.Euler(-20, 0, 0));
            yield return Shot("rome-sky", true);
            SetView(new Vector3(0, 4, -4), Quaternion.Euler(26, 0, 0));
            yield return Shot("rome-arena", true);
            var guide = FindAnyObjectByType<ScenarioCharacterIdentity>();
            if (guide != null) yield return Portraits(guide.transform, "rome-guide");
            yield return People("rome", 10);
        }
        if (Wanted("cafe"))
        {
            ScenarioTransitionService.LoadScenario("cafe");
            yield return WaitScene("Cafestore");
            yield return Shot("cafe-arrival", false);
            TopOfView("cafe-top.txt");
            // Give a guest time to walk up to the counter and order.
            yield return new WaitForSecondsRealtime(45f);
            yield return Shot("cafe-later", false);
            yield return People("cafe", 8);
        }
        if (Wanted("classroom"))
        {
            ScenarioTransitionService.LoadScenario("classroom");
            yield return WaitScene("Classroom");
            yield return Shot("classroom-arrival", false);
            yield return People("classroom", 4);
        }
        File.WriteAllText(Path.Combine(output, "done.txt"), DateTime.UtcNow.ToString("O"));
        Application.Quit();
    }

    /// <summary>Lists what is drawn across the top of the view, near the camera: for tracking down stray strips.</summary>
    private void TopOfView(string file)
    {
        var view = Camera.main;
        if (view == null) return;
        var lines = new System.Collections.Generic.List<string> { "camera " + view.transform.position + " forward " + view.transform.forward };
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || !r.isVisible) continue;
            Bounds b = r.bounds;
            if ((b.ClosestPoint(view.transform.position) - view.transform.position).magnitude > 18f) continue;
            float minX = 1, maxX = 0, minY = 1, maxY = 0; bool front = false;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 v = view.WorldToViewportPoint(c);
                if (v.z <= 0) continue;
                front = true;
                minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
            }
            if (!front || maxY < .78f || minY > 1.02f || maxX - minX < .35f) continue;
            string path = r.name; for (var t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            lines.Add(path + "  y " + minY.ToString("0.00") + "-" + maxY.ToString("0.00") + "  x " + minX.ToString("0.00") + "-" + maxX.ToString("0.00") + "  mat " + (r.sharedMaterial != null ? r.sharedMaterial.name : "none"));
        }
        File.WriteAllLines(Path.Combine(output, file), lines);
    }

    private IEnumerator People(string world, int count)
    {
        var people = FindObjectsByType<Animator>()
            .Where(a => a.isHuman && a.GetComponentInParent<ScenarioCharacterIdentity>() == null)
            .Select(a => a.transform).Distinct().Take(count).ToArray();
        for (int i = 0; i < people.Length; i++)
        {
            if (people[i] == null) continue;
            Transform root = people[i].GetComponentInParent<AmbientNpcRoutine>()?.transform ?? people[i];
            string name = world + "-person" + i.ToString("00") + "-" + Sanitize(root.name);
            Face(root, .85f, 0);
            yield return new WaitForSecondsRealtime(.25f);
            yield return Shot(name + "-face", true);
            Body(root, 2.6f, 0);
            yield return new WaitForSecondsRealtime(.15f);
            yield return Shot(name + "-body", true);
        }
    }

    private static string Sanitize(string value) =>
        new string(value.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());

    private IEnumerator Portraits(Transform subject, string label)
    {
        foreach (var (angle, tag) in new[] { (0f, "front"), (40f, "threequarter"), (90f, "side"), (180f, "back") })
        {
            Face(subject, .7f, angle);
            yield return new WaitForSecondsRealtime(.3f);
            yield return Shot(label + "-head-" + tag, true);
        }
        Body(subject, 2.4f, 0);
        yield return new WaitForSecondsRealtime(.2f);
        yield return Shot(label + "-body-front", true);
        Body(subject, 2.4f, 150);
        yield return new WaitForSecondsRealtime(.2f);
        yield return Shot(label + "-body-back", true);
    }

    private static Transform Head(Transform subject)
    {
        var animator = subject.GetComponentInChildren<Animator>();
        return animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
    }

    private void Face(Transform subject, float distance, float angle)
    {
        Transform head = Head(subject);
        Vector3 target = head != null ? head.position + subject.up * .05f : subject.position + Vector3.up * 1.6f;
        Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * Flat(subject.forward);
        Vector3 eye = target + direction * distance;
        SetView(eye, Quaternion.LookRotation(target - eye));
    }

    private void Body(Transform subject, float distance, float angle)
    {
        Vector3 target = subject.position + Vector3.up * .95f;
        Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * Flat(subject.forward);
        Vector3 eye = target + direction * distance + Vector3.up * .25f;
        SetView(eye, Quaternion.LookRotation(target - eye));
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0;
        return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized;
    }

    private static void SetView(Vector3 position, Quaternion rotation)
    {
        foreach (var walker in FindObjectsByType<CafeWalkController>()) walker.enabled = false;
        foreach (var walker in FindObjectsByType<FirstPersonController>()) walker.enabled = false;
        if (Camera.main != null)
        {
            Camera.main.transform.SetPositionAndRotation(position, rotation);
            Camera.main.nearClipPlane = .03f;
        }
    }

    private IEnumerator WaitScene(string scene)
    {
        float until = Time.realtimeSinceStartup + 40;
        while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup < until) yield return null;
        yield return new WaitForSecondsRealtime(4);
    }

    private IEnumerator Shot(string name, bool hideHud)
    {
        var hidden = hideHud
            ? FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray()
            : new Canvas[0];
        foreach (var overlay in hidden) overlay.enabled = false;
        yield return new WaitForEndOfFrame();
        var capture = ScreenCapture.CaptureScreenshotAsTexture();
        if (capture != null)
        {
            File.WriteAllBytes(Path.Combine(output, name + ".png"), capture.EncodeToPNG());
            Destroy(capture);
        }
        foreach (var overlay in hidden) if (overlay != null) overlay.enabled = true;
        yield return null;
    }
}

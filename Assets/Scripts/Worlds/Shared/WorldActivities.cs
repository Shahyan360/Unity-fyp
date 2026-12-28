using PlayerPrefs = LumenPreferences;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A few things to do in each world, shown as a quiet checklist under the world's name.
/// Steps complete themselves from what the visitor actually does: walking to a landmark,
/// talking to someone, ordering in the café, opening a model. Progress stays on this PC.
/// </summary>
public sealed class WorldActivities : MonoBehaviour
{
    private sealed class Step
    {
        public string id, title;
        public int needed = 1;
        public Step(string stepId, string stepTitle, int count = 1) { id = stepId; title = stepTitle; needed = count; }
    }

    [Serializable] private sealed class Saved { public List<string> done = new List<string>(); public List<string> seen = new List<string>(); }

    private const string Key = "Lumen.Activities.v1";
    private const string CollapsedKey = "Lumen.Activities.Collapsed";
    private static WorldActivities current;
    private static Saved saved;

    private string scenario;
    private Step[] steps;
    private Color accent;
    private RectTransform list;
    private TMP_Text header;
    private readonly List<(Image mark, TMP_Text label)> rows = new List<(Image, TMP_Text)>();
    private CanvasGroup toast;
    private TMP_Text toastText;
    private float toastUntil;
    private float nextProximity;
    private readonly List<(string name, Bounds bounds)> landmarks = new List<(string, Bounds)>();
    private float nextLandmarkScan, installedAt;

    public static void Install(Canvas canvas, string scene)
    {
        if (canvas == null) return;
        // The museum shares the Classroom scene; its HUD is built under the name "Museum".
        string world = scene == "Museum" ? "museum" : ScenarioRuntimeManager.GetScenarioForScene(scene);
        Step[] plan = Plan(world);
        if (plan == null) return;
        var owner = canvas.gameObject.AddComponent<WorldActivities>();
        owner.scenario = world;
        owner.steps = plan;
        owner.accent = LumenUiStyle.Accent(world);
        owner.Build(canvas.transform);
        current = owner;
    }

    private static Step[] Plan(string world) => world switch
    {
        "ancient_rome" => new[]
        {
            new Step("landmarks", "Explore three landmarks", 3),
            new Step("read", "Read a sign or exhibit"),
            new Step("resident", "Talk with a Roman resident"),
            new Step("guide", "Ask your guide a question"),
            new Step("practice", "Rehearse a moment in Practice")
        },
        "cafe" => new[]
        {
            new Step("order", "Order from the café menu"),
            new Step("collect", "Collect your order"),
            new Step("barista", "Chat with the barista"),
            new Step("guest", "Get to know a café guest"),
            new Step("practice", "Rehearse a moment in Practice")
        },
        "classroom" => new[]
        {
            new Step("model", "Open a 3D model"),
            new Step("models", "Explore three models", 3),
            new Step("guide", "Ask your teacher a question"),
            new Step("practice", "Rehearse a short talk in Practice")
        },
        "museum" => new[]
        {
            new Step("read", "Ask about a painting or object"),
            new Step("works", "Study three works", 3),
            new Step("inspect", "Turn an object around in 3D"),
            new Step("guide", "Ask your guide a question")
        },
        _ => null
    };

    // ---- Events, called from the places where the visitor acts ----

    /// <summary>The visitor sent a message, pressed Talk, or asked about what they were looking at.</summary>
    public static void Asked(string message, ObjectMetadata subject, ObjectMetadata speaker)
    {
        if (current == null) return;
        string text = message ?? "";
        // The café sends its own order notes to the barista; those are not the visitor talking.
        if (text.StartsWith("I just placed a simulated", StringComparison.Ordinal) || text.StartsWith("I have collected", StringComparison.Ordinal)) return;
        if (speaker != null && speaker.category == "Person") { current.Talked(speaker); return; }
        if (subject != null && subject.category != "Person" && subject.category != "AI companion")
        {
            current.Complete("read");
            current.Count("works", subject.GetDisplayName());
            return;
        }
        current.Complete("guide");
    }

    /// <summary>A reply arrived by voice; find who answered by name.</summary>
    public static void Spoke(string speakerName)
    {
        if (current == null || string.IsNullOrWhiteSpace(speakerName)) return;
        foreach (var person in FindObjectsByType<ObjectMetadata>(FindObjectsInactive.Exclude))
            if (person.category == "Person" && person.GetDisplayName() == speakerName) { current.Talked(person); return; }
        current.Complete("guide");
    }

    /// <summary>For verification: whether a step of the current world is done.</summary>
    public static bool IsComplete(string id) { var step = current?.Find(id); return step != null && current.IsDone(step); }

    /// <summary>For verification: how far a counted step has got.</summary>
    public static int CountFor(string id) { var step = current?.Find(id); return step != null ? current.CountOf(step) : 0; }

    public static void Ordered() => current?.Complete("order");
    public static void Collected() => current?.Complete("collect");
    public static void Practised() => current?.Complete("practice");

    /// <summary>A model or exhibit was opened: in the classroom a lesson model, in the museum a 3D object.</summary>
    public static void Opened(string item)
    {
        if (current == null) return;
        current.Complete(current.scenario == "museum" ? "inspect" : "model");
        current.Count(current.scenario == "museum" ? "works" : "models", item);
    }

    private void Talked(ObjectMetadata person)
    {
        if (person.GetComponentInParent<ScenarioCharacterIdentity>() != null) { Complete("guide"); return; }
        string tags = (person.contextualTags ?? "").ToLowerInvariant();
        if (person.gameObject.name == "Cafe_Chef" || tags.Contains("barista")) Complete("barista");
        else if (tags.Contains("guest")) Complete("guest");
        else if (tags.Contains("resident") || scenario == "ancient_rome") Complete("resident");
    }

    // ---- Progress ----

    private static Saved Data
    {
        get
        {
            if (saved != null) return saved;
            try { saved = JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(Key, "{}")); } catch (ArgumentException) { saved = null; }
            if (saved == null || saved.done == null || saved.seen == null) saved = new Saved();
            return saved;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { saved = null; current = null; }

    public static void ResetProgress() { saved = new Saved(); PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); current?.Refresh(); }

    private bool IsDone(Step step) => Data.done.Contains(scenario + ":" + step.id);

    private int CountOf(Step step)
    {
        if (step.needed <= 1) return IsDone(step) ? 1 : 0;
        string prefix = scenario + ":" + step.id + ":";
        int n = 0;
        foreach (string item in Data.seen) if (item.StartsWith(prefix, StringComparison.Ordinal)) n++;
        return Mathf.Min(n, step.needed);
    }

    private Step Find(string id) { foreach (var step in steps) if (step.id == id) return step; return null; }

    private void Count(string id, string item)
    {
        Step step = Find(id);
        if (step == null || string.IsNullOrWhiteSpace(item) || IsDone(step)) return;
        string entry = scenario + ":" + id + ":" + item.Trim().ToLowerInvariant();
        if (entry.Length > 120) entry = entry.Substring(0, 120);
        if (!Data.seen.Contains(entry)) { Data.seen.Add(entry); if (Data.seen.Count > 200) Data.seen.RemoveAt(0); }
        if (CountOf(step) >= step.needed) Complete(id);
        else { Save(); Refresh(); }
    }

    private void Complete(string id)
    {
        Step step = Find(id);
        if (step == null || IsDone(step)) return;
        Data.done.Add(scenario + ":" + id);
        Save();
        Refresh();
        int finished = 0;
        foreach (var s in steps) if (IsDone(s)) finished++;
        Toast(finished == steps.Length ? "Every activity done here. Well explored!" : "Done  ·  " + step.title);
    }

    private static void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data)); PlayerPrefs.Save(); }

    // ---- Interface ----

    private void Build(Transform root)
    {
        var column = LumenUiStyle.Group(root, "HudTopLeft", LumenUiStyle.Corner.TopLeft, true);
        var card = new GameObject("World activities", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        card.transform.SetParent(column, false);
        LumenUiStyle.Surface(card.GetComponent<Image>(), LumenUiStyle.Chip, 14f, false);
        var layout = card.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 8, 10);
        layout.spacing = 4f;
        layout.childControlWidth = layout.childControlHeight = true;
        // No forced expansion: it would make the card claim the whole width of the top-left column.
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        card.AddComponent<LayoutElement>().minWidth = 236f;

        var toggle = new GameObject("Activities header", typeof(RectTransform), typeof(Image), typeof(Button));
        toggle.transform.SetParent(card.transform, false);
        var toggleImage = toggle.GetComponent<Image>();
        toggleImage.color = new Color(1f, 1f, 1f, 0f);
        header = Text(toggle.transform, "", 13, LumenUiStyle.Paper, FontStyles.Bold);
        // The header's text sets the card's width, so larger text sizes never spill out of it.
        LumenUiStyle.FitToContent(toggleImage, 0f, 3f);
        header.alignment = TextAlignmentOptions.MidlineLeft;
        toggle.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        toggle.AddComponent<LayoutElement>().minHeight = 24f;
        toggle.GetComponent<Button>().onClick.AddListener(() =>
        {
            bool show = !list.gameObject.activeSelf;
            list.gameObject.SetActive(show);
            PlayerPrefs.SetInt(CollapsedKey, show ? 0 : 1); PlayerPrefs.Save();
            Refresh();
        });

        list = (RectTransform)new GameObject("Activities list", typeof(RectTransform), typeof(VerticalLayoutGroup)).transform;
        list.SetParent(card.transform, false);
        var listLayout = list.GetComponent<VerticalLayoutGroup>();
        listLayout.spacing = 3f;
        listLayout.childControlWidth = listLayout.childControlHeight = true;
        listLayout.childForceExpandWidth = false;
        listLayout.childForceExpandHeight = false;
        foreach (var step in steps)
        {
            var row = LumenUiStyle.Row(list, "Activity " + step.id, 9f);
            var mark = new GameObject("Mark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            mark.transform.SetParent(row, false);
            mark.raycastTarget = false;
            mark.preserveAspect = true;
            var size = mark.gameObject.AddComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = 11f;
            size.minHeight = size.preferredHeight = 11f;
            var label = Text(row, step.title, 13, LumenUiStyle.Paper, FontStyles.Normal);
            rows.Add((mark, label));
        }
        // Small screens start folded so the world stays in view.
        bool folded = PlayerPrefs.GetInt(CollapsedKey, Screen.height < 760 ? 1 : 0) != 0;
        list.gameObject.SetActive(!folded);

        // A brief note at the top centre when a step is done.
        var note = new GameObject("Activity done note", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        note.transform.SetParent(root, false);
        var noteRect = (RectTransform)note.transform;
        noteRect.anchorMin = noteRect.anchorMax = noteRect.pivot = new Vector2(.5f, 1f);
        noteRect.anchoredPosition = new Vector2(0f, -LumenUiStyle.Margin - 56f);
        LumenUiStyle.Surface(note.GetComponent<Image>(), LumenUiStyle.GlassSolid, 16f);
        note.GetComponent<Image>().raycastTarget = false;
        toastText = Text(note.transform, "", 15, LumenUiStyle.Paper, FontStyles.Bold);
        toastText.alignment = TextAlignmentOptions.Center;
        LumenUiStyle.FitToContent(note.GetComponent<Image>(), 20f, 10f);
        var fit = note.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        toast = note.GetComponent<CanvasGroup>();
        toast.alpha = 0f; toast.blocksRaycasts = false; toast.interactable = false;

        installedAt = Time.unscaledTime;
        FindLandmarks();
        nextLandmarkScan = installedAt + 3f;
        Refresh();
    }

    private TMP_Text Text(Transform parent, string value, float size, Color color, FontStyles style)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        LumenUiStyle.StyleLabel(text, color);
        text.text = value; text.fontSize = size; text.fontStyle = style;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.richText = true;
        return text;
    }

    private void Refresh()
    {
        if (header == null) return;
        int finished = 0;
        for (int i = 0; i < steps.Length; i++)
        {
            Step step = steps[i];
            bool done = IsDone(step);
            if (done) finished++;
            var (mark, label) = rows[i];
            mark.sprite = LumenUiStyle.Circle;
            mark.type = Image.Type.Simple;
            mark.color = done ? accent : new Color(1f, 1f, 1f, .22f);
            string count = step.needed > 1 && !done ? "  <color=#8E969F>" + CountOf(step) + "/" + step.needed + "</color>" : "";
            label.text = done ? "<color=#8E969F>" + step.title + "</color>" : step.title + count;
        }
        string hex = ColorUtility.ToHtmlStringRGB(accent);
        string arrow = list != null && list.gameObject.activeSelf ? "–" : "+";
        header.text = "<color=#" + hex + ">●</color>  Things to do  <color=#8E969F>" + finished + " of " + steps.Length + "   " + arrow + "</color>";
    }

    private void Toast(string message)
    {
        if (toast == null) return;
        toastText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(accent) + ">●</color>  " + message;
        toastUntil = Time.unscaledTime + 3.4f;
    }

    private void FindLandmarks()
    {
        landmarks.Clear();
        if (scenario != "ancient_rome") return;
        foreach (var item in FindObjectsByType<ObjectMetadata>(FindObjectsInactive.Exclude))
        {
            if (item == null || !(item.category == "Destination" || item.category == "City market")) continue;
            Bounds bounds = new Bounds(item.transform.position, Vector3.one * 2f);
            foreach (var r in item.GetComponentsInChildren<Renderer>()) if (r.enabled) bounds.Encapsulate(r.bounds);
            // A whole-city renderer would make every spot count as "at" the landmark.
            if (bounds.size.x > 120f || bounds.size.z > 120f) bounds = new Bounds(item.transform.position, Vector3.one * 8f);
            landmarks.Add((item.GetDisplayName(), bounds));
        }
    }

    private void Update()
    {
        if (toast != null)
        {
            float target = Time.unscaledTime < toastUntil ? 1f : 0f;
            toast.alpha = Mathf.MoveTowards(toast.alpha, target, Time.unscaledDeltaTime * 4f);
        }
        if (scenario != "ancient_rome" || Time.unscaledTime < nextProximity) return;
        nextProximity = Time.unscaledTime + .5f;
        // Some places (the market stalls, for one) are built a few seconds after arrival.
        if (Time.unscaledTime >= nextLandmarkScan)
        {
            FindLandmarks();
            nextLandmarkScan = Time.unscaledTime + (Time.unscaledTime - installedAt < 60f ? 3f : 20f);
        }
        if (landmarks.Count == 0) return;
        var camera = Camera.main;
        if (camera == null) return;
        Vector3 at = camera.transform.position;
        foreach (var (name, bounds) in landmarks)
        {
            Vector3 closest = bounds.ClosestPoint(at);
            closest.y = 0f; at.y = 0f;
            if (Vector3.Distance(closest, at) < 6f) Count("landmarks", name);
        }
    }

    private void OnDestroy() { if (current == this) current = null; }
}

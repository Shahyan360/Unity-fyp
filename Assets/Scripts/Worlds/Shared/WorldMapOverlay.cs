using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// An in-world map: a floor plan drawn from the world's walkable area, with the visitor, the guide
/// and numbered named places. Choosing a place walks the visitor there with the same route planner
/// as "take me to …", and the guide comes along.
/// </summary>
public sealed class WorldMapOverlay : MonoBehaviour
{
    private const int TextureSize = 320;
    private const int MaxPlaces = 12;
    private GameObject panel;   // the full-screen veil; the map card is its child
    private RectTransform plan;
    private RawImage planImage;
    private AspectRatioFitter planFit;
    private RectTransform visitorMarker, guideMarker, visitorPulse;
    private RectTransform listContent;
    private TMP_Text status, guideLegend;
    private Texture2D texture;
    private Vector2 worldMin, worldSize;
    private bool planBuilt;
    private Color accent;
    private Transform visitor, guide;
    private readonly List<GameObject> markers = new List<GameObject>();
    private readonly List<string> places = new List<string>();
    private readonly List<RectTransform> primaryMarkers = new List<RectTransform>();
    private static Sprite arrow;

    public bool IsOpen => panel != null && panel.activeSelf;
    public bool HasPlan => texture != null;
    public int PlaceCount => places.Count;
    public IReadOnlyList<string> Places => places;

    public static WorldMapOverlay Install(Canvas canvas, string scene)
    {
        var owner = canvas.gameObject.AddComponent<WorldMapOverlay>();
        owner.Build(canvas.transform, scene);
        return owner;
    }

    private void Build(Transform root, string scene)
    {
        accent = LumenUiStyle.CurrentAccent;
        // Leftmost chip of the top-right group: Map, Practice, Worlds.
        var open = NewButton(LumenUiStyle.Group(root, "HudTopRight", LumenUiStyle.Corner.TopRight), "OpenWorldMap", "Map");
        LumenUiStyle.StyleButton(open, false, null, 12f, LumenUiStyle.Chip);
        LumenUiStyle.FitToContent(open, 18f, 9f);
        open.onClick.AddListener(Toggle);

        // A dim veil over the world and HUD, so the map reads as one calm card.
        panel = new GameObject("World map", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root, false);
        Place((RectTransform)panel.transform, Vector2.zero, Vector2.one);
        var veil = panel.GetComponent<Image>();
        veil.color = new Color(.012f, .022f, .037f, .72f);
        veil.raycastTarget = true;
        var card = new GameObject("World map card", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(panel.transform, false);
        Place((RectTransform)card.transform, new Vector2(.08f, .06f), new Vector2(.92f, .92f));
        LumenUiStyle.Surface(card.GetComponent<Image>(), LumenUiStyle.GlassSolid, 18f).raycastTarget = true;
        var cardRoot = card.transform;
        var eyebrow = Text(cardRoot, "Map eyebrow", "MAP", 12, accent, FontStyles.Bold, new Vector2(.035f, .93f), new Vector2(.6f, .975f));
        eyebrow.characterSpacing = 6f;
        Text(cardRoot, "Map title", WorldTitle(scene), 22, LumenUiStyle.Paper, FontStyles.Bold, new Vector2(.035f, .845f), new Vector2(.78f, .93f));
        status = Text(cardRoot, "Map status", "", 14, LumenUiStyle.Mute, FontStyles.Normal, new Vector2(.035f, .785f), new Vector2(.97f, .85f));
        var close = NewButton(cardRoot, "Close map", "Close");
        Place((RectTransform)close.transform, new Vector2(.84f, .885f), new Vector2(.97f, .965f));
        LumenUiStyle.StyleButton(close);
        close.onClick.AddListener(Close);

        // The plan sits in a dark well; markers are children of the plan, placed by normalised position.
        var well = new GameObject("Map well", typeof(RectTransform), typeof(Image));
        well.transform.SetParent(cardRoot, false);
        Place((RectTransform)well.transform, new Vector2(.035f, .04f), new Vector2(.585f, .765f));
        LumenUiStyle.Surface(well.GetComponent<Image>(), new Color(0f, 0f, 0f, .3f), 14f, false);
        var frame = new GameObject("Plan frame", typeof(RectTransform));
        frame.transform.SetParent(well.transform, false);
        Place((RectTransform)frame.transform, Vector2.zero, Vector2.one);
        ((RectTransform)frame.transform).offsetMin = new Vector2(14f, 48f);
        ((RectTransform)frame.transform).offsetMax = new Vector2(-14f, -14f);
        var planObject = new GameObject("Floor plan", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        planObject.transform.SetParent(frame.transform, false);
        plan = (RectTransform)planObject.transform;
        planImage = planObject.GetComponent<RawImage>();
        planImage.raycastTarget = false;
        planImage.color = new Color(1f, 1f, 1f, 0f);
        planFit = planObject.GetComponent<AspectRatioFitter>();
        planFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        visitorPulse = NewImage(plan, "You are here pulse", LumenUiStyle.Circle, new Color(1f, 1f, 1f, .25f), 30f);
        visitorMarker = NewImage(plan, "You are here", Arrow, LumenUiStyle.Paper, 26f);
        guideMarker = NewImage(plan, "Guide position", LumenUiStyle.Circle, accent, 16f);
        var ring = guideMarker.gameObject.AddComponent<Outline>();
        ring.effectColor = LumenUiStyle.Paper;
        ring.effectDistance = new Vector2(2f, -2f);

        // Legend chip along the bottom of the well.
        var legend = new GameObject("Map legend", typeof(RectTransform), typeof(Image));
        legend.transform.SetParent(well.transform, false);
        var legendRect = (RectTransform)legend.transform;
        legendRect.anchorMin = legendRect.anchorMax = legendRect.pivot = Vector2.zero;
        legendRect.anchoredPosition = new Vector2(10f, 8f);
        LumenUiStyle.Surface(legend.GetComponent<Image>(), LumenUiStyle.Chip, 10f, false);
        NewImage(legend.transform, "Legend you", Arrow, LumenUiStyle.Paper, 14f, true);
        Text(legend.transform, "Legend you label", "You", 13, LumenUiStyle.Paper, FontStyles.Normal, Vector2.zero, Vector2.one);
        NewImage(legend.transform, "Legend guide", LumenUiStyle.Circle, accent, 12f, true);
        guideLegend = Text(legend.transform, "Legend guide label", "Guide", 13, LumenUiStyle.Paper, FontStyles.Normal, Vector2.zero, Vector2.one);
        LumenUiStyle.FitToContent(legend.GetComponent<Image>(), 10f, 4f, 0f, 6f);
        var legendFit = legend.AddComponent<ContentSizeFitter>();
        legendFit.horizontalFit = legendFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var heading = Text(cardRoot, "Places heading", "PLACES", 12, accent, FontStyles.Bold, new Vector2(.615f, .71f), new Vector2(.97f, .765f));
        heading.characterSpacing = 4f;
        var viewport = new GameObject("Places viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        viewport.transform.SetParent(cardRoot, false);
        var viewportRect = (RectTransform)viewport.transform;
        Place(viewportRect, new Vector2(.615f, .04f), new Vector2(.97f, .71f));
        viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, .01f);
        var content = new GameObject("Places list", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        listContent = (RectTransform)content.transform;
        listContent.anchorMin = new Vector2(0f, 1f);
        listContent.anchorMax = Vector2.one;
        listContent.pivot = new Vector2(.5f, 1f);
        listContent.offsetMin = listContent.offsetMax = Vector2.zero;
        var column = content.GetComponent<VerticalLayoutGroup>();
        column.spacing = 6f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = viewport.GetComponent<ScrollRect>();
        scroll.viewport = viewportRect;
        scroll.content = listContent;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        panel.SetActive(false);
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (panel == null) return;
        GameObject.Find("VisitSettings")?.SetActive(false);
        GameObject.Find("Guide choices")?.SetActive(false);
        GameObject.Find("Optional practice panel")?.SetActive(false);
        visitor = FindAnyObjectByType<CafeWalkController>()?.transform;
        if (!planBuilt) BuildPlan();
        var identity = FindAnyObjectByType<ScenarioCharacterIdentity>();
        guide = identity != null ? identity.transform : null;
        guideLegend.text = identity != null && !string.IsNullOrWhiteSpace(identity.DisplayName) ? identity.DisplayName : "Guide";
        Refresh();
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        LumenAccessibility.MenuOpen = true;
        Track();
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        LumenAccessibility.MenuOpen = false;
    }

    /// <summary>Walk the visitor to a named place. The map closes when a route is found.</summary>
    public WorldActionExecution WalkTo(string place)
    {
        // The walking motor stops whenever a menu is open, so close first.
        LumenAccessibility.MenuOpen = false;
        var action = VoiceCommandRouter.Execute("take me to " + place.ToLowerInvariant(), "map-" + System.Guid.NewGuid().ToString("N"));
        if (action.accepted)
        {
            if (panel != null) panel.SetActive(false);
            return action;
        }
        LumenAccessibility.MenuOpen = IsOpen;
        if (status != null) status.text = "There's no clear walking route to " + place + " from here.";
        return action;
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (EscapePressed() || !LumenAccessibility.MenuOpen)
        {
            Close();
            return;
        }
        Track();
    }

    private void Track()
    {
        bool showVisitor = texture != null && visitor != null;
        visitorMarker.gameObject.SetActive(showVisitor);
        visitorPulse.gameObject.SetActive(showVisitor);
        if (showVisitor)
        {
            Anchor(visitorMarker, Normalised(visitor.position));
            // A slow breathing ring so "you are here" is found at a glance.
            Anchor(visitorPulse, Normalised(visitor.position));
            float phase = LumenAccessibility.ReducedMotion ? .5f : Mathf.Repeat(Time.unscaledTime * .7f, 1f);
            visitorPulse.localScale = Vector3.one * (1f + phase * 1.4f);
            visitorPulse.GetComponent<Image>().color = new Color(1f, 1f, 1f, .38f * (1f - phase));
            visitorPulse.SetAsLastSibling();
            var view = Camera.main != null ? Camera.main.transform.forward : visitor.forward;
            float yaw = Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg;
            visitorMarker.localEulerAngles = new Vector3(0f, 0f, -yaw);
            visitorMarker.SetAsLastSibling();
        }
        bool showGuide = texture != null && guide != null;
        guideMarker.gameObject.SetActive(showGuide);
        if (showGuide) Anchor(guideMarker, Normalised(guide.position));
    }

    private void Refresh()
    {
        foreach (var marker in markers) if (marker != null) Destroy(marker);
        markers.Clear();
        foreach (Transform child in listContent) Destroy(child.gameObject);
        places.Clear();
        Vector3 from = Origin();
        var groups = PlaceGroups(from);
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            string number = (i + 1).ToString();
            places.Add(group.name);
            string kind = group.primary ? "Destination" : string.IsNullOrWhiteSpace(group.category) ? "Place" : group.category;
            var item = NewButton(listContent, "Map place " + number, "");
            LumenUiStyle.StyleButton(item);
            var rows = item.gameObject.AddComponent<VerticalLayoutGroup>();
            rows.padding = new RectOffset(12, 12, 8, 8);
            rows.childControlWidth = rows.childControlHeight = true;
            rows.childForceExpandWidth = true;
            rows.childForceExpandHeight = false;
            var label = item.GetComponentInChildren<TMP_Text>();
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            label.text = "<b>" + number + "</b>   " + Readable(group.name) + "\n<size=82%><color=#A3ACB6>" + kind + "  ·  " + Mathf.RoundToInt(group.distance) + "\u00A0m\u00A0away</color></size>";
            string place = group.name;
            item.onClick.AddListener(() => WalkTo(place));
            if (texture == null) continue;
            foreach (var target in group.Shown(from))
            {
                var marker = NewButton(plan, "Map marker " + number, number);
                // Accent for destinations, pale for exhibits; the shared style keeps its own hover tint.
                LumenUiStyle.StyleButton(marker, true, group.primary ? accent : new Color(.82f, .84f, .86f, 1f), 12f);
                LumenUiStyle.FitToContent(marker, 7f, 1f, 22f);
                var fit = marker.gameObject.AddComponent<ContentSizeFitter>();
                fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var rect = (RectTransform)marker.transform;
                rect.pivot = new Vector2(.5f, .5f);
                Anchor(rect, Normalised(target.transform.position));
                marker.onClick.AddListener(() => WalkTo(place));
                markers.Add(marker.gameObject);
                if (group.primary) primaryMarkers.Add(rect);
            }
        }
        SpreadMarkers();
        // Destinations above exhibits, and the visitor above everything (Track keeps it last).
        foreach (var rect in primaryMarkers) rect.SetAsLastSibling();
        primaryMarkers.Clear();
        status.text = groups.Length == 0 ? "No named places here yet. Walk freely, or ask your guide."
            : "Pick a place to walk there with your guide.";
    }

    private sealed class PlaceGroup
    {
        public string name, category;
        public ObjectMetadata[] items;
        public bool primary;
        public float distance;

        /// <summary>Every stall or terrace of a destination, but one marker (the nearest) per kind of exhibit.</summary>
        public IEnumerable<ObjectMetadata> Shown(Vector3 from) =>
            primary ? items.Take(6) : items.OrderBy(item => (item.transform.position - from).sqrMagnitude).Take(1);
    }

    private Vector3 Origin() =>
        visitor != null ? visitor.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;

    private static PlaceGroup[] PlaceGroups(Vector3 from) =>
        Candidates()
            .GroupBy(item => item.GetDisplayName())
            .Select(group => new PlaceGroup
            {
                name = group.Key,
                items = group.ToArray(),
                primary = group.Any(item => item.category == "Destination" || item.category == "City market"),
                category = group.First().category,
                distance = group.Min(item => Vector3.Distance(from, item.transform.position))
            })
            .OrderByDescending(group => group.primary).ThenBy(group => group.distance)
            .Take(MaxPlaces).ToArray();

    private static IEnumerable<ObjectMetadata> Candidates() =>
        FindObjectsByType<ObjectMetadata>(FindObjectsInactive.Exclude)
            .Where(item => item.enabled && item.isInteractable && item.category != "Person" && item.category != "AI companion")
            .Where(item =>
            {
                string label = (item.GetDisplayName() ?? "").ToLowerInvariant();
                return label.Length > 0 && !label.Contains("walls") && !label.Contains("waypoint");
            });

    /// <summary>Exhibit labels written in capitals read as shouting in a list.</summary>
    private static string Readable(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 4 || !name.Any(char.IsLetter) || name.Any(char.IsLower)) return name;
        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
    }

    private void BuildPlan()
    {
        planBuilt = true;
        var mesh = NavMesh.CalculateTriangulation();
        var vertices = mesh.vertices;
        var indices = mesh.indices;
        if (vertices == null || indices == null || vertices.Length < 3 || indices.Length < 3) return;
        Vector2 low = new Vector2(float.MaxValue, float.MaxValue), high = new Vector2(float.MinValue, float.MinValue);
        foreach (var v in vertices)
        {
            low = Vector2.Min(low, new Vector2(v.x, v.z));
            high = Vector2.Max(high, new Vector2(v.x, v.z));
        }
        // Frame the listed places and the visitor rather than every far-off scrap of
        // walkable ground: the café and museum otherwise filled a corner of the map.
        Vector2 focusLow = new Vector2(float.MaxValue, float.MaxValue), focusHigh = new Vector2(float.MinValue, float.MinValue);
        Vector3 from = Origin();
        var interest = PlaceGroups(from).SelectMany(group => group.Shown(from)).Select(item => item.transform.position).ToList();
        if (visitor != null) interest.Add(visitor.position);
        foreach (var point in interest)
        {
            focusLow = Vector2.Min(focusLow, new Vector2(point.x, point.z));
            focusHigh = Vector2.Max(focusHigh, new Vector2(point.x, point.z));
        }
        if (interest.Count > 0)
        {
            Vector2 centre = (focusLow + focusHigh) * .5f;
            Vector2 half = Vector2.Max((focusHigh - focusLow) * .5f + Vector2.one * 4f, Vector2.one * 8f);
            Vector2 cropLow = Vector2.Max(low, centre - half), cropHigh = Vector2.Min(high, centre + half);
            if (cropHigh.x - cropLow.x > 2f && cropHigh.y - cropLow.y > 2f)
            {
                low = cropLow;
                high = cropHigh;
            }
        }
        // A margin so markers at the edge of the walkable area are not cut by the frame.
        Vector2 pad = (high - low) * .05f + Vector2.one;
        worldMin = low - pad;
        worldSize = Vector2.Max(high - low + pad * 2f, Vector2.one);
        float aspect = worldSize.x / worldSize.y;
        int width = aspect >= 1f ? TextureSize : Mathf.Max(64, Mathf.RoundToInt(TextureSize * aspect));
        int height = aspect >= 1f ? Mathf.Max(64, Mathf.RoundToInt(TextureSize / aspect)) : TextureSize;
        var walkable = new bool[width * height];
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            Vector2 a = Pixel(vertices[indices[t]], width, height);
            Vector2 b = Pixel(vertices[indices[t + 1]], width, height);
            Vector2 c = Pixel(vertices[indices[t + 2]], width, height);
            float area = Cross(b - a, c - a);
            if (Mathf.Abs(area) < 1e-5f) continue;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            float sign = Mathf.Sign(area);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + .5f, y + .5f);
                // Half a pixel of tolerance keeps thin triangles from leaving gaps.
                if (sign * Cross(b - a, p - a) >= -.5f * (b - a).magnitude &&
                    sign * Cross(c - b, p - b) >= -.5f * (c - b).magnitude &&
                    sign * Cross(a - c, p - c) >= -.5f * (a - c).magnitude)
                    walkable[y * width + x] = true;
            }
        }
        var pixels = new Color32[width * height];
        // Walkable ground is a soft wash of the world's accent with a bright rim and a
        // faint glow outside it; the rest of the well carries a light grid.
        var fill = (Color32)Color.Lerp(new Color(.16f, .15f, .26f, .80f), new Color(accent.r, accent.g, accent.b, .80f), .30f);
        var edge = (Color32)new Color(Mathf.Lerp(accent.r, 1f, .25f), Mathf.Lerp(accent.g, 1f, .25f), Mathf.Lerp(accent.b, 1f, .25f), 1f);
        var glow = (Color32)new Color(accent.r, accent.g, accent.b, .22f);
        var grid = new Color32(255, 255, 255, 16);
        int cell = Mathf.Max(12, Mathf.Max(width, height) / 18);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            if (!walkable[i])
            {
                bool near = false;
                for (int dy = -2; dy <= 2 && !near; dy++)
                for (int dx = -2; dx <= 2 && !near; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    near = nx >= 0 && ny >= 0 && nx < width && ny < height && walkable[ny * width + nx];
                }
                if (near) pixels[i] = glow;
                else if (x % cell == 0 || y % cell == 0) pixels[i] = grid;
                continue;
            }
            bool border = x == 0 || y == 0 || x == width - 1 || y == height - 1 ||
                          !walkable[i - 1] || !walkable[i + 1] || !walkable[i - width] || !walkable[i + width];
            pixels[i] = border ? edge : fill;
        }
        texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Lumen world map " + SceneManager.GetActiveScene().name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        planImage.texture = texture;
        planImage.color = Color.white;
        planFit.aspectRatio = (float)width / height;
    }

    private Vector2 Pixel(Vector3 world, int width, int height) =>
        new Vector2((world.x - worldMin.x) / worldSize.x * width, (world.z - worldMin.y) / worldSize.y * height);

    private Vector2 Normalised(Vector3 world) =>
        new Vector2(Mathf.Clamp01((world.x - worldMin.x) / worldSize.x), Mathf.Clamp01((world.z - worldMin.y) / worldSize.y));

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    /// <summary>Exhibits a step apart drew their numbers on top of each other: push close pins apart a little.</summary>
    private void SpreadMarkers()
    {
        Canvas.ForceUpdateCanvases();
        Vector2 size = plan.rect.size;
        if (size.x < 10f || size.y < 10f || markers.Count < 2) return;
        const float gap = 40f;
        var points = new Vector2[markers.Count];
        for (int i = 0; i < points.Length; i++) points[i] = Vector2.Scale(((RectTransform)markers[i].transform).anchorMin, size);
        for (int pass = 0; pass < 10; pass++)
        {
            bool moved = false;
            for (int i = 0; i < points.Length; i++)
            for (int j = i + 1; j < points.Length; j++)
            {
                Vector2 apart = points[j] - points[i];
                float distance = apart.magnitude;
                if (distance >= gap) continue;
                Vector2 direction = distance > .01f ? apart / distance : new Vector2(1f, 0f);
                Vector2 push = direction * ((gap - distance) * .5f);
                points[i] -= push; points[j] += push; moved = true;
            }
            if (!moved) break;
        }
        for (int i = 0; i < points.Length; i++)
        {
            var at = new Vector2(Mathf.Clamp01(points[i].x / size.x), Mathf.Clamp01(points[i].y / size.y));
            Anchor((RectTransform)markers[i].transform, at);
        }
    }

    private static void Anchor(RectTransform rect, Vector2 at)
    {
        rect.anchorMin = rect.anchorMax = at;
        rect.anchoredPosition = Vector2.zero;
    }

    private static string WorldTitle(string scene)
    {
        if (LumenUiStyle.CurrentWorldKey() == "museum") return "Museum";
        if (scene == "HistoricalPlace") return "Ancient Rome";
        if (scene == "Cafestore") return "The café";
        return "Classroom";
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    private static Sprite Arrow
    {
        get
        {
            if (arrow != null) return arrow;
            // An upward arrowhead with a notched tail, drawn at 4x4 supersampling for smooth edges.
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Lumen map arrow", wrapMode = TextureWrapMode.Clamp };
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Vector2 tip = new Vector2(32f, 60f), left = new Vector2(8f, 6f), notch = new Vector2(32f, 20f), right = new Vector2(56f, 6f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                {
                    var p = new Vector2(x + (sx + .5f) / 4f, y + (sy + .5f) / 4f);
                    if (InTriangle(p, tip, left, notch) || InTriangle(p, tip, notch, right)) hits++;
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, hits / 16f));
            }
            tex.Apply();
            arrow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
            arrow.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return arrow;
        }
    }

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
        bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
        return !(negative && positive);
    }

    private static Button NewButton(Transform parent, string name, string label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var button = go.GetComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        var text = Text(go.transform, "Label", label, 15, LumenUiStyle.Paper, FontStyles.Normal, Vector2.zero, Vector2.one);
        text.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static RectTransform NewImage(Transform parent, string name, Sprite sprite, Color color, float size, bool inLayout = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.preserveAspect = true;
        var rect = (RectTransform)go.transform;
        rect.sizeDelta = new Vector2(size, size);
        if (inLayout)
        {
            var element = go.AddComponent<LayoutElement>();
            element.preferredWidth = element.preferredHeight = element.minWidth = size;
        }
        return rect;
    }

    private static TMP_Text Text(Transform parent, string name, string value, float size, Color color, FontStyles style, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TMP_Text>();
        Place(text.rectTransform, min, max);
        text.font = LumenUiStyle.Font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void OnDestroy()
    {
        if (texture != null) Destroy(texture);
    }
}

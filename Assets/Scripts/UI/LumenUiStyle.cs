using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// One visual language for every runtime-built panel: rounded glass surfaces, pill buttons,
/// a world accent colour and the Inter typeface (SIL OFL 1.1, see Resources/Fonts/Inter).
/// Scripts keep their own object names and layout; this class only decides how things look.
/// </summary>
public static class LumenUiStyle
{
    public static readonly Color Ink = new Color(.027f, .035f, .047f, 1f);
    // The project renders in linear colour space, where UI blends in linear light: a dark panel at
    // 80% alpha over a bright sky reads as mid-grey. These alphas are chosen to read as dark glass.
    public static readonly Color Glass = new Color(.055f, .055f, .062f, .92f);
    // UI blends in linear colour: .975 still let a bright scene glow through, so solid panels are nearly opaque.
    public static readonly Color GlassSolid = new Color(.055f, .055f, .062f, .995f);
    public static readonly Color Raised = new Color(1f, 1f, 1f, .05f);
    public static readonly Color Paper = new Color(.96f, .96f, .97f, 1f);
    public static readonly Color Mute = new Color(.62f, .66f, .70f, 1f);
    // Primary actions are white with dark text, as on a product page; world colour stays in small marks.
    public static readonly Color Glow = new Color(.97f, .97f, .97f, 1f);
    public static readonly Color Ready = new Color(.44f, .83f, .63f, 1f);
    public static readonly Color Alert = new Color(.96f, .58f, .45f, 1f);
    public static readonly Color DarkText = new Color(.11f, .11f, .12f, 1f);
    /// <summary>Dark translucent chip that stays readable over a bright 3D sky.</summary>
    public static readonly Color Chip = new Color(.07f, .07f, .078f, .95f);
    /// <summary>Distance, in reference-canvas units, between HUD groups and the screen edge.</summary>
    public const float Margin = 16f;

    public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight, BottomCenter }

    private static Sprite rounded;
    private static Sprite ring;
    private static Sprite circle;
    private static TMP_FontAsset inter;

    /// <summary>Accent per world, matching the website: Rome amber, museum lilac, science blue, café green.</summary>
    public static Color Accent(string worldKey)
    {
        string key = (worldKey ?? "").ToLowerInvariant();
        if (key.Contains("museum")) return new Color(.74f, .58f, 1f);
        if (key.Contains("historical") || key.Contains("rome")) return new Color(1f, .64f, .32f);
        if (key.Contains("cafe")) return new Color(.33f, .88f, .64f);
        if (key.Contains("classroom")) return new Color(.40f, .72f, 1f);
        return new Color(1f, .55f, .48f);
    }

    public static string CurrentWorldKey()
    {
        string scene = SceneManager.GetActiveScene().name;
        return scene == "Classroom" && ScenarioRuntimeManager.GetScenarioForScene(scene) == "museum" ? "museum" : scene;
    }

    public static Color CurrentAccent => Accent(CurrentWorldKey());

    public static Sprite Rounded
    {
        get
        {
            if (rounded == null) rounded = MakeRounded(64, 16);
            return rounded;
        }
    }

    /// <summary>A hollow rounded outline, 2.5 texture pixels wide, for focus rings. Slice it like <see cref="Rounded"/>.</summary>
    public static Sprite Ring
    {
        get
        {
            if (ring == null) ring = MakeRounded(64, 16, 2.5f);
            return ring;
        }
    }

    public static Sprite Circle
    {
        get
        {
            if (circle == null) circle = MakeRounded(64, 32);
            return circle;
        }
    }

    public static TMP_FontAsset Font => inter != null ? inter : TMP_Settings.defaultFontAsset;

    /// <summary>Glass or solid surface with soft rounded corners and a faint hairline edge.</summary>
    public static Image Surface(Image image, Color color, float radius = 14f, bool hairline = true)
    {
        if (image == null) return null;
        image.sprite = Rounded;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 16f / Mathf.Max(2f, radius);
        image.color = color;
        var edge = image.GetComponent<LumenHairline>();
        if (hairline && edge == null) edge = image.gameObject.AddComponent<LumenHairline>();
        if (edge != null)
        {
            edge.effectColor = new Color(1f, 1f, 1f, .06f);
            edge.effectDistance = new Vector2(1f, -1f);
            // Scaled by the fill's alpha: copies drawn behind a translucent chip must not haze it.
            edge.useGraphicAlpha = true;
            edge.enabled = hairline;
        }
        return image;
    }

    /// <summary>Pill button: secondary is a quiet translucent chip, primary is filled with the accent.
    /// Pass fill to give a secondary button its own base, such as <see cref="Chip"/> over the 3D world.</summary>
    public static Button StyleButton(Button button, bool primary = false, Color? accent = null, float radius = 12f, Color? fill = null)
    {
        if (button == null) return null;
        var image = button.targetGraphic as Image;
        if (image == null) image = button.GetComponent<Image>();
        Surface(image, primary ? accent ?? Glow : fill ?? Raised, radius, !primary);
        // Tints multiply the fill; the x2 multiplier lets hover brighten a translucent chip.
        var colors = button.colors;
        colors.colorMultiplier = 2f;
        colors.normalColor = new Color(.5f, .5f, .5f, .5f);
        colors.highlightedColor = primary ? new Color(.6f, .6f, .6f, .5f) : new Color(.74f, .74f, .74f, .95f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.42f, .42f, .42f, .5f);
        colors.disabledColor = new Color(.35f, .35f, .35f, .25f);
        colors.fadeDuration = .1f;
        button.colors = colors;
        foreach (var label in button.GetComponentsInChildren<TMP_Text>(true))
        {
            label.font = Font;
            label.color = primary ? DarkText : Paper;
            label.fontStyle = primary ? FontStyles.Bold : label.fontStyle & ~FontStyles.Bold;
            label.characterSpacing = 0f;
        }
        return button;
    }

    public static TMP_Text StyleLabel(TMP_Text label, Color? color = null)
    {
        if (label == null) return null;
        label.font = Font;
        if (color.HasValue) label.color = color.Value;
        return label;
    }

    /// <summary>
    /// Finds or creates a group pinned to a screen corner that sizes itself to its children.
    /// HUD buttons inside grow with their labels, so larger text settings never clip them.
    /// In a right-hand row the first child sits nearest the corner.
    /// </summary>
    public static RectTransform Group(Transform canvasRoot, string name, Corner corner, bool vertical = false, float spacing = 8f)
    {
        var found = canvasRoot.Find(name) as RectTransform;
        if (found != null) return found;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvasRoot, false);
        var rect = (RectTransform)go.transform;
        bool left = corner == Corner.TopLeft || corner == Corner.BottomLeft;
        bool centre = corner == Corner.BottomCenter;
        bool top = corner == Corner.TopLeft || corner == Corner.TopRight;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(left ? 0f : centre ? .5f : 1f, top ? 1f : 0f);
        rect.anchoredPosition = new Vector2(left ? Margin : centre ? 0f : -Margin, top ? -Margin : Margin);
        HorizontalOrVerticalLayoutGroup layout = vertical ? go.AddComponent<VerticalLayoutGroup>() : go.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = vertical
            ? (top ? (left ? TextAnchor.UpperLeft : TextAnchor.UpperRight) : (left ? TextAnchor.LowerLeft : centre ? TextAnchor.LowerCenter : TextAnchor.LowerRight))
            : (left ? TextAnchor.MiddleLeft : centre ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = !vertical;
        layout.reverseArrangement = !vertical && !left && !centre;
        var fit = go.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return rect;
    }

    /// <summary>A row inside a vertical group; its children share the row's height.</summary>
    public static RectTransform Row(Transform parent, string name, float spacing = 8f, bool alignRight = false)
    {
        var found = parent.Find(name) as RectTransform;
        if (found != null) return found;
        var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
        go.transform.SetParent(parent, false);
        var layout = go.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = alignRight ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        layout.reverseArrangement = alignRight;
        return (RectTransform)go.transform;
    }

    /// <summary>Lets a button (or any panel holding one label) take the width and height of its text plus padding.</summary>
    public static T FitToContent<T>(T component, float padX = 16f, float padY = 8f, float minWidth = 0f, float spacing = 8f) where T : Component
    {
        if (component == null) return null;
        var go = component.gameObject;
        var layout = go.GetComponent<HorizontalLayoutGroup>();
        if (layout == null) layout = go.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(Mathf.RoundToInt(padX), Mathf.RoundToInt(padX), Mathf.RoundToInt(padY), Mathf.RoundToInt(padY));
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        foreach (Transform child in go.transform)
        {
            var label = child.GetComponent<TMP_Text>();
            if (label == null) continue;
            // The box grows with the text, so the text never needs truncating.
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.enableAutoSizing = false;
        }
        if (minWidth > 0f)
        {
            var element = go.GetComponent<LayoutElement>();
            if (element == null) element = go.AddComponent<LayoutElement>();
            element.minWidth = minWidth;
        }
        return component;
    }

    /// <summary>Calm, short wording for the assistant's connection state, with the dot colour to show beside it.</summary>
    public static string FriendlyState(string state, out Color dot)
    {
        string raw = state ?? "";
        string lower = raw.ToLowerInvariant();
        dot = Glow;
        if (lower.StartsWith("offline")) { dot = Mute; return "Offline · exhibit labels"; }
        if (lower.Contains("unavailable")) { dot = Alert; return "Guide unavailable · start the local service"; }
        if (lower.Contains("connecting") || lower.Contains("reconnecting")) return "Connecting to your guide…";
        if (lower.Contains("processing")) return "Thinking…";
        if (lower.StartsWith("walking")) return raw;
        if (lower.Contains("falling behind")) { dot = Alert; return "Microphone is falling behind"; }
        dot = Ready;
        if (lower.Contains("speaking")) return "Speaking";
        if (lower == "listening") return "Listening";
        if (lower.Contains("gemini speech") || lower.Contains("live voice")) return "Local guide ready · cloud voice";
        if (lower.Contains("ready") || lower.Contains("connected")) return "Local guide ready";
        dot = Glow;
        return raw;
    }

    /// <summary>Small round status dot (connection, microphone).</summary>
    /// <summary>Draws a panel above every HUD canvas (they sort at 250 or lower) but below the front page.</summary>
    public static void Raise(GameObject panel, int order = 300)
    {
        if (panel == null) return;
        if (panel.GetComponent<Canvas>() == null) panel.AddComponent<Canvas>();
        if (panel.GetComponent<GraphicRaycaster>() == null) panel.AddComponent<GraphicRaycaster>();
        var raised = panel.GetComponent<RaisedPanel>();
        if (raised == null) raised = panel.AddComponent<RaisedPanel>();
        raised.order = order;
        if (panel.activeInHierarchy) raised.Apply();
    }

    public static Image Dot(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.GetComponent<Image>();
        image.sprite = Circle; image.type = Image.Type.Simple; image.preserveAspect = true;
        image.color = color; image.raycastTarget = false;
        // Inside a layout row the dot keeps a fixed small width and stays round.
        var element = go.AddComponent<LayoutElement>();
        element.minWidth = element.preferredWidth = 10f;
        // Without a height the layout uses the circle sprite's native 64 px,
        // which stretched every pill that carries a status dot.
        element.minHeight = element.preferredHeight = 10f;
        element.flexibleHeight = 0f;
        return image;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InstallTypeface()
    {
        if (inter != null) { TMP_Settings.defaultFontAsset = inter; return; }
        var fallback = TMP_Settings.defaultFontAsset;
        var regular = Create("Inter-Regular");
        if (regular == null) return;
        var bold = Create("Inter-Bold");
        var italic = Create("Inter-Italic");
        var boldItalic = Create("Inter-BoldItalic");
        var weights = regular.fontWeightTable;
        if (weights != null && weights.Length > 7)
        {
            weights[4].italicTypeface = italic;
            weights[7].regularTypeface = bold;
            weights[7].italicTypeface = boldItalic;
        }
        foreach (var face in new[] { regular, bold, italic, boldItalic })
        {
            if (face == null || fallback == null) continue;
            face.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
            if (!face.fallbackFontAssetTable.Contains(fallback)) face.fallbackFontAssetTable.Add(fallback);
        }
        inter = regular;
        TMP_Settings.defaultFontAsset = inter;
    }

    private static TMP_FontAsset Create(string file)
    {
        var source = Resources.Load<Font>("Fonts/Inter/" + file);
        if (source == null) return null;
        // One 1024² dynamic atlas per face holds the Latin set at UI sizes.
        var asset = TMP_FontAsset.CreateFontAsset(source, 56, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (asset != null) asset.name = file + " (runtime)";
        return asset;
    }

    private static Sprite MakeRounded(int size, int radius, float stroke = 0f)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Lumen UI rounded " + radius + (stroke > 0f ? " ring" : ""), wrapMode = TextureWrapMode.Clamp };
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(radius - x - .5f, x + .5f - (size - radius));
            float dy = Mathf.Max(radius - y - .5f, y + .5f - (size - radius));
            // Signed distance to the rounded edge: negative inside, positive outside.
            float edge = new Vector2(Mathf.Max(0, dx), Mathf.Max(0, dy)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
            float alpha = Mathf.Clamp01(.5f - edge);
            if (stroke > 0f) alpha *= Mathf.Clamp01(edge + stroke + .5f);
            texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        texture.Apply();
        float border = Mathf.Min(radius + 1, size / 2 - 1);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        sprite.name = texture.name;
        sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return sprite;
    }
}

/// <summary>Keeps a nested canvas sorted on top. Unity can drop overrideSorting set while the panel is hidden, so it is set again each time the panel opens.</summary>
public sealed class RaisedPanel : MonoBehaviour
{
    public int order = 300;
    private void OnEnable() => Apply();
    public void Apply()
    {
        var canvas = GetComponent<Canvas>();
        if (canvas == null) return;
        canvas.overrideSorting = true;
        canvas.sortingOrder = order;
    }
}

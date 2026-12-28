using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Small, generated visual pieces for the opening page: soft colour fields,
/// gradients, hover lift, drifting light and a typed speech line.</summary>
public static class UiGradients
{
    private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    /// <summary>A soft round light: full colour at the centre, transparent at the edge.</summary>
    public static Texture2D Glow(Color color, int size = 128)
    {
        string key = "glow" + ColorUtility.ToHtmlStringRGBA(color) + size;
        if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = key };
        var pixels = new Color32[size * size];
        float half = (size - 1) * .5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);
            pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * a * a);
        }
        texture.SetPixels32(pixels); texture.Apply(false, true);
        return cache[key] = texture;
    }

    /// <summary>A straight gradient between two colours (left to right, or bottom to top).</summary>
    public static Texture2D Linear(Color from, Color to, bool horizontal, int size = 256)
    {
        string key = "lin" + ColorUtility.ToHtmlStringRGBA(from) + ColorUtility.ToHtmlStringRGBA(to) + horizontal + size;
        if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
        var texture = horizontal ? new Texture2D(size, 1, TextureFormat.RGBA32, false) : new Texture2D(1, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp; texture.name = key;
        var pixels = new Color[size];
        for (int i = 0; i < size; i++)
        {
            float t = i / (size - 1f);
            t = t * t * (3f - 2f * t);
            pixels[i] = Color.Lerp(from, to, t);
        }
        texture.SetPixels(pixels); texture.Apply(false, true);
        return cache[key] = texture;
    }

    public static RawImage Layer(Transform parent, string name, Texture texture, Vector2 min, Vector2 max, Color tint)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.GetComponent<RawImage>();
        image.texture = texture; image.color = tint; image.raycastTarget = false;
        return image;
    }

    /// <summary>Crops a picture to fill its frame without stretching it.</summary>
    public static void Fill(RawImage image)
    {
        if (image == null || image.texture == null) return;
        Canvas.ForceUpdateCanvases();
        var r = image.rectTransform.rect;
        if (r.width < 1 || r.height < 1) return;
        float source = (float)image.texture.width / image.texture.height, target = r.width / r.height;
        image.uvRect = source > target
            ? new Rect((1 - target / source) * .5f, 0, target / source, 1)
            : new Rect(0, (1 - source / target) * .5f, 1, source / target);
    }
}

/// <summary>Lifts and brightens a card while it is hovered or keyboard-selected.</summary>
public sealed class HoverLift : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public Graphic glow;
    public RectTransform content;
    public float scale = 1.035f;
    public float rise = 8f;
    private bool hot;
    private float k;
    private Vector2 restPosition;
    private bool captured;

    public void OnPointerEnter(PointerEventData e) => hot = true;
    public void OnPointerExit(PointerEventData e) => hot = false;
    public void OnSelect(BaseEventData e) => hot = true;
    public void OnDeselect(BaseEventData e) => hot = false;
    private void OnDisable() { hot = false; k = 0; Apply(); }

    private void Update()
    {
        float target = hot ? 1f : 0f;
        if (Mathf.Approximately(k, target)) return;
        float speed = LumenAccessibility.ReducedMotion ? 100f : 9f;
        k = Mathf.MoveTowards(k, target, Time.unscaledDeltaTime * speed);
        Apply();
    }

    private void Apply()
    {
        var target = content != null ? content : (RectTransform)transform;
        if (!captured) { restPosition = target.anchoredPosition; captured = true; }
        float e = k * k * (3f - 2f * k);
        target.localScale = Vector3.one * Mathf.Lerp(1f, scale, e);
        target.anchoredPosition = restPosition + new Vector2(0, rise * e);
        if (glow != null) { var c = glow.color; c.a = Mathf.Lerp(0f, 1f, e); glow.color = c; }
    }
}

/// <summary>Slowly drifting colour fields that lean toward the pointer.</summary>
public sealed class AuroraDrift : MonoBehaviour
{
    private readonly List<(RectTransform rect, Vector2 home, float speed, float phase, float depth)> layers = new();

    public void Add(RectTransform rect, float speed, float phase, float depth)
    {
        layers.Add((rect, rect.anchoredPosition, speed, phase, depth));
    }

    private void Update()
    {
        if (LumenAccessibility.ReducedMotion) return;
        float t = Time.unscaledTime;
        Vector2 pointer = Vector2.zero;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null && Screen.width > 0)
        {
            var p = mouse.position.ReadValue();
            pointer = new Vector2(p.x / Screen.width - .5f, p.y / Screen.height - .5f);
        }
        foreach (var layer in layers)
        {
            if (layer.rect == null) continue;
            var drift = new Vector2(Mathf.Sin(t * layer.speed + layer.phase), Mathf.Cos(t * layer.speed * .8f + layer.phase)) * 38f;
            layer.rect.anchoredPosition = layer.home + drift + pointer * layer.depth;
        }
    }
}

/// <summary>Reveals a line of text as if it were being said.</summary>
public sealed class TypedLine : MonoBehaviour
{
    private TMP_Text label;
    private Coroutine running;

    public void Play(TMP_Text text, float delay = .4f, float charactersPerSecond = 38f, bool keepFirstLine = false)
    {
        label = text;
        if (running != null) StopCoroutine(running);
        running = null;
        // A reveal stopped part-way must never leave the line blank.
        if (label != null) label.maxVisibleCharacters = 99999;
        if (!isActiveAndEnabled || label == null) return;
        running = StartCoroutine(Reveal(delay, charactersPerSecond, keepFirstLine));
    }

    private void OnDisable()
    {
        if (running != null) StopCoroutine(running);
        running = null;
        if (label != null) label.maxVisibleCharacters = 99999;
    }

    private IEnumerator Reveal(float delay, float speed, bool keepFirstLine)
    {
        label.ForceMeshUpdate();
        int total = label.textInfo.characterCount;
        if (LumenAccessibility.ReducedMotion) { label.maxVisibleCharacters = total; yield break; }
        // A speaker line stays in place, so the bubble is never an empty box.
        int start = 0;
        if (keepFirstLine)
            for (int i = 0; i < total; i++)
                if (label.textInfo.characterInfo[i].character == '\n') { start = i + 1; break; }
        label.maxVisibleCharacters = start;
        yield return new WaitForSecondsRealtime(delay);
        for (float shown = start; shown < total; shown += Time.unscaledDeltaTime * speed)
        {
            label.maxVisibleCharacters = Mathf.CeilToInt(shown);
            yield return null;
        }
        label.maxVisibleCharacters = total;
        running = null;
    }
}

/// <summary>Fades and raises a group of elements in one after another.</summary>
public sealed class StaggeredEntrance : MonoBehaviour
{
    private readonly List<CanvasGroup> items = new List<CanvasGroup>();
    private Coroutine running;

    public void Add(GameObject item)
    {
        var group = item.GetComponent<CanvasGroup>();
        if (group == null) group = item.AddComponent<CanvasGroup>();
        items.Add(group);
    }

    public void Play()
    {
        if (running != null) StopCoroutine(running);
        if (isActiveAndEnabled) running = StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        if (LumenAccessibility.ReducedMotion) { foreach (var g in items) if (g != null) g.alpha = 1; yield break; }
        foreach (var g in items) if (g != null) g.alpha = 0;
        float start = Time.unscaledTime;
        const float gap = .07f, duration = .45f;
        while (Time.unscaledTime - start < gap * items.Count + duration)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null) continue;
                float k = Mathf.Clamp01((Time.unscaledTime - start - i * gap) / duration);
                items[i].alpha = 1 - Mathf.Pow(1 - k, 3);
            }
            yield return null;
        }
        foreach (var g in items) if (g != null) g.alpha = 1;
        running = null;
    }
}

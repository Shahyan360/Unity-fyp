using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Audio-driven speech articulation, blinking, brow and cheek motion and restrained emotional
/// expression on the ARKit facial blendshapes. Mouth shapes follow the voice's loudness and its
/// spectral balance (open vowels, rounded vowels, bright consonants, closures): an approximation,
/// not phoneme alignment. Exposes the speech energy and emphasis beats so the body can gesture in time.
/// </summary>
[DisallowMultipleComponent]
public sealed class CharacterFacialAnimation : MonoBehaviour
{
    private struct Shape
    {
        public SkinnedMeshRenderer renderer;
        public int index;
        public int channel;
    }

    private const int Jaw = 0, Funnel = 1, Pucker = 2, Blink = 3, Smile = 4, BrowInner = 5, BrowDown = 6, Frown = 7,
        Stretch = 8, LowerDown = 9, UpperUp = 10, Press = 11, BrowOuter = 12, CheekSquint = 13, EyeWide = 14,
        EyeSquint = 15, LookDown = 16, LookUp = 17, Dimple = 18, Channels = 19;

    private readonly List<Shape> shapes = new List<Shape>();
    private readonly float[] samples = new float[256];
    private readonly float[] spectrum = new float[256];
    private readonly float[] values = new float[Channels];
    private AudioSource speech;
    private Func<float> nativeLevel;
    private float nextBlink;
    private float blinkStarted = -10f;
    private float expressionUntil;
    private float smileTarget = 8f;
    private float browTarget;
    private float frownTarget;
    private float amplitude;
    private float slowLevel;
    private float lastPeak;
    private float beat;
    private float rounded, bright, open;
    private float closure;
    private float previousLevel;
    private bool initialized;
    private float restSmile = 7f;
    private float restBrow = 2f;
    private float gazeDown;

    public int BoundShapeCount => shapes.Count;
    /// <summary>Smoothed loudness of the current speech, 0..1.</summary>
    public float SpeechEnergy => amplitude;
    /// <summary>A decaying pulse (0..1) on stressed syllables, for nods and hand beats.</summary>
    public float Beat => beat;
    /// <summary>True while speech audio is playing.</summary>
    public bool Speaking => speech != null && speech.isPlaying;
    /// <summary>Lets the gaze lower the lids a little when looking down.</summary>
    public void SetGazeDown(float amount) { gazeDown = Mathf.Clamp01(amount); }
    /// <summary>Called by the body on a large gaze shift: people often blink when they look elsewhere.</summary>
    public void BlinkSoon() { if (Time.unscaledTime - blinkStarted > .9f) nextBlink = Mathf.Min(nextBlink, Time.unscaledTime + .04f); }

    public void SetRestExpression(float smile, float brow)
    {
        restSmile = Mathf.Clamp(smile, 0, 18); restBrow = Mathf.Clamp(brow, 0, 8);
    }

    public void RefreshVisual()
    {
        shapes.Clear();
        foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Mesh mesh = renderer.sharedMesh;
            if (mesh == null) continue;
            for (int index = 0; index < mesh.blendShapeCount; index++)
            {
                string name = mesh.GetBlendShapeName(index).ToLowerInvariant();
                // One compatible family only: stacking ARKit, FACS and vendor shapes distorts the same vertices.
                if (!name.Contains("ak_")) continue;
                int channel = name.Contains("jawopen") ? Jaw : name.Contains("mouthfunnel") ? Funnel :
                    name.Contains("mouthpucker") ? Pucker : name.Contains("eyeblink") ? Blink :
                    name.Contains("mouthsmile") ? Smile : name.Contains("browinnerup") ? BrowInner :
                    name.Contains("browdown") ? BrowDown : name.Contains("mouthfrown") ? Frown :
                    name.Contains("mouthstretch") ? Stretch : name.Contains("mouthlowerdown") ? LowerDown :
                    name.Contains("mouthupperup") ? UpperUp : name.Contains("mouthpress") ? Press :
                    name.Contains("browouterup") ? BrowOuter : name.Contains("cheeksquint") ? CheekSquint :
                    name.Contains("eyewide") ? EyeWide : name.Contains("eyesquint") ? EyeSquint :
                    name.Contains("eyelookdown") ? LookDown : name.Contains("eyelookup") ? LookUp :
                    name.Contains("mouthdimple") ? Dimple : -1;
                if (channel >= 0) shapes.Add(new Shape { renderer = renderer, index = index, channel = channel });
            }
        }
        initialized = true;
        nextBlink = Time.unscaledTime + UnityEngine.Random.Range(1.3f, 4.2f);
    }

    public void SetEmotion(string emotion)
    {
        string value = (emotion ?? string.Empty).Trim().ToLowerInvariant();
        smileTarget = value == "excited" ? 34f : value == "confident" ? 20f : value == "concerned" ? 0f : value == "thinking" ? 6f : 14f;
        browTarget = value == "excited" ? 18f : value == "concerned" ? 26f : value == "thinking" ? 10f : 4f;
        frownTarget = value == "concerned" ? 12f : 0f;
        expressionUntil = Time.unscaledTime + 9f;
    }

    public void BeginSpeech(AudioSource source, Func<float> level = null) { speech = source; nativeLevel = level; }
    public void EndSpeech() { speech = null; nativeLevel = null; amplitude = 0f; }

    private void LateUpdate()
    {
        if (!initialized) RefreshVisual();
        if (shapes.Count == 0) return;
        float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        float step = 1f - Mathf.Exp(-dt * 18f);
        bool speaking = Speaking;
        float level = 0f;
        if (speaking)
        {
            speech.GetOutputData(samples, 0);
            float square = 0f;
            for (int i = 0; i < samples.Length; i++) square += samples[i] * samples[i];
            level = nativeLevel != null ? nativeLevel() : Mathf.Sqrt(square / samples.Length);
            speech.GetSpectrumData(spectrum, 0, FFTWindow.Hanning);
            // Bands at 48 kHz/512: low (rounded vowels) < 400 Hz, mid (open vowels) to 2 kHz, high (s, sh, t, ee) above.
            float low = 0, mid = 0, high = 0;
            for (int i = 1; i < 5; i++) low += spectrum[i];
            for (int i = 5; i < 22; i++) mid += spectrum[i];
            for (int i = 22; i < 90; i++) high += spectrum[i];
            float total = low + mid + high;
            if (total > 1e-6f)
            {
                float k = 1f - Mathf.Exp(-dt * 22f);
                rounded = Mathf.Lerp(rounded, low / total, k);
                open = Mathf.Lerp(open, mid / total, k);
                bright = Mathf.Lerp(bright, high / total, k);
            }
        }
        float target = speaking ? Mathf.Clamp01((level - 0.006f) * 11f) : 0f;
        float articulationStep = 1f - Mathf.Exp(-dt * (target > amplitude ? 24f : 30f));
        amplitude = Mathf.Lerp(amplitude, target, articulationStep);
        if (!speaking || target < .012f) amplitude = Mathf.MoveTowards(amplitude, 0, dt * 6);
        // Syllable emphasis: the voice rises well above its recent average.
        slowLevel = Mathf.Lerp(slowLevel, amplitude, 1f - Mathf.Exp(-dt * 2.2f));
        if (speaking && amplitude > .32f && amplitude > slowLevel * 1.35f && now - lastPeak > .28f)
        {
            lastPeak = now;
            beat = Mathf.Max(beat, Mathf.Clamp01((amplitude - slowLevel) * 2.4f + .35f));
        }
        beat = Mathf.MoveTowards(beat, 0f, dt * 2.6f);
        // A brief lip closure when the voice drops sharply (p, b, m and pauses).
        if (speaking && previousLevel - target > .22f) closure = 1f;
        closure = Mathf.MoveTowards(closure, 0f, dt * 7f);
        previousLevel = target;

        float a = amplitude;
        float roundness = Mathf.Clamp01(rounded * 1.6f);
        float brightness = Mathf.Clamp01(bright * 2.2f);
        values[Jaw] = a * (30f + 24f * Mathf.Clamp01(open * 1.4f)) * (1f - .35f * brightness);
        values[LowerDown] = a * (16f + 10f * brightness);
        values[UpperUp] = a * 9f * (1f - roundness);
        values[Funnel] = a * roundness * 24f;
        values[Pucker] = a * roundness * 12f;
        values[Stretch] = a * brightness * 18f;
        values[Press] = closure * 26f * (speaking ? 1f : 0f);

        if (now >= nextBlink)
        {
            blinkStarted = now;
            // Now and then a quick double blink, otherwise every few seconds.
            nextBlink = now + (UnityEngine.Random.value < .12f ? .32f : UnityEngine.Random.Range(2.4f, 5.6f));
        }
        // Fast close, slower open.
        float t = now - blinkStarted;
        float blink = t < .07f ? t / .07f : t < .19f ? 1f - (t - .07f) / .12f : 0f;
        values[Blink] = Mathf.Clamp01(blink) * 100f + gazeDown * 18f;
        values[LookDown] = gazeDown * 30f;

        bool expression = now < expressionUntil;
        float speakingWarmth = speaking ? 5f : 0f;
        float smile = (expression ? smileTarget : restSmile) + speakingWarmth;
        values[Smile] = Mathf.Lerp(values[Smile], smile * (1f - roundness * .6f * a), step * 0.25f);
        values[CheekSquint] = values[Smile] * .35f;
        values[Dimple] = values[Smile] * .2f;
        values[BrowInner] = Mathf.Lerp(values[BrowInner], (expression ? browTarget : restBrow) + beat * 10f, step * .35f);
        values[BrowOuter] = Mathf.Lerp(values[BrowOuter], beat * 14f + (expression && smileTarget > 25f ? 8f : 0f), step * .35f);
        values[EyeWide] = Mathf.Lerp(values[EyeWide], beat * 8f, step * .3f);
        values[EyeSquint] = values[Smile] * .25f;
        values[BrowDown] = Mathf.Lerp(values[BrowDown], expression && frownTarget > 0f ? 8f : 0f, step * 0.25f);
        values[Frown] = Mathf.Lerp(values[Frown], expression ? frownTarget : 0f, step * 0.25f);
        values[LookUp] = 0f;
        foreach (Shape shape in shapes)
            if (shape.renderer != null) shape.renderer.SetBlendShapeWeight(shape.index, Mathf.Clamp(values[shape.channel], 0f, 100f));
    }

    private void OnDisable()
    {
        EndSpeech();
        foreach (Shape shape in shapes)
            if (shape.renderer != null) shape.renderer.SetBlendShapeWeight(shape.index, 0f);
    }
}

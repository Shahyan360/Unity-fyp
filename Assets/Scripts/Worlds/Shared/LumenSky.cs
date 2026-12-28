using UnityEngine;

/// <summary>Painted skies (shader Lumen/Sky): a soft gradient, sun glow and slowly drifting clouds.</summary>
public static class LumenSky
{
    private struct Preset
    {
        public Color zenith, horizon, ground, sun, cloud, shade;
        public Vector3 sunDirection;
        public float softness, glow, disc, cover, cloudSoftness, scale, exposure;
    }

    private static Preset For(string name)
    {
        switch (name)
        {
            case "rome":
                // A clear Mediterranean afternoon: deep blue overhead, warm haze at the horizon.
                return new Preset
                {
                    zenith = new Color(.24f, .47f, .80f), horizon = new Color(.90f, .87f, .80f), ground = new Color(.70f, .64f, .55f),
                    sun = new Color(1f, .90f, .74f), cloud = new Color(1f, .99f, .97f), shade = new Color(.70f, .74f, .82f),
                    sunDirection = new Vector3(-.45f, .55f, .70f), softness = .42f, glow = .55f, disc = 1.6f,
                    cover = .40f, cloudSoftness = .22f, scale = .85f, exposure = 1f
                };
            default:
                // The opening hub: bright and calm, pale blue fading to a warm ivory horizon.
                return new Preset
                {
                    zenith = new Color(.42f, .62f, .86f), horizon = new Color(.97f, .92f, .86f), ground = new Color(.86f, .80f, .72f),
                    sun = new Color(1f, .86f, .68f), cloud = new Color(1f, 1f, 1f), shade = new Color(.80f, .82f, .90f),
                    sunDirection = new Vector3(-.26f, .20f, .94f), softness = .50f, glow = .70f, disc = 1.2f,
                    cover = .36f, cloudSoftness = .26f, scale = .75f, exposure = 1f
                };
        }
    }

    /// <summary>Sets the scene's skybox to the named preset ("home", "rome") and makes the camera draw it.</summary>
    public static Material Apply(string name, Camera view = null)
    {
        var shader = Shader.Find("Lumen/Sky");
        if (shader == null) return null;
        Preset p = For(name);
        var material = LumenRuntimeResources.Own(new Material(shader) { name = "Lumen sky · " + name });
        material.SetColor("_ZenithColor", p.zenith);
        material.SetColor("_HorizonColor", p.horizon);
        material.SetColor("_GroundColor", p.ground);
        material.SetColor("_SunColor", p.sun);
        material.SetColor("_CloudColor", p.cloud);
        material.SetColor("_CloudShade", p.shade);
        material.SetVector("_SunDirection", p.sunDirection.normalized);
        material.SetFloat("_HorizonSoftness", p.softness);
        material.SetFloat("_SunGlow", p.glow);
        material.SetFloat("_SunDisc", p.disc);
        material.SetFloat("_CloudCover", p.cover);
        material.SetFloat("_CloudSoftness", p.cloudSoftness);
        material.SetFloat("_CloudScale", p.scale);
        material.SetFloat("_Exposure", p.exposure);
        RenderSettings.skybox = material;
        if (view == null) view = Camera.main;
        if (view != null) view.clearFlags = CameraClearFlags.Skybox;
        return material;
    }
}

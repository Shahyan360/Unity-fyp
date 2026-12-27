using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gives the arrival hub its colour: a twilight sky, portals that show the
/// place they lead to, a coloured floor rosette with lit runways to each
/// portal, floating lanterns and warm evening light. Built on top of the
/// atrium so its layout, colliders and portal triggers are unchanged.
/// </summary>
public static class HubColourUpgrade
{
    private static readonly (string title, string preview, Color accent)[] Portals =
    {
        ("Ancient Rome", "ancient_rome", new Color(1f, .52f, .36f)),
        ("Classroom", "classroom", new Color(.36f, .70f, 1f)),
        ("Café", "cafe", new Color(.30f, .88f, .62f)),
        ("Museum", "museum", new Color(.72f, .54f, 1f)),
    };

    public static void Apply(Transform world)
    {
        if (world == null || world.Find("Hub colour") != null) return;
        var root = new GameObject("Hub colour").transform;
        root.SetParent(world, false);

        // Peach at the horizon, rose through the portals' height, indigo overhead.
        WorldSurroundings.SkyDome(root, new Vector3(0f, -6f, 40f), 420f,
            new Color(1f, .76f, .56f), new Color(.88f, .46f, .60f), new Color(.14f, .11f, .34f));
        SettingSun(root);
        Camera view = Camera.main;
        if (view != null)
        {
            view.farClipPlane = Mathf.Max(view.farClipPlane, 480f);
            view.backgroundColor = new Color(.10f, .09f, .28f);
        }
        WarmLight(world);
        WarmStone(world);

        foreach (var portal in Portals)
        {
            Transform frame = world.Find("Portal · " + portal.title);
            if (frame != null) DestinationWindow(frame, portal.preview, portal.accent);
        }
        Rosette(root, new Vector3(0f, .028f, 39.7f));
        foreach (var portal in Portals)
        {
            Transform frame = world.Find("Portal · " + portal.title);
            if (frame == null) continue;
            // Inner runways start beyond the rosette so they do not cross it.
            float start = Mathf.Abs(frame.position.x) < 4.2f ? 39.7f + 4.1f : 28.5f;
            Runway(root, new Vector3(frame.position.x, .03f, start), new Vector3(frame.position.x, .03f, frame.position.z - 1.4f), portal.accent);
        }
        Lanterns(root);
    }

    // Golden-hour light: a low warm sun and a lilac-and-peach ambient fill.
    private static void WarmLight(Transform world)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.56f, .46f, .66f);
        RenderSettings.ambientEquatorColor = new Color(.66f, .48f, .44f);
        RenderSettings.ambientGroundColor = new Color(.22f, .18f, .24f);
        RenderSettings.ambientIntensity = 1f;
        Transform sunObject = world.Find("Garden daylight");
        Light sun = sunObject != null ? sunObject.GetComponent<Light>() : null;
        if (sun == null) return;
        sun.transform.rotation = Quaternion.Euler(24f, -38f, 0f);
        sun.color = new Color(1f, .78f, .60f);
        sun.intensity = 1.3f;
        sun.shadowStrength = .55f;
    }

    private static void WarmStone(Transform world)
    {
        Transform path = world.Find("Welcome stone path");
        var surface = path != null ? path.GetComponent<Renderer>() : null;
        if (surface != null && surface.sharedMaterial != null) surface.sharedMaterial.color = new Color(.80f, .72f, .62f);
        Transform ground = world.Find("Open meadow ground");
        var grass = ground != null ? ground.GetComponent<Renderer>() : null;
        if (grass != null && grass.sharedMaterial != null) grass.sharedMaterial.color = new Color(.20f, .34f, .24f);
    }

    // The doorway becomes a window onto the destination: its photo fills the
    // arch, with a glowing rim in the world's colour.
    private static void DestinationWindow(Transform portal, string preview, Color accent)
    {
        Texture2D photo = Resources.Load<Texture2D>("DestinationPreviews/" + preview);
        if (photo == null) return;
        foreach (string hidden in new[] { "Rift depth window", "Scenario Preview", "Rift Rings" })
        {
            Transform part = portal.Find(hidden);
            if (part != null) part.gameObject.SetActive(false);
        }

        const float radius = 1.83f, spring = 3.15f, sill = .12f;
        float top = spring + radius, height = top - sill, width = radius * 2f;
        float photoAspect = photo.width / (float)Mathf.Max(1, photo.height);
        float uSpan = Mathf.Min(1f, (width / height) / photoAspect);
        Vector2 Uv(Vector3 p) => new Vector2(.5f + p.x / width * uSpan, (p.y - sill) / height);

        var outline = new System.Collections.Generic.List<Vector3>
        {
            new Vector3(-radius, sill, 0f), new Vector3(radius, sill, 0f)
        };
        const int steps = 32;
        for (int i = 0; i <= steps; i++)
        {
            float a = i / (float)steps * Mathf.PI;
            outline.Add(new Vector3(Mathf.Cos(a) * radius, spring + Mathf.Sin(a) * radius, 0f));
        }
        // Fan from the centre of the window.
        var vertices = new System.Collections.Generic.List<Vector3> { new Vector3(0f, (sill + top) * .5f, 0f) };
        vertices.AddRange(outline);
        var uvs = new Vector2[vertices.Count];
        for (int i = 0; i < vertices.Count; i++) uvs[i] = Uv(vertices[i]);
        var triangles = new System.Collections.Generic.List<int>();
        for (int i = 1; i < vertices.Count; i++)
        {
            int next = i + 1 < vertices.Count ? i + 1 : 1;
            triangles.Add(0); triangles.Add(next); triangles.Add(i);
        }
        var mesh = new Mesh { name = "Destination window" };
        mesh.SetVertices(vertices); mesh.uv = uvs; mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();

        var window = new GameObject("Destination window", typeof(MeshFilter), typeof(MeshRenderer));
        window.transform.SetParent(portal, false);
        window.transform.localPosition = new Vector3(0f, 0f, .30f);
        window.GetComponent<MeshFilter>().sharedMesh = mesh;
        window.AddComponent<WardrobeMeshLifetime>().mesh = mesh;
        var material = LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = preview + " window" }, window);
        material.SetTexture("_BaseMap", photo); material.mainTexture = photo;
        material.color = new Color(1.08f, 1.04f, 1f);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        var surface = window.GetComponent<MeshRenderer>();
        surface.sharedMaterial = material;
        surface.shadowCastingMode = ShadowCastingMode.Off;

        // Glowing rim just inside the stone.
        var rim = new GameObject("Destination rim").AddComponent<LineRenderer>();
        rim.transform.SetParent(portal, false);
        rim.transform.localPosition = new Vector3(0f, 0f, .26f);
        rim.useWorldSpace = false;
        rim.positionCount = outline.Count - 1;
        for (int i = 1; i < outline.Count; i++) rim.SetPosition(i - 1, outline[i] * .985f + Vector3.up * sill * .015f);
        rim.loop = false;
        rim.startWidth = rim.endWidth = .07f;
        var glow = LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = preview + " rim" }, rim.gameObject);
        glow.color = Color.Lerp(accent, Color.white, .25f);
        rim.sharedMaterial = glow;
        rim.startColor = rim.endColor = glow.color;
        rim.shadowCastingMode = ShadowCastingMode.Off;

        // A soft pool of the world's colour on the ground in front of the door.
        var pool = new GameObject("Destination light").AddComponent<Light>();
        pool.transform.SetParent(portal, false);
        pool.transform.localPosition = new Vector3(0f, 1.6f, -1.6f);
        pool.type = LightType.Point; pool.color = accent; pool.intensity = 2.2f; pool.range = 6.5f;
        pool.shadows = LightShadows.None;

        Transform plaque = portal.Find("Destination name plaque");
        var plaqueSurface = plaque != null ? plaque.GetComponent<Renderer>() : null;
        if (plaqueSurface != null && plaqueSurface.sharedMaterial != null)
            plaqueSurface.sharedMaterial.color = Color.Lerp(accent, new Color(.05f, .04f, .10f), .62f);
    }

    // A low, glowing sun behind the portals gives the sky a focal point.
    private static void SettingSun(Transform root)
    {
        var sun = GameObject.CreatePrimitive(PrimitiveType.Sphere); sun.name = "Setting sun";
        Object.Destroy(sun.GetComponent<Collider>());
        sun.transform.SetParent(root, false);
        sun.transform.position = new Vector3(-48f, 13f, 190f); sun.transform.localScale = Vector3.one * 11f;
        sun.GetComponent<Renderer>().sharedMaterial = Unlit("Setting sun", new Color(1f, .95f, .82f));
        sun.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere); halo.name = "Sun halo";
        Object.Destroy(halo.GetComponent<Collider>());
        halo.transform.SetParent(root, false);
        halo.transform.position = new Vector3(-48f, 13f, 192f); halo.transform.localScale = Vector3.one * 19f;
        var glow = Unlit("Sun halo", new Color(1f, .82f, .62f, .30f));
        glow.SetFloat("_Surface", 1f); glow.SetFloat("_Blend", 0f);
        glow.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); glow.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        glow.SetFloat("_ZWrite", 0f); glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glow.renderQueue = (int)RenderQueue.Transparent;
        halo.GetComponent<Renderer>().sharedMaterial = glow;
        halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // A compass rose of the four world colours around the orrery.
    private static void Rosette(Transform root, Vector3 centre)
    {
        Material inner = Lit("Rosette inner stone", new Color(.74f, .64f, .76f), false);
        Material innerDark = Lit("Rosette inner inlay", new Color(.56f, .46f, .64f), false);
        Material brass = Lit("Rosette brass", new Color(.86f, .62f, .30f), false);
        brass.SetFloat("_Metallic", .6f); brass.SetFloat("_Smoothness", .55f);
        Sector(root, "Rosette centre", centre, 0f, 2.6f, 0f, 360f, inner);
        // An eight-point star inlaid in the centre.
        for (int i = 0; i < 8; i++)
            Sector(root, "Rosette star", centre + Vector3.up * .001f, .5f, 2.45f, i * 45f - 7f, i * 45f + 7f, innerDark);
        Sector(root, "Rosette brass ring", centre + Vector3.up * .002f, 2.6f, 2.72f, 0f, 360f, brass);
        // Each petal points at its portal (bearings from the orrery), and is
        // mirrored behind so the rose reads as a whole from the spawn point.
        float[] bearings = { 134f, 108f, 72f, 46f };
        for (int i = 0; i < Portals.Length; i++)
        {
            Material colour = Lit("Rosette " + Portals[i].title, Portals[i].accent * .85f, false);
            colour.EnableKeyword("_EMISSION"); colour.SetColor("_EmissionColor", Portals[i].accent * .30f);
            foreach (float bearing in new[] { bearings[i], bearings[i] + 180f })
                Sector(root, "Rosette petal " + Portals[i].title, centre + Vector3.up * .003f, 2.75f, 3.7f, bearing - 11f, bearing + 11f, colour);
        }
        Sector(root, "Rosette outer ring", centre + Vector3.up * .002f, 3.75f, 3.85f, 0f, 360f, brass);
    }

    private static void Sector(Transform root, string name, Vector3 centre, float r0, float r1, float fromDegrees, float toDegrees, Material material)
    {
        int steps = Mathf.Max(6, Mathf.CeilToInt(Mathf.Abs(toDegrees - fromDegrees) / 4f));
        var vertices = new Vector3[(steps + 1) * 2];
        var triangles = new int[steps * 6];
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Deg2Rad * Mathf.Lerp(fromDegrees, toDegrees, i / (float)steps);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            vertices[i * 2] = dir * r0; vertices[i * 2 + 1] = dir * r1;
            if (i == steps) break;
            int v = i * 2, t = i * 6;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 3;
            triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
        }
        // Make sure the faces point up whichever way the angles ran.
        Vector3 n = Vector3.Cross(vertices[1] - vertices[0], vertices[3] - vertices[0]);
        if (n.y < 0f)
            for (int t = 0; t < triangles.Length; t += 3) { int s = triangles[t + 1]; triangles[t + 1] = triangles[t + 2]; triangles[t + 2] = s; }
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root, false); go.transform.position = centre;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<WardrobeMeshLifetime>().mesh = mesh;
        var surface = go.GetComponent<MeshRenderer>();
        surface.sharedMaterial = material; surface.shadowCastingMode = ShadowCastingMode.Off;
    }

    // A glowing strip with small runway lights leading to a portal.
    private static void Runway(Transform root, Vector3 from, Vector3 to, Color accent)
    {
        Material strip = Lit("Runway " + accent, Color.Lerp(accent, Color.white, .1f), true);
        Vector3 mid = (from + to) * .5f; float length = Vector3.Distance(from, to);
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); bar.name = "Runway glow";
        Object.Destroy(bar.GetComponent<Collider>());
        bar.transform.SetParent(root, false);
        bar.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(to - from));
        bar.transform.localScale = new Vector3(.09f, .012f, length);
        bar.GetComponent<Renderer>().sharedMaterial = strip;
        bar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Material dot = Unlit("Runway light " + accent, Color.Lerp(accent, Color.white, .55f));
        int count = Mathf.FloorToInt(length / 2.2f);
        for (int i = 0; i <= count; i++)
            foreach (float side in new[] { -.55f, .55f })
            {
                var light = GameObject.CreatePrimitive(PrimitiveType.Sphere); light.name = "Runway light";
                Object.Destroy(light.GetComponent<Collider>());
                light.transform.SetParent(root, false);
                light.transform.position = Vector3.Lerp(from, to, i / (float)Mathf.Max(1, count)) + new Vector3(side, .03f, 0f);
                light.transform.localScale = new Vector3(.12f, .05f, .12f);
                light.GetComponent<Renderer>().sharedMaterial = dot;
                light.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
    }

    // Paper lanterns drifting over the garden, in the four world colours.
    private static void Lanterns(Transform root)
    {
        var random = new System.Random(27);
        Color[] colours = { new Color(1f, .80f, .55f), new Color(1f, .62f, .52f), new Color(.70f, .82f, 1f), new Color(.86f, .72f, 1f), new Color(.68f, 1f, .82f) };
        Material[] materials = new Material[colours.Length];
        for (int i = 0; i < colours.Length; i++) materials[i] = Unlit("Lantern " + i, colours[i]);
        for (int i = 0; i < 34; i++)
        {
            float x = (float)(random.NextDouble() * 36 - 18);
            if (Mathf.Abs(x) < 2.2f) x += Mathf.Sign(x == 0 ? 1 : x) * 2.5f;
            float z = 24f + (float)random.NextDouble() * 40f;
            float y = 3.4f + (float)random.NextDouble() * 4.2f;
            var lantern = GameObject.CreatePrimitive(PrimitiveType.Sphere); lantern.name = "Floating lantern";
            Object.Destroy(lantern.GetComponent<Collider>());
            lantern.transform.SetParent(root, false);
            lantern.transform.position = new Vector3(x, y, z);
            lantern.transform.localScale = new Vector3(.22f, .30f, .22f) * (.8f + (float)random.NextDouble() * .5f);
            lantern.GetComponent<Renderer>().sharedMaterial = materials[i % materials.Length];
            lantern.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            lantern.AddComponent<LanternDrift>().phase = (float)random.NextDouble() * 6.28f;
        }
    }

    private static Material Lit(string name, Color color, bool glow)
    {
        var material = LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color });
        material.SetFloat("_Smoothness", .35f);
        if (glow)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * .9f);
        }
        return material;
    }

    private static Material Unlit(string name, Color color) =>
        LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name, color = color });
}

/// <summary>Gentle bob and sway for a floating lantern.</summary>
public sealed class LanternDrift : MonoBehaviour
{
    public float phase;
    private Vector3 origin;
    private void Start() { origin = transform.position; }
    private void Update()
    {
        if (LumenAccessibility.ReducedMotion) return;
        float t = Time.time * .45f + phase;
        transform.position = origin + new Vector3(Mathf.Sin(t * .7f) * .18f, Mathf.Sin(t) * .22f, Mathf.Cos(t * .6f) * .14f);
    }
}

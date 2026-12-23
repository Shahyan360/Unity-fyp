using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Late-afternoon atmosphere for Ancient Rome: warm aerial haze for depth, sunlit dust
/// drifting over the Forum, and double-sided interpretive plaques that visitors can read
/// and ask their guide about. Purely additive; the authored city is untouched.
/// </summary>
public sealed class RomanAtmosphere : MonoBehaviour
{
    private struct Plaque
    {
        public string title, body, summary, tags;
        public Vector3 position;
        public float yaw;
    }

    private static readonly Plaque[] Plaques =
    {
        new Plaque
        {
            title = "AMPHITHEATRE",
            body = "Rome's Flavian Amphitheatre, the Colosseum, opened in AD 80 under Titus and seated about 50,000. Entry to the games was free.\n\nThis arena is an interpretive reconstruction.",
            summary = "An information plaque about the amphitheatre: the Colosseum opened in AD 80 under Emperor Titus, seated about 50,000 spectators, and admission to the games was free. The arena here is an interpretive reconstruction.",
            tags = "rome, colosseum, amphitheatre, arena, games, titus",
            position = new Vector3(2.9f, 0f, -13.6f), yaw = 0f,
        },
        new Plaque
        {
            title = "MARKET STREET",
            body = "Shops called tabernae opened onto the street, selling bread, olive oil, wine and pottery. Many families lived above their shop.\n\nStalls and goods are reconstructions.",
            summary = "An information plaque about Roman markets: street-front shops called tabernae sold bread, olive oil, wine and pottery, and many families lived above them. The stalls here are reconstructions.",
            tags = "rome, market, tabernae, shops, trade, food",
            position = new Vector3(-4.1f, 0f, -20.4f), yaw = 90f,
        },
        new Plaque
        {
            title = "TEMPLE",
            body = "Romans worshipped many gods. A temple housed a god's statue in its inner room, the cella; most rituals and sacrifices happened at an altar outside.\n\nThis temple is an original reconstruction.",
            summary = "An information plaque about Roman temples: a temple housed a god's statue in its inner room, the cella, while most rituals took place at an altar outside. This temple is an original reconstruction.",
            tags = "rome, temple, gods, religion, cella, worship",
            position = new Vector3(-25f, 0f, 8.7f), yaw = 0f,
        },
        new Plaque
        {
            title = "TEMPLE",
            body = "Roman builders combined columns from Greek tradition with their own concrete, opus caementicium, which made arches, vaults and domes possible.\n\nThis temple is an original reconstruction.",
            summary = "An information plaque about Roman building: Romans combined Greek-style columns with their own concrete, opus caementicium, which made arches, vaults and domes possible. This temple is an original reconstruction.",
            tags = "rome, temple, concrete, architecture, columns, arches",
            position = new Vector3(25f, 0f, 8.7f), yaw = 0f,
        },
    };

    private Material stone, bronze;

    public static void Install(Transform parent)
    {
        if (parent.GetComponentInChildren<RomanAtmosphere>() != null) return;
        var go = new GameObject("Roman atmosphere");
        go.transform.SetParent(parent, false);
        go.AddComponent<RomanAtmosphere>();
    }

    private void Start()
    {
        // Aerial perspective: distant buildings soften into warm haze, giving the city depth.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(.80f, .75f, .66f);
        RenderSettings.fogDensity = .0062f;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null)
        {
            stone = LumenRuntimeResources.Own(new Material(lit) { name = "Plaque travertine", color = new Color(.86f, .81f, .70f) });
            stone.SetFloat("_Smoothness", .22f);
            bronze = LumenRuntimeResources.Own(new Material(lit) { name = "Plaque bronze", color = new Color(.42f, .30f, .18f) });
            bronze.SetFloat("_Metallic", .75f);
            bronze.SetFloat("_Smoothness", .45f);
            foreach (var plaque in Plaques) BuildPlaque(plaque);
        }
        if (!LumenAccessibility.ReducedMotion) BuildDust();
    }

    private void BuildPlaque(Plaque plaque)
    {
        Vector3 position = plaque.position;
        if (NavMesh.SamplePosition(position, out NavMeshHit ground, 1.5f, NavMesh.AllAreas)) position = ground.position;
        var root = new GameObject("Interpretive plaque: " + plaque.title.ToLowerInvariant());
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, plaque.yaw, 0f));

        var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name = "Plaque post"; post.transform.SetParent(root.transform, false);
        post.transform.localPosition = new Vector3(0f, .55f, 0f); post.transform.localScale = new Vector3(.14f, 1.1f, .14f);
        post.GetComponent<Renderer>().sharedMaterial = bronze;

        var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.name = "Plaque board"; board.transform.SetParent(root.transform, false);
        board.transform.localPosition = new Vector3(0f, 1.42f, 0f); board.transform.localScale = new Vector3(1.36f, .92f, .07f);
        board.GetComponent<Renderer>().sharedMaterial = stone;
        var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frame.name = "Plaque frame"; frame.transform.SetParent(root.transform, false);
        frame.transform.localPosition = new Vector3(0f, 1.42f, 0f); frame.transform.localScale = new Vector3(1.44f, 1f, .05f);
        frame.GetComponent<Renderer>().sharedMaterial = bronze;
        Destroy(frame.GetComponent<Collider>());

        // Two faces so the plaque reads correctly from either side of the street.
        AddFace(board.transform.parent, plaque, -.041f, 0f);
        AddFace(board.transform.parent, plaque, .041f, 180f);

        var data = board.AddComponent<ObjectMetadata>();
        data.objectName = data.displayName = plaque.title == "TEMPLE" ? "Temple plaque" : char.ToUpper(plaque.title[0]) + plaque.title.Substring(1).ToLowerInvariant() + " plaque";
        data.category = "Information plaque"; data.scenario = "ancient_rome"; data.isInteractable = true;
        data.description = data.descriptionSummary = plaque.summary;
        data.contextualTags = plaque.tags;
        data.interactionHint = "Ask your guide to tell you more";

        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.carving = true; obstacle.center = new Vector3(0f, .9f, 0f); obstacle.size = new Vector3(1.5f, 1.8f, .4f);
    }

    private static void AddFace(Transform root, Plaque plaque, float depth, float yaw)
    {
        var face = new GameObject("Plaque text", typeof(RectTransform), typeof(TextMeshPro));
        face.transform.SetParent(root, false);
        var rect = (RectTransform)face.transform;
        rect.localPosition = new Vector3(0f, 1.42f, depth);
        rect.localRotation = Quaternion.Euler(0f, yaw, 0f);
        rect.sizeDelta = new Vector2(1.2f, .8f);
        var text = face.GetComponent<TextMeshPro>();
        text.font = TMP_Settings.defaultFontAsset;
        text.richText = true;
        // Auto-size fits the board exactly; relative sizes keep the title/body hierarchy.
        text.enableAutoSizing = true; text.fontSizeMin = .05f; text.fontSizeMax = 6f;
        text.text = "<size=160%><b><color=#6B3F1D>" + plaque.title + "</color></b></size>\n<size=40%> </size>\n<color=#2B2118>" + plaque.body + "</color>";
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Truncate;
        text.margin = new Vector4(.02f, .02f, .02f, .02f);
        text.characterSpacing = 1f;
    }

    private void BuildDust()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return;
        var dot = LumenRuntimeResources.Own(new Texture2D(32, 32, TextureFormat.RGBA32, false));
        dot.name = "Soft dust mote"; dot.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(16, 16)) / 16f;
                dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d)));
            }
        dot.Apply();
        var material = LumenRuntimeResources.Own(new Material(shader) { name = "Sunlit dust (additive)" });
        material.SetTexture("_BaseMap", dot);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        var go = new GameObject("Sunlit dust over the Forum");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, 2.6f, -6f);
        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.03f, .12f);
        main.startSize = new ParticleSystem.MinMaxCurve(.025f, .06f);
        main.startColor = new Color(1f, .9f, .72f, .55f);
        main.maxParticles = 260;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission; emission.rateOverTime = 18f;
        var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(46f, 4.5f, 46f);
        var noise = particles.noise; noise.enabled = true; noise.strength = .18f; noise.frequency = .25f; noise.scrollSpeed = .1f;
        var fade = particles.colorOverLifetime; fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(1f, .75f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        particles.Play();
    }
}

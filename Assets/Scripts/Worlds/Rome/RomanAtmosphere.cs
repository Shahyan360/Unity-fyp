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

    private Material stone, bronze, terracotta, timber, cloth, gold;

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
            BuildStreetLife(lit);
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

    /// <summary>
    /// Everyday detail: clay amphorae and crates beside the market stalls, a handcart, and red
    /// banners lining the road to the amphitheatre. Simple shapes in the city's low-poly style.
    /// </summary>
    private void BuildStreetLife(Shader lit)
    {
        terracotta = LumenRuntimeResources.Own(new Material(lit) { name = "Amphora terracotta", color = new Color(.70f, .38f, .22f) });
        terracotta.SetFloat("_Smoothness", .28f);
        timber = LumenRuntimeResources.Own(new Material(lit) { name = "Weathered timber", color = new Color(.45f, .31f, .19f) });
        timber.SetFloat("_Smoothness", .12f);
        cloth = LumenRuntimeResources.Own(new Material(lit) { name = "Banner wool", color = new Color(.62f, .10f, .08f) });
        cloth.SetFloat("_Smoothness", .05f);
        gold = LumenRuntimeResources.Own(new Material(lit) { name = "Banner ochre", color = new Color(.86f, .64f, .24f) });
        gold.SetFloat("_Smoothness", .2f);
        var life = new GameObject("Roman street life").transform;
        life.SetParent(transform, false);
        // Goods at both ends of each market stall.
        foreach (Vector3 stall in new[] { new Vector3(-7f, 0f, -23f), new Vector3(7f, 0f, -23f), new Vector3(-20f, 0f, 5f), new Vector3(20f, 0f, 5f) })
        {
            GoodsCluster(life, stall + new Vector3(-2.45f, 0f, -.2f), (int)(stall.x * 3 + stall.z));
            GoodsCluster(life, stall + new Vector3(2.45f, 0f, -.4f), (int)(stall.x * 5 - stall.z));
        }
        Handcart(life, new Vector3(-12.5f, 0f, -21.5f), 24f);
        // Banners on both sides of the processional road to the arena.
        foreach (float z in new[] { -25f, -18f })
            foreach (float x in new[] { -3.7f, 3.7f })
                Banner(life, new Vector3(x, 0f, z));
    }

    private void GoodsCluster(Transform parent, Vector3 centre, int seed)
    {
        if (!NavMesh.SamplePosition(centre, out NavMeshHit ground, 1.2f, NavMesh.AllAreas)) return;
        var cluster = new GameObject("Amphorae and crates").transform;
        cluster.SetParent(parent, false);
        cluster.SetPositionAndRotation(ground.position, Quaternion.Euler(0f, seed * 37 % 360, 0f));
        var random = new System.Random(seed);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.1f + (float)random.NextDouble() * .6f;
            Amphora(cluster, new Vector3(Mathf.Cos(angle) * .38f, 0f, Mathf.Sin(angle) * .38f), .85f + (float)random.NextDouble() * .3f);
        }
        Shape(PrimitiveType.Cube, cluster, "Crate", new Vector3(.15f, .24f, -.62f), new Vector3(.5f, .48f, .5f), timber, true);
        Shape(PrimitiveType.Cube, cluster, "Crate lid", new Vector3(.15f, .49f, -.62f), new Vector3(.54f, .03f, .54f), timber, false);
        var obstacle = cluster.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.carving = true; obstacle.shape = NavMeshObstacleShape.Capsule; obstacle.radius = .75f; obstacle.height = 1f; obstacle.center = new Vector3(0f, .5f, -.15f);
    }

    private void Amphora(Transform parent, Vector3 position, float size)
    {
        var jar = new GameObject("Amphora").transform;
        jar.SetParent(parent, false);
        jar.localPosition = position; jar.localScale = Vector3.one * size;
        Shape(PrimitiveType.Sphere, jar, "Body", new Vector3(0f, .36f, 0f), new Vector3(.32f, .5f, .32f), terracotta, true);
        Shape(PrimitiveType.Sphere, jar, "Foot", new Vector3(0f, .08f, 0f), new Vector3(.11f, .1f, .11f), terracotta, false);
        Shape(PrimitiveType.Cylinder, jar, "Neck", new Vector3(0f, .68f, 0f), new Vector3(.1f, .08f, .1f), terracotta, false);
        Shape(PrimitiveType.Cylinder, jar, "Rim", new Vector3(0f, .77f, 0f), new Vector3(.13f, .015f, .13f), terracotta, false);
        Shape(PrimitiveType.Cube, jar, "Handle", new Vector3(.085f, .66f, 0f), new Vector3(.025f, .13f, .03f), terracotta, false);
        Shape(PrimitiveType.Cube, jar, "Handle", new Vector3(-.085f, .66f, 0f), new Vector3(.025f, .13f, .03f), terracotta, false);
    }

    private void Handcart(Transform parent, Vector3 position, float yaw)
    {
        if (!NavMesh.SamplePosition(position, out NavMeshHit ground, 1.5f, NavMesh.AllAreas)) return;
        var cart = new GameObject("Market handcart").transform;
        cart.SetParent(parent, false);
        cart.SetPositionAndRotation(ground.position, Quaternion.Euler(0f, yaw, 0f));
        Shape(PrimitiveType.Cube, cart, "Bed", new Vector3(0f, .55f, 0f), new Vector3(1.1f, .08f, .75f), timber, true);
        Shape(PrimitiveType.Cube, cart, "Side", new Vector3(0f, .7f, .36f), new Vector3(1.1f, .22f, .04f), timber, false);
        Shape(PrimitiveType.Cube, cart, "Side", new Vector3(0f, .7f, -.36f), new Vector3(1.1f, .22f, .04f), timber, false);
        Shape(PrimitiveType.Cube, cart, "Shaft", new Vector3(.95f, .5f, .28f), new Vector3(1.1f, .05f, .05f), timber, false);
        Shape(PrimitiveType.Cube, cart, "Shaft", new Vector3(.95f, .5f, -.28f), new Vector3(1.1f, .05f, .05f), timber, false);
        foreach (float side in new[] { .42f, -.42f })
        {
            var wheel = Shape(PrimitiveType.Cylinder, cart, "Wheel", new Vector3(-.1f, .4f, side), new Vector3(.8f, .03f, .8f), timber, false);
            wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        Amphora(cart, new Vector3(-.25f, .59f, .12f), .7f);
        Amphora(cart, new Vector3(.2f, .59f, -.1f), .7f);
        var obstacle = cart.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.carving = true; obstacle.center = new Vector3(.3f, .5f, 0f); obstacle.size = new Vector3(2.2f, 1f, 1f);
    }

    private void Banner(Transform parent, Vector3 position)
    {
        if (!NavMesh.SamplePosition(position, out NavMeshHit ground, 1.5f, NavMesh.AllAreas)) return;
        var banner = new GameObject("Processional banner").transform;
        banner.SetParent(parent, false);
        // Cloth faces the road from either side.
        banner.SetPositionAndRotation(ground.position, Quaternion.Euler(0f, position.x < 0f ? 90f : -90f, 0f));
        Shape(PrimitiveType.Cylinder, banner, "Pole", new Vector3(0f, 2.3f, 0f), new Vector3(.08f, 2.3f, .08f), bronze, true);
        Shape(PrimitiveType.Sphere, banner, "Finial", new Vector3(0f, 4.66f, 0f), new Vector3(.16f, .16f, .16f), gold, false);
        Shape(PrimitiveType.Cube, banner, "Crossbar", new Vector3(0f, 4.35f, .12f), new Vector3(.95f, .05f, .05f), bronze, false);
        Shape(PrimitiveType.Cube, banner, "Cloth", new Vector3(0f, 3.4f, .14f), new Vector3(.85f, 1.85f, .02f), cloth, false);
        Shape(PrimitiveType.Cube, banner, "Border", new Vector3(0f, 2.5f, .145f), new Vector3(.85f, .1f, .02f), gold, false);
        Shape(PrimitiveType.Cube, banner, "Emblem", new Vector3(0f, 3.55f, .155f), new Vector3(.32f, .32f, .01f), gold, false);
        var obstacle = banner.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.carving = true; obstacle.shape = NavMeshObstacleShape.Capsule; obstacle.radius = .2f; obstacle.height = 2f; obstacle.center = Vector3.up;
    }

    private static GameObject Shape(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid)
    {
        var shape = GameObject.CreatePrimitive(type);
        shape.name = name;
        shape.transform.SetParent(parent, false);
        shape.transform.localPosition = position;
        shape.transform.localScale = size;
        shape.GetComponent<Renderer>().sharedMaterial = material;
        // Only the main piece of each prop blocks the visitor; small trims need no collider.
        if (!solid) Destroy(shape.GetComponent<Collider>());
        return shape;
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

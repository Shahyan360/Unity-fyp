using TMPro;
using UnityEngine;

/// <summary>Fills what lies around the authored rooms: a lively evening street around the
/// café, and colourful, useful walls in the classroom. Decoration only: no walkable space
/// inside the rooms changes, and nothing here takes part in conversations.</summary>
public static class WorldSurroundings
{
    private static Transform root;

    // ------------------------------------------------------------------ café street
    public static void BuildCafeStreet()
    {
        if (GameObject.Find("Cafe street surroundings") != null) return;
        root = new GameObject("Cafe street surroundings").transform;
        SkyDome(new Color(.98f, .62f, .45f), new Color(.38f, .27f, .52f), new Color(.07f, .08f, .20f));

        var asphalt = Mat("Street asphalt", new Color(.10f, .10f, .12f));
        var kerb = Mat("Street kerb", new Color(.42f, .40f, .38f));
        var paving = Mat("Street pavement", new Color(.36f, .32f, .30f));
        Box("Evening street", new Vector3(0f, -.10f, -21f), new Vector3(70f, .1f, 9f), asphalt, false);
        Box("Near pavement", new Vector3(0f, -.06f, -15.6f), new Vector3(70f, .1f, 2.4f), paving, false);
        Box("Far pavement", new Vector3(0f, -.06f, -26.4f), new Vector3(70f, .1f, 2.6f), paving, false);
        Box("Near kerb", new Vector3(0f, -.03f, -16.85f), new Vector3(70f, .14f, .22f), kerb, false);
        Box("Far kerb", new Vector3(0f, -.03f, -25.1f), new Vector3(70f, .14f, .22f), kerb, false);
        var lane = Mat("Lane paint", new Color(.85f, .80f, .62f));
        for (float x = -32f; x < 34f; x += 4f) Box("Lane marking", new Vector3(x, -.045f, -21f), new Vector3(1.8f, .02f, .12f), lane, false);
        // Side pavements beside the café so its neighbours stand on solid ground.
        Box("Side pavement left", new Vector3(-20f, -.06f, -1f), new Vector3(24f, .1f, 26f), paving, false);
        Box("Side pavement right", new Vector3(20f, -.06f, -1f), new Vector3(24f, .1f, 26f), paving, false);

        // Neighbours either side of the café, flush with its facade line (z = -6).
        Shop(new Vector3(-12.2f, 0f, 0f), new Vector2(8f, 10.5f), new Color(.80f, .42f, .32f), "BAKERY", new Color(.98f, .86f, .55f), 1);
        Shop(new Vector3(-20.6f, 0f, 0f), new Vector2(8.4f, 13f), new Color(.30f, .50f, .55f), "BOOKS", new Color(.75f, .93f, .95f), 2);
        Shop(new Vector3(12.2f, 0f, 0f), new Vector2(8f, 9f), new Color(.86f, .70f, .36f), "FLOWERS", new Color(1f, .70f, .78f), 3);
        Shop(new Vector3(20.6f, 0f, 0f), new Vector2(8.4f, 12f), new Color(.55f, .38f, .58f), "MUSIC", new Color(.80f, .90f, 1f), 4);
        // Across the street, facing the café.
        float[] widths = { 9f, 7f, 10f, 8f, 9f, 7f };
        Color[] fronts = { new Color(.62f, .36f, .30f), new Color(.78f, .74f, .64f), new Color(.30f, .42f, .58f), new Color(.84f, .58f, .38f), new Color(.40f, .54f, .42f), new Color(.70f, .48f, .56f) };
        string[] signs = { "GALLERY", "", "BOOKSHOP", "ICE CREAM", "", "STUDIO" };
        float cursor = -31f;
        for (int i = 0; i < widths.Length; i++)
        {
            float h = 8f + (i * 37 % 6);
            Facing(new Vector3(cursor + widths[i] / 2f, 0f, -32f), new Vector2(widths[i] - .3f, h), fronts[i], signs[i], i);
            cursor += widths[i] + .4f;
        }

        // Street lamps along the near pavement, and festoon lights over the terrace.
        var iron = Mat("Lamp iron", new Color(.08f, .08f, .09f));
        var lampGlass = Emissive("Lamp glow", new Color(1f, .78f, .48f), 2.2f);
        foreach (var spot in new[] { new Vector3(-14f, 0f, -16.4f), new Vector3(0f, 0f, -16.4f), new Vector3(14f, 0f, -16.4f),
                                     new Vector3(-21f, 0f, -26.6f), new Vector3(-7f, 0f, -26.6f), new Vector3(7f, 0f, -26.6f), new Vector3(21f, 0f, -26.6f) })
        {
            float x = spot.x, z = spot.z;
            Box("Lamp post", new Vector3(x, 1.9f, z), new Vector3(.12f, 3.8f, .12f), iron, false);
            Box("Lamp base", new Vector3(x, .25f, z), new Vector3(.26f, .5f, .26f), iron, false);
            Box("Lamp cap", new Vector3(x, 4.42f, z), new Vector3(.46f, .08f, .46f), iron, false);
            var globe = GameObject.CreatePrimitive(PrimitiveType.Sphere); globe.name = "Lamp globe";
            Object.Destroy(globe.GetComponent<Collider>());
            globe.transform.SetParent(root, false); globe.transform.position = new Vector3(x, 4.12f, z); globe.transform.localScale = new Vector3(.40f, .48f, .40f);
            globe.GetComponent<Renderer>().sharedMaterial = lampGlass;
            globe.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var go = new GameObject("Street lamp light"); go.transform.SetParent(root, false); go.transform.position = new Vector3(x, 3.9f, z);
            var light = go.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, .78f, .52f); light.intensity = 8f; light.range = 13f; light.shadows = LightShadows.None;
        }
        Color[] bulbs = { new Color(1f, .72f, .30f), new Color(1f, .42f, .55f), new Color(.38f, .90f, .80f), new Color(.70f, .55f, 1f) };
        for (int strand = 0; strand < 4; strand++)
        {
            float x = -6f + strand * 4f;
            Vector3 from = new Vector3(x, 4.2f, -6.2f), to = new Vector3(x + 1.2f, 3.6f, -15.8f);
            Box("Festoon pole", new Vector3(to.x, 1.8f, to.z), new Vector3(.08f, 3.6f, .08f), iron, false);
            for (int b = 0; b <= 12; b++)
            {
                float t = b / 12f;
                Vector3 p = Vector3.Lerp(from, to, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * .55f;
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); bulb.name = "Festoon bulb";
                bulb.transform.SetParent(root, false); bulb.transform.position = p; bulb.transform.localScale = Vector3.one * .11f;
                Object.Destroy(bulb.GetComponent<Collider>());
                bulb.GetComponent<Renderer>().sharedMaterial = Emissive("Festoon " + ((b + strand) % bulbs.Length), bulbs[(b + strand) % bulbs.Length], 2.6f);
            }
        }
        var olive = Resources.Load<GameObject>("LumenCollection/CityOlivePlanter");
        if (olive != null)
            foreach (float x in new[] { -21f, -7f, 7f, 21f })
            {
                var tree = Object.Instantiate(olive, root, false); tree.name = "Street olive";
                tree.transform.position = new Vector3(x, 0f, -16.2f); tree.transform.localScale = Vector3.one * 1.25f;
                tree.transform.rotation = Quaternion.Euler(0f, x * 31f, 0f);
            }
        var view = Camera.main;
        if (view != null) { view.farClipPlane = Mathf.Max(view.farClipPlane, 420f); view.clearFlags = CameraClearFlags.SolidColor; view.backgroundColor = new Color(.07f, .08f, .20f); }
    }

    private static void Shop(Vector3 centre, Vector2 size, Color front, string sign, Color signColor, int seed)
    {
        // A building whose front sits on the café's facade line and whose body runs back.
        // At night almost no light reaches the street; a faint self-glow keeps
        // each building's colour readable, like light bouncing off the city.
        var wall = Emissive("Facade " + sign, front, .30f);
        var trim = Emissive("Facade trim " + seed, Color.Lerp(front, Color.white, .45f), .30f);
        Box(sign + " building", centre + new Vector3(0f, size.y / 2f, 0f), new Vector3(size.x, size.y, 12f), wall, true);
        Box(sign + " cornice", centre + new Vector3(0f, size.y + .15f, -6.1f), new Vector3(size.x + .2f, .3f, .5f), trim, false);
        Windows(centre + new Vector3(0f, 0f, -6.02f), size, seed, 0f);
        // Ground floor shop window, awning and sign.
        Box(sign + " shop window", centre + new Vector3(0f, 1.6f, -6.03f), new Vector3(size.x * .7f, 2.2f, .05f), Emissive("Shop window " + seed, new Color(1f, .78f, .50f), .75f), false);
        Mullions(centre + new Vector3(0f, 1.6f, -6.07f), size.x * .7f, 2.2f);
        Awning(centre + new Vector3(0f, 3.05f, -6.6f), size.x * .8f, seed);
        if (!string.IsNullOrEmpty(sign)) Sign(sign, centre + new Vector3(0f, 3.75f, -6.08f), signColor, Quaternion.identity);
    }

    private static void Facing(Vector3 centre, Vector2 size, Color front, string sign, int seed)
    {
        var wall = Emissive("Opposite facade " + seed, front, .30f);
        var trim = Emissive("Opposite trim " + seed, Color.Lerp(front, Color.white, .45f), .30f);
        Box("Opposite building", centre + new Vector3(0f, size.y / 2f, 0f), new Vector3(size.x, size.y, 8f), wall, true);
        Box("Opposite cornice", centre + new Vector3(0f, size.y + .15f, 4.1f), new Vector3(size.x + .2f, .3f, .5f), trim, false);
        // Faces +z (toward the café): rotate the window grid around.
        var grid = new GameObject("Opposite windows").transform; grid.SetParent(root, false);
        grid.position = centre + new Vector3(0f, 0f, 4.02f); grid.rotation = Quaternion.Euler(0f, 180f, 0f);
        Windows(Vector3.zero, size, seed + 10, 0f, grid);
        Box("Opposite shop window", centre + new Vector3(0f, 1.6f, 4.03f), new Vector3(size.x * .7f, 2.2f, .05f), Emissive("Opposite shop " + seed, new Color(1f, .78f, .50f), .75f), false);
        Mullions(centre + new Vector3(0f, 1.6f, 4.07f), size.x * .7f, 2.2f);
        var awning = new GameObject("Opposite awning").transform; awning.SetParent(root, false);
        awning.position = centre + new Vector3(0f, 3.05f, 4.6f); awning.rotation = Quaternion.Euler(0f, 180f, 0f);
        Awning(Vector3.zero, size.x * .8f, seed + 5, awning);
        if (!string.IsNullOrEmpty(sign)) Sign(sign, centre + new Vector3(0f, 3.75f, 4.08f), new Color(1f, .93f, .78f), Quaternion.Euler(0f, 180f, 0f));
    }

    // A dark frame and glazing bars over a lit shop window.
    private static void Mullions(Vector3 centre, float width, float height)
    {
        var frame = Mat("Shop frame", new Color(.12f, .10f, .09f));
        Box("Shop frame top", centre + new Vector3(0f, height / 2f, 0f), new Vector3(width + .16f, .12f, .06f), frame, false);
        Box("Shop frame bottom", centre + new Vector3(0f, -height / 2f, 0f), new Vector3(width + .16f, .2f, .06f), frame, false);
        Box("Shop transom", centre + new Vector3(0f, height * .28f, 0f), new Vector3(width, .06f, .05f), frame, false);
        int bars = Mathf.Max(2, Mathf.RoundToInt(width / 1.6f));
        for (int i = 0; i <= bars; i++)
            Box("Shop mullion", centre + new Vector3(-width / 2f + i * width / bars, 0f, 0f), new Vector3(.08f, height, .05f), frame, false);
    }

    // Upper-floor windows: a cream frame and sill, glazing bars, and either a warm
    // lit room with curtains or deep evening glass. The street side is local -z.
    private static void Windows(Vector3 face, Vector2 size, int seed, float unused, Transform parent = null)
    {
        if (parent == null)
        {
            parent = new GameObject("Windows " + seed).transform; parent.SetParent(root, false);
            parent.position = face; parent.rotation = Quaternion.identity;
        }
        Color[] warm = { new Color(1f, .80f, .52f), new Color(.98f, .70f, .44f), new Color(1f, .88f, .62f) };
        Color[] curtains = { new Color(.62f, .20f, .22f), new Color(.20f, .42f, .40f), new Color(.80f, .58f, .26f), new Color(.36f, .30f, .58f) };
        var dark = Emissive("Evening glass", new Color(.16f, .22f, .36f), .18f);
        var frame = Emissive("Window frame", new Color(.93f, .89f, .80f), .22f);
        var bar = Mat("Glazing bar", new Color(.16f, .14f, .13f));
        int columns = Mathf.Max(2, Mathf.RoundToInt(size.x / 2.2f));
        int floors = Mathf.Max(1, Mathf.FloorToInt((size.y - 4.2f) / 2.6f));
        for (int f = 0; f < floors; f++)
        for (int c = 0; c < columns; c++)
        {
            float x = -size.x / 2f + (c + .5f) * size.x / columns, y = 5f + f * 2.6f;
            int hash = c * 7 + f * 3 + seed;
            bool on = (hash % 5) < 3;
            var glass = on ? Emissive("Lit window " + hash % 3, warm[hash % 3], 1.1f) : dark;
            Box("Window frame", new Vector3(x, y, .012f), new Vector3(1.32f, 1.72f, .03f), frame, false, parent);
            Box("Window", new Vector3(x, y, 0f), new Vector3(1.1f, 1.5f, .05f), glass, false, parent);
            Box("Window sill", new Vector3(x, y - .86f, -.07f), new Vector3(1.46f, .09f, .16f), frame, false, parent);
            if (on)
            {
                var cloth = Emissive("Curtain " + hash % curtains.Length, curtains[hash % curtains.Length], .45f);
                Box("Curtain", new Vector3(x - .41f, y + .02f, -.03f), new Vector3(.26f, 1.42f, .01f), cloth, false, parent);
                Box("Curtain", new Vector3(x + .41f, y + .02f, -.03f), new Vector3(.26f, 1.42f, .01f), cloth, false, parent);
            }
            Box("Glazing bar", new Vector3(x, y, -.035f), new Vector3(.05f, 1.5f, .02f), bar, false, parent);
            Box("Glazing bar", new Vector3(x, y + .18f, -.035f), new Vector3(1.1f, .05f, .02f), bar, false, parent);
        }
    }

    private static void Awning(Vector3 position, float width, int seed, Transform parent = null)
    {
        Color[] stripes = { new Color(.86f, .22f, .22f), new Color(.15f, .52f, .48f), new Color(.95f, .64f, .18f), new Color(.30f, .38f, .75f) };
        var a = Emissive("Awning stripe " + seed % stripes.Length, stripes[seed % stripes.Length], .55f);
        var b = Emissive("Awning cream", new Color(.95f, .92f, .84f), .40f);
        int count = Mathf.Max(4, Mathf.RoundToInt(width / .5f));
        for (int i = 0; i < count; i++)
        {
            float x = -width / 2f + (i + .5f) * width / count;
            var stripe = Box("Awning stripe", Vector3.zero, new Vector3(width / count, .06f, 1.3f), i % 2 == 0 ? a : b, false, parent);
            stripe.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            if (parent != null) stripe.transform.localPosition = new Vector3(x, 0f, 0f);
            else { stripe.transform.position = position + new Vector3(x, 0f, 0f); stripe.transform.rotation = Quaternion.Euler(-18f, 0f, 0f); }
        }
    }

    private static void Sign(string text, Vector3 position, Color color, Quaternion rotation)
    {
        var go = new GameObject(text + " sign", typeof(TextMeshPro));
        go.transform.SetParent(root, false); go.transform.SetPositionAndRotation(position, rotation);
        var t = go.GetComponent<TextMeshPro>();
        t.text = text; t.fontSize = 4.2f; t.fontStyle = FontStyles.Bold; t.characterSpacing = 12f; t.color = color;
        t.alignment = TextAlignmentOptions.Center; t.rectTransform.sizeDelta = new Vector2(6f, 1f);
    }

    // ------------------------------------------------------------------ classroom walls
    public static void DecorateClassroom()
    {
        if (GameObject.Find("Classroom wall decor") != null) return;
        root = new GameObject("Classroom wall decor").transform;
        // Room: x -8..8, z -6..6, 3.6 m high. Windows are on the left wall, the board on the front (+z).
        var wainscot = Mat("Classroom teal wainscot", new Color(.16f, .44f, .45f));
        var rail = Mat("Classroom oak rail", new Color(.55f, .38f, .22f));
        Box("Right wall wainscot", new Vector3(7.80f, .55f, 0f), new Vector3(.06f, 1.1f, 11.6f), wainscot, false);
        Box("Right wall rail", new Vector3(7.77f, 1.12f, 0f), new Vector3(.08f, .07f, 11.6f), rail, false);
        Box("Left wall wainscot", new Vector3(-7.80f, .45f, 0f), new Vector3(.06f, .9f, 11.6f), wainscot, false);
        Box("Left wall rail", new Vector3(-7.77f, .92f, 0f), new Vector3(.08f, .07f, 11.6f), rail, false);
        foreach (float x in new[] { -4.9f, 4.9f })
        {
            Box("Back wall wainscot", new Vector3(x, .55f, -5.82f), new Vector3(6.1f, 1.1f, .06f), wainscot, false);
            Box("Back wall rail", new Vector3(x, 1.12f, -5.79f), new Vector3(6.1f, .07f, .08f), rail, false);
        }

        // Three teaching posters on the right wall (they face the room, toward -x).
        PeriodicPoster(new Vector3(7.76f, 2.25f, -3.2f), Quaternion.Euler(0f, 90f, 0f));
        SolarPoster(new Vector3(7.76f, 2.25f, .2f), Quaternion.Euler(0f, 90f, 0f));
        MethodPoster(new Vector3(7.76f, 2.25f, 3.5f), Quaternion.Euler(0f, 90f, 0f));
        // Back wall: a pin board with notes, a motto banner and a clock over the door.
        PinBoard(new Vector3(-4.6f, 2.0f, -5.78f), Quaternion.Euler(0f, 180f, 0f));
        Motto(new Vector3(4.6f, 2.15f, -5.78f), Quaternion.Euler(0f, 180f, 0f));
        Clock(new Vector3(0f, 3.15f, -5.78f), Quaternion.Euler(0f, 180f, 0f));
        WriteOnWhiteboard();
        // Plants soften the back corners.
        var olive = Resources.Load<GameObject>("LumenCollection/CityOlivePlanter");
        if (olive != null)
            foreach (var p in new[] { new Vector3(-7.1f, 0f, -5.1f), new Vector3(7.1f, 0f, -5.1f) })
            {
                var plant = Object.Instantiate(olive, root, false); plant.name = "Classroom plant";
                plant.transform.position = p; plant.transform.localScale = Vector3.one * .7f;
            }
    }

    // The rolling stand board (Standing_Board) showed a flat saturated green panel that
    // read as a blank screen. Its panel is part of one palette-textured mesh, so
    // instead of recolouring, a thin white slab encloses the panel (both faces) and
    // today's lesson is written on the side facing the room. The front board is
    // left alone because exhibits write their notes on it.
    private static void WriteOnWhiteboard()
    {
        // The scene's instance of the Board_2c prefab is named Standing_Board.
        var boardObject = GameObject.Find("Standing_Board") ?? GameObject.Find("Board_2c");
        var parts = boardObject != null ? boardObject.GetComponentsInChildren<Renderer>() : new Renderer[0];
        if (parts.Length == 0) return;
        // The board is several meshes (frame, panel, legs); frame them all.
        Bounds b = parts[0].bounds;
        foreach (var part in parts) b.Encapsulate(part.bounds);
        float width = Mathf.Max(b.size.x, b.size.z), fullHeight = b.size.y;
        if (width < .4f || fullHeight < .5f) return;
        // The panel faces along the board's thinner horizontal axis, toward the room.
        Vector3 normal = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
        Vector3 toRoom = new Vector3(-b.center.x, 0f, -b.center.z);
        if (Vector3.Dot(normal, toRoom) < 0f) normal = -normal;
        // The panel spans the board's width and its upper half; the stand is below.
        // Deep enough to enclose the model's chunky panel (a thin slab stayed hidden inside it).
        float panelWidth = width * .87f, height = fullHeight * .54f, depth = .34f;
        Vector3 panelCentre = new Vector3(b.center.x, b.max.y - fullHeight * .29f, b.center.z);
        var writing = new GameObject("Whiteboard lesson").transform;
        writing.SetParent(root, false);
        writing.SetPositionAndRotation(panelCentre, Quaternion.LookRotation(-normal));
        Box("Whiteboard surface", Vector3.zero, new Vector3(panelWidth, height, depth), Emissive("Whiteboard surface", new Color(.95f, .96f, .97f), .25f), false, writing);
        float front = -depth * .5f - .004f;
        var title = Text(writing, "<u>Today: Our Solar System</u>", new Vector3(0f, height * .32f, front), 2.2f, new Color(.10f, .32f, .78f), new Vector2(panelWidth * .88f, height * .2f), FontStyles.Bold);
        title.alignment = TextAlignmentOptions.Left;
        var notes = Text(writing, "\u2022 Why do planets orbit the Sun?\n\u2022 How big is Jupiter?\n\u2022 What makes a day and a year?",
            new Vector3(0f, -height * .02f, front), 1.6f, new Color(.12f, .14f, .18f), new Vector2(panelWidth * .88f, height * .44f), FontStyles.Normal);
        notes.alignment = TextAlignmentOptions.Left;
        var ask = Text(writing, "Ask Professor Hassan!", new Vector3(panelWidth * .18f, -height * .36f, front), 1.6f, new Color(.82f, .20f, .22f), new Vector2(panelWidth * .5f, height * .14f), FontStyles.Bold | FontStyles.Italic);
        ask.alignment = TextAlignmentOptions.Right;
    }

    private static Transform Poster(string name, Vector3 position, Quaternion rotation, Vector2 size, Color paper, string title, Color titleColor)
    {
        var poster = new GameObject(name).transform; poster.SetParent(root, false); poster.SetPositionAndRotation(position, rotation);
        var frame = Mat("Poster frame", new Color(.12f, .10f, .09f));
        Box("Poster frame", Vector3.zero, new Vector3(size.x + .08f, size.y + .08f, .03f), frame, false, poster).transform.localPosition = new Vector3(0f, 0f, .01f);
        Box("Poster paper", Vector3.zero, new Vector3(size.x, size.y, .02f), Mat("Poster " + name, paper), false, poster).transform.localPosition = new Vector3(0f, 0f, -.01f);
        Text(poster, title, new Vector3(0f, size.y / 2f - .16f, -.03f), .9f, titleColor, new Vector2(size.x - .1f, .25f), FontStyles.Bold);
        return poster;
    }

    private static void PeriodicPoster(Vector3 position, Quaternion rotation)
    {
        var p = Poster("Periodic table poster", position, rotation, new Vector2(2.3f, 1.45f), new Color(.96f, .95f, .90f), "THE PERIODIC TABLE", new Color(.12f, .16f, .30f));
        Color[] groups = { new Color(.95f, .45f, .40f), new Color(.98f, .70f, .35f), new Color(.98f, .88f, .45f), new Color(.55f, .82f, .55f), new Color(.45f, .72f, .95f), new Color(.70f, .58f, .95f) };
        float cell = .105f;
        for (int row = 0; row < 7; row++)
        for (int col = 0; col < 18; col++)
        {
            bool present = row == 0 ? (col == 0 || col == 17) : row < 3 ? (col < 2 || col > 11) : true;
            if (!present) continue;
            int g = col < 2 ? 0 : col < 12 ? (row > 4 ? 5 : 1) : col < 16 ? 3 : col == 16 ? 4 : 2;
            var c = Box("Element", Vector3.zero, new Vector3(cell * .9f, cell * .9f, .01f), Mat("Element group " + g, groups[g]), false, p);
            c.transform.localPosition = new Vector3(-cell * 8.5f + col * cell, .38f - row * cell, -.025f);
        }
        Text(p, "118 elements, arranged by atomic number", new Vector3(0f, -.60f, -.03f), .55f, new Color(.25f, .28f, .35f), new Vector2(2.1f, .18f), FontStyles.Normal);
    }

    private static void SolarPoster(Vector3 position, Quaternion rotation)
    {
        var p = Poster("Solar system poster", position, rotation, new Vector2(2.3f, 1.45f), new Color(.07f, .09f, .20f), "OUR SOLAR SYSTEM", new Color(1f, .86f, .50f));
        var sun = GameObject.CreatePrimitive(PrimitiveType.Sphere); sun.name = "Poster sun"; Object.Destroy(sun.GetComponent<Collider>());
        sun.transform.SetParent(p, false); sun.transform.localPosition = new Vector3(-1.05f, -.05f, -.02f); sun.transform.localScale = new Vector3(.62f, .62f, .02f);
        sun.GetComponent<Renderer>().sharedMaterial = Emissive("Poster sun", new Color(1f, .70f, .25f), 1.2f);
        (float size, Color color, string name)[] planets = {
            (.05f, new Color(.70f,.65f,.60f), "Mercury"), (.08f, new Color(.92f,.78f,.50f), "Venus"), (.085f, new Color(.30f,.55f,.95f), "Earth"), (.065f, new Color(.90f,.42f,.28f), "Mars"),
            (.20f, new Color(.88f,.70f,.52f), "Jupiter"), (.17f, new Color(.93f,.83f,.60f), "Saturn"), (.12f, new Color(.55f,.85f,.90f), "Uranus"), (.115f, new Color(.32f,.45f,.95f), "Neptune") };
        float x = -.62f;
        foreach (var planet in planets)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "Poster " + planet.name; Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(p, false); go.transform.localPosition = new Vector3(x + planet.size / 2f, -.05f, -.02f); go.transform.localScale = new Vector3(planet.size, planet.size, .02f);
            go.GetComponent<Renderer>().sharedMaterial = Mat("Planet " + planet.name, planet.color);
            Text(p, planet.name, new Vector3(x + planet.size / 2f, -.30f, -.03f), .36f, new Color(.85f, .88f, .98f), new Vector2(.3f, .1f), FontStyles.Normal);
            x += planet.size + .07f;
        }
        Text(p, "Sizes shown larger than real, distances not to scale", new Vector3(0f, -.60f, -.03f), .5f, new Color(.70f, .75f, .90f), new Vector2(2.1f, .18f), FontStyles.Normal);
    }

    private static void MethodPoster(Vector3 position, Quaternion rotation)
    {
        var p = Poster("Scientific method poster", position, rotation, new Vector2(2.3f, 1.45f), new Color(.99f, .95f, .86f), "THE SCIENTIFIC METHOD", new Color(.55f, .20f, .18f));
        string[] steps = { "Ask a question", "Research", "Make a hypothesis", "Experiment", "Share what you found" };
        Color[] colors = { new Color(.95f, .45f, .40f), new Color(.98f, .66f, .30f), new Color(.55f, .78f, .45f), new Color(.40f, .66f, .92f), new Color(.66f, .52f, .92f) };
        for (int i = 0; i < steps.Length; i++)
        {
            float y = .36f - i * .22f;
            var chip = Box("Method step", Vector3.zero, new Vector3(1.9f, .17f, .01f), Mat("Method step " + i, colors[i]), false, p);
            chip.transform.localPosition = new Vector3(0f, y, -.025f);
            Text(p, (i + 1) + "   " + steps[i], new Vector3(0f, y, -.035f), .62f, new Color(.10f, .08f, .10f), new Vector2(1.8f, .16f), FontStyles.Bold);
        }
    }

    private static void PinBoard(Vector3 position, Quaternion rotation)
    {
        var board = new GameObject("Pin board").transform; board.SetParent(root, false); board.SetPositionAndRotation(position, rotation);
        Box("Pin board frame", Vector3.zero, new Vector3(3.0f, 1.6f, .04f), Mat("Pin board frame", new Color(.45f, .30f, .18f)), false, board).transform.localPosition = new Vector3(0, 0, .01f);
        Box("Cork", Vector3.zero, new Vector3(2.85f, 1.45f, .03f), Mat("Cork", new Color(.74f, .56f, .36f)), false, board).transform.localPosition = new Vector3(0, 0, -.01f);
        Color[] notes = { new Color(1f, .92f, .45f), new Color(1f, .62f, .70f), new Color(.60f, .90f, .75f), new Color(.62f, .80f, 1f), new Color(1f, .75f, .45f) };
        string[] words = { "Quiz on\nFriday!", "Bring a\nleaf", "Water\ncycle", "Ask\nwhy?", "Space\nweek", "Lab\nsafety", "Great\nwork!", "Read\np. 42" };
        for (int i = 0; i < words.Length; i++)
        {
            float x = -1.1f + (i % 4) * .73f, y = .33f - (i / 4) * .66f;
            var note = Box("Sticky note", Vector3.zero, new Vector3(.5f, .5f, .01f), Mat("Note " + i % notes.Length, notes[i % notes.Length]), false, board);
            note.transform.localPosition = new Vector3(x, y, -.03f); note.transform.localRotation = Quaternion.Euler(0, 0, (i * 37 % 11) - 5);
            Text(board, words[i], new Vector3(x, y, -.04f), .55f, new Color(.18f, .14f, .12f), new Vector2(.45f, .4f), FontStyles.Bold).transform.localRotation = note.transform.localRotation;
        }
    }

    private static void Motto(Vector3 position, Quaternion rotation)
    {
        var banner = new GameObject("Motto banner").transform; banner.SetParent(root, false); banner.SetPositionAndRotation(position, rotation);
        Box("Motto band", Vector3.zero, new Vector3(3.2f, 1.1f, .03f), Mat("Motto band", new Color(.20f, .26f, .55f)), false, banner);
        Text(banner, "<color=#FFD36B>THINK</color>  ·  <color=#7FE3C6>ASK</color>  ·  <color=#FF9C8A>DISCOVER</color>", new Vector3(0f, .14f, -.03f), 1.5f, Color.white, new Vector2(3.0f, .4f), FontStyles.Bold);
        Text(banner, "Every big idea started as a small question.", new Vector3(0f, -.24f, -.03f), .7f, new Color(.85f, .88f, 1f), new Vector2(3.0f, .3f), FontStyles.Italic);
    }

    private static void Clock(Vector3 position, Quaternion rotation)
    {
        var clock = new GameObject("Wall clock").transform; clock.SetParent(root, false); clock.SetPositionAndRotation(position, rotation);
        var face = GameObject.CreatePrimitive(PrimitiveType.Cylinder); face.name = "Clock face"; Object.Destroy(face.GetComponent<Collider>());
        face.transform.SetParent(clock, false); face.transform.localRotation = Quaternion.Euler(90, 0, 0); face.transform.localScale = new Vector3(.5f, .02f, .5f);
        face.GetComponent<Renderer>().sharedMaterial = Mat("Clock face", new Color(.97f, .96f, .92f));
        var hand = Mat("Clock hands", new Color(.10f, .10f, .12f));
        Box("Hour hand", Vector3.zero, new Vector3(.025f, .13f, .01f), hand, false, clock).transform.localPosition = new Vector3(0f, .05f, -.03f);
        var minute = Box("Minute hand", Vector3.zero, new Vector3(.018f, .19f, .01f), hand, false, clock);
        minute.transform.localPosition = new Vector3(.06f, .03f, -.035f); minute.transform.localRotation = Quaternion.Euler(0, 0, -60);
    }

    // ------------------------------------------------------------------ helpers
    private static void SkyDome(Color horizon, Color middle, Color zenith) => SkyDome(root, new Vector3(0f, -20f, 0f), 380f, horizon, middle, zenith);

    /// <summary>An inside-out sphere with a vertical colour gradient, for worlds
    /// that need a painted sky rather than the default skybox.</summary>
    public static GameObject SkyDome(Transform parent, Vector3 centre, float diameter, Color horizon, Color middle, Color zenith)
    {
        var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere); dome.name = "Evening sky dome";
        Object.Destroy(dome.GetComponent<Collider>());
        dome.transform.SetParent(parent, false); dome.transform.position = centre; dome.transform.localScale = Vector3.one * diameter;
        var filter = dome.GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(filter.sharedMesh);
        var tris = mesh.triangles;
        for (int i = 0; i < tris.Length; i += 3) { int t = tris[i]; tris[i] = tris[i + 1]; tris[i + 1] = t; }
        mesh.triangles = tris; filter.sharedMesh = mesh;
        dome.AddComponent<WardrobeMeshLifetime>().mesh = mesh;
        var gradient = new Texture2D(1, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Sky gradient" };
        for (int y = 0; y < 128; y++)
        {
            float v = y / 127f;
            // The lower half of the dome sits below the street; the horizon glow is just above it.
            float h = Mathf.InverseLerp(.50f, 1f, v);
            Color c = h < .25f ? Color.Lerp(horizon, middle, h / .25f) : Color.Lerp(middle, zenith, Mathf.SmoothStep(0, 1, (h - .25f) / .75f));
            gradient.SetPixel(0, y, c);
        }
        gradient.Apply(false, true);
        LumenRuntimeResources.Own(gradient, dome);
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        var material = LumenRuntimeResources.Own(new Material(shader) { name = "Evening sky" }, dome);
        material.mainTexture = gradient; material.SetTexture("_BaseMap", gradient); material.color = Color.white;
        dome.GetComponent<Renderer>().sharedMaterial = material;
        dome.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dome.GetComponent<Renderer>().receiveShadows = false;
        return dome;
    }

    private static GameObject Box(string name, Vector3 position, Vector3 scale, Material material, bool collision, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
        go.transform.SetParent(parent != null ? parent : root, false);
        if (parent == null) go.transform.position = position; else go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        go.GetComponent<Collider>().enabled = collision;
        if (!collision) go.GetComponent<Renderer>().shadowCastingMode = scale.y > 2f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    private static TextMeshPro Text(Transform parent, string content, Vector3 local, float size, Color color, Vector2 box, FontStyles style)
    {
        var go = new GameObject("Label", typeof(TextMeshPro)); go.transform.SetParent(parent, false); go.transform.localPosition = local;
        var t = go.GetComponent<TextMeshPro>();
        t.text = content; t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = TextAlignmentOptions.Center;
        t.richText = true; t.rectTransform.sizeDelta = box; t.enableAutoSizing = true; t.fontSizeMin = size * .5f; t.fontSizeMax = size;
        return t;
    }

    private static readonly System.Collections.Generic.Dictionary<string, Material> materials = new System.Collections.Generic.Dictionary<string, Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { materials.Clear(); root = null; }

    private static Material Mat(string name, Color color)
    {
        if (materials.TryGetValue(name, out var m) && m != null) return m;
        m = LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color });
        m.SetFloat("_Smoothness", .25f);
        return materials[name] = m;
    }

    private static Material Emissive(string name, Color color, float strength)
    {
        if (materials.TryGetValue(name, out var m) && m != null) return m;
        m = LumenRuntimeResources.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color });
        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * strength);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return materials[name] = m;
    }
}

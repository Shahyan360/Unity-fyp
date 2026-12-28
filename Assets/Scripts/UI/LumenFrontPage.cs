using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Scene-owned presentation over the existing courtyard, host and validated travel service.</summary>
public sealed class LumenFrontPage : MonoBehaviour
{
    private static LumenFrontPage instance;
    public static bool IsOpen => instance != null && instance.menu != null && !instance.exploring;
    private static readonly Color Ink = new Color(.07f, .05f, .14f, .94f);
    private static readonly Color Paper = new Color(.95f, .94f, .88f);
    private readonly string[] destinations = { "cafe", "classroom", "ancient_rome", "museum" };
    private readonly string[] titles = { "CAFÉ", "CLASSROOM", "ANCIENT ROME", "MUSEUM" };
    private readonly string[] names = { "Café", "Classroom", "Ancient Rome", "Museum" };
    private RectTransform tabRow;
    private readonly string[] roles = { "SOCIAL COACH", "VIRTUAL TUTOR", "HISTORICAL GUIDE", "GALLERY GUIDE" };
    private readonly string[] descriptions = {
        "Practise everyday conversation.",
        "Explore science with interactive models.",
        "Discover Roman life and architecture.",
        "Explore art and natural history." };
    private readonly Color[] accents = { new Color(1f,.71f,.28f), new Color(.30f,.72f,1f), new Color(1f,.42f,.35f), new Color(.66f,.52f,1f) };
    private readonly Texture2D[] previews = new Texture2D[4];
    private readonly List<Button> markers = new List<Button>();
    private Canvas canvas, legacy;
    private CanvasGroup legacyGroup;
    private GameObject menu, map, chooser, about, settings, help, account, navigation, footer, reopen, presentationLights, backdrop;
    private StaggeredEntrance entrance;
    private TMP_Text bubbleGreeting;
    private readonly List<RawImage> cardPhotos = new List<RawImage>();
    private static readonly Color Coral = new Color(1f, .52f, .42f);
    private static readonly Color Gold = new Color(1f, .62f, .46f);
    // Linear colour space blends UI in linear light, so glass needs a high alpha to stay dark.
    private static readonly Color Glass = LumenUiStyle.Glass;
    private TMP_Text greeting, accountTab, accountTitle, accountMessage, accountSummary;
    private TMP_InputField nameField, emailField, passwordField;
    private GameObject signedOutGroup, signedInGroup, nameRow;
    private Button submitButton;
    private bool creatingAccount = true, accountBusy;
    private Coroutine pageTransition;
    private readonly List<(Button button, GameObject page)> tabs = new();
    private TMP_Text destinationTitle, destinationDescription, previewCaption;
    private RawImage preview;
    private Image previewFrame;
    private int selected;
    private Camera cameraView;
    private Transform guide;
    private CafeWalkController movement;
    private Behaviour follower;
    private bool movementWasEnabled, followerWasEnabled, exploring, hasExplored, entering;
    private bool legacyWasEnabled, legacyWasInteractable, legacyWasBlocking;
    private Vector3 savedCameraPosition;
    private Quaternion savedCameraRotation;
    private Quaternion savedGuideRotation;
    private float savedFov;
    private Transform drawerParent;
    private WorldVisitControls controls;
    private Coroutine cameraTransition, selectionTransition;

    public static void Install()
    {
        if (FindAnyObjectByType<LumenFrontPage>() == null)
            new GameObject("Lumen cinematic front page").AddComponent<LumenFrontPage>();
    }

    private IEnumerator Start()
    {
        instance = this;
        // Existing installers and controller Start methods own initial placement.
        yield return null;
        yield return null;
        legacy = GameObject.Find("LumenWalkableHubHUD")?.GetComponent<Canvas>();
        if (legacy != null)
        {
            // Unity's missing-component objects use its overloaded null comparison.
            // The C# ?? operator can retain a missing native component in the Editor.
            legacyGroup = legacy.GetComponent<CanvasGroup>();
            if (legacyGroup == null) legacyGroup = legacy.gameObject.AddComponent<CanvasGroup>();
            controls = legacy.GetComponent<WorldVisitControls>();
        }
        cameraView = Camera.main;
        guide = (GameObject.Find("HomeAgent") ?? GameObject.Find("Assistant"))?.transform;
        movement = cameraView != null ? cameraView.GetComponentInParent<CafeWalkController>() : null;
        follower = guide != null ? guide.GetComponent<WalkableGuideFollower>() : null;
        for (int i = 0; i < previews.Length; i++)
            previews[i] = Resources.Load<Texture2D>("DestinationPreviews/" + destinations[i]);
        Build();
        exploring = true;
        ShowMenu();
    }

    private void Build()
    {
        var root = new GameObject("Lumen front page canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        // Colour and light behind everything: a deep scrim on the left for the words,
        // and slow drifting colour fields that lean toward the pointer.
        backdrop = new GameObject("Opening colour field", typeof(RectTransform));
        backdrop.transform.SetParent(root.transform, false);
        Place((RectTransform)backdrop.transform, Vector2.zero, Vector2.one);
        // A light overall dim keeps the 3D hub as atmosphere rather than detail
        // competing with the headline.
        // Neutral shade only: the world keeps its own colours, and the words sit on a
        // quiet graphite fade, as on a product page.
        UiGradients.Layer(backdrop.transform, "Overall dim", Texture2D.whiteTexture, Vector2.zero, Vector2.one, new Color(0f,0f,0f,.16f));
        UiGradients.Layer(backdrop.transform, "Left scrim", UiGradients.Linear(new Color(.03f,.03f,.04f,.92f), new Color(.03f,.03f,.04f,0f), true), new Vector2(0,0), new Vector2(.74f,1), Color.white);
        UiGradients.Layer(backdrop.transform, "Bottom scrim", UiGradients.Linear(new Color(.02f,.02f,.03f,.86f), new Color(.02f,.02f,.03f,0f), false), new Vector2(0,0), new Vector2(1,.40f), Color.white);
        var drift = backdrop.AddComponent<AuroraDrift>();
        // One soft white light that leans toward the pointer, nothing tinted.
        (Color color, Vector2 min, Vector2 max, float speed, float depth)[] fields = {
            (new Color(1f,1f,1f,.07f), new Vector2(-.10f,.40f), new Vector2(.40f,1.10f), .15f, 40f) };
        for (int i = 0; i < fields.Length; i++)
        {
            var field = UiGradients.Layer(backdrop.transform, "Colour field " + i, UiGradients.Glow(Color.white), fields[i].min, fields[i].max, fields[i].color);
            drift.Add(field.rectTransform, fields[i].speed, i * 1.7f, fields[i].depth);
        }

        navigation = Panel(root.transform, "Website navigation", new Vector2(0,.915f), Vector2.one, new Color(0,0,0,0), false);
        navigation.GetComponent<Image>().raycastTarget = false;
        var mark = UiGradients.Layer(navigation.transform, "Brand mark", UiGradients.Glow(new Color(1f,1f,1f,.55f)), new Vector2(.028f,.18f), new Vector2(.052f,.82f), Color.white);
        mark.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        UiGradients.Layer(mark.transform, "Brand mark core", UiGradients.Glow(Color.white), new Vector2(.30f,.30f), new Vector2(1.05f,1.05f), Color.white);
        var brand = Label(navigation.transform, "Embodied AI", new Vector2(.058f,.12f), new Vector2(.24f,.88f), 26);
        brand.fontStyle = FontStyles.Bold; brand.richText = true;

        // Pages start right under the navigation bar.
        menu = Panel(root.transform, "Main menu", new Vector2(.025f,.03f), new Vector2(.975f,.905f), Color.clear, false);
        menu.GetComponent<Image>().raycastTarget = false;
        entrance = menu.AddComponent<StaggeredEntrance>();
        var eyebrowChip = Panel(menu.transform, "Opening eyebrow", new Vector2(.02f,.875f), new Vector2(.02f,.935f), new Color(1f,1f,1f,.08f));
        ((RectTransform)eyebrowChip.transform).pivot = new Vector2(0,.5f);
        var eyebrow = Label(eyebrowChip.transform, "4 worlds  ·  6 guides  ·  Runs on your PC", Vector2.zero, Vector2.one, 14);
        eyebrow.richText = true; eyebrow.characterSpacing = .5f; eyebrow.fontStyle = FontStyles.Normal; eyebrow.color = new Color(1f,1f,1f,.82f);
        LumenUiStyle.FitToContent(eyebrowChip.GetComponent<Image>(), 16f, 6f);
        eyebrowChip.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        entrance.Add(eyebrowChip);
        greeting = Label(menu.transform, Headline(), new Vector2(.02f,.71f), new Vector2(.62f,.86f), 64);
        greeting.fontStyle = FontStyles.Bold; greeting.richText = true; greeting.characterSpacing = -1.5f;
        greeting.enableAutoSizing = true; greeting.fontSizeMin = 38; greeting.fontSizeMax = 64;
        entrance.Add(greeting.gameObject);
        var accentLine = Label(menu.transform, "Ask anything.", new Vector2(.02f,.575f), new Vector2(.62f,.72f), 64);
        accentLine.fontStyle = FontStyles.Bold; accentLine.characterSpacing = -1.5f; accentLine.overflowMode = TextOverflowModes.Overflow;
        // Two-tone headline: the second line in a soft grey rather than a colour.
        accentLine.color = new Color(1f,1f,1f,.64f);
        entrance.Add(accentLine.gameObject);
        var lede = Label(menu.transform, "Explore Ancient Rome, a museum, a classroom and a café. Friendly AI guides talk with you and show you around.", new Vector2(.02f,.44f), new Vector2(.50f,.58f), 18);
        lede.color = new Color(1f,1f,1f,.80f); lede.lineSpacing = 6;
        entrance.Add(lede.gameObject);
        // The two calls to action share a row and take the width of their words.
        var actions = new GameObject("Hero actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        actions.transform.SetParent(menu.transform, false);
        Place((RectTransform)actions.transform, new Vector2(.02f,.345f), new Vector2(.62f,.425f));
        var actionRow = actions.GetComponent<HorizontalLayoutGroup>();
        actionRow.spacing = 14; actionRow.childAlignment = TextAnchor.MiddleLeft;
        actionRow.childControlWidth = actionRow.childControlHeight = true; actionRow.childForceExpandWidth = false; actionRow.childForceExpandHeight = true;
        var meet = Button(actions.transform, "START EXPERIENCE", Vector2.zero, Vector2.one, StartExperience, true);
        LumenUiStyle.StyleButton(meet, true, new Color(.98f,.98f,.98f), 26f);
        var meetLabel = meet.GetComponentInChildren<TMP_Text>(); meetLabel.text = "Start exploring"; meetLabel.fontSize = 18; meetLabel.color = new Color(.11f,.11f,.12f);
        LumenUiStyle.FitToContent(meet, 30f, 0f);
        var find = Button(actions.transform, "CHOOSE ENVIRONMENT", Vector2.zero, Vector2.one, () => ShowMap(false));
        LumenUiStyle.StyleButton(find, false, null, 26f, new Color(1f,1f,1f,.16f));
        var findLabel = find.GetComponentInChildren<TMP_Text>(); findLabel.text = "Choose a place  ›"; findLabel.fontSize = 18; findLabel.color = Color.white;
        find.gameObject.AddComponent<HoverLift>().rise = 3f;
        LumenUiStyle.FitToContent(find, 30f, 0f);
        entrance.Add(actions);

        // Adam says hello from beside his shoulder; selecting the bubble starts the visit.
        var bubble = Button(menu.transform, "Guide greeting", new Vector2(.745f,.60f), new Vector2(.985f,.79f), StartExperience);
        LumenUiStyle.StyleButton(bubble, false, null, 22f, new Color(1f,1f,1f,.97f));
        var bubbleLabel = bubble.GetComponentInChildren<TMP_Text>();
        bubbleLabel.richText = true; bubbleLabel.alignment = TextAlignmentOptions.MidlineLeft; bubbleLabel.margin = new Vector4(8,0,6,0);
        bubbleLabel.text = "<size=72%><color=#6E6E73><b>Adam  ·  Your guide</b></color></size>\n<color=#1D1D1F>Hi! I'm Adam. Where shall we go first?</color>";
        bubbleLabel.color = Color.white; bubbleLabel.fontSize = 19;
        bubbleGreeting = bubbleLabel;
        var tail = UiGradients.Layer(bubble.transform, "Bubble tail", Texture2D.whiteTexture, new Vector2(.08f,-.10f), new Vector2(.14f,.06f), new Color(1f,1f,1f,.97f));
        tail.rectTransform.localRotation = Quaternion.Euler(0,0,45);
        tail.transform.SetAsFirstSibling();
        bubble.gameObject.AddComponent<TypedLine>();
        bubble.gameObject.AddComponent<HoverLift>().rise = 4f;
        entrance.Add(bubble.gameObject);

        var placesLabel = Label(menu.transform, "Pick a place", new Vector2(.02f,.268f), new Vector2(.40f,.31f), 17);
        placesLabel.characterSpacing = 0; placesLabel.fontStyle = FontStyles.Bold; placesLabel.color = new Color(1f,1f,1f,.92f);
        entrance.Add(placesLabel.gameObject);
        string[] tags = { "Practise", "Science", "History", "Art & objects" };
        string[] blurbs = { "Order a drink, chat, rehearse", "3D models you can explore", "The Forum, market and arena", "Paintings, fossils, artefacts" };
        for (int i = 0; i < destinations.Length; i++)
        {
            int destination = i;
            float left = .02f + i * .2425f;
            var card = Button(menu.transform, "Destination " + destinations[i], new Vector2(left,0), new Vector2(left+.2275f,.255f), () => Travel(destination));
            LumenUiStyle.StyleButton(card, false, null, 18f, new Color(.08f,.08f,.09f,.96f));
            card.GetComponentInChildren<TMP_Text>().text = "";
            var art = new GameObject("Card art", typeof(RectTransform), typeof(RectMask2D));
            art.transform.SetParent(card.transform, false);
            Place((RectTransform)art.transform, new Vector2(.012f,.02f), new Vector2(.988f,.98f));
            art.GetComponent<RectMask2D>().softness = new Vector2Int(2,2);
            var photo = UiGradients.Layer(art.transform, "Preview", previews[i], Vector2.zero, Vector2.one, previews[i] != null ? Color.white : accents[i] * .5f);
            cardPhotos.Add(photo);
            UiGradients.Layer(art.transform, "Card shade", UiGradients.Linear(new Color(.02f,.02f,.03f,.94f), new Color(.02f,.02f,.03f,0f), false), Vector2.zero, new Vector2(1,.78f), Color.white);
            // Shade the top edge too, so the tag reads over any photo.
            UiGradients.Layer(art.transform, "Card top shade", UiGradients.Linear(new Color(.02f,.02f,.03f,0f), new Color(.02f,.02f,.03f,.70f), false), new Vector2(0,.66f), Vector2.one, Color.white);
            var glow = UiGradients.Layer(card.transform, "Hover glow", UiGradients.Linear(new Color(1f,1f,1f,0f), new Color(1f,1f,1f,.16f), false), new Vector2(0,0), new Vector2(1,.55f), new Color(1,1,1,0));
            var tag = Label(card.transform, tags[i], new Vector2(.06f,.80f), new Vector2(.94f,.94f), 13);
            tag.fontStyle = FontStyles.Bold; tag.characterSpacing = .5f; tag.color = new Color(1f,1f,1f,.74f);
            var title = Label(card.transform, names[i] + "  <color=#FFFFFF99>›</color>", new Vector2(.06f,.28f), new Vector2(.94f,.50f), 25);
            title.fontStyle = FontStyles.Bold; title.richText = true;
            var line = Label(card.transform, blurbs[i], new Vector2(.06f,.08f), new Vector2(.94f,.28f), 14);
            line.color = new Color(1f,1f,1f,.76f);
            var lift = card.gameObject.AddComponent<HoverLift>(); lift.glow = glow;
            entrance.Add(card.gameObject);
        }
        footer = Panel(root.transform, "Website footer", new Vector2(.86f,.93f), new Vector2(.86f,.93f), new Color(0,0,0,0), false);
        footer.GetComponent<Image>().raycastTarget = false;
        // Tall enough for the label at the largest text size on a 1024-pixel screen.
        // A plain text link on the "Pick a place" line: what the project is, one click away.
        var aboutLink = Button(menu.transform, "About Embodied AI", new Vector2(.66f,.256f), new Vector2(.98f,.322f), ShowAbout);
        // A compact dark pill, so it stays readable wherever the guide happens to stand behind it.
        LumenUiStyle.StyleButton(aboutLink, false, null, 18f, LumenUiStyle.Chip);
        var aboutLabel = aboutLink.GetComponentInChildren<TMP_Text>(); aboutLabel.text = "What is Embodied AI?  ›"; aboutLabel.fontSize = 15; aboutLabel.margin = Vector4.zero;
        aboutLabel.alignment = TextAlignmentOptions.Center; aboutLabel.fontStyle = FontStyles.Bold; aboutLabel.color = Color.white;
        var aboutRect = (RectTransform)aboutLink.transform;
        aboutRect.anchorMin = aboutRect.anchorMax = new Vector2(.98f,.289f); aboutRect.pivot = new Vector2(1f,.5f); aboutRect.anchoredPosition = Vector2.zero;
        LumenUiStyle.FitToContent(aboutLink, 18f, 8f);
        var aboutFit = aboutLink.gameObject.AddComponent<ContentSizeFitter>();
        aboutFit.horizontalFit = aboutFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        aboutLink.gameObject.AddComponent<HoverLift>().rise = 2f;

        map = Panel(root.transform, "World atlas", new Vector2(.025f,.09f), new Vector2(.975f,.905f), Ink);
        Label(map.transform, "The world at your own pace", new Vector2(.035f,.87f), new Vector2(.80f,.97f), 32).fontStyle = FontStyles.Bold;
        Label(map.transform, "Choose a place. Meet your companion. Follow your curiosity.", new Vector2(.035f,.80f), new Vector2(.85f,.88f), 16);
        Button(map.transform, "BACK", new Vector2(.86f,.90f), new Vector2(.965f,.97f), ShowMenu).GetComponentInChildren<TMP_Text>().text = "Back";
        var sea = Panel(map.transform, "Atlas ocean", new Vector2(.025f,.075f), new Vector2(.65f,.78f), new Color(.065f,.16f,.20f));
        var terrainObject = new GameObject("Illustrated regions", typeof(RectTransform), typeof(LumenAtlasTerrain));
        terrainObject.transform.SetParent(sea.transform, false);
        Place((RectTransform)terrainObject.transform, Vector2.zero, Vector2.one);
        terrainObject.GetComponent<LumenAtlasTerrain>().raycastTarget = false;
        for (int i = 0; i < destinations.Length; i++)
        {
            int destination = i;
            // A name pill just below each island's coast, sized to its name.
            Vector2 p = LumenAtlasTerrain.LabelPoint(i);
            var marker = Button(sea.transform, titles[i], p, p, () => SelectDestination(destination));
            var markerLabel = marker.GetComponentInChildren<TMP_Text>();
            markerLabel.fontStyle = FontStyles.Bold; markerLabel.characterSpacing = 4; markerLabel.fontSize = 14;
            LumenUiStyle.FitToContent(marker, 14f, 6f);
            var markerFit = marker.gameObject.AddComponent<ContentSizeFitter>();
            markerFit.horizontalFit = markerFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            markers.Add(marker);
        }
        Label(sea.transform, "N\n│", new Vector2(.91f,.78f), new Vector2(.98f,.95f), 18).alignment = TextAlignmentOptions.Center;
        var atlasCaption = Label(sea.transform, "FOUR PLACES TO EXPLORE", new Vector2(.035f,.012f), new Vector2(.92f,.088f), 12);
        atlasCaption.color = LumenUiStyle.Mute; atlasCaption.characterSpacing = 5; atlasCaption.fontStyle = FontStyles.Bold;
        destinationTitle = Label(map.transform, "", new Vector2(.69f,.68f), new Vector2(.96f,.77f), 25);
        var image = new GameObject("Environment preview", typeof(RectTransform), typeof(RawImage));
        image.transform.SetParent(map.transform, false);
        Place((RectTransform)image.transform, new Vector2(.69f,.43f), new Vector2(.965f,.66f));
        preview = image.GetComponent<RawImage>(); preview.raycastTarget = false;
        previewFrame = Panel(image.transform, "Preview tint", Vector2.zero, Vector2.one, Color.clear).GetComponent<Image>();
        previewFrame.raycastTarget = false;
        previewCaption = Label(map.transform, "", new Vector2(.69f,.36f), new Vector2(.965f,.42f), 13);
        destinationDescription = Label(map.transform, "", new Vector2(.69f,.20f), new Vector2(.965f,.35f), 17);
        Button(map.transform, "ENTER ENVIRONMENT", new Vector2(.69f,.085f), new Vector2(.965f,.175f), EnterSelected)
            .GetComponentInChildren<TMP_Text>().text = "Explore";
        chooser = Panel(root.transform, "Choose environment", new Vector2(.025f,.09f), new Vector2(.975f,.905f), Ink);
        var chooserTitle = Label(chooser.transform, "Where shall we begin?", new Vector2(.04f,.80f), new Vector2(.82f,.96f), 34);
        chooserTitle.fontStyle = FontStyles.Bold;
        Button(chooser.transform, "BACK", new Vector2(.86f,.85f), new Vector2(.96f,.95f), ShowMenu).GetComponentInChildren<TMP_Text>().text = "Back";
        for (int i = 0; i < destinations.Length; i++)
        {
            int destination = i;
            float left = .035f + (i % 2) * .47f;
            float bottom = i < 2 ? .44f : .065f;
            var card = Panel(chooser.transform, titles[i], new Vector2(left,bottom), new Vector2(left+.45f,bottom+.34f), new Color(.10f,.10f,.11f,.96f));
            card.AddComponent<HoverLift>().rise = 3f;
            var photo = new GameObject("Scene preview", typeof(RectTransform), typeof(RawImage));
            photo.transform.SetParent(card.transform, false);
            Place((RectTransform)photo.transform, new Vector2(.035f,.12f), new Vector2(.39f,.88f));
            photo.GetComponent<RawImage>().texture = previews[i];
            photo.GetComponent<RawImage>().color = previews[i] != null ? Color.white : accents[i] * .5f;
            photo.GetComponent<RawImage>().raycastTarget = false;
            if(previews[i]==null)
                Label(photo.transform,"SCENE PREVIEW PENDING",new Vector2(.07f,.1f),new Vector2(.93f,.9f),14).alignment=TextAlignmentOptions.Center;
            var role = Label(card.transform, roles[i], new Vector2(.43f,.79f), new Vector2(.94f,.92f), 12);
            role.color = new Color(1f,1f,1f,.62f); role.fontStyle = FontStyles.Bold; role.characterSpacing = 1;
            Label(card.transform, titles[i], new Vector2(.43f,.61f), new Vector2(.94f,.79f), 24).fontStyle = FontStyles.Bold;
            Label(card.transform, descriptions[i], new Vector2(.43f,.29f), new Vector2(.94f,.61f), 15).color = new Color(1f,1f,1f,.76f);
            var explore = Button(card.transform, "EXPLORE DESTINATION", new Vector2(.43f,.06f), new Vector2(.95f,.27f), () => Travel(destination));
            LumenUiStyle.StyleButton(explore, false, null, 14f, new Color(1f,1f,1f,.16f));
            var exploreLabel = explore.GetComponentInChildren<TMP_Text>();
            exploreLabel.text = "Explore  ›"; exploreLabel.color = Color.white; exploreLabel.fontStyle = FontStyles.Bold;
        }
        about = Panel(root.transform, "About Embodied AI", new Vector2(.13f,.10f), new Vector2(.87f,.88f), Ink);
        Label(about.transform, "EMBODIED AI", new Vector2(.07f,.80f), new Vector2(.93f,.94f), 32);
        Label(about.transform, "A Multi-Scenario 3D Virtual Assistant with Intelligent Interaction and Environmental Navigation.", new Vector2(.07f,.63f), new Vector2(.93f,.79f), 22);
        ScrollableText(about.transform, "Learn by walking around and asking. In every world a 3D guide listens, answers out loud with a moving face and hands, and shows you around. Type or speak, whichever you prefer.\n\nCLASSROOM  ·  A tutor explains science with 3D models you can turn and explore.\n\nMUSEUM  ·  A curator tells the stories behind paintings, fossils and artefacts.\n\nANCIENT ROME  ·  Walk the Forum, market and arena with a citizen guide. Residents answer in character.\n\nCAFÉ  ·  Order from the menu, chat with the barista and guests, and rehearse everyday conversations in Practice.\n\nEach world has a short list of things to do, so you always know what to try next.\n\nPRIVATE BY DESIGN  ·  Replies are written by a language model running on this PC. Your account and progress stay here too.", new Vector2(.07f,.23f), new Vector2(.93f,.62f), 18);
        Button(about.transform, "BACK", new Vector2(.07f,.07f), new Vector2(.30f,.17f), ShowMenu).GetComponentInChildren<TMP_Text>().text = "Back";
        settings = Panel(root.transform, "Settings backdrop", new Vector2(0,.075f), new Vector2(1,.915f), Ink, false);
        Label(settings.transform, "Make yourself\ncomfortable", new Vector2(.64f,.63f), new Vector2(.95f,.85f), 34).fontStyle = FontStyles.Bold;
        Label(settings.transform, "Display, sound and accessibility preferences are shared across all your visits.", new Vector2(.64f,.43f), new Vector2(.94f,.61f), 18);
        Button(settings.transform, "BACK", new Vector2(.64f,.14f), new Vector2(.94f,.22f), ShowMenu).GetComponentInChildren<TMP_Text>().text = "Back";
        help = Panel(root.transform, "How to explore", new Vector2(.07f,.11f), new Vector2(.93f,.88f), Ink);
        Label(help.transform, "Make yourself at home", new Vector2(.06f,.79f), new Vector2(.94f,.94f), 33);
        string[] steps = { "01  Choose a place", "02  Ask your guide", "03  Look a little closer" };
        string[] detail = {
            "Enter the classroom, museum, Ancient Rome or café. Each place has a guide and objects to discover.",
            "Open Chat to type. For speech, switch on the microphone or hold V. You can always use text.",
            "Use WASD to walk. Right-click for mouse look and press Esc to release it. Look at an exhibit and press E, or choose Talk above a person." };
        for (int i = 0; i < steps.Length; i++)
        {
            float top = .75f - i * .20f;
            Label(help.transform, steps[i], new Vector2(.06f,top-.065f), new Vector2(.94f,top), 22).color = Color.white;
            Label(help.transform, detail[i], new Vector2(.06f,top-.18f), new Vector2(.94f,top-.07f), 18);
        }
        Label(help.transform, "Settings includes movement keys, sound, text size and reduced motion. Worlds returns you to the courtyard.", new Vector2(.06f,.055f), new Vector2(.94f,.15f), 17);
        BuildAccount(root.transform);
        AddTab("Explore", .24f, .10f, menu, ShowMenu);
        AddTab("Destinations", .35f, .13f, chooser, () => ShowMap(false));
        AddTab("Atlas", .49f, .09f, map, () => ShowMap(true));
        AddTab("How to use", .59f, .11f, help, () => ShowOnly(help));
        AddTab("Settings", .71f, .10f, settings, OpenSettings);
        AddTab("Account", .83f, .145f, account, ShowAccount);
        accountTab = tabs[tabs.Count - 1].button.GetComponentInChildren<TMP_Text>();
        LumenAccount.Changed += RefreshAccount;
        RefreshAccount();
        LumenAccount.Refresh();
        reopen = Button(root.transform, "EXPLORE", new Vector2(.83f,.94f), new Vector2(.975f,.99f), ShowMenu).gameObject;
        reopen.name = "Open front page";
        presentationLights = new GameObject("Front page portrait lighting");
        presentationLights.transform.SetParent(transform, false);
        AddPortraitLight("Warm key", new Vector3(-2f,2.6f,-2f), new Color(1,.86f,.70f), 2.6f);
        AddPortraitLight("Cool rim", new Vector3(1.6f,2.2f,1f), new Color(.55f,.77f,1), 2f);
    }

    private void AddTab(string label, float left, float width, GameObject page, UnityEngine.Events.UnityAction action)
    {
        // Tabs share one right-aligned row and take the width of their words.
        if (tabRow == null)
        {
            var row = new GameObject("Navigation tabs", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            row.transform.SetParent(navigation.transform, false);
            tabRow = (RectTransform)row.transform;
            Place(tabRow, new Vector2(.975f,.14f), new Vector2(.975f,.86f));
            tabRow.pivot = new Vector2(1f,.5f);
            row.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            LumenUiStyle.Surface(row.GetComponent<Image>(), new Color(.07f,.07f,.08f,.62f), 22f);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(6,6,5,5);
            layout.spacing = 4; layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = false; layout.childForceExpandHeight = true;
        }
        var tab = Button(tabRow, "Navigate " + label, Vector2.zero, Vector2.one, action);
        tab.GetComponentInChildren<TMP_Text>().text = label;
        LumenUiStyle.FitToContent(tab, 18f, 0f, 64f);
        // Website-style tabs: quiet text, with a soft coral pill behind the page that is open.
        LumenUiStyle.Surface(tab.GetComponent<Image>(), new Color(1f,1f,1f,0f), 18f, false);
        tabs.Add((tab, page));
    }

    private void AddPortraitLight(string label, Vector3 offset, Color color, float intensity)
    {
        if (guide == null) return;
        var go = new GameObject(label); go.transform.SetParent(presentationLights.transform, false);
        go.transform.localPosition = offset;
        var light = go.AddComponent<Light>(); light.type = LightType.Point;
        light.color = color; light.intensity = intensity; light.range = 6f;
        light.shadows = LightShadows.None; // Reuse the garden's directional soft shadow.
    }

    public void ShowMenu()
    {
        if (exploring)
        {
            CaptureVisit();
            exploring = false;
            if (movement != null) movement.enabled = false;
            if (follower != null) follower.enabled = false;
            SetLegacy(false);
            presentationLights.SetActive(true);
            if (guide != null)
            {
                presentationLights.transform.position=guide.position;
                guide.rotation = Quaternion.LookRotation(new Vector3(-.2f, 0f, -1f));
                var animator = guide.GetComponent<AgentAnimator>();
                animator?.ApplyEmotion("friendly");
                if (!LumenAccessibility.ReducedMotion) animator?.PlayAction(hasExplored ? "nod" : "gesture");
                if (cameraView != null)
                {
                    Vector3 eye = guide.position + new Vector3(-1.36f,1.42f,-3.70f);
                    Quaternion angle = Quaternion.LookRotation(guide.position + new Vector3(-1.24f,1.07f,0) - eye);
                    MoveCamera(eye, angle, 47f, false);
                }
            }
        }
        ShowOnly(menu);
        LumenAccessibility.MenuOpen = true;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    private void CaptureVisit()
    {
        if (cameraView != null) { savedCameraPosition=cameraView.transform.position; savedCameraRotation=cameraView.transform.rotation; savedFov=cameraView.fieldOfView; }
        movementWasEnabled = movement != null && movement.enabled;
        followerWasEnabled = follower != null && follower.enabled;
        if(guide!=null)savedGuideRotation=guide.rotation;
        if (legacy != null) { legacyWasEnabled=legacy.enabled; legacyWasInteractable=legacyGroup.interactable; legacyWasBlocking=legacyGroup.blocksRaycasts; }
    }

    public void StartExperience()
    {
        if (exploring || entering) return;
        entering = true;
        ShowOnly(null);
        presentationLights.SetActive(false);
        MoveCamera(savedCameraPosition, savedCameraRotation, savedFov, true);
    }

    private void FinishEntry()
    {
        exploring = hasExplored = true;
        entering = false;
        SetLegacy(true);
        // The courtyard HUD carries its own Menu button in its top-right group; this one is the fallback.
        reopen.SetActive(GameObject.Find("OpenFrontPageMenu") == null);
        LumenAccessibility.MenuOpen = false;
        if (movement != null) movement.enabled = movementWasEnabled;
        if (follower != null) follower.enabled = followerWasEnabled;
        if (guide != null) guide.rotation = savedGuideRotation;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void MoveCamera(Vector3 position, Quaternion rotation, float fov, bool enter)
    {
        if (cameraTransition != null) StopCoroutine(cameraTransition);
        if (cameraView == null) { if (enter) FinishEntry(); return; }
        cameraTransition = StartCoroutine(BlendCamera(position, rotation, fov, enter));
    }

    private IEnumerator BlendCamera(Vector3 position, Quaternion rotation, float fov, bool enter)
    {
        Vector3 start=cameraView.transform.position; Quaternion angle=cameraView.transform.rotation; float initialFov=cameraView.fieldOfView;
        float duration=LumenAccessibility.ReducedMotion?0f:.55f;
        for(float elapsed=0;elapsed<duration;elapsed+=Time.unscaledDeltaTime)
        {
            float t=Mathf.SmoothStep(0,1,elapsed/duration);
            cameraView.transform.SetPositionAndRotation(Vector3.Lerp(start,position,t),Quaternion.Slerp(angle,rotation,t));
            cameraView.fieldOfView=Mathf.Lerp(initialFov,fov,t); yield return null;
        }
        cameraView.transform.SetPositionAndRotation(position,rotation); cameraView.fieldOfView=fov;
        cameraTransition=null; if(enter)FinishEntry();
    }

    public void ShowMap(bool atlas) { ShowOnly(atlas ? map : chooser); if(atlas)SelectDestination(selected); }
    public void SelectDestination(int index)
    {
        if (index < 0 || index >= destinations.Length) return;
        selected=index; destinationTitle.text=titles[index]; destinationTitle.color=Color.white;
        destinationDescription.text=descriptions[index]; preview.texture=previews[index];
        preview.color=previews[index]!=null?Color.white:accents[index]*.45f;
        previewCaption.text=previews[index]!=null?"Destination preview":"Preview unavailable";
        // Crop to fill the preview window while preserving the image proportions.
        Canvas.ForceUpdateCanvases();
        if(previews[index]!=null)
        {
            float source=(float)previews[index].width/previews[index].height;
            float target=preview.rectTransform.rect.width/Mathf.Max(1,preview.rectTransform.rect.height);
            preview.uvRect=source>target?new Rect((1-target/source)*.5f,0,target/source,1):new Rect(0,(1-source/target)*.5f,1,source/target);
        }
        for(int i=0;i<markers.Count;i++)
        {
            // The chosen place's pill fills with its colour; the others stay dark glass.
            LumenUiStyle.StyleButton(markers[i],i==index,new Color(.96f,.96f,.97f),12f,LumenUiStyle.Chip);
            markers[i].GetComponentInChildren<TMP_Text>().text=titles[i];
        }
        if(selectionTransition!=null)StopCoroutine(selectionTransition);
        selectionTransition=StartCoroutine(SelectionFeedback());
    }
    private IEnumerator SelectionFeedback()
    {
        for(float t=0;t<.3f&&!LumenAccessibility.ReducedMotion;t+=Time.unscaledDeltaTime)
        { previewFrame.color=new Color(accents[selected].r,accents[selected].g,accents[selected].b,.22f*(1-t/.3f)); yield return null; }
        previewFrame.color=Color.clear; selectionTransition=null;
    }
    private void EnterSelected() => Travel(selected);

    private void Travel(int destination)
    {
        var result=ScenarioTransitionService.RequestTravel(destinations[destination]);
        if(!result.accepted)destinationDescription.text=result.reason;
    }
    private void ShowAbout() => ShowOnly(about);
    private void OpenSettings()
    {
        ShowOnly(settings);
        if(controls==null||controls.SettingsPanel==null)return;
        var drawer=controls.SettingsPanel;
        drawerParent=drawer.transform.parent;
        drawer.transform.SetParent(canvas.transform,false);
        controls.ShowSettings();
        Focus(drawer);
    }
    private void CloseSettings()
    {
        if(drawerParent==null||controls==null)return;
        controls.SettingsPanel.SetActive(false);
        controls.SettingsPanel.transform.SetParent(drawerParent,false); drawerParent=null;
    }
    private void ShowOnly(GameObject page)
    {
        CloseSettings();
        foreach(var item in new[]{menu,map,chooser,about,settings,help,account}) item.SetActive(item==page);
        if(page!=null){if(pageTransition!=null)StopCoroutine(pageTransition);pageTransition=StartCoroutine(Reveal(page));}
        reopen.SetActive(false);
        navigation.SetActive(page != null);
        footer.SetActive(page != null);
        if (backdrop != null) backdrop.SetActive(page != null);
        if (page == menu)
        {
            entrance?.Play();
            foreach (var photo in cardPhotos) UiGradients.Fill(photo);
            if (bubbleGreeting != null) bubbleGreeting.GetComponentInParent<TypedLine>()?.Play(bubbleGreeting, .45f, 38f, true);
        }
        foreach (var tab in tabs)
        {
            bool open = tab.page == page;
            tab.button.GetComponent<Image>().color = open ? new Color(1f,1f,1f,.18f) : new Color(1f,1f,1f,0f);
            var tabLabel = tab.button.GetComponentInChildren<TMP_Text>();
            tabLabel.color = open ? Paper : LumenUiStyle.Mute;
            tabLabel.fontStyle = open ? FontStyles.Bold : FontStyles.Normal;
        }
        LumenAccessibility.MenuOpen=true;
        if(page!=null)Focus(page);
    }
    private static void Focus(GameObject page)
    {
        var first=page.GetComponentInChildren<Button>();
        EventSystem.current?.SetSelectedGameObject(first!=null?first.gameObject:null);
    }
    /// <summary>Returns from the courtyard to the main menu (used by the courtyard HUD's Menu button).</summary>
    public static void Reopen()
    {
        if (instance != null && instance.exploring && !instance.entering) instance.ShowMenu();
    }
    public static bool HandleEscape()
    {
        if(!IsOpen)return false;
        if(instance.entering)return true;
        if(instance.menu.activeSelf) { if(instance.hasExplored)instance.StartExperience(); }
        else instance.ShowMenu();
        return true;
    }
    private void SetLegacy(bool active)
    {
        if(legacy==null)return;
        legacy.enabled=active&&legacyWasEnabled;
        legacyGroup.interactable=active&&legacyWasInteractable;
        legacyGroup.blocksRaycasts=active&&legacyWasBlocking;
    }
    private void OnDestroy()
    {
        if(instance!=this)return;
        instance=null; LumenAccessibility.MenuOpen=false; LumenAccount.Changed -= RefreshAccount;
    }
    private string Headline() => LumenAccount.SignedIn && !string.IsNullOrWhiteSpace(LumenAccount.FirstName)
        ? "Welcome back, " + LumenAccount.FirstName + "."
        : "Step inside.";

    private IEnumerator Reveal(GameObject page)
    {
        var group=page.GetComponent<CanvasGroup>();if(group==null)group=page.AddComponent<CanvasGroup>();
        var rect=(RectTransform)page.transform;Vector2 min=rect.offsetMin,max=rect.offsetMax;
        float duration=LumenAccessibility.ReducedMotion?0f:.32f;
        for(float t=0;t<duration;t+=Time.unscaledDeltaTime)
        {
            float k=1-Mathf.Pow(1-t/duration,3);
            group.alpha=k;var lift=new Vector2(0,(1-k)*-18f);rect.offsetMin=min+lift;rect.offsetMax=max+lift;yield return null;
        }
        group.alpha=1;rect.offsetMin=min;rect.offsetMax=max;pageTransition=null;
    }

    private void BuildAccount(Transform root)
    {
        account = Panel(root, "Your Lumen account", new Vector2(.30f,.11f), new Vector2(.70f,.885f), Glass);
        var eyebrow = Label(account.transform, "Your account  ·  Stored on this PC", new Vector2(.08f,.90f), new Vector2(.92f,.965f), 13);
        eyebrow.color = new Color(1f,1f,1f,.62f); eyebrow.characterSpacing = .5f; eyebrow.fontStyle = FontStyles.Bold;
        accountTitle = Label(account.transform, "", new Vector2(.08f,.80f), new Vector2(.92f,.90f), 30);
        Button(account.transform, "BACK", new Vector2(.74f,.905f), new Vector2(.92f,.965f), ShowMenu).GetComponentInChildren<TMP_Text>().text = "Back";

        signedOutGroup = new GameObject("Signed out", typeof(RectTransform)); signedOutGroup.transform.SetParent(account.transform, false);
        Place((RectTransform)signedOutGroup.transform, Vector2.zero, Vector2.one);
        var intro = Label(signedOutGroup.transform, "Your guides will greet you by name, and your visits and discoveries are saved. Optional — you can always explore without one.", new Vector2(.08f,.68f), new Vector2(.92f,.80f), 15);
        intro.color = new Color(1f,1f,1f,.76f);
        nameRow = new GameObject("Name row", typeof(RectTransform)); nameRow.transform.SetParent(signedOutGroup.transform, false);
        Place((RectTransform)nameRow.transform, new Vector2(.08f,.56f), new Vector2(.92f,.655f));
        nameField = Field(nameRow.transform, "What should we call you?", false, Vector2.zero, Vector2.one);
        emailField = Field(signedOutGroup.transform, "Email", false, new Vector2(.08f,.445f), new Vector2(.92f,.54f));
        emailField.contentType = TMP_InputField.ContentType.EmailAddress;
        passwordField = Field(signedOutGroup.transform, "Password (8+ characters, not only letters)", true, new Vector2(.08f,.33f), new Vector2(.92f,.425f));
        passwordField.onSubmit.AddListener(_ => SubmitAccount());
        submitButton = Button(signedOutGroup.transform, "Submit account", new Vector2(.08f,.20f), new Vector2(.92f,.30f), SubmitAccount, true);
        accountMessage = Label(signedOutGroup.transform, "", new Vector2(.08f,.12f), new Vector2(.92f,.195f), 14);
        accountMessage.alignment = TextAlignmentOptions.Center;
        var toggle = Button(signedOutGroup.transform, "Switch account mode", new Vector2(.08f,.035f), new Vector2(.92f,.115f), () => { creatingAccount = !creatingAccount; accountMessage.text = ""; RefreshAccount(); });
        toggle.GetComponent<Image>().color = new Color(1,1,1,0);

        signedInGroup = new GameObject("Signed in", typeof(RectTransform)); signedInGroup.transform.SetParent(account.transform, false);
        Place((RectTransform)signedInGroup.transform, Vector2.zero, Vector2.one);
        accountSummary = Label(signedInGroup.transform, "", new Vector2(.08f,.30f), new Vector2(.92f,.78f), 18);
        accountSummary.richText = true; accountSummary.alignment = TextAlignmentOptions.TopLeft; accountSummary.lineSpacing = 12;
        Button(signedInGroup.transform, "Continue exploring", new Vector2(.08f,.16f), new Vector2(.92f,.26f), ShowMenu, true).GetComponentInChildren<TMP_Text>().text = "Continue exploring  →";
        Button(signedInGroup.transform, "Sign out", new Vector2(.08f,.045f), new Vector2(.92f,.135f), () => { LumenAccount.SignOut(); creatingAccount = false; passwordField.text = ""; accountMessage.text = "<color=#9AA3AD>You are signed out. Sign in again any time.</color>"; RefreshAccount(); ShowAccount(); });
    }

    private void ShowAccount()
    {
        ShowOnly(account);
        if (LumenAccount.SignedIn) LumenAccount.Refresh();
        else EventSystem.current?.SetSelectedGameObject(creatingAccount ? nameField.gameObject : emailField.gameObject);
    }

    private void SubmitAccount()
    {
        if (accountBusy || LumenAccount.SignedIn) return;
        string email = emailField.text.Trim(), password = passwordField.text, name = nameField.text.Trim();
        if (creatingAccount && name.Length == 0) { accountMessage.text = "<color=#FFB4A6>Tell us what to call you.</color>"; return; }
        if (email.Length == 0 || password.Length == 0) { accountMessage.text = "<color=#FFB4A6>Enter your email and password.</color>"; return; }
        accountBusy = true; submitButton.interactable = false;
        accountMessage.text = creatingAccount ? "Creating your account…" : "Signing in…";
        void Done(bool ok, string message)
        {
            accountBusy = false; if (submitButton != null) submitButton.interactable = true;
            if (accountMessage == null) return;
            accountMessage.text = ok ? "<color=#9BE3BD>" + message + "</color>" : "<color=#FFB4A6>" + message + "</color>";
            if (ok) { passwordField.text = ""; RefreshAccount(); }
        }
        if (creatingAccount) LumenAccount.SignUp(name, email, password, Done);
        else LumenAccount.SignIn(email, password, Done);
    }

    private void RefreshAccount()
    {
        if (account == null) return;
        bool signedIn = LumenAccount.SignedIn;
        if (greeting != null) greeting.text = Headline();
        if (accountTab != null) accountTab.text = signedIn ? LumenAccount.FirstName : "Sign in";
        signedOutGroup.SetActive(!signedIn); signedInGroup.SetActive(signedIn);
        accountMessage.richText = true;
        if (!signedIn)
        {
            accountTitle.text = creatingAccount ? "Create your account" : "Welcome back";
            nameRow.SetActive(creatingAccount);
            if (passwordField.placeholder is TMP_Text hint) hint.text = creatingAccount ? "Password (8+ characters, not only letters)" : "Password";
            submitButton.GetComponentInChildren<TMP_Text>().text = creatingAccount ? "Create account" : "Sign in";
            var toggle = signedOutGroup.transform.Find("Switch account mode")?.GetComponentInChildren<TMP_Text>();
            if (toggle != null) toggle.text = creatingAccount ? "Already have an account? <u>Sign in</u>" : "New here? <u>Create an account</u>";
            if (toggle != null) toggle.richText = true;
            return;
        }
        accountTitle.text = "Hello, " + LumenAccount.FirstName;
        var progress = LumenAccount.LatestProgress;
        string stats = progress == null ? "<color=#9AA3AD>Loading your progress…</color>"
            : "<color=#F5C773><b>" + Mathf.Min(4, Count(progress.worlds_visited)) + "/4</b></color>  worlds explored\n" +
              "<color=#F5C773><b>" + progress.total_conversations + "</b></color>  conversations\n" +
              "<color=#F5C773><b>" + progress.discovery_count + "</b></color>  discoveries\n" +
              "<color=#F5C773><b>" + progress.streak_days + "</b></color>  day streak" +
              (Count(progress.worlds_visited) == 0
                  ? "\n\n<size=15><color=#9AA3AD>Step through any doorway and talk to its guide. Your visits, conversations and discoveries will appear here.</color></size>"
                  : "\n\n<size=15><color=#9AA3AD>Saved after every visit, so you can pick up where you left off.</color></size>");
        accountSummary.text = "<size=15><color=#9AA3AD>" + LumenAccount.Email + "</color></size>\n\n" + stats;
    }

    private static int Count(string[] worlds)
    {
        int n = 0;
        if (worlds != null) foreach (var w in worlds) if (w != "general_assistant") n++;
        return n;
    }

    private TMP_InputField Field(Transform parent, string placeholder, bool secret, Vector2 min, Vector2 max)
    {
        var box = Panel(parent, placeholder, min, max, new Color(0f,0f,0f,.35f));
        var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        area.transform.SetParent(box.transform, false);
        Place((RectTransform)area.transform, new Vector2(.04f,0), new Vector2(.96f,1));
        var hint = Label(area.transform, placeholder, Vector2.zero, Vector2.one, 16);
        hint.color = new Color(1,1,1,.35f); hint.fontStyle = FontStyles.Italic;
        var text = Label(area.transform, "", Vector2.zero, Vector2.one, 16);
        text.overflowMode = TextOverflowModes.Overflow; text.textWrappingMode = TextWrappingModes.NoWrap;
        var input = box.AddComponent<TMP_InputField>();
        input.targetGraphic = box.GetComponent<Image>();
        input.textViewport = (RectTransform)area.transform;
        input.textComponent = text; input.placeholder = hint;
        input.fontAsset = TMP_Settings.defaultFontAsset; input.pointSize = 16;
        input.characterLimit = secret ? 128 : 120;
        input.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        input.caretColor = Color.white; input.selectionColor = new Color(1f,1f,1f,.25f);
        input.customCaretColor = true;
        return input;
    }

    private GameObject Panel(Transform parent,string name,Vector2 min,Vector2 max,Color color,bool round=true)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
        Place((RectTransform)go.transform,min,max); var image=go.GetComponent<Image>();image.color=color;
        if(round)LumenUiStyle.Surface(image,color,16f,color.a>.2f);
        return go;
    }
    private static TMP_Text Label(Transform parent,string value,Vector2 min,Vector2 max,float size)
    {
        var go=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);
        var label=go.GetComponent<TMP_Text>();Place(label.rectTransform,min,max);
        label.text=value;label.font=LumenUiStyle.Font;label.fontSize=size;label.color=Paper;
        label.raycastTarget=false;label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Ellipsis;
        label.alignment=TextAlignmentOptions.MidlineLeft;
        return label;
    }
    private Button Button(Transform parent,string value,Vector2 min,Vector2 max,UnityEngine.Events.UnityAction action,bool primary=false)
    {
        var go=Panel(parent,value,min,max,primary?new Color(.98f,.98f,.98f):LumenUiStyle.Raised);
        var button=go.AddComponent<Button>();button.targetGraphic=go.GetComponent<Image>();button.onClick.AddListener(action);
        var label=Label(go.transform,value,new Vector2(.065f,.08f),new Vector2(.95f,.92f),16);
        label.alignment=TextAlignmentOptions.Center;
        // Shared pill style; its own hover tints also stop the keyboard-selection tint turning gold to green.
        LumenUiStyle.StyleButton(button,primary,new Color(.98f,.98f,.98f),12f);
        return button;
    }
    private TMP_Text ScrollableText(Transform parent,string value,Vector2 min,Vector2 max,float size)
    {
        var viewport=Panel(parent,"Readable project introduction",min,max,new Color(0,0,0,.01f));
        viewport.AddComponent<RectMask2D>();
        var scroll=viewport.AddComponent<ScrollRect>();
        scroll.viewport=(RectTransform)viewport.transform;scroll.horizontal=false;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        var label=Label(viewport.transform,value,new Vector2(0,1),Vector2.one,size);
        label.rectTransform.pivot=new Vector2(.5f,1);
        label.alignment=TextAlignmentOptions.TopLeft;label.overflowMode=TextOverflowModes.Overflow;
        label.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        scroll.content=label.rectTransform;
        return label;
    }
    private static void Place(RectTransform rect,Vector2 min,Vector2 max)
    {rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;}
}

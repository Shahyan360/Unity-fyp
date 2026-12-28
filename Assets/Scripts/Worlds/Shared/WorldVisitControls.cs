using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One restrained visit drawer shared by the hub and every destination.</summary>
public sealed class WorldVisitControls:MonoBehaviour
{
    private GameObject drawer;
    private GameObject displayOptions;
    private GameObject preferences, notebook;
    private Button preferencesTab, displayTab, notebookTab;
    public GameObject SettingsPanel=>drawer;
    public void ShowSettings()
    {
        drawer.SetActive(true);
        // The chat panel sits beside the drawer and the two overlapped; close it.
        WorldExperienceDirector.CloseWorldChat();
        ShowPage(preferences);
        LumenAccessibility.MenuOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        StartCoroutine(RefreshNotes());
    }
    private void ShowPage(GameObject page)
    {
        preferences.SetActive(page == preferences);
        displayOptions.SetActive(page == displayOptions);
        notebook.SetActive(page == notebook);
        // The open page's tab is filled with the world accent.
        StyleTab(preferencesTab, page == preferences);
        StyleTab(displayTab, page == displayOptions);
        StyleTab(notebookTab, page == notebook);
    }
    private static void StyleTab(Button tab, bool active)
    {
        if (tab != null) LumenUiStyle.StyleButton(tab, active, LumenUiStyle.CurrentAccent);
    }
    private void Close()
    {
        drawer.SetActive(false);
        if(LumenFrontPage.IsOpen)FindAnyObjectByType<LumenFrontPage>()?.ShowMenu();
        LumenAccessibility.MenuOpen = LumenFrontPage.IsOpen;
    }
    private TMP_Text notes;
    private RectTransform notesViewport;
    public static void Install(Canvas canvas,string scene)
    {var owner=canvas.gameObject.AddComponent<WorldVisitControls>();owner.Build(canvas.transform,scene);LumenActivityPanel.Install(canvas);}
    private void Build(Transform root,string scene)
    {
        string title=scene.StartsWith("Home")?"Courtyard":scene=="HistoricalPlace"?"Ancient Rome":scene=="Cafestore"?"The Café":scene=="Museum"||ScenarioRuntimeManager.GetScenarioForScene(scene)=="museum"?"Museum":"Classroom";
        // Top left: the world's name and Settings, then the guide chip beside them, then the status line below.
        var column=LumenUiStyle.Group(root,"HudTopLeft",LumenUiStyle.Corner.TopLeft,true);
        var row=LumenUiStyle.Row(column,"HudTopLeftRow");
        var header=new GameObject("VisitHeader",typeof(RectTransform),typeof(Image));header.transform.SetParent(row,false);
        var headerImage=LumenUiStyle.Surface(header.GetComponent<Image>(),LumenUiStyle.Chip,12f);
        LumenUiStyle.Dot(header.transform,"World accent",LumenUiStyle.CurrentAccent,Vector2.zero,Vector2.one);
        var heading=Label(header.transform,title,Vector2.zero,Vector2.one,15);heading.fontStyle=FontStyles.Bold;heading.characterSpacing=.5f;
        var open=Button(header.transform,"Settings",Vector2.zero,Vector2.one);
        LumenUiStyle.FitToContent(open,14f,6f);
        LumenUiStyle.FitToContent(headerImage,14f,5f,0f,10f);
        header.GetComponent<HorizontalLayoutGroup>().padding=new RectOffset(14,5,5,5);
        drawer=Panel(root,"VisitSettings",new Vector2(.018f,.075f),new Vector2(.59f,.915f));
        LumenUiStyle.Surface(drawer.GetComponent<Image>(),LumenUiStyle.GlassSolid,18f);
        // An opaque surface: the drawer used to show the chat and labels through it.
        var drawerImage=drawer.GetComponent<Image>();var surfaceColour=drawerImage.color;surfaceColour.a=1f;drawerImage.color=surfaceColour;
        // Its own canvas, so the status pill and the objective card no longer draw over it.
        LumenUiStyle.Raise(drawer);
        var drawerTitle=Label(drawer.transform,"Your preferences",new Vector2(.045f,.90f),new Vector2(.80f,.98f),22);drawerTitle.fontStyle=FontStyles.Bold;
        Button(drawer.transform,"Close",new Vector2(.81f,.905f),new Vector2(.96f,.975f)).onClick.AddListener(Close);
        preferences = Page(drawer.transform,"Preferences");
        notebook = Page(drawer.transform,"Discovery notebook");
        preferencesTab=Button(drawer.transform,"Preferences",new Vector2(.045f,.80f),new Vector2(.33f,.88f));preferencesTab.onClick.AddListener(()=>ShowPage(preferences));
        displayTab=Button(drawer.transform,"Display",new Vector2(.35f,.80f),new Vector2(.65f,.88f));displayTab.onClick.AddListener(()=>ShowPage(displayOptions));
        notebookTab=Button(drawer.transform,"Notebook",new Vector2(.67f,.80f),new Vector2(.95f,.88f));notebookTab.onClick.AddListener(()=>{ShowPage(notebook);StartCoroutine(RefreshNotes());});
        var quality=Button(preferences.transform,"Graphics: "+WorldPresentationQuality.SelectedQuality,new Vector2(.045f,.73f),new Vector2(.49f,.81f));
        quality.onClick.AddListener(()=>quality.GetComponentInChildren<TMP_Text>().text="Graphics: "+WorldPresentationQuality.CycleQuality());
        var cues=Button(preferences.transform,"UI cues: "+LumenPreferences.GetInt("Lumen.UIVolume",80)+"%",new Vector2(.51f,.73f),new Vector2(.95f,.81f));
        cues.onClick.AddListener(()=>
        {
            int level=LumenPreferences.GetInt("Lumen.UIVolume",80);level=level==0?50:level==50?80:level==80?100:0;LumenPreferences.SetInt("Lumen.UIVolume",level);LumenPreferences.Save();
            foreach(var source in FindObjectsByType<AudioSource>())if(source.outputAudioMixerGroup!=null&&source.outputAudioMixerGroup.name=="UI")source.volume=.34f*level/100f;
            cues.GetComponentInChildren<TMP_Text>().text="UI cues: "+level+"%";
        });
        var text=Button(preferences.transform,TextLabel(),new Vector2(.045f,.64f),new Vector2(.49f,.72f));
        text.onClick.AddListener(()=>{LumenPreferences.SetInt("Lumen.TextTier",(LumenAccessibility.TextTier+1)%3);LumenPreferences.Save();text.GetComponentInChildren<TMP_Text>().text=TextLabel();LumenAccessibility.Refresh();});
        var motion=Button(preferences.transform,MotionLabel(),new Vector2(.51f,.64f),new Vector2(.95f,.72f));
        motion.onClick.AddListener(()=>{LumenPreferences.SetInt("Lumen.ReducedMotion",LumenAccessibility.ReducedMotion?0:1);LumenPreferences.Save();motion.GetComponentInChildren<TMP_Text>().text=MotionLabel();});
        var movement=Button(preferences.transform,"Move: "+LumenAccessibility.MovementLabel,new Vector2(.045f,.55f),new Vector2(.95f,.63f));
        movement.onClick.AddListener(()=>{LumenPreferences.SetInt("Lumen.MovementLayout",(LumenAccessibility.MovementLayout+1)%3);LumenPreferences.Save();movement.GetComponentInChildren<TMP_Text>().text="Move: "+LumenAccessibility.MovementLabel;});
        var voice=Button(preferences.transform,VoiceLabel(),new Vector2(.045f,.46f),new Vector2(.49f,.54f));
        voice.onClick.AddListener(()=>
        {
            int volume=LumenPreferences.GetInt("Lumen.SpeechVolume",90);volume=volume==0?60:volume==60?90:volume==90?100:0;
            LumenPreferences.SetInt("Lumen.SpeechVolume",volume);LumenPreferences.SetInt("Lumen.MuteVoice",volume==0?1:0);LumenPreferences.Save();
            foreach(var output in FindObjectsByType<SpeechOutputController>()){output.SetVoiceMuted(volume==0);output.SetVoiceVolume(volume/100f);}
            GeminiLiveConversation.Instance?.SetVoiceMuted(volume==0);GeminiLiveConversation.Instance?.SetVoiceVolume(volume/100f);
            voice.GetComponentInChildren<TMP_Text>().text=VoiceLabel();
        });
        var visual=Button(preferences.transform,VisualLabel(),new Vector2(.51f,.46f),new Vector2(.95f,.54f));
        visual.onClick.AddListener(()=>{int mode=ConversationImagePanel.PictureMode;ConversationImagePanel.SetPictureMode(mode==1?2:mode==2?0:1);if(ConversationImagePanel.PictureMode==0)GeminiLiveConversation.Instance?.Images?.ResetConversation();visual.GetComponentInChildren<TMP_Text>().text=VisualLabel();});
        var connection=Button(preferences.transform,ConnectionLabel(),new Vector2(.045f,.37f),new Vector2(.95f,.45f));
        connection.onClick.AddListener(()=>{bool offline=LumenPreferences.GetInt("Lumen.Offline",0)==0;if(offline)FindAnyObjectByType<SocialCoachingController>()?.EndPractice();LumenPreferences.SetInt("Lumen.Offline",offline?1:0);LumenPreferences.Save();GeminiLiveConversation.Instance?.Reconnect();connection.GetComponentInChildren<TMP_Text>().text=ConnectionLabel();});
        Label(preferences.transform,"Changes apply across your destinations. Use Display for audio and pointer controls.",new Vector2(.045f,.04f),new Vector2(.95f,.24f),16).color=LumenUiStyle.Mute;
        var forget=Button(notebook.transform,"Forget conversation",new Vector2(.045f,.055f),new Vector2(.49f,.16f));
        forget.onClick.AddListener(()=>{VisitorConversationMemory.Reset();FindAnyObjectByType<AIClient>()?.ResetSession();GeminiLiveConversation.Instance?.Reconnect();});
        var reset=Button(notebook.transform,"Reset discoveries",new Vector2(.51f,.055f),new Vector2(.95f,.16f));
        reset.onClick.AddListener(()=>{ExplorationNotebook.Reset();StartCoroutine(RefreshNotes());});
        var notebookHeading=Label(notebook.transform,"DISCOVERY NOTEBOOK · SAVED ON THIS DEVICE",new Vector2(.045f,.83f),new Vector2(.95f,.96f),14);
        notebookHeading.color=LumenUiStyle.CurrentAccent;notebookHeading.fontStyle=FontStyles.Bold;notebookHeading.characterSpacing=6f;
        var scrollRoot=Panel(notebook.transform,"Notebook scroll",new Vector2(.045f,.20f),new Vector2(.95f,.81f));
        LumenUiStyle.Surface(scrollRoot.GetComponent<Image>(),new Color(0f,0f,0f,.22f),12f,false);
        var scroll=scrollRoot.AddComponent<UnityEngine.UI.ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.movementType=UnityEngine.UI.ScrollRect.MovementType.Clamped;
        var viewport=Panel(scrollRoot.transform,"Viewport",Vector2.zero,Vector2.one);viewport.GetComponent<Image>().color=Color.white;viewport.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic=false;notesViewport=(RectTransform)viewport.transform;scroll.viewport=notesViewport;
        var content=new GameObject("Content",typeof(RectTransform),typeof(UnityEngine.UI.VerticalLayoutGroup),typeof(UnityEngine.UI.ContentSizeFitter));content.transform.SetParent(viewport.transform,false);
        var contentRect=(RectTransform)content.transform;contentRect.anchorMin=new Vector2(0,1);contentRect.anchorMax=Vector2.one;contentRect.pivot=new Vector2(.5f,1);contentRect.offsetMin=contentRect.offsetMax=Vector2.zero;scroll.content=contentRect;
        var layout=content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();layout.childControlWidth=layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.padding=new RectOffset(8,8,8,8);
        content.GetComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit=UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        notes=Label(content.transform,ExplorationNotebook.Summary(),Vector2.zero,Vector2.one,18);notes.overflowMode=TextOverflowModes.Overflow;notes.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        open.onClick.AddListener(()=>{GameObject.Find("Guide choices")?.SetActive(false);if(drawer.activeSelf)Close();else ShowSettings();});
        BuildDisplayOptions();
        StyleTiles(preferences.transform,true);StyleTiles(displayOptions.transform,false);
        ShowPage(preferences);
        drawer.SetActive(false);
    }
    private void BuildDisplayOptions()
    {
        displayOptions=Page(drawer.transform,"Display sound and pointer");
        var displayHeading=Label(displayOptions.transform,"DISPLAY & SOUND",new Vector2(.06f,.87f),new Vector2(.94f,.97f),14);
        displayHeading.color=LumenUiStyle.CurrentAccent;displayHeading.fontStyle=FontStyles.Bold;displayHeading.characterSpacing=6f;
        var master=Button(displayOptions.transform,"Master volume: "+LumenPreferences.GetInt("Lumen.MasterVolume",100)+"%",new Vector2(.06f,.73f),new Vector2(.94f,.83f));
        master.onClick.AddListener(()=>
        {
            int level=(LumenPreferences.GetInt("Lumen.MasterVolume",100)+25)%125;
            LumenPreferences.SetInt("Lumen.MasterVolume",level);LumenPreferences.Save();AudioListener.volume=level/100f;
            master.GetComponentInChildren<TMP_Text>().text="Master volume: "+level+"%";
        });
        var sensitivity=Button(displayOptions.transform,SensitivityLabel(),new Vector2(.06f,.60f),new Vector2(.94f,.70f));
        sensitivity.onClick.AddListener(()=>
        {
            int tier=(LumenPreferences.GetInt("Lumen.PointerSensitivity",1)+1)%3;
            LumenPreferences.SetInt("Lumen.PointerSensitivity",tier);LumenPreferences.Save();
            sensitivity.GetComponentInChildren<TMP_Text>().text=SensitivityLabel();
        });
        var fullscreen=Button(displayOptions.transform,"Fullscreen: "+(Screen.fullScreen?"on":"off"),new Vector2(.06f,.47f),new Vector2(.94f,.57f));
        fullscreen.onClick.AddListener(()=>
        {
            bool enabled=!Screen.fullScreen;
            LumenPreferences.SetInt("Lumen.Fullscreen",enabled?1:0);LumenPreferences.Save();Screen.fullScreen=enabled;
            fullscreen.GetComponentInChildren<TMP_Text>().text="Fullscreen: "+(enabled?"on":"off");
        });
#if !UNITY_WEBGL || UNITY_EDITOR
        var resolution=Button(displayOptions.transform,"Resolution: "+Screen.width+" × "+Screen.height,new Vector2(.06f,.34f),new Vector2(.94f,.44f));
        var modes=new System.Collections.Generic.List<Vector2Int>();
        foreach(var mode in Screen.resolutions)
        {
            var dimensions=new Vector2Int(mode.width,mode.height);
            if(!modes.Contains(dimensions))modes.Add(dimensions);
        }
        resolution.interactable=modes.Count>0;
        resolution.onClick.AddListener(()=>
        {
            int index=modes.FindIndex(m=>m.x==Screen.width&&m.y==Screen.height);
            Vector2Int next=modes[(index+1)%modes.Count];
            LumenPreferences.SetInt("Lumen.DisplayWidth",next.x);LumenPreferences.SetInt("Lumen.DisplayHeight",next.y);LumenPreferences.Save();
            Screen.SetResolution(next.x,next.y,Screen.fullScreenMode);
            resolution.GetComponentInChildren<TMP_Text>().text="Resolution: "+next.x+" × "+next.y;
        });
#endif
        Label(displayOptions.transform,"Speech and UI cue levels are in Preferences.\nTab: focus · Enter: choose · Esc: close",new Vector2(.06f,.17f),new Vector2(.94f,.30f),16).color=LumenUiStyle.Mute;
        Button(displayOptions.transform,"BACK TO PREFERENCES",new Vector2(.06f,.04f),new Vector2(.94f,.14f)).onClick.AddListener(()=>ShowPage(preferences));
        displayOptions.SetActive(false);
    }
    private static string SensitivityLabel()=>"Pointer sensitivity: "+new[]{"gentle","standard","quick"}[Mathf.Clamp(LumenPreferences.GetInt("Lumen.PointerSensitivity",1),0,2)];
    private System.Collections.IEnumerator RefreshNotes()
    {
        notes.text=ExplorationNotebook.Summary();yield return null;Canvas.ForceUpdateCanvases();
        notes.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight=notes.GetPreferredValues(notes.text,Mathf.Max(100,notesViewport.rect.width-16),float.PositiveInfinity).y+8;
    }
    private static string TextLabel()=>"Text: "+(LumenAccessibility.TextTier==0?"standard":LumenAccessibility.TextTier==1?"large":"largest");
    private static string MotionLabel()=>"Motion: "+(LumenAccessibility.ReducedMotion?"reduced":"standard");
    private static string VoiceLabel()=>"Speech: "+LumenPreferences.GetInt("Lumen.SpeechVolume",90)+"%";
    private static string VisualLabel()=>"Pictures: "+ConversationImagePanel.PictureModeLabel;
    private static string ConnectionLabel()=>LumenPreferences.GetInt("Lumen.Offline",0)!=0?"Connect assistant":"Switch to offline labels";
    private static GameObject Panel(Transform root,string name,Vector2 min,Vector2 max)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Image));go.transform.SetParent(root,false);Place((RectTransform)go.transform,min,max);
        LumenUiStyle.Surface(go.GetComponent<Image>(),LumenUiStyle.GlassSolid,14f);return go;
    }
    /// <summary>A transparent page inside the drawer.</summary>
    // Settings read as tiles: a small muted name over the current value, with
    // an accent edge. The preference rows also spread to fill the page.
    private static void StyleTiles(Transform page,bool spread)
    {
        var tiles=new System.Collections.Generic.List<RectTransform>();
        foreach(Transform child in page)
        {
            var button=child.GetComponent<UnityEngine.UI.Button>();var label=child.GetComponentInChildren<TMP_Text>();
            if(button==null||label==null||label.text.IndexOf(": ",System.StringComparison.Ordinal)<0&&!child.name.Contains("Connect")&&!child.name.Contains("offline"))continue;
            tiles.Add((RectTransform)child);
            LumenUiStyle.StyleButton(button,false,LumenUiStyle.CurrentAccent,12f,new Color(1f,1f,1f,.07f));
            label.alignment=TextAlignmentOptions.MidlineLeft;label.margin=new Vector4(26,0,12,0);label.richText=true;
            // The same inset in every tile: some buttons came with their own label offsets.
            var labelRect=label.rectTransform;labelRect.anchorMin=Vector2.zero;labelRect.anchorMax=Vector2.one;labelRect.offsetMin=Vector2.zero;labelRect.offsetMax=Vector2.zero;
            child.gameObject.AddComponent<SettingTile>().label=label;
            var edge=new GameObject("Tile accent",typeof(RectTransform),typeof(Image));edge.transform.SetParent(child,false);
            var edgeRect=(RectTransform)edge.transform;edgeRect.anchorMin=new Vector2(0,.22f);edgeRect.anchorMax=new Vector2(0,.78f);edgeRect.sizeDelta=new Vector2(4,0);edgeRect.anchoredPosition=new Vector2(8,0);
            var edgeImage=edge.GetComponent<Image>();edgeImage.color=LumenUiStyle.CurrentAccent;edgeImage.raycastTarget=false;
        }
        if(!spread||tiles.Count==0)return;
        float low=1f,high=0f;
        foreach(var tile in tiles){low=Mathf.Min(low,tile.anchorMin.y);high=Mathf.Max(high,tile.anchorMax.y);}
        if(high-low<.05f)return;
        float Map(float y)=>Mathf.Lerp(.30f,.97f,(y-low)/(high-low));
        foreach(var tile in tiles){tile.anchorMin=new Vector2(tile.anchorMin.x,Map(tile.anchorMin.y)+.006f);tile.anchorMax=new Vector2(tile.anchorMax.x,Map(tile.anchorMax.y)-.006f);}
    }
    private static GameObject Page(Transform drawer,string name)
    {
        var page=Panel(drawer,name,new Vector2(.025f,.035f),new Vector2(.975f,.78f));
        LumenUiStyle.Surface(page.GetComponent<Image>(),Color.clear,14f,false);page.GetComponent<Image>().raycastTarget=false;return page;
    }
    private static TMP_Text Label(Transform root,string value,Vector2 min,Vector2 max,float size)
    {
        var go=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(root,false);
        var label=go.GetComponent<TMP_Text>();Place(label.rectTransform,min,max);label.text=value;label.fontSize=size;label.color=LumenUiStyle.Paper;label.font=LumenUiStyle.Font;label.raycastTarget=false;label.alignment=TextAlignmentOptions.MidlineLeft;label.richText=false;return label;
    }
    private static UnityEngine.UI.Button Button(Transform root,string value,Vector2 min,Vector2 max)
    {
        var go=Panel(root,"VisitButton "+value,min,max);
        var button=go.AddComponent<UnityEngine.UI.Button>();button.targetGraphic=go.GetComponent<UnityEngine.UI.Image>();
        Label(go.transform,value,new Vector2(.04f,.06f),new Vector2(.96f,.94f),16).alignment=TextAlignmentOptions.Center;
        LumenUiStyle.StyleButton(button);return button;
    }
    private static void Place(RectTransform rect,Vector2 min,Vector2 max){rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;}
}

/// <summary>Shows a "Name: value" button label as a small name over a bold value,
/// whatever code later writes the plain text.</summary>
public sealed class SettingTile:MonoBehaviour
{
    public TMP_Text label;
    private string shown,raw;
    private float shownSize;
    private Vector2 shownRect;
    private void LateUpdate()
    {
        if(label==null)return;
        var size=label.rectTransform.rect.size;
        if(label.text==shown&&Mathf.Approximately(label.fontSize,shownSize)&&size==shownRect)return;
        // A new value was written ("Name: value"); otherwise re-fit the last one.
        if(label.text!=shown)raw=label.text;
        if(string.IsNullOrEmpty(raw)||raw.StartsWith("<")){shown=label.text;shownSize=label.fontSize;shownRect=size;return;}
        int split=raw.IndexOf(": ",System.StringComparison.Ordinal);
        string name=split>0?raw.Substring(0,split):"Assistant",value=split>0?raw.Substring(split+2):raw;
        string text="<size=64%><color=#A9A4C8>"+name.ToUpperInvariant()+"</color></size>\n<b>"+value+"</b>";
        // With the largest text the two lines can outgrow a short tile: use one line then.
        if(size.y>1f&&label.GetPreferredValues(text,size.x,float.PositiveInfinity).y>size.y)
            text="<color=#A9A4C8>"+name+"</color>  <b>"+value+"</b>";
        label.text=text;
        shown=text;shownSize=label.fontSize;shownRect=size;
    }
}

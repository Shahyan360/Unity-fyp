using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Optional rehearsal and reversible inspection remain explicit visitor choices.</summary>
public sealed class LumenActivityPanel:MonoBehaviour
{
    private GameObject practice,inspection,welcome;
    private TMP_Text practiceState,inspectLabel,assistant,stripLabel;
    private GameObject strip;private Image stripDot;private float completedAt=-1f;
    private Image assistantDot;
    private float next;
    public static void Install(Canvas canvas)
    {
        var owner=canvas.gameObject.AddComponent<LumenActivityPanel>();owner.Build(canvas.transform);
    }
    private void Build(Transform root)
    {
        // A small status pill under the world's name: a coloured dot and a short phrase.
        var column=LumenUiStyle.Group(root,"HudTopLeft",LumenUiStyle.Corner.TopLeft,true);
        var statePanel=Panel(column,"Assistant connection state",Vector2.zero,Vector2.one);
        LumenUiStyle.Surface(statePanel.GetComponent<Image>(),LumenUiStyle.Chip,12f,false);
        assistantDot=LumenUiStyle.Dot(statePanel.transform,"Connection dot",LumenUiStyle.Glow,Vector2.zero,Vector2.one);
        assistant=Label(statePanel.transform,"Connecting to your guide…",Vector2.zero,Vector2.one,14);
        assistant.alignment=TextAlignmentOptions.MidlineLeft;assistant.color=LumenUiStyle.Paper;
        LumenUiStyle.FitToContent(statePanel.GetComponent<Image>(),12f,5f,0f,8f);
        // Practice sits left of Worlds in the top-right group.
        var open=Button(LumenUiStyle.Group(root,"HudTopRight",LumenUiStyle.Corner.TopRight),"Optional practice",Vector2.zero,Vector2.one);
        open.GetComponentInChildren<TMP_Text>().text="Practice";
        LumenUiStyle.StyleButton(open,false,null,12f,LumenUiStyle.Chip);LumenUiStyle.FitToContent(open,18f,9f);
        practice=Panel(root,"Optional practice panel",new Vector2(.22f,.25f),new Vector2(.78f,.76f));
        LumenUiStyle.Surface(practice.GetComponent<Image>(),LumenUiStyle.GlassSolid,22f);
        // Above the chat transcript and the other HUD canvases.
        LumenUiStyle.Raise(practice);
        var practiceEyebrow=Label(practice.transform,"PRACTICE",new Vector2(.05f,.89f),new Vector2(.70f,.96f),13);
        practiceEyebrow.color=LumenUiStyle.CurrentAccent;practiceEyebrow.fontStyle=FontStyles.Bold;practiceEyebrow.characterSpacing=8f;
        var practiceTitle=Label(practice.transform,"Rehearse a real moment",new Vector2(.05f,.76f),new Vector2(.80f,.89f),28);practiceTitle.fontStyle=FontStyles.Bold;
        var practiceIntro=Label(practice.transform,"Your guide plays the other person. Just answer out loud or type, like you would in real life. Three short turns, no scores.",new Vector2(.05f,.62f),new Vector2(.95f,.76f),16);practiceIntro.color=LumenUiStyle.Mute;
        var layout=practice.AddComponent<PracticeLayout>();layout.intro=practiceIntro;
        string[] modes={"conversation","interview","presentation"};
        string[] titles={"Meet someone new","Job interview","Give a short talk"};
        string[] blurbs={"Small talk at a party: say hello, ask a question, say goodbye.","Answer three friendly interview questions.","Open, give an example, and close with confidence."};
        Color[] tints={new Color(.98f,.56f,.42f),new Color(.40f,.66f,.98f),new Color(.66f,.52f,.96f)};
        for(int i=0;i<modes.Length;i++)
        {
            string mode=modes[i];
            var card=Button(practice.transform,mode,new Vector2(.05f+i*.305f,.18f),new Vector2(.035f+(i+1)*.305f,.59f));
            LumenUiStyle.StyleButton(card,false,tints[i],16f,new Color(tints[i].r*.22f,tints[i].g*.22f,tints[i].b*.22f,.96f));
            var cardLabel=card.GetComponentInChildren<TMP_Text>();
            cardLabel.richText=true;cardLabel.alignment=TextAlignmentOptions.TopLeft;cardLabel.margin=new Vector4(14,14,12,10);cardLabel.textWrappingMode=TextWrappingModes.Normal;
            cardLabel.text="<size=135%><color=#"+ColorUtility.ToHtmlStringRGB(tints[i])+">●</color></size>\n<b>"+titles[i]+"</b>\n<size=84%><color=#B9C1CB>"+blurbs[i]+"</color></size>";
            layout.cards.Add((cardLabel,"<size=135%><color=#"+ColorUtility.ToHtmlStringRGB(tints[i])+">●</color></size>\n<b>"+titles[i]+"</b>",cardLabel.text));
            var start=Label(card.transform,"Start  →",new Vector2(.08f,.05f),new Vector2(.92f,.22f),15);
            start.color=tints[i];start.fontStyle=FontStyles.Bold;start.alignment=TextAlignmentOptions.MidlineLeft;
            card.gameObject.AddComponent<HoverLift>().rise=4f;
            card.onClick.AddListener(()=>
            {
                GeminiLiveConversation.Instance?.SelectPartner(null);
                var coach=FindAnyObjectByType<SocialCoachingController>();coach?.StartPractice(mode);
                if(coach!=null&&coach.State!="Unavailable"){practice.SetActive(false);LumenAccessibility.MenuOpen=false;}
            });
        }
        practiceState=Label(practice.transform,"",new Vector2(.05f,.05f),new Vector2(.70f,.17f),15);practiceState.color=LumenUiStyle.Alert;
        var close=Button(practice.transform,"Not now",new Vector2(.74f,.05f),new Vector2(.95f,.15f));close.onClick.AddListener(()=>{practice.SetActive(false);LumenAccessibility.MenuOpen=false;});
        open.onClick.AddListener(()=>{practice.SetActive(!practice.activeSelf);LumenAccessibility.MenuOpen=practice.activeSelf;});practice.SetActive(false);
        // While practising, a slim strip at the top shows where you are, with a way out.
        strip=Panel(root,"Practice status",new Vector2(.36f,.905f),new Vector2(.64f,.965f));
        LumenUiStyle.Surface(strip.GetComponent<Image>(),LumenUiStyle.Chip,20f);
        stripDot=LumenUiStyle.Dot(strip.transform,"Practice dot",LumenUiStyle.CurrentAccent,new Vector2(.035f,.30f),new Vector2(.07f,.70f));
        stripLabel=Label(strip.transform,"",new Vector2(.09f,.05f),new Vector2(.74f,.95f),14);stripLabel.alignment=TextAlignmentOptions.MidlineLeft;stripLabel.richText=true;
        var stop=Button(strip.transform,"End",new Vector2(.76f,.14f),new Vector2(.97f,.86f));stop.onClick.AddListener(()=>
        {
            var coach=FindAnyObjectByType<SocialCoachingController>();if(coach==null)return;
            bool wasActive=coach.IsActive;coach.EndPractice();
            if(wasActive){string line="No problem, we'll stop there. We can practise again whenever you like.";FindAnyObjectByType<ChatUIManager>()?.AddGuideLine(line);FindAnyObjectByType<AgentResponseHandler>()?.SpeakIncremental(line);}
        });
        strip.SetActive(false);
        // Stacked above the interaction prompt in the bottom-left group; it grows with its labels.
        inspection=Panel(LumenUiStyle.Group(root,"HudBottomLeft",LumenUiStyle.Corner.BottomLeft,true),"Exhibit inspection controls",Vector2.zero,Vector2.one);
        LumenUiStyle.Surface(inspection.GetComponent<Image>(),LumenUiStyle.Chip,12f);
        inspectLabel=Label(inspection.transform,"EXHIBIT",Vector2.zero,Vector2.one,13);
        inspectLabel.color=LumenUiStyle.CurrentAccent;inspectLabel.fontStyle=FontStyles.Bold;inspectLabel.characterSpacing=6f;
        string[] controls={"Inspect","Rotate","Zoom","Reset"};
        for(int i=0;i<controls.Length;i++)
        {
            int index=i;var button=Button(inspection.transform,controls[i],Vector2.zero,Vector2.one);LumenUiStyle.FitToContent(button,14f,6f);
            button.onClick.AddListener(()=>{var model=LearningModelInspection.Current;if(model==null)return;if(index==0)model.Toggle();else if(index==1)model.Rotate();else if(index==2)model.Zoom();else model.ResetView();});
        }
        LumenUiStyle.FitToContent(inspection.GetComponent<Image>(),12f,5f,0f,6f);
        inspection.GetComponent<HorizontalLayoutGroup>().childAlignment=TextAnchor.MiddleLeft;
        if(!LumenPreferences.HasKey("Lumen.VoiceChoiceSeen"))
        {
            welcome=Panel(root,"Choose how to converse",new Vector2(.245f,.36f),new Vector2(.755f,.70f));
            LumenUiStyle.Surface(welcome.GetComponent<Image>(),LumenUiStyle.GlassSolid,18f);
            var welcomeTitle=Label(welcome.transform,"Welcome",new Vector2(.05f,.82f),new Vector2(.95f,.97f),22);welcomeTitle.fontStyle=FontStyles.Bold;
#if UNITY_WEBGL && !UNITY_EDITOR
            string audioNotice = "If you enable the microphone, your recorded question is sent to the local AI service on this PC for transcription.";
#else
            string audioNotice = "Local mode processes speech on this device. You can turn the microphone off at any time.";
#endif
            Label(welcome.transform,"Start with text or enable your microphone. Captions stay visible.\n\n" + audioNotice,new Vector2(.05f,.24f),new Vector2(.95f,.81f),16).color=LumenUiStyle.Mute;
            var text=Button(welcome.transform,"Explore with text",new Vector2(.05f,.04f),new Vector2(.49f,.21f));text.onClick.AddListener(()=>ChooseVoice(false));
            var mic=Button(welcome.transform,"Enable microphone",new Vector2(.51f,.04f),new Vector2(.95f,.21f));mic.onClick.AddListener(()=>ChooseVoice(true));
            LumenUiStyle.StyleButton(mic,true,LumenUiStyle.CurrentAccent);
        }
    }
    private void ChooseVoice(bool enable)
    {
        LumenPreferences.SetInt("Lumen.VoiceChoiceSeen",1);LumenPreferences.Save();SpeechInputController.Instance?.SetListening(enable);Destroy(welcome);
    }
    private void Update()
    {
        if(Time.unscaledTime<next)return;next=Time.unscaledTime+.25f;
        var live=GeminiLiveConversation.Instance;
        assistant.text=LumenUiStyle.FriendlyState(live!=null?live.State:"Assistant unavailable",out Color dot);assistantDot.color=dot;
        var coach=FindAnyObjectByType<SocialCoachingController>();
        if(coach!=null)
        {
            practiceState.text=coach.State=="Unavailable"||coach.State=="Expired"?coach.CurrentPrompt:"";
            if(coach.State=="Completed"&&completedAt<0)completedAt=Time.unscaledTime;
            if(coach.State!="Completed")completedAt=-1f;
            bool show=coach.IsActive||coach.State=="Starting"||(coach.State=="Completed"&&Time.unscaledTime-completedAt<6f);
            strip.SetActive(show);
            if(show)stripLabel.text="<b>"+coach.Title+"</b>   <color=#B9C1CB>"+(coach.State=="Starting"?"getting ready…":coach.State=="Completed"?"complete":"step "+Mathf.Clamp(coach.Turn,1,3)+" of 3")+"</color>";
        }
        var model=LearningModelInspection.Current;inspection.SetActive(model!=null);if(model!=null)
        {
            inspectLabel.text=model.IsInspecting?"ESC TO RETURN":"EXHIBIT";
            inspection.GetComponentsInChildren<Button>()[0].GetComponentInChildren<TMP_Text>().text=model.IsInspecting?"Return":"Inspect";
        }
    }
    private static GameObject Panel(Transform root,string name,Vector2 min,Vector2 max)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(root,false);Place((RectTransform)go.transform,min,max);LumenUiStyle.Surface(go.GetComponent<Image>(),LumenUiStyle.GlassSolid,14f);return go;
    }
    private static TMP_Text Label(Transform root,string value,Vector2 min,Vector2 max,float size)
    {
        var go=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(root,false);var text=go.GetComponent<TMP_Text>();Place(text.rectTransform,min,max);text.text=value;text.font=LumenUiStyle.Font;text.fontSize=size;text.color=LumenUiStyle.Paper;text.raycastTarget=false;return text;
    }
    private static Button Button(Transform root,string text,Vector2 min,Vector2 max)
    {
        var go=Panel(root,text,min,max);var result=go.AddComponent<Button>();result.targetGraphic=go.GetComponent<Image>();Label(go.transform,text,new Vector2(.03f,.05f),new Vector2(.97f,.95f),16).alignment=TextAlignmentOptions.Center;LumenUiStyle.StyleButton(result);return result;
    }
    private static void Place(RectTransform r,Vector2 min,Vector2 max){r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;}
}

/// <summary>
/// On narrow screens or with larger text the practice panel grows, the intro
/// shortens and the cards show only their titles, so nothing overflows.
/// </summary>
public sealed class PracticeLayout:MonoBehaviour
{
    public TMP_Text intro;
    public readonly System.Collections.Generic.List<(TMP_Text label,string brief,string full)> cards=new System.Collections.Generic.List<(TMP_Text,string,string)>();
    private int appliedWidth=-1,appliedHeight=-1,appliedTier=-1;
    private const string FullIntro="Your guide plays the other person. Just answer out loud or type, like you would in real life. Three short turns, no scores.";
    private const string BriefIntro="Your guide plays the other person. Three short turns, no scores.";
    private void OnEnable()=>Apply();
    private void LateUpdate(){if(Screen.width!=appliedWidth||Screen.height!=appliedHeight||LumenAccessibility.TextTier!=appliedTier)Apply();}
    private void Apply()
    {
        appliedWidth=Screen.width;appliedHeight=Screen.height;appliedTier=LumenAccessibility.TextTier;
        float aspect=(float)Screen.width/Mathf.Max(1,Screen.height);
        bool roomy=aspect>=1.6f&&appliedTier==0;
        bool brief=aspect<1.6f&&appliedTier>0||appliedTier==2;
        var rect=(RectTransform)transform;
        rect.anchorMin=roomy?new Vector2(.22f,.25f):new Vector2(.06f,.10f);
        rect.anchorMax=roomy?new Vector2(.78f,.76f):new Vector2(.94f,.88f);
        rect.offsetMin=rect.offsetMax=Vector2.zero;
        if(intro!=null)intro.text=brief?BriefIntro:FullIntro;
        foreach(var card in cards)if(card.label!=null)card.label.text=brief?card.brief:card.full;
    }
}

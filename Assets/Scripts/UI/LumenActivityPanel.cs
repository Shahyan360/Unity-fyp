using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Optional rehearsal and reversible inspection remain explicit visitor choices.</summary>
public sealed class LumenActivityPanel:MonoBehaviour
{
    private GameObject practice,inspection,welcome;
    private TMP_Text practiceState,inspectLabel,assistant;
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
        practice=Panel(root,"Optional practice panel",new Vector2(.2575f,.30f),new Vector2(.7425f,.73f));
        LumenUiStyle.Surface(practice.GetComponent<Image>(),LumenUiStyle.GlassSolid,18f);
        var practiceTitle=Label(practice.transform,"Practise at your pace",new Vector2(.04f,.84f),new Vector2(.96f,.98f),22);practiceTitle.fontStyle=FontStyles.Bold;
        Label(practice.transform,"Three short turns with your companion.\nNo scores. Leave whenever you wish.",new Vector2(.04f,.65f),new Vector2(.96f,.85f),16).color=LumenUiStyle.Mute;
        string[] modes={"conversation","interview","presentation"};
        for(int i=0;i<modes.Length;i++)
        {
            string mode=modes[i];var choose=Button(practice.transform,mode,new Vector2(.04f+i*.31f,.49f),new Vector2(.33f+i*.31f,.64f));
            choose.onClick.AddListener(()=>{GeminiLiveConversation.Instance?.SelectPartner(null);FindAnyObjectByType<SocialCoachingController>()?.StartPractice(mode);});
        }
        practiceState=Label(practice.transform,"Choose a mode to begin.",new Vector2(.04f,.18f),new Vector2(.96f,.47f),16);
        var end=Button(practice.transform,"End practice",new Vector2(.04f,.025f),new Vector2(.64f,.17f));end.onClick.AddListener(()=>FindAnyObjectByType<SocialCoachingController>()?.EndPractice());
        var close=Button(practice.transform,"Close",new Vector2(.67f,.025f),new Vector2(.96f,.17f));close.onClick.AddListener(()=>{practice.SetActive(false);LumenAccessibility.MenuOpen=false;});
        open.onClick.AddListener(()=>{practice.SetActive(!practice.activeSelf);LumenAccessibility.MenuOpen=practice.activeSelf;});practice.SetActive(false);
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
            var welcomeTitle=Label(welcome.transform,"Welcome to Lumen",new Vector2(.05f,.82f),new Vector2(.95f,.97f),22);welcomeTitle.fontStyle=FontStyles.Bold;
#if UNITY_WEBGL && !UNITY_EDITOR
            string audioNotice = "If you enable the microphone, Lumen sends your recorded question to its server for transcription.";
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
        if(coach!=null)practiceState.text=coach.State=="Off"?"Choose a mode to begin.":coach.State+" / "+coach.ActiveMode+" / "+Mathf.Clamp(coach.Turn,1,3)+" of 3\n"+coach.CurrentPrompt;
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

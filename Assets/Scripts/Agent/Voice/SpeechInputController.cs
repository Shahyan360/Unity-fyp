using PlayerPrefs = LumenPreferences;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Continuous local microphone capture, bounded VAD utterances and interruptible conversation.</summary>
public sealed class SpeechInputController:MonoBehaviour
{
    public static SpeechInputController Instance {get;private set;}
    [SerializeField] private KeyCode pushToTalkKey=KeyCode.V;
    [SerializeField] private ChatUIManager chat;
    [SerializeField] private HomeUIManager homeChat;
    [SerializeField] private bool enabledForThisBuild=true;
    [SerializeField] private float minimumLevel=.006f;
    private AudioClip microphone;private string device;
    private bool listening,voiced,held,recognizing;
    private float listenUntil;
    private const float ListeningSeconds = 12f;
    private int readAt,preAt,voicedFrames,bargeFrames;
    private float noise=.0015f,silence,micStarted,nextCheck;
    private int lastPosition=-1;private float lastCaptureAt;
    private readonly float[] frame=new float[320],pre=new float[4800];
    private readonly List<float> utterance=new List<float>(200000);
    private struct Capture {public byte[] wav;public bool forced;public int tries;}
    private const string SpeechWarming="Speech is warming up… one moment",SpeechUnreachable="Can't reach the speech service. Is it running?",
        SpeechSlow="That took too long to hear. Please say it again.",
        MicrophoneSilent="Microphone is silent: check its mute key or Windows settings";
    private float lastSoundAt=-100f;
    private float speechFailedAt=-100f,heardNothingAt=-100f;
    private readonly Queue<Capture> pending=new Queue<Capture>();
    private UnityWebRequest active;
    private TMP_Text statusText;private GameObject statusCanvas;private Image statusDot;private float heardAt=-100f;
    private string state="Starting microphone",lastHeard="";
    public string State=>state;
    public string LastTranscript=>lastHeard;
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void LumenRecordStart(string receiver, string endpoint);
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void LumenRecordStop(int submit);
    public bool IsListening => listening;
#else
    public bool IsListening=>listening&&microphone!=null;
#endif
    public float InputLevel {get;private set;}
    private void Awake()
    {
        if(Instance!=null&&Instance!=this){Destroy(this);return;}Instance=this;
        listening=false;
        if(GetComponent<GeminiLiveConversation>()==null)gameObject.AddComponent<GeminiLiveConversation>();
    }
    private IEnumerator Start()
    {
        if(Instance!=this||!enabledForThisBuild)yield break;
        yield return new WaitForSecondsRealtime(1);
        BuildControl();if(listening)StartMicrophone();else state="Microphone off";
    }
    public void ToggleListening(){SetListening(!listening);}
    public void SetListening(bool value)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (listening == value) return;
        listening = value;
        if (value)
        {
            var client = GetComponent<AIClient>();
            if (client == null) client = FindAnyObjectByType<AIClient>();
            if (client == null) { listening = false; state = "Assistant unavailable"; return; }
            FindAnyObjectByType<ChatUIManager>()?.CaptureConversationFocus();
            state = "Requesting microphone access";
            FindAnyObjectByType<SpeechOutputController>()?.CancelSpeech();
            LumenRecordStart(gameObject.name, client.BackendUrl + "/transcribe");
        }
        else LumenRecordStop(1);
#else
        listenUntil=value?Time.unscaledTime+ListeningSeconds:0;
        listening=value;PlayerPrefs.SetInt("Lumen.VoiceEnabled",listening?1:0);PlayerPrefs.Save();
        if(listening)StartMicrophone();else{StopMicrophone();state="Microphone off";}
#endif
    }
#if UNITY_WEBGL && !UNITY_EDITOR
    [UnityEngine.Scripting.Preserve]
    public void BrowserListening(string message) => state = message;
    [UnityEngine.Scripting.Preserve]
    public void BrowserTranscript(string transcript)
    {
        listening = false;
        state = string.IsNullOrWhiteSpace(transcript) ? "No words detected" : "Microphone off";
        if (!string.IsNullOrWhiteSpace(transcript)) AcceptTranscript(transcript, true);
    }
    [UnityEngine.Scripting.Preserve]
    public void BrowserMicrophoneError(string message)
    {
        listening = false;
        state = message;
    }
#endif
    public void SelectMicrophone(string name)
    {
        if(Array.IndexOf(Microphone.devices,name)<0)return;
        StopMicrophone();PlayerPrefs.SetString("Lumen.Microphone",name);listening=true;listenUntil=Time.unscaledTime+ListeningSeconds;StartMicrophone();
    }
    private void StartMicrophone()
    {
        if(microphone!=null)return;
        if(Microphone.devices.Length==0){state="No microphone found. Connect one, then switch the mic on.";return;}
        device=PlayerPrefs.GetString("Lumen.Microphone",Microphone.devices[0]);
        if(Array.IndexOf(Microphone.devices,device)<0)device=Microphone.devices[0];
        try{microphone=Microphone.Start(device,true,2,16000);readAt=0;lastPosition=-1;micStarted=lastCaptureAt=Time.unscaledTime;state="Listening";}
        catch(Exception e){state="Microphone unavailable: "+e.Message;}
    }
    private void StopMicrophone()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        LumenRecordStop(0);
#endif
        GeminiLiveConversation.Instance?.PauseMicrophone();
        if(microphone!=null){Microphone.End(device);Destroy(microphone);microphone=null;}
        voiced=false;utterance.Clear();pending.Clear();
        active?.Abort();FindAnyObjectByType<SpeechOutputController>()?.SetListeningDucked(false);
    }
    private void Update()
    {
        if(statusCanvas!=null)statusCanvas.SetActive(!LumenFrontPage.IsOpen);
        if(Instance!=this||!enabledForThisBuild)return;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (statusText != null && Time.unscaledTime >= nextCheck)
        {
            nextCheck = Time.unscaledTime + .15f;
            statusText.text = PillText(listening, listening ? "Listening · click to send" : "Click to talk");
        }
#else
        if(listening && Time.unscaledTime>=listenUntil)
        {
            Flush(true); listening=false; GeminiLiveConversation.Instance?.PauseMicrophone();
        }
        bool forced=false;
#if ENABLE_INPUT_SYSTEM
        var key=Keyboard.current;
        var selected=UnityEngine.EventSystems.EventSystem.current!=null?UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject:null;
        bool typing=selected!=null&&selected.GetComponent<TMP_InputField>()!=null;
        if(key!=null&&!typing)
        {
            if(key.mKey.wasPressedThisFrame)ToggleListening();
            forced=Enum.TryParse(pushToTalkKey.ToString(),true,out Key binding)&&key[binding].isPressed;
        }
#endif
        bool keyHeld=forced;
        if(keyHeld && !held) listenUntil=Time.unscaledTime+ListeningSeconds;
        forced=forced && Time.unscaledTime<listenUntil;
        if(forced&&microphone==null)StartMicrophone();
        if(!listening&&!forced&&held)Flush(true);
        if(microphone!=null&&(listening||forced))
        {
            int position=Microphone.GetPosition(device);
            if(position!=lastPosition){lastPosition=position;lastCaptureAt=Time.unscaledTime;if(state.StartsWith("No microphone signal"))state="Listening";}
            if(Time.unscaledTime-lastCaptureAt>4)state="No microphone signal. Check Windows microphone access and selected input.";
            // A muted laptop microphone (its F-key, or a privacy switch) still delivers samples, all exact zeros:
            // without this the pill said "Listening" while nothing could ever be heard.
            else if(Time.unscaledTime-Mathf.Max(micStarted,lastSoundAt)>3f)state=MicrophoneSilent;
            else if(state==MicrophoneSilent)state="Listening";
            int available=(position-readAt+microphone.samples)%microphone.samples;
            int blocks=0;
            while(available>=frame.Length&&blocks++<80)
            {
                microphone.GetData(frame,readAt);readAt=(readAt+frame.Length)%microphone.samples;available-=frame.Length;
                Consume(frame,forced);
            }
        }
        if(held&&!forced)
        {
            if(voiced)Flush(true);
            else if(listening)GeminiLiveConversation.Instance?.PauseMicrophone();
        }
        held=keyHeld;
        if(!recognizing&&pending.Count>0)StartCoroutine(Recognize(pending.Dequeue()));
        if(!listening&&!forced&&!recognizing&&pending.Count==0&&microphone!=null)StopMicrophone();
        if(statusText!=null&&Time.unscaledTime>=nextCheck)
        {
            nextCheck=Time.unscaledTime+.15f;
            statusText.text=PillText(listening||forced,listening||forced?(state=="Hearing you"?"Hearing you…":state=="Understanding your words"?"Understanding…":"Listening… press M to stop"):"Press <b>M</b> to talk  ·  hold <b>V</b>");
        }
#endif
    }
    private void Consume(float[] samples,bool forced)
    {
        float energy=0;foreach(float value in samples)energy+=value*value;
        InputLevel=Mathf.Sqrt(energy/samples.Length);
        if(InputLevel>.00002f)lastSoundAt=Time.unscaledTime;
        var live=GeminiLiveConversation.Instance;
        if(live!=null&&live.Selected&&!live.VoiceOnly&&live.Ready&&!voiced)
        {
            if(forced&&!held)
            {
                InterruptLocalSpeech();
                live.StopPlayback();
            }
            live.SendMicrophone(samples);state=live.Ready?"Listening / cloud conversation":"Microphone ready / assistant unavailable";lastHeard=live.LastHeard;
            return;
        }
        bool signal=forced||InputLevel>Mathf.Max(minimumLevel,noise*3.3f);
        if(!voiced&&!signal)noise=Mathf.Lerp(noise,InputLevel,.015f);
        if(signal&&!voiced)
        {
            FindAnyObjectByType<ChatUIManager>()?.CaptureConversationFocus();
            voiced=true;silence=0;voicedFrames=0;bargeFrames=0;utterance.Clear();
            for(int i=0;i<pre.Length;i++)utterance.Add(pre[(preAt+i)%pre.Length]);
            FindAnyObjectByType<SpeechOutputController>()?.SetListeningDucked(true);
        }
        foreach(float value in samples){pre[preAt]=value;preAt=(preAt+1)%pre.Length;}
        if(!voiced)return;
        bargeFrames = signal ? bargeFrames + 1 : 0;
        if ((forced && !held) || (bargeFrames == 8 && FindAnyObjectByType<SpeechOutputController>()?.IsSpeaking == true))
            InterruptLocalSpeech();
        utterance.AddRange(samples);if(signal){silence=0;voicedFrames++;}else silence+=.02f;
        state="Hearing you";
        if((!forced&&silence>.55f)||utterance.Count>=16000*12)Flush(forced);
    }
    private void Flush(bool forced)
    {
        if(!voiced)return;voiced=false;
        if(voicedFrames>=7&&pending.Count<4)pending.Enqueue(new Capture{wav=EncodeWave(utterance),forced=forced});
        utterance.Clear();state=pending.Count>0?"Understanding your words":"Listening";
        if(pending.Count==0&&!recognizing)FindAnyObjectByType<SpeechOutputController>()?.SetListeningDucked(false);
    }

    private static void InterruptLocalSpeech()
    {
        var chat = FindAnyObjectByType<ChatUIManager>();
        if (chat != null) chat.InterruptLocalReply();
        else FindAnyObjectByType<HomeUIManager>()?.InterruptLocalReply();
    }
    public static byte[] EncodeWave(IList<float> samples)
    {
        using(var memory=new MemoryStream())using(var writer=new BinaryWriter(memory))
        {
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples.Count*2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);
            writer.Write(16000);writer.Write(32000);writer.Write((short)2);writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(samples.Count*2);
            for(int i=0;i<samples.Count;i++)writer.Write((short)(Mathf.Clamp(samples[i],-1,1)*32767));return memory.ToArray();
        }
    }
    [Serializable] private sealed class Recognition {public string text,error;public bool retry;public float recognition_ms;}
    private IEnumerator Recognize(Capture capture)
    {
        recognizing=true;var client=GetComponent<AIClient>();if(client==null)client=FindAnyObjectByType<AIClient>();
        // Recognition runs on the CPU beside the world: the world steps back while the words are read.
        LumenInferenceFrameBudget.SetRecognizing(true);
        using(var request=new UnityWebRequest((client!=null?client.BackendUrl:"http://127.0.0.1:5000")+"/transcribe","POST"))
        {
            active=request;request.uploadHandler=new UploadHandlerRaw(capture.wav);request.downloadHandler=new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type","audio/wav");request.timeout=30;
            yield return request.SendWebRequest();active=null;
            Recognition result=null;try{result=JsonUtility.FromJson<Recognition>(request.downloadHandler.text);}catch(Exception){}
            // A timed-out request is still being worked on: sending it again would only queue the same words twice.
            bool timedOut=(request.error??"").IndexOf("timeout",StringComparison.OrdinalIgnoreCase)>=0||(request.error??"").IndexOf("timed out",StringComparison.OrdinalIgnoreCase)>=0;
            bool aborted=(request.error??"").IndexOf("abort",StringComparison.OrdinalIgnoreCase)>=0;
            if(aborted){} // The visitor switched the microphone off; those words are dropped, not retried.
            else if(request.responseCode==429){pending.Enqueue(capture);yield return new WaitForSecondsRealtime(.3f);}
            else if(request.result==UnityWebRequest.Result.Success&&result!=null)
            {if(!string.IsNullOrWhiteSpace(result.text))AcceptTranscript(result.text,capture.forced);else heardNothingAt=Time.unscaledTime;state="Listening";}
            else if(timedOut)
            {
                state=SpeechSlow;speechFailedAt=Time.unscaledTime;
            }
            else if((request.result==UnityWebRequest.Result.ConnectionError||request.responseCode==0||request.responseCode==503)&&capture.tries<1)
            {
                // Right after start-up the service can be busy loading its models: try the same words once more.
                capture.tries++;state=SpeechWarming;yield return new WaitForSecondsRealtime(2f);pending.Enqueue(capture);
            }
            else
            {
                string reason=result!=null&&!string.IsNullOrWhiteSpace(result.error)?result.error:"";
                state=reason.Length>0&&reason.Length<=60?reason:SpeechUnreachable;speechFailedAt=Time.unscaledTime;
            }
        }
        recognizing=false;
        if(pending.Count==0)LumenInferenceFrameBudget.SetRecognizing(false);
        if(!voiced&&pending.Count==0)FindAnyObjectByType<SpeechOutputController>()?.SetListeningDucked(false);
    }
    public static bool LooksLikeEcho(string heard,string spoken)
    {
        var words=Regex.Matches(heard.ToLowerInvariant(),@"[a-z']+");if(words.Count<3)return false;
        string normal=" "+Regex.Replace(spoken.ToLowerInvariant(),@"[^a-z']+"," ")+" ";int matched=0;
        foreach(Match word in words)if(normal.Contains(" "+word.Value+" "))matched++;
        return matched/(float)words.Count>.78f;
    }
    public bool AcceptTranscript(string text,bool forced=false)
    {
        text=text.Trim();if(text.Length<2)return false;
        var output=FindAnyObjectByType<SpeechOutputController>();
        if(!forced&&output!=null&&output.WasRecentlySpeaking)
        {
            if(LooksLikeEcho(text,output.RecentSpokenText))return false;
            bool addressed=Regex.IsMatch(text.ToLowerInvariant(),@"\b(?:adam|omar|hassan|maya|lucius|aurelius|you|i|we|stop|wait|go|come|follow|why|how|what|where|when|yes|no|actually|but)\b");
            var topic=new HashSet<string>();foreach(Match m in Regex.Matches(output.RecentSpokenText.ToLowerInvariant(),@"[a-z]{4,}"))topic.Add(m.Value);
            foreach(Match m in Regex.Matches(text.ToLowerInvariant(),@"[a-z]{4,}"))if(topic.Contains(m.Value))addressed=true;
            if(!addressed)return false;
        }
        lastHeard=text.Length>90?text.Substring(0,90)+"...":text;heardAt=Time.unscaledTime;
        chat=FindAnyObjectByType<ChatUIManager>();homeChat=FindAnyObjectByType<HomeUIManager>();
        if(chat!=null)chat.SubmitVoiceTranscription(text);else homeChat?.SubmitVoiceTranscription(text);
        return chat!=null||homeChat!=null;
    }
    /// <summary>Short pill wording: a problem stays visible, a fresh transcript shows briefly, otherwise the hint.</summary>
    private string PillText(bool on,string hint)
    {
        string current=state??"";
        // A failed request is not a lasting fault: after a few seconds the pill invites the next try.
        if((current==SpeechUnreachable||current==SpeechSlow||current==SpeechWarming&&!recognizing&&pending.Count==0)&&Time.unscaledTime-speechFailedAt>10f&&!recognizing){state=current=listening?"Listening":"Microphone off";}
        if(current==SpeechWarming){if(statusDot!=null)statusDot.color=LumenUiStyle.Mute;return current;}
        bool problem=current.StartsWith("No microphone")||current.StartsWith("Microphone unavailable")||current.StartsWith("Speech service")||current==SpeechUnreachable||current==SpeechSlow||current==MicrophoneSilent||current.Contains("unavailable");
        // The microphone heard sound but no words: say so, so a quiet voice does not look like a broken mic.
        if(!problem&&on&&current!="Hearing you"&&Time.unscaledTime-heardNothingAt<4f&&Time.unscaledTime-heardAt>4f)
        {if(statusDot!=null)statusDot.color=LumenUiStyle.Mute;return "Didn't catch that. Try again, a little closer";}
        if(statusDot!=null)statusDot.color=problem?LumenUiStyle.Alert:on?LumenUiStyle.Ready:LumenUiStyle.Mute;
        if(problem)return current.Length>64?current.Substring(0,61)+"…":current;
        if(!string.IsNullOrEmpty(lastHeard)&&Time.unscaledTime-heardAt<6f)return "Heard: “"+(lastHeard.Length>26?lastHeard.Substring(0,24)+"…":lastHeard)+"”";
        return hint;
    }
    private void BuildControl()
    {
        // A compact pill at the bottom centre, on the same 1280×720 scale as the world HUD.
        statusCanvas=new GameObject("Voice listening control",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=statusCanvas.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=120;
        var scaler=statusCanvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
        var group=LumenUiStyle.Group(statusCanvas.transform,"HudBottomCentre",LumenUiStyle.Corner.BottomCenter);
        var button=new GameObject("Toggle microphone",typeof(RectTransform),typeof(Image),typeof(Button));button.transform.SetParent(group,false);
        button.GetComponent<Button>().targetGraphic=button.GetComponent<Image>();button.GetComponent<Button>().onClick.AddListener(ToggleListening);
        statusDot=LumenUiStyle.Dot(button.transform,"Microphone dot",LumenUiStyle.Mute,Vector2.zero,Vector2.one);
        var label=new GameObject("Microphone status",typeof(RectTransform),typeof(TextMeshProUGUI));label.transform.SetParent(button.transform,false);
        statusText=label.GetComponent<TextMeshProUGUI>();statusText.font=LumenUiStyle.Font;
        statusText.fontSize=13;statusText.alignment=TextAlignmentOptions.MidlineLeft;statusText.raycastTarget=false;statusText.richText=true;statusText.color=new Color(.92f,.90f,1f,.92f);statusText.text="Press <b>M</b> to talk  ·  hold <b>V</b>";
        LumenUiStyle.StyleButton(button.GetComponent<Button>(),false,null,12f,LumenUiStyle.Chip);
        LumenUiStyle.FitToContent(button.GetComponent<Button>(),14f,7f,0f,8f);
        group.gameObject.AddComponent<HudOverlapAvoider>();
    }
    private void OnDisable(){if(Instance==this)StopMicrophone();}
    private void OnDestroy(){if(Instance!=this)return;StopMicrophone();LumenInferenceFrameBudget.SetRecognizing(false);if(statusCanvas!=null)Destroy(statusCanvas);Instance=null;}
}

/// <summary>
/// Keeps the bottom-centre microphone pill clear of the world HUD's bottom corners. With large text on a
/// small screen the exhibit card grew underneath it; the pill now slides right of the card, or rises above it.
/// </summary>
public sealed class HudOverlapAvoider : MonoBehaviour
{
    private RectTransform self;
    private float next;
    private Vector2 home;
    private bool homeKnown;
    private readonly Vector3[] corners = new Vector3[4];

    private void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + .25f;
        if (self == null) self = (RectTransform)transform;
        if (!homeKnown) { home = self.anchoredPosition; homeKnown = true; }
        var canvas = GetComponentInParent<Canvas>();
        float scale = canvas != null ? Mathf.Max(.01f, canvas.scaleFactor) : 1f;
        self.anchoredPosition = home;
        Rect mine = ScreenRect(self);
        Rect left = Find("HudBottomLeft"), right = Find("HudBottomRight");
        const float gap = 12f;
        if (left.width > 0f && mine.Overlaps(left))
        {
            float shift = left.xMax + gap - mine.xMin;
            Rect moved = new Rect(mine.x + shift, mine.y, mine.width, mine.height);
            if (right.width <= 0f || !moved.Overlaps(right)) self.anchoredPosition = home + new Vector2(shift / scale, 0f);
            else self.anchoredPosition = home + new Vector2(0f, (left.yMax + gap - mine.yMin) / scale);
        }
        else if (right.width > 0f && mine.Overlaps(right))
            self.anchoredPosition = home + new Vector2(0f, (right.yMax + gap - mine.yMin) / scale);
    }

    private Rect Find(string name)
    {
        var go = GameObject.Find(name);
        if (go == null || !go.activeInHierarchy) return new Rect();
        var rect = go.transform as RectTransform;
        return rect != null ? ScreenRect(rect) : new Rect();
    }

    private Rect ScreenRect(RectTransform rect)
    {
        rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
}

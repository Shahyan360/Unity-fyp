using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class AIClient : MonoBehaviour
{
    private static string sharedSessionId;
    [SerializeField] private AppConfig appConfig;
    [SerializeField] private string fallbackBackendUrl="http://127.0.0.1:5000";
    private UnityWebRequest activeRequest;
    private int generation;
    private string partial="", interrupted="";
    public string SessionId {get;private set;}
    public string BackendUrl
    {
        get
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var page)
                && (page.Scheme == Uri.UriSchemeHttps || page.Scheme == Uri.UriSchemeHttp))
                return page.GetLeftPart(UriPartial.Authority) + "/api";
#endif
            return (appConfig != null && !string.IsNullOrWhiteSpace(appConfig.backendUrl) ? appConfig.backendUrl : fallbackBackendUrl).TrimEnd('/');
        }
    }
    private void Awake(){SessionId=sharedSessionId;if(appConfig==null)appConfig=FindAnyObjectByType<AppConfig>();EmbodiedExperienceBootstrap.Ensure(this);}
    public void CancelLocalRequest(){generation++;interrupted=partial;partial="";activeRequest?.Abort();activeRequest=null;}
    public void CancelRequest(){CancelLocalRequest();GeminiLiveConversation.Instance?.CancelReply();}
    public void AdoptSessionId(string id){if(!string.IsNullOrWhiteSpace(id))SessionId=sharedSessionId=id;}
    public void ResetSession()
    {
        string old=SessionId;FindAnyObjectByType<SocialCoachingController>()?.EndPractice();CancelRequest();SessionId=sharedSessionId=null;
        VisitorConversationMemory.Reset();if(!string.IsNullOrWhiteSpace(old))StartCoroutine(DeleteSession(old));
    }
    private IEnumerator DeleteSession(string id)
    {
        using(var request=UnityWebRequest.Delete(BackendUrl+"/sessions/"+UnityWebRequest.EscapeURL(id)))
        {request.timeout=5;yield return request.SendWebRequest();}
    }
    private void OnDestroy(){CancelRequest();}

    [Serializable] private sealed class Packet {public string @event,text;public ChatResponse result;}
    private sealed class Lines : DownloadHandlerScript
    {
        private readonly Decoder decoder=Encoding.UTF8.GetDecoder();
        private readonly StringBuilder pending=new StringBuilder();
        private readonly Queue<string> lines=new Queue<string>();
        private readonly char[] chars=new char[32768];
        public Lines():base(new byte[16384]){}
        protected override bool ReceiveData(byte[] data,int count)
        {
            if(data==null||count==0)return true;
            lock(lines)
            {
                int n=decoder.GetChars(data,0,count,chars,0);
                for(int i=0;i<n;i++)if(chars[i]=='\n'){lines.Enqueue(pending.ToString());pending.Clear();}else pending.Append(chars[i]);
                return pending.Length<65536&&lines.Count<4096;
            }
        }
        public string Take(){lock(lines)return lines.Count>0?lines.Dequeue():null;}
    }
    public IEnumerator SendChatMessage(string query,string scenario,string objectName,string objectDescription,
        Action<ChatResponse> onSuccess,Action<string> onError,Action<string> onSentence=null,Action<string> onPartial=null,
        ObjectMetadata targetSnapshot=null, bool describingTarget=false)
    {
        if(string.IsNullOrWhiteSpace(query)){onError?.Invoke("Please enter a message.");yield break;}
        int ticket=++generation;partial="";
        VisitorConversationMemory.ObservePreference(query);
        if(LumenPreferences.GetInt("Lumen.Offline",0)!=0)
        {
            var local=VoiceCommandRouter.Execute(query);
            string message=local.handled?local.reason:LumenOfflineGuide.Reply(query,objectName,objectDescription);
            onSuccess?.Invoke(new ChatResponse{response=message,action="idle",emotion="friendly",scenario=scenario});yield break;
        }
        var live=GeminiLiveConversation.Instance;
        if (VoiceCommandRouter.IsReturnHomeRequest(query))
        {
            var travel = VoiceCommandRouter.Execute(query);
            onSuccess?.Invoke(new ChatResponse { response=travel.reason, action="idle", emotion="friendly", scenario=scenario, response_source="local-action" });
            yield break;
        }
        if(live!=null&&live.Selected&&!live.VoiceOnly)
        {
            if(!string.IsNullOrWhiteSpace(objectName))
            {
                foreach(var person in FindObjectsByType<ObjectMetadata>(FindObjectsInactive.Exclude))
                    if(person.category=="Person"&&person.GetDisplayName()==objectName){live.SelectPartner(person);break;}
            }
            float deadline=Time.realtimeSinceStartup+12;
            while(!live.Ready&&Time.realtimeSinceStartup<deadline){if(ticket!=generation)yield break;yield return null;}
            bool done=false;
            if(!live.SendText(query,response=>{if(ticket==generation)onSuccess?.Invoke(response);done=true;},
                text=>{partial=text;onPartial?.Invoke(text);},message=>{if(ticket==generation)onError?.Invoke(message);done=true;}, targetSnapshot))
            {onError?.Invoke(live.State);yield break;}
            deadline=Time.realtimeSinceStartup+45;
            while(!done&&ticket==generation&&Time.realtimeSinceStartup<deadline)yield return null;
            if(!done&&ticket==generation){live.CancelReply();onError?.Invoke("Gemini Live did not finish this turn. Please try again.");}
            yield break;
        }
        var identity=FindAnyObjectByType<ScenarioCharacterIdentity>();
        if(VoiceCommandRouter.TryExecute(query,out string acknowledgement))
        {onSuccess?.Invoke(new ChatResponse{response=acknowledgement,action="idle",emotion="friendly",scenario=scenario,response_source="local-action"});yield break;}
        if(live!=null&&live.Images!=null)
        {
            live.Images.BeginQuestion(!string.IsNullOrWhiteSpace(objectName) && System.Text.RegularExpressions.Regex.IsMatch(query,@"(?i)\b(this|that|looking at)\b") ? "What is " + objectName : query,true);
            live.Images.CompleteAnswer("",BackendUrl);
        }
        string memoryContext=VisitorConversationMemory.Context(string.IsNullOrWhiteSpace(objectName)?identity?.ConversationId??"kai":objectName);
        var gaze=FindAnyObjectByType<ObjectRaycaster>();
        var target = targetSnapshot != null ? targetSnapshot : gaze?.RefreshTarget();
        string worldContext=(target!=null?"Looking at: "+target.ToAIContext()+". ":"")+WorldStateContext.Snapshot();
        if(memoryContext.Length>800)memoryContext=memoryContext.Substring(0,800);
        if(worldContext.Length>650)worldContext=worldContext.Substring(0,650);
        var body=new ChatRequest{query=query,scenario=scenario,object_name=objectName,object_description=objectDescription,
            object_category=live!=null&&live.Partner!=null&&live.Partner.GetDisplayName()==objectName?"Person":target!=null&&target.GetDisplayName()==objectName?target.category:"",
            session_id=SessionId,speaker_id=identity!=null&&(describingTarget||string.IsNullOrWhiteSpace(objectName)||objectName==identity.DisplayName)?identity.ConversationId:"",
            interrupted_response=interrupted,world_context=memoryContext+" "+worldContext,coaching_active=FindAnyObjectByType<SocialCoachingController>()?.IsActive??false};interrupted="";
        // Fewer frames while the shared GPU generates the answer; restored however this turn ends.
        LumenInferenceFrameBudget.Begin();
        try
        {
        using(var request=new UnityWebRequest(BackendUrl+"/chat/stream","POST"))
        {
            var lines=new Lines();request.downloadHandler=lines;
            request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
            request.SetRequestHeader("Content-Type","application/json");request.timeout=40;activeRequest=request;
            var operation=request.SendWebRequest();ChatResponse final=null;string error=null;bool spoken=false;
            while(true)
            {
                if(ticket!=generation)yield break;
                string line;
                while((line=lines.Take())!=null)
                {
                    Packet packet=null;
                    try{packet=JsonUtility.FromJson<Packet>(line);}catch(Exception e){error="Could not read the local reply: "+e.Message;}
                    if(packet==null)continue;
                    if(packet.@event=="delta"){partial+=packet.text;onPartial?.Invoke(partial);}
                    // Hybrid sends one complete, locally authored answer to Gemini TTS.
                    // Text still streams immediately; local speech keeps sentence playback.
#if !UNITY_WEBGL || UNITY_EDITOR
                    else if(packet.@event=="sentence"&&onSentence!=null&&(live==null||!live.VoiceOnly)){onSentence(packet.text);spoken=true;}
                    // A short acknowledgement voiced ahead of time ("Good question."): the guide
                    // answers at once while the local model writes. Voice only; not the answer.
                    else if(packet.@event=="ack"&&onSentence!=null&&(live==null||!live.VoiceOnly))onSentence(packet.text);
#endif
                    else if(packet.@event=="done")final=packet.result;
                    else if(packet.@event=="error")error=packet.text;
                }
                if(operation.isDone)break;
                yield return null;
            }
            activeRequest=null;
            if(final!=null&&!string.IsNullOrWhiteSpace(final.response))
            {
                live?.Images?.CompleteAnswer(final.response,BackendUrl);
                final.spoken_stream=spoken;
                if(!string.IsNullOrWhiteSpace(final.session_id))SessionId=sharedSessionId=final.session_id;
                VisitorConversationMemory.Record(!string.IsNullOrWhiteSpace(objectName)?objectName:identity!=null?identity.ConversationId:"kai",query,final.response);FindAnyObjectByType<SocialCoachingController>()?.CompleteTurn(query,System.Guid.NewGuid().ToString("N"));partial="";onSuccess?.Invoke(final);
            }
            else onError?.Invoke(error??("Local conversation unavailable. Check the backend on "+BackendUrl+". "+request.error));
        }
        }
        finally{LumenInferenceFrameBudget.End();}
    }
}

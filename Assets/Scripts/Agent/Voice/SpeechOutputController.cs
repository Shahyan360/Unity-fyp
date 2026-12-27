using PlayerPrefs = LumenPreferences;
using System;
using System.Collections;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Speaks application replies through configured TTS, with local Windows fallback.</summary>
public sealed class SpeechOutputController : MonoBehaviour
{
    [SerializeField] private TMP_Text liveCaption;
    [SerializeField] private AudioSource speaker;
    [SerializeField] private float captionSeconds = 8f;
    [SerializeField, Range(0, 100)] private int speechVolume = 90;
    [SerializeField, Range(-5, 5)] private int speechRate = 0;
    private float clearAt;
    private string readyCaption = string.Empty;
    private Coroutine speechRoutine;
    private string activeWavePath;
    private System.Diagnostics.Process synthesisProcess;
    private AgentAnimator activeCharacter;
    private AudioClip activeClip;
    private UnityWebRequest synthesisRequest;
    private struct QueuedSpeech {public string text,voice,label;public AgentAnimator character;public int rate;public float pitch;}
    private readonly System.Collections.Generic.Queue<QueuedSpeech> queue=new System.Collections.Generic.Queue<QueuedSpeech>();
    private Coroutine queueRoutine;
    private float lastAudioAt=-100;
    public string RecentSpokenText {get;private set;}="";
    public bool WasRecentlySpeaking => IsSpeaking||Time.unscaledTime-lastAudioAt<1.2f;
    private bool ducked;
    public void SetVoiceVolume(float value){speechVolume=Mathf.RoundToInt(Mathf.Clamp01(value)*100);if(speaker!=null)speaker.volume=value*(ducked?.18f:1);}
    public void SetListeningDucked(bool value){ducked=value;SetVoiceVolume(LumenPreferences.GetInt("Lumen.SpeechVolume",90)/100f);}
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void LumenSpeak(string text, float volume, float rate, float pitch);
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void LumenCancelSpeech();
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int LumenIsSpeaking();
#endif
    public void CancelSpeech()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        LumenCancelSpeech();
#endif
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if(queueRoutine!=null)StopCoroutine(queueRoutine);queueRoutine=null;queue.Clear();
        if(speechRoutine!=null)StopCoroutine(speechRoutine);speechRoutine=null;StopCurrentSpeech();
        SetListeningDucked(false);
#endif
    }
    public void EnqueueAs(string text,string voice,string label,AgentAnimator character,int rate=0,float pitch=1)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if(string.IsNullOrWhiteSpace(text))return;
        RecentSpokenText=(RecentSpokenText+" "+text).Trim();if(RecentSpokenText.Length>1200)RecentSpokenText=RecentSpokenText.Substring(RecentSpokenText.Length-1200);
        // The Windows fallback voice starts a process per item, so only neural speech is chunked.
        foreach(var part in neuralReady?SpeechChunks(text):new System.Collections.Generic.List<string>{text})
            queue.Enqueue(new QueuedSpeech{text=part,voice=voice,label=label,character=character,rate=rate,pitch=pitch});
        if(queueRoutine==null)queueRoutine=StartCoroutine(PlayQueue());
#endif
    }
    /// <summary>Splits long replies at sentence and clause boundaries so the first words
    /// are voiced after a short synthesis while the rest is prepared during playback.</summary>
    private static readonly string[] OpeningBreakWords={"and","but","so","because","by","with","which","that","while","when","where","to","from","into","for","as","if","or","after","before","since","until","through"};
    public static System.Collections.Generic.List<string> SpeechChunks(string text,int minimumWords=6,int splitAboveWords=12)
    {
        var chunks=new System.Collections.Generic.List<string>();
        foreach(var sentence in System.Text.RegularExpressions.Regex.Split(text.Trim(),@"(?<=[.!?])\s+"))
        {
            if(string.IsNullOrWhiteSpace(sentence))continue;
            if(sentence.Split(' ').Length<=splitAboveWords){chunks.Add(sentence.Trim());continue;}
            var current=new StringBuilder();
            foreach(var clause in System.Text.RegularExpressions.Regex.Split(sentence,@"(?<=[,;:\u2014])\s+"))
            {
                if(current.Length>0)current.Append(' ');
                current.Append(clause.Trim());
                if(current.ToString().Split(' ').Length>=minimumWords){chunks.Add(current.ToString());current.Clear();}
            }
            if(current.Length>0)
            {
                // Never leave a tiny trailing fragment on its own.
                if(chunks.Count>0&&current.ToString().Split(' ').Length<3)chunks[chunks.Count-1]+=" "+current;
                else chunks.Add(current.ToString());
            }
        }
        if(chunks.Count==0)chunks.Add(text.Trim());
        // Merge neighbours that are short together: fewer requests, same quick start.
        var merged=new System.Collections.Generic.List<string>();
        foreach(var chunk in chunks)
        {
            if(merged.Count>0&&merged[merged.Count-1].Split(' ').Length+chunk.Split(' ').Length<=splitAboveWords)
                merged[merged.Count-1]+=" "+chunk;
            else merged.Add(chunk);
        }
        // A short opening clause (3-7 words) is voiced first: it synthesises in a
        // fraction of the time, so the guide starts speaking almost with the text.
        if(merged.Count>0)
        {
            var first=System.Text.RegularExpressions.Regex.Match(merged[0],@"^((?:\S+\s+){2,6}?\S+[,;:\u2014])\s+(.+)$");
            if(first.Success&&first.Groups[2].Value.Split(' ').Length>=3){merged[0]=first.Groups[1].Value;merged.Insert(1,first.Groups[2].Value);}
            // Still long (no early comma): break before a joining word. A 23-word opener took
            // 2.4 s to synthesise on the development PC and much longer beside the 3D world.
            var words=merged[0].Split(' ');
            if(words.Length>10)
                for(int i=4;i<=9;i++)
                {
                    string word=words[i].Trim().ToLowerInvariant();
                    if(System.Array.IndexOf(OpeningBreakWords,word)<0||words.Length-i<3)continue;
                    merged.Insert(1,string.Join(" ",words,i,words.Length-i));
                    merged[0]=string.Join(" ",words,0,i);
                    break;
                }
        }
        return merged;
    }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    // The next queued sentence is synthesised while the current one plays, so a
    // streamed answer is spoken without a pause between sentences.
    private UnityWebRequest prefetchRequest;
    private QueuedSpeech prefetchItem;
    private IEnumerator PlayQueue()
    {
        for(int attempt=0;attempt<2&&!neuralConfigKnown;attempt++)yield return RefreshSpeechConfig();
        yield return AwaitLoadingVoice();
        while(queue.Count>0||prefetchRequest!=null)
        {
            QueuedSpeech item;UnityWebRequest request;
            if(prefetchRequest!=null){item=prefetchItem;request=prefetchRequest;prefetchRequest=null;}
            else{item=queue.Dequeue();request=neuralReady?BeginNeural(item.text,item.voice,item.label,item.character):null;}
            activeCharacter=item.character;speaker.pitch=item.pitch;
            if(liveCaption!=null)liveCaption.text=item.label.ToUpperInvariant()+"  /  SPEAKING";
            clearAt=Time.unscaledTime+captionSeconds;
            bool played=false;
            if(request!=null)
            {
                synthesisRequest=request;PlaybackStage="Local neural synthesis";
                while(!request.isDone){Prefetch();yield return null;}
                synthesisRequest=null;
                if(request.result==UnityWebRequest.Result.Success)
                {
                    activeClip=DownloadHandlerAudioClip.GetContent(request);
                    speaker.clip=activeClip;speaker.pitch=1f;speaker.Play();
                    if(activeCharacter!=null)activeCharacter.BeginSpeech(speaker);
                    LastSpeechEngine=request.GetResponseHeader("X-Lumen-Speech-Engine")??"piper";
                    PlaybackStage="Playing local neural voice";played=true;
                    while(speaker.isPlaying){Prefetch();yield return null;}
                    if(activeCharacter!=null)activeCharacter.EndSpeech();
                    speaker.clip=null;Destroy(activeClip);activeClip=null;activeCharacter=null;
                }
                request.Dispose();
            }
            if(!played)yield return SynthesizeAndPlay(item.text,item.voice,item.rate,item.label,request==null);
        }
        queueRoutine=null;
    }
    // While the backend reports the natural voice loading (the first seconds of a
    // session), wait for it rather than reading the reply in the Windows voice.
    // The reply text is already in the transcript, so only the audio is later.
    private const float LoadingVoiceWaitSeconds = 12f;
    private IEnumerator AwaitLoadingVoice()
    {
        if(neuralReady||!neuralLoading)yield break;
        float until=Time.unscaledTime+LoadingVoiceWaitSeconds;
        PlaybackStage="Waiting for the local neural voice";
        awaitingVoice=true;
        while(!neuralReady&&neuralLoading&&Time.unscaledTime<until)
        {
            yield return new WaitForSecondsRealtime(1f);
            yield return RefreshSpeechConfig();
        }
        awaitingVoice=false;
        if(!neuralReady||queue.Count==0)yield break;
        // Items queued before the voice was ready were not split into clauses.
        var pending=new System.Collections.Generic.List<QueuedSpeech>(queue);queue.Clear();
        foreach(var item in pending)
            foreach(var part in SpeechChunks(item.text))
                queue.Enqueue(new QueuedSpeech{text=part,voice=item.voice,label=item.label,character=item.character,rate=item.rate,pitch=item.pitch});
    }
    private void Prefetch()
    {
        if(prefetchRequest!=null||queue.Count==0||!neuralReady)return;
        prefetchItem=queue.Dequeue();
        prefetchRequest=BeginNeural(prefetchItem.text,prefetchItem.voice,prefetchItem.label,prefetchItem.character);
    }
    private UnityWebRequest BeginNeural(string text,string voiceName,string speakerLabel,AgentAnimator character)
    {
        var identity=character!=null?character.GetComponent<ScenarioCharacterIdentity>():null;
        string voice=identity!=null?identity.NeuralSpeakerLabel:(voiceName??"").Contains("Zira")?"p229":"p226";
        var client=FindAnyObjectByType<AIClient>();
        var request=UnityWebRequestMultimedia.GetAudioClip((client!=null?client.BackendUrl:"http://127.0.0.1:5000")+"/speech/synthesize",AudioType.WAV);
        request.method="POST";
        request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new NeuralVoiceRequest{
            text=text,speaker=voice,speaker_id=identity!=null?identity.ConversationId:"",
            object_name=identity==null?speakerLabel:"",voice_name=identity!=null?identity.CloudVoiceName:""})));
        request.SetRequestHeader("Content-Type","application/json");
        request.timeout=speechEngine=="gemini-tts"?40:20;
        request.SendWebRequest();
        return request;
    }
#endif
#if UNITY_WEBGL && !UNITY_EDITOR
    public bool IsSpeaking => LumenIsSpeaking() != 0;
#else
    public bool IsSpeaking => speaker != null && speaker.isPlaying;
#endif
    public string PlaybackStage { get; private set; } = "Idle";
    public string LastSpeechEngine { get; private set; } = "";
    // Shared across scene loads: every world has its own controller instance.
    private static string configuredSpeechEngine = "";
    public string ConfiguredSpeechEngine => configuredSpeechEngine;
    public bool IsSpeechPending => speechRoutine != null || queueRoutine != null;
    public void SetVoiceMuted(bool muted)
    {
        if (speaker != null) speaker.mute = muted;
        if (muted) CancelSpeech();
    }

    private void Awake()
    {
        if (liveCaption == null)
            liveCaption = GameObject.Find("StatusText")?.GetComponent<TMP_Text>();
        if (speaker == null)
            speaker = GetComponent<AudioSource>();
        if (speaker == null)
            speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        LumenAudioMix.Route(speaker,"Speech");
        speaker.spatialBlend = 0f;
        SetVoiceVolume(LumenPreferences.GetInt("Lumen.SpeechVolume",90)/100f);
        speaker.mute = PlayerPrefs.GetInt("Lumen.MuteVoice", 0) != 0;
    }

    public void BindCaption(TMP_Text caption)
    {
        liveCaption = caption;
        readyCaption = caption != null ? caption.text : string.Empty;
    }

    public void Speak(string text)
    {
        SpeakAs(text, string.Empty);
    }

    public void SpeakAs(string text, string voiceName)
    {
        SpeakAs(text, voiceName, "Guide");
    }

    public void SpeakAs(string text, string voiceName, string speakerLabel)
    {
        SpeakAs(text, voiceName, speakerLabel, null, speechRate, 1f);
    }

    public void SpeakAs(string text, string voiceName, string speakerLabel, AgentAnimator character, int rate = 0, float pitch = 1f)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        CancelSpeech();RecentSpokenText=text;
        if (liveCaption != null)
        {
            string label = string.IsNullOrWhiteSpace(speakerLabel) ? "Guide" : speakerLabel.Trim();
            // Full accessible captions are retained in the chat transcript.
            liveCaption.text = label.ToUpperInvariant() + "  /  SPEAKING";
            clearAt = Time.unscaledTime + Mathf.Max(captionSeconds, text.Length * 0.045f);
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (speechRoutine != null) StopCoroutine(speechRoutine);
        StopCurrentSpeech();
        activeCharacter = character;
        speaker.pitch = Mathf.Clamp(pitch, 0.9f, 1.1f);
        // Also while the voice state is unknown: the first poll can time out while the
        // backend is busy loading the voice, and the reply was then read by Windows.
        if (!neuralReady && (neuralLoading || !neuralConfigKnown))
        {
            // The queue waits for the loading natural voice, then splits the reply.
            queue.Enqueue(new QueuedSpeech{text=text,voice=voiceName,label=speakerLabel,character=character,rate=Mathf.Clamp(rate,-5,5),pitch=Mathf.Clamp(pitch,0.9f,1.1f)});
            queueRoutine = StartCoroutine(PlayQueue());
            return;
        }
        if (neuralReady)
        {
            // Neural voices: clause chunks with prefetch start speaking sooner.
            foreach (var part in SpeechChunks(text))
                queue.Enqueue(new QueuedSpeech{text=part,voice=voiceName,label=speakerLabel,character=character,rate=Mathf.Clamp(rate,-5,5),pitch=Mathf.Clamp(pitch,0.9f,1.1f)});
            queueRoutine = StartCoroutine(PlayQueue());
            return;
        }
        speechRoutine = StartCoroutine(SynthesizeAndPlay(text, voiceName, Mathf.Clamp(rate, -5, 5), speakerLabel));
#elif UNITY_WEBGL && !UNITY_EDITOR
        if (speaker != null && !speaker.mute)
        {
            LumenSpeak(text, speechVolume / 100f, Mathf.Clamp(1f + rate * .07f, .6f, 1.4f), pitch);
            LastSpeechEngine = "browser";
        }
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [Serializable] private sealed class NeuralVoiceConfig { public bool ready, loading; public string engine; }
    [Serializable] private sealed class NeuralVoiceRequest { public string text, speaker, speaker_id, object_name, voice_name; }
    // Readiness is shared across scenes. Previously each new world started with
    // neuralReady=false until its first poll, so a reply spoken right after a
    // scene change used the slow Windows voice instead of the character's Piper voice.
    private static bool neuralReady;
    private static bool neuralLoading;
    private static bool neuralConfigKnown;
    private static int failedConfigPolls;
    private static string speechEngine="piper";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedSpeechState()
    {
        neuralReady=neuralLoading=neuralConfigKnown=false;failedConfigPolls=0;speechEngine="piper";configuredSpeechEngine="";
    }
    private IEnumerator Start()
    {
        while(enabled)
        {
            yield return RefreshSpeechConfig();
            yield return new WaitForSecondsRealtime(10);
        }
    }
    private IEnumerator RefreshSpeechConfig()
    {
        var client=GetComponent<AIClient>();
        if(client==null)client=FindAnyObjectByType<AIClient>();
        using(var request=UnityWebRequest.Get((client!=null?client.BackendUrl:"http://127.0.0.1:5000")+"/speech/config"))
        {
            // Longer until the first answer: the backend is slow to reply while it loads the voice.
            request.timeout=neuralConfigKnown?2:5;
            yield return request.SendWebRequest();
            if(request.result==UnityWebRequest.Result.Success)
            {
                NeuralVoiceConfig config=null;
                try { config=JsonUtility.FromJson<NeuralVoiceConfig>(request.downloadHandler.text); } catch(Exception) {}
                neuralReady=config!=null&&config.ready;
                neuralLoading=config!=null&&!config.ready&&config.loading;
                if(config!=null)speechEngine=configuredSpeechEngine=config.engine??"piper";
                neuralConfigKnown=true;failedConfigPolls=0;
            }
            // One slow poll while the backend is busy must not switch replies to the
            // Windows voice. A failed synthesis request below still falls back at once.
            else if(++failedConfigPolls>=2)neuralReady=neuralLoading=false;
        }
    }
    private IEnumerator SynthesizeAndPlay(string text, string voiceName, int rate, string speakerLabel, bool allowNeural = true)
    {
        if(!neuralConfigKnown)yield return RefreshSpeechConfig();
        if(neuralReady&&allowNeural)
        {
            var identity=activeCharacter!=null?activeCharacter.GetComponent<ScenarioCharacterIdentity>():null;
            string voice=identity!=null?identity.NeuralSpeakerLabel:(voiceName??"").Contains("Zira")?"p229":"p226";
            var client=FindAnyObjectByType<AIClient>();
            string url=(client!=null?client.BackendUrl:"http://127.0.0.1:5000")+"/speech/synthesize";
            using(var request=UnityWebRequestMultimedia.GetAudioClip(url,AudioType.WAV))
            {
                request.method="POST";
                request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new NeuralVoiceRequest{
                    text=text,speaker=voice,speaker_id=identity!=null?identity.ConversationId:"",
                    object_name=identity==null?speakerLabel:"",voice_name=identity!=null?identity.CloudVoiceName:""})));
                request.SetRequestHeader("Content-Type","application/json");
                request.timeout=speechEngine=="gemini-tts"?40:12;
                synthesisRequest=request;
                PlaybackStage=speechEngine=="gemini-tts"?"Gemini speech synthesis":"Local neural synthesis";
                yield return request.SendWebRequest();
                synthesisRequest=null;
                if(request.result==UnityWebRequest.Result.Success)
                {
                    activeClip=DownloadHandlerAudioClip.GetContent(request);
                    speaker.clip=activeClip;speaker.pitch=1f;speaker.Play();
                    if(activeCharacter!=null)activeCharacter.BeginSpeech(speaker);
                    LastSpeechEngine=request.GetResponseHeader("X-Lumen-Speech-Engine")??"piper";
                    PlaybackStage=LastSpeechEngine=="gemini-tts"?"Playing Gemini voice":"Playing local neural voice";
                    while(speaker.isPlaying)yield return null;
                    if(activeCharacter!=null)activeCharacter.EndSpeech();
                    speaker.clip=null;Destroy(activeClip);activeClip=null;activeCharacter=null;speechRoutine=null;
                    yield break;
                }
                if(speechEngine=="gemini-tts")Debug.LogWarning("Gemini speech is unavailable; using the local voice for this answer.");
            }
        }

        PlaybackStage = "Starting local synthesis";
        LastSpeechEngine = "windows";
        activeWavePath = Path.Combine(Path.GetTempPath(), "LumenSpeech-" + Guid.NewGuid().ToString("N") + ".wav");
        string textBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        string pathBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(activeWavePath));
        string voiceBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(voiceName ?? string.Empty));
        string script = "$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.Speech; " +
            "$p=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + pathBase64 + "')); " +
            "$t=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + textBase64 + "')); " +
            "$n=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + voiceBase64 + "')); " +
            "$v=New-Object System.Speech.Synthesis.SpeechSynthesizer; $v.Rate=" + rate + "; $v.Volume=100; " +
            "if($n){try{$v.SelectVoice($n)}catch{}}; " +
            "$v.SetOutputToWaveFile($p); $v.Speak($t); $v.Dispose();";
        string encodedCommand = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + encodedCommand,
            CreateNoWindow = true,
            WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
            UseShellExecute = false,
            // A Windows GUI player has no console output handle to inherit.
            // Give native voice tools valid pipes and drain both streams.
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        string startError = string.Empty;
        System.Threading.Tasks.Task<string> stderr = null;
        System.Threading.Tasks.Task<string> stdout = null;
        try
        {
            synthesisProcess = System.Diagnostics.Process.Start(start);
            if (synthesisProcess != null)
            {
                stderr = synthesisProcess.StandardError.ReadToEndAsync();
                stdout = synthesisProcess.StandardOutput.ReadToEndAsync();

            }
        }
        catch (Exception exception) { startError = exception.Message; }
        if (synthesisProcess == null)
        {
            Debug.LogWarning("Offline voice could not start on this device. " + startError);
            CleanupSpeechFile();
            yield break;
        }
        float synthesisDeadline = Time.realtimeSinceStartup + 30f;
        PlaybackStage = "Waiting for local synthesis";
        while (!synthesisProcess.HasExited)
        {
            if (Time.realtimeSinceStartup >= synthesisDeadline)
            {
                Debug.LogWarning("Offline voice synthesis exceeded 30 seconds. The response remains available in captions.");
                StopCurrentSpeech();
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.05f);
        }
        PlaybackStage = "Draining local voice output";
        while ((stderr != null && !stderr.IsCompleted) || (stdout != null && !stdout.IsCompleted)) yield return null;
        string error = stderr != null && stderr.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? stderr.Result : string.Empty;
        if (synthesisProcess.ExitCode != 0)
        {
            Debug.LogWarning("Offline voice synthesis failed: " + error);
            CleanupSpeechFile();
            yield break;
        }

        string uri = new Uri(activeWavePath).AbsoluteUri;
        PlaybackStage = "Loading generated audio";
        using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.WAV))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("Offline voice audio could not be played: " + request.error);
                CleanupSpeechFile();
                yield break;
            }
            AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
            if (clip != null && speaker != null)
            {
                activeClip = clip;
                speaker.Stop();
                speaker.clip = clip;
                speaker.Play();
                PlaybackStage = "Playing local audio";
                if (activeCharacter != null) activeCharacter.BeginSpeech(speaker);
                while (speaker != null && speaker.isPlaying) yield return null;
                if (activeCharacter != null) activeCharacter.EndSpeech();
                activeCharacter = null;
                speaker.Stop();
                speaker.clip = null;
                Destroy(clip);
                activeClip = null;
            }
        }
        CleanupSpeechFile();
        speechRoutine = null;
    }

    private void StopCurrentSpeech()
    {
        awaitingVoice=false;
        if(prefetchRequest!=null)
        {
            var pending=prefetchRequest;prefetchRequest=null;
            try{pending.Abort();pending.Dispose();}catch(ObjectDisposedException){}
        }
        if(synthesisRequest!=null)
        {
            var pending=synthesisRequest;synthesisRequest=null;
            try{pending.Abort();}catch(ObjectDisposedException){}
        }
        if (speaker != null) speaker.Stop();
        if (activeCharacter != null) activeCharacter.EndSpeech();
        activeCharacter = null;
        if (activeClip != null)
        {
            if (speaker != null) speaker.clip = null;
            Destroy(activeClip);
            activeClip = null;
        }
        if (synthesisProcess != null)
        {
            try { if (!synthesisProcess.HasExited) synthesisProcess.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            synthesisProcess.Dispose();
            synthesisProcess = null;
        }
        CleanupSpeechFile();
    }

    // Kokoro runs on the same small GPU as the 3D world: while a neural voice is being
    // synthesised the world renders at 30 fps, as it does while a local answer is written.
    // A first sentence in Rome took 17 s with the world at 60 fps, against 2 s with the player closed.
    private bool holdingFrameBudget;
    private bool awaitingVoice;
    private void HoldFrameBudgetWhileSynthesising()
    {
        bool busy;
        try { busy=awaitingVoice||(synthesisRequest!=null&&!synthesisRequest.isDone)||(prefetchRequest!=null&&!prefetchRequest.isDone); }
        catch(Exception) { busy=false; }
        if(busy!=holdingFrameBudget)
        {
            holdingFrameBudget=busy;
            if(busy)LumenInferenceFrameBudget.Begin();else LumenInferenceFrameBudget.End();
        }
        // Lower still until the reply's first sound (not while the voice itself is loading).
        bool firstSound;
        try { firstSound=busy&&synthesisRequest!=null&&!synthesisRequest.isDone&&(speaker==null||!speaker.isPlaying); }
        catch(Exception) { firstSound=false; }
        LumenInferenceFrameBudget.SetWaitingForFirstSound(firstSound);
    }

    private void CleanupSpeechFile()
    {
        if (synthesisProcess != null)
        {
            synthesisProcess.Dispose();
            synthesisProcess = null;
        }
        if (!string.IsNullOrEmpty(activeWavePath) && File.Exists(activeWavePath))
        {
            try { File.Delete(activeWavePath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        activeWavePath = null;
    }
#endif

    private void Update()
    {
        if(IsSpeaking)lastAudioAt=Time.unscaledTime;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        HoldFrameBudgetWhileSynthesising();
#endif
        if (liveCaption != null && clearAt > 0f && Time.unscaledTime > clearAt)
        {
            liveCaption.text = readyCaption;
            clearAt = 0f;
        }
    }

    private void OnDisable()
    {
        CancelSpeech();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (speechRoutine != null) StopCoroutine(speechRoutine);
        speechRoutine = null;
        StopCurrentSpeech();
        LumenInferenceFrameBudget.SetWaitingForFirstSound(false);
        if (holdingFrameBudget) { holdingFrameBudget = false; LumenInferenceFrameBudget.End(); }
#endif
    }
}

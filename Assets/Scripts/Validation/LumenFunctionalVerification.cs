using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Opt-in isolated acceptance of routes, exhibits, rehearsal, orders and responsive UI.</summary>
public sealed class LumenFunctionalVerification:MonoBehaviour
{
    [Serializable] private sealed class Report
    {
        public string status="Running",build,startedUtc,finishedUtc;
        public List<string> checks=new List<string>(),errors=new List<string>(),overflow=new List<string>();
    }
    private Report report;private string output;private bool finished;private float deadline;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Requested()
    {
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-lumen-functional-dir");
        if(i>=0&&i+1<args.Length)StartRun(args[i+1]);
    }
    public static bool StartRun(string path)
    {
        if(FindAnyObjectByType<LumenFunctionalVerification>()!=null||!Application.isPlaying||!LumenPreferences.IsIsolated)return false;
        var go=new GameObject("Isolated functional acceptance");DontDestroyOnLoad(go);go.AddComponent<LumenFunctionalVerification>().Begin(path);return true;
    }
    private void Begin(string path)
    {
        output=Path.GetFullPath(path);Directory.CreateDirectory(output);
        if(File.Exists(Path.Combine(output,"functional.json")))throw new InvalidOperationException("Preserve existing acceptance output.");
        report=new Report{build=Application.isEditor?"EDITOR_SOURCE_REVIEW":Application.buildGUID,startedUtc=DateTime.UtcNow.ToString("O")};deadline=Time.realtimeSinceStartup+900;
        LumenPreferences.SetInt("Lumen.Offline",1);LumenPreferences.SetInt("Lumen.VoiceEnabled",0);LumenPreferences.SetInt("Lumen.VoiceChoiceSeen",1);LumenPreferences.SetInt("Lumen.TextTier",0);LumenPreferences.Save();
        SpeechInputController.Instance?.SetListening(false);GeminiLiveConversation.Instance?.Reconnect();Application.runInBackground=true;
        Application.logMessageReceived+=Log;Check(LumenPreferences.IsIsolated,"Preferences are isolated");StartCoroutine(Run());
    }
    private void Check(bool ok,string text){report.checks.Add((ok?"PASS ":"FAIL ")+text);if(!ok)report.errors.Add(text);Save();}
    private void Save()=>File.WriteAllText(Path.Combine(output,"functional.json"),JsonUtility.ToJson(report,true));
    private void Log(string text,string stack,LogType type){if((type==LogType.Error||type==LogType.Exception||type==LogType.Assert)&&report.errors.Count<100){report.errors.Add(SceneManager.GetActiveScene().name+": "+text);Save();}}
    private void Update(){if(!finished&&report!=null&&Time.realtimeSinceStartup>deadline){Check(false,"Fifteen minute acceptance limit");Finish();}}
    private IEnumerator Load(string world)
    {
        var action=ScenarioTransitionService.RequestTravel(world);float until=Time.realtimeSinceStartup+45;
        while(!action.Terminal&&Time.realtimeSinceStartup<until)yield return null;
        yield return new WaitForSecondsRealtime(3);
        if(world=="home")
        {
            FindAnyObjectByType<LumenFrontPage>()?.StartExperience();
            yield return new WaitForSecondsRealtime(1);
        }
        string variant=ScenarioRuntimeManager.GetScenarioForScene(SceneManager.GetActiveScene().name);
        Check(action.Succeeded&&variant==(world=="home"?"general_assistant":world),"Actual world "+world+" = "+SceneManager.GetActiveScene().name+"/"+variant);
        if(world=="museum"||world=="classroom")
            Check(GameObject.Find("VisitHeader")?.GetComponentsInChildren<TMP_Text>().Any(t=>t.text==(world=="museum"?"Museum":"Classroom"))==true,"Visible visit header matches "+world+" variant");
        if(!action.Succeeded){Finish();yield break;}
    }
    private IEnumerator Walk(string command,string target)
    {
        var action=VoiceCommandRouter.Execute(command,"functional-"+Guid.NewGuid().ToString("N"));float until=Time.realtimeSinceStartup+70;
        while(!action.Terminal&&Time.realtimeSinceStartup<until)yield return null;
        Check(action.Succeeded,target+" actual arrival / "+JsonUtility.ToJson(action));
    }
    private IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(3);yield return Load("home");if(finished)yield break;
        var imagePanel=GeminiLiveConversation.Instance.Images;imagePanel.RequestImage("DNA",null);
        Check(imagePanel.State=="Unavailable","Retry before an image connection is configured fails gracefully");imagePanel.ResetConversation();
        VoiceCommandRouter.Execute("stop");var follower=FindAnyObjectByType<WalkableGuideFollower>();Check(follower!=null&&!follower.IsFollowing,"Home guide stop controls actual follower");
        VoiceCommandRouter.Execute("follow me");Check(follower!=null&&follower.IsFollowing,"Home guide follow controls actual follower");
        yield return new WaitForSecondsRealtime(3);var visitor=FindAnyObjectByType<CafeWalkController>();Vector3 guideBefore=follower.transform.position;
        visitor.GetComponent<CharacterController>().Move(visitor.transform.forward*2);yield return new WaitForSecondsRealtime(4);
        Check(Vector3.Distance(guideBefore,follower.transform.position)>.5f,"Home guide follows actual visitor displacement");
        guideBefore=follower.transform.position;visitor.transform.Rotate(0,90,0);yield return new WaitForSecondsRealtime(3);
        Check(Vector3.Distance(guideBefore,follower.transform.position)<.15f,"Looking at the stationary Home guide does not make it orbit");
        Check(!VoiceCommandRouter.Execute("Do not take me to the market").handled,"Negated movement does not execute");
        yield return Load("ancient_rome");if(finished)yield break;
        Check(WorldStateContext.Snapshot().Contains("Roman market stall"),"Provider context includes actual market destinations");
        yield return Walk("take me to market","Market");yield return Walk("take me to arena viewing","Arena terrace");
        var map=FindAnyObjectByType<WorldMapOverlay>();Check(map!=null,"Rome has an in-world map");
        if(map!=null)
        {
            map.Open();yield return new WaitForSecondsRealtime(.5f);
            Check(map.IsOpen&&map.HasPlan&&map.PlaceCount>0,"Rome map draws its walkable plan and lists named places ("+map.PlaceCount+": "+string.Join(", ",map.Places)+")");
            string place=map.Places.FirstOrDefault(p=>p.IndexOf("market",StringComparison.OrdinalIgnoreCase)>=0)??map.Places.FirstOrDefault();
            var mapWalk=place!=null?map.WalkTo(place):null;
            Check(mapWalk!=null&&mapWalk.accepted&&!map.IsOpen,"Choosing a place on the map starts a walk and closes the map ("+place+")");
            float mapUntil=Time.realtimeSinceStartup+70;while(mapWalk!=null&&!mapWalk.Terminal&&Time.realtimeSinceStartup<mapUntil)yield return null;
            Check(mapWalk!=null&&mapWalk.Succeeded,"Map walk arrives at "+place);
            yield return new WaitForSecondsRealtime(.8f);
            Check(WorldActivities.CountFor("landmarks")>=1,"Walking to Roman landmarks counts toward the activity ("+WorldActivities.CountFor("landmarks")+")");
        }
        var walk=VoiceCommandRouter.Execute("move me backward ten meters");VoiceCommandRouter.Execute("stop");yield return null;Check(!FindAnyObjectByType<VoicePlayerNavigation>().IsWalking,"Stop cancels actual visitor motor");
        yield return Load("classroom");if(finished)yield break;ExplorationNotebook.Reset();
        string[] models={"Atom","Solar System","Mercury","Venus","Earth","Mars","Jupiter","Saturn","Uranus","Neptune","Plant Cell","Animal Cell","DNA","Human Heart","Water Cycle","Electric Circuit","Water Molecule","Volcano","Pythagorean Theorem","Plant","Animal Anatomy","Sunflower","Oak Tree","Light Spectrum","Periodic Table","Triceratops","Fern","Apollo 11"};
        foreach(string name in models)
        {
            bool shown=ClassroomLearningExhibit.ShowModel(name);yield return new WaitForSecondsRealtime(.5f);
            Check(shown&&ClassroomLearningExhibit.ActiveModel==name&&ClassroomLearningExhibit.HasActiveModel,name+" actual exhibit and lesson context");
            Check(ExplorationNotebook.Summary().Split('\n').Count(x=>x.TrimStart('•',' ')==name)==1,name+" one canonical discovery");
            var inspect=LearningModelInspection.Current;var camera=Camera.main.transform;Vector3 p=camera.localPosition;Quaternion q=camera.localRotation;
            inspect.Enter();inspect.Rotate();for(int i=0;i<12;i++)inspect.Zoom();inspect.ResetView();inspect.Exit();
            Check(!inspect.IsInspecting&&Vector3.Distance(camera.localPosition,p)<.001f&&Quaternion.Angle(camera.localRotation,q)<.01f,name+" inspection restores camera");
        }
        string retained=ClassroomLearningExhibit.ActiveModel;Check(!ClassroomLearningExhibit.ShowModel("Eiffel Tower")&&ClassroomLearningExhibit.ActiveModel==retained,"Unsupported model preserves previous valid exhibit");
        ClassroomLearningExhibit.ShowModel("DNA");ClassroomLearningExhibit.ShowModel("DNA");yield return null;Check(ExplorationNotebook.Summary().Split('\n').Count(x=>x.TrimStart('•',' ')=="DNA")==1,"Repeated model display does not duplicate notebook");
        Check(WorldActivities.IsComplete("model")&&WorldActivities.IsComplete("models"),"Opening models completes the classroom activities");
        yield return Load("cafe");if(finished)yield break;
        var order=FindAnyObjectByType<CafeOrderExperience>();order.Show();
        GameObject.Find("MenuItem_0/Plus")?.GetComponent<Button>().onClick.Invoke();
        // Find by the actual nested row, rather than an ambiguous repeated Plus button.
        var row=GameObject.Find("MenuItem_0");row.transform.Find("Plus").GetComponent<Button>().onClick.Invoke();GameObject.Find("PlaceOrder").GetComponent<Button>().onClick.Invoke();
        Check(order.OrderState.StartsWith("Preparing"),"Order enters preparing");order.CancelOrder();yield return new WaitForSecondsRealtime(9);
        Check(order.OrderState=="No pending order","Cancelled preparation cannot become ready later");
        row.transform.Find("Plus").GetComponent<Button>().onClick.Invoke();GameObject.Find("PlaceOrder").GetComponent<Button>().onClick.Invoke();yield return new WaitForSecondsRealtime(9);
        Check(order.OrderState.StartsWith("Ready"),"Restarted order reaches ready");GameObject.Find("PlaceOrder").GetComponent<Button>().onClick.Invoke();Check(order.OrderState=="No pending order","Order collection completes cleanly");order.Hide();
        Check(WorldActivities.IsComplete("order")&&WorldActivities.IsComplete("collect"),"Ordering and collecting complete the café activities");
        var coach=FindAnyObjectByType<SocialCoachingController>();coach.StartPractice("conversation");Check(coach.State=="Unavailable"&&!coach.IsActive,"Offline practice explains connection requirement");
        var live=GeminiLiveConversation.Instance;live.enabled=false;LumenPreferences.SetInt("Lumen.Offline",0);
        foreach(string mode in new[]{"conversation","interview","presentation"})
        {
            coach.StartPractice(mode);float until=Time.realtimeSinceStartup+15;while(coach.State=="Starting"&&Time.realtimeSinceStartup<until)yield return null;
            Check(coach.IsActive&&coach.ActiveMode==mode,mode+" starts real backend session");
            Check(WorldActivities.IsComplete("practice"),mode+" practice completes its activity");
            for(int i=0;i<3&&coach.IsActive;i++)
            {coach.CompleteTurn("I would introduce myself and ask a clear question.",mode+"-"+i);until=Time.realtimeSinceStartup+15;while(coach.IsAdvancing&&Time.realtimeSinceStartup<until)yield return null;Check(coach.Turn==Mathf.Min(i+2,3),mode+" actual backend step after answer "+(i+1)+" / "+coach.State+" / turn "+coach.Turn+" / partner "+(live.Partner!=null?live.Partner.GetDisplayName():"companion"));}
            Check(coach.State=="Completed",mode+" completes three steps");coach.EndPractice();Check(coach.State=="Off",mode+" opt out/reset");
        }
        LumenPreferences.SetInt("Lumen.Offline",1);live.enabled=true;live.Reconnect();
        foreach(string world in new[]{"home","ancient_rome","classroom","museum","cafe"})
        {
            yield return Load(world);if(finished)yield break;
            if(world=="classroom"){ClassroomLearningExhibit.ShowModel("Atom");yield return new WaitForSecondsRealtime(1);}
            foreach(var resolution in new[]{new Vector2Int(1024,768),new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(1720,720)})
            {
                Screen.SetResolution(resolution.x,resolution.y,FullScreenMode.Windowed);yield return new WaitForSecondsRealtime(1);
                Check(Screen.width==resolution.x&&Screen.height==resolution.y,"Actual display matches requested "+resolution);
                foreach(int tier in new[]{0,2})
                {
                    LumenPreferences.SetInt("Lumen.TextTier",tier);LumenAccessibility.Refresh();yield return new WaitForSecondsRealtime(1.2f);Canvas.ForceUpdateCanvases();
                    string label=world+"-"+resolution.x+"x"+resolution.y+"-text"+tier;
                    var labels=VisibleLabels();RecordOverflow(label,labels);
                    Check(labels.All(t=>t.fontSize*t.canvas.scaleFactor>=15.9f),label+" minimum readable text");
                    yield return Capture(label);
                    if((resolution.x==1024&&tier==2)||(resolution.x==1920&&tier==0))yield return Panels(label,world);
                }
            }
        }
        Check(report.overflow.Count==0,"No overflowing visible labels in all captured HUDs and panels");
        LumenPreferences.SetInt("Lumen.TextTier",0);Screen.SetResolution(1280,720,FullScreenMode.Windowed);yield return Load("home");Finish();
    }
    private TextMeshProUGUI[] VisibleLabels()=>FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude).Where(t=>t.GetComponentsInParent<CanvasGroup>().All(g=>g.alpha>.05f)).ToArray();
    private void RecordOverflow(string label,TextMeshProUGUI[] labels)
    {
        foreach(var text in labels){text.ForceMeshUpdate();if(text.isTextOverflowing&&text.GetComponentInParent<ScrollRect>()==null)report.overflow.Add(label+" / "+text.transform.parent.name+"/"+text.name+" / "+text.text);}
        foreach(var scroll in FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude).Where(s=>s.GetComponentsInParent<CanvasGroup>().All(g=>g.alpha>.05f)))
            if(!scroll.horizontal&&scroll.content!=null&&scroll.viewport!=null&&scroll.viewport.rect.width>5&&scroll.content.rect.width>scroll.viewport.rect.width+1)
                report.overflow.Add(label+" / "+scroll.name+" content wider than its nonhorizontal viewport");
    }
    private IEnumerator Panels(string label,string world)
    {
        if(world=="home")
        {
            var front=FindAnyObjectByType<LumenFrontPage>();
            front?.ShowMenu();yield return new WaitForSecondsRealtime(.7f);
            foreach(string tab in new[]{"Explore","Destinations","Atlas","How to use","Settings"})
            {
                var target=GameObject.Find("Navigate "+tab)?.GetComponent<Button>();
                Check(target!=null,"Visible website navigation: "+tab);
                target?.onClick.Invoke();yield return new WaitForSecondsRealtime(.3f);
                Canvas.ForceUpdateCanvases();RecordOverflow(label+"-navigation-"+tab,VisibleLabels());
                yield return Capture(label+"-navigation-"+tab.Replace(" ","-"));
                if(tab=="Settings")yield return PreferencePages(label+"-opening");
            }
            front?.ShowMenu();front?.StartExperience();yield return new WaitForSecondsRealtime(.7f);
            Check(FindAnyObjectByType<WalkableGuideFollower>()?.enabled==true,"Guide movement restored after leaving website menu");
        }
        foreach(string name in new[]{"VisitHeader","SwitchGuideCharacter","Optional practice","OpenWorldMap","ToggleConversation","RevealWorlds","OpenCafeMenu"})
        {
            var target=GameObject.Find(name);if(target==null)continue;var button=target.GetComponent<Button>()??target.GetComponentInChildren<Button>();if(button==null)continue;
            button.onClick.Invoke();yield return new WaitForSecondsRealtime(1.2f);Canvas.ForceUpdateCanvases();RecordOverflow(label+"-"+name,VisibleLabels());yield return Capture(label+"-"+name);
            if(name=="VisitHeader")yield return PreferencePages(label);
            if(name=="OpenCafeMenu")FindAnyObjectByType<CafeOrderExperience>()?.Hide();
            else button.onClick.Invoke();yield return new WaitForSecondsRealtime(.5f);
            if(name=="Optional practice"){GameObject.Find("Optional practice panel")?.SetActive(false);LumenAccessibility.MenuOpen=false;}
        }
    }
    private IEnumerator PreferencePages(string label)
    {
        foreach(string page in new[]{"Display","Notebook","Preferences"})
        {
            var tab=GameObject.Find("VisitButton "+page)?.GetComponent<Button>();
            Check(tab!=null,"Preferences category exists: "+page);
            tab?.onClick.Invoke();yield return new WaitForSecondsRealtime(.3f);Canvas.ForceUpdateCanvases();
            RecordOverflow(label+"-preferences-"+page,VisibleLabels());
            yield return Capture(label+"-preferences-"+page.Replace(" ","-"));
        }
    }
    private IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();var image=LumenPlayerVerification.CaptureOffscreen(Camera.main);
        var pixels=image.GetPixels32();int lit=0;for(int i=0;i<pixels.Length;i+=97)if(pixels[i].r+pixels[i].g+pixels[i].b>24)lit++;
        Check(lit>pixels.Length/97*.04f,name+" nonblank actual view "+Screen.width+"x"+Screen.height);
        File.WriteAllBytes(Path.Combine(output,name+"__"+SceneManager.GetActiveScene().name+"__"+report.build+".png"),image.EncodeToPNG());Destroy(image);
    }
    private void Finish()
    {
        if(finished)return;finished=true;LumenPreferences.SetInt("Lumen.Offline",1);GeminiLiveConversation.Instance?.Reconnect();Application.logMessageReceived-=Log;
        report.finishedUtc=DateTime.UtcNow.ToString("O");report.status=report.errors.Count==0?"Behavior passed; visual and overflow review required":"Failed";Save();if(!Application.isEditor)Application.Quit(report.errors.Count==0?0:1);
    }
}

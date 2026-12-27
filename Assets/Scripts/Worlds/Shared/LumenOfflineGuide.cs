using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Explicit local exhibit help; never impersonates a connected AI conversation.</summary>
public static class LumenOfflineGuide
{
    public static string Reply(string query, string objectName = null, string objectDescription = null)
    {
        string text=(query??"").ToLowerInvariant();
        string scene=SceneManager.GetActiveScene().name;
        string variant=ScenarioRuntimeManager.GetScenarioForScene(scene);
        if(Regex.IsMatch(text,@"\b(show|display|bring up)\b")&&!Regex.IsMatch(text,@"\b(don't|do not|never)\b"))
        {
            if(scene=="Classroom"&&variant!="museum")
            {
                bool shown=ClassroomLearningExhibit.ShowModel(query);
                return shown?"Here is the "+ClassroomLearningExhibit.ActiveModel+". "+ClassroomLearningExhibit.ActiveDescription
                    :"That model isn't in the local collection. Try a heart, DNA, the Solar System, the water cycle or a plant cell.";
            }
        }
        // An authored exhibit label is honest offline content: read it, and say it is a label.
        string description=(objectDescription??"").Trim();
        if(!string.IsNullOrWhiteSpace(objectName)&&description.Length>20)
        {
            if(description.Length>320)description=description.Substring(0,description.LastIndexOf(' ',317)>0?description.LastIndexOf(' ',317):317)+"…";
            return objectName+": "+description+"\n\nI'm offline, so this is the exhibit label. Switch on the local assistant in Settings to ask me follow-up questions.";
        }
        string near=NearestPlace();
        return "I'm offline right now, so I can't hold a conversation. You're in "+WorldName(scene,variant)+(near!=null?", near the "+PlacePhrase(near):"")+
            ". You can still walk around, look at an exhibit and press E to read its label, or switch on the local assistant in Settings to talk with me.";
    }

    private static string WorldName(string scene,string variant)=>variant=="museum"?"the museum":scene=="HistoricalPlace"?"Ancient Rome"
        :scene=="Classroom"?"the classroom":scene=="Cafestore"?"the café":"the courtyard";

    /// <summary>Lower-cases a common place name ("Market" → "market") but keeps proper names ("Roman", "Colosseum").</summary>
    private static string PlacePhrase(string place)
    {
        string first=place.Split(' ')[0];
        bool proper=first=="Roman"||first=="Colosseum"||first=="Forum"||first=="Temple"||first=="Pantheon";
        return proper||place.Length<2?place:char.ToLowerInvariant(place[0])+place.Substring(1);
    }
    private static string NearestPlace()
    {
        var player=Object.FindAnyObjectByType<CafeWalkController>();
        if(player==null)return null;
        Vector3 position=player.transform.position;
        var place=Object.FindObjectsByType<ObjectMetadata>(FindObjectsInactive.Exclude)
            .Where(p=>p.enabled&&p.isInteractable&&(p.category=="Destination"||p.category=="City market"))
            .OrderBy(p=>(p.transform.position-position).sqrMagnitude).FirstOrDefault();
        return place!=null&&(place.transform.position-position).sqrMagnitude<20f*20f?place.GetDisplayName():null;
    }
}

using TMPro;
using UnityEngine;

public sealed class GuideTargetLabel:MonoBehaviour
{
    private TMP_Text label;
    private float next;
    private void Awake()=>label=GetComponentInChildren<TMP_Text>();
    private void Update()
    {
        if(Time.unscaledTime<next||label==null)return;next=Time.unscaledTime+.2f;
        var live=GeminiLiveConversation.Instance;
        label.text=live?.Partner!=null?"Talking with "+live.Partner.GetDisplayName():"Guide · "+(FindAnyObjectByType<ScenarioCharacterIdentity>()?.DisplayName??"Guide");
        var homeTitle=GameObject.Find("GuidePromptTitle");if(homeTitle!=null)homeTitle.GetComponent<TMP_Text>().text=(FindAnyObjectByType<ScenarioCharacterIdentity>()?.DisplayName??"Guide").ToUpperInvariant()+" / YOUR COMPANION";
    }
}

using UnityEngine;
using UnityEngine.AI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Optional spoken player walking along a complete NavMesh path; manual input cancels.</summary>
public sealed class VoicePlayerNavigation:MonoBehaviour
{
    private CafeWalkController walk;private CharacterController body;
    private Vector3[] corners;private int corner;private float stuckAt;private Vector3 previous;
    public bool IsWalking=>corners!=null||QuickTravel.Active;
    public bool Go(Vector3 destination)
    {
        walk=GetComponent<CafeWalkController>();body=GetComponent<CharacterController>();
        if(walk==null||body==null||!NavMesh.SamplePosition(destination,out NavMeshHit to,2.5f,NavMesh.AllAreas))return false;
        var path=new NavMeshPath();
        bool walkable=NavMesh.SamplePosition(transform.position,out NavMeshHit from,3,NavMesh.AllAreas)
            &&NavMesh.CalculatePath(from.position,to.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete;
        // No walking route (the visitor is somewhere the paths do not reach): move them there with a
        // short fade rather than refusing, so nobody is ever left stuck.
        if(!walkable){QuickTravel.Begin(this,to.position);return true;}
        corners=path.corners;corner=1;walk.enabled=false;previous=transform.position;stuckAt=Time.unscaledTime;return true;
    }
    public void Cancel(){corners=null;if(walk!=null)walk.enabled=true;}
    private void Update()
    {
        if(corners==null)return;
#if ENABLE_INPUT_SYSTEM
        var k=Keyboard.current;if(k!=null&&(LumenAccessibility.ReadMovement(k).sqrMagnitude>0||k.escapeKey.wasPressedThisFrame||LumenAccessibility.MenuOpen)){Cancel();return;}
#endif
        if(corner>=corners.Length){Cancel();return;}
        var delta=corners[corner]-transform.position;delta.y=0;
        if(delta.magnitude<.25f){corner++;return;}
        transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(delta),Time.deltaTime*3f);
        body.Move((delta.normalized*walk.walkSpeed+Vector3.down*2)*Time.deltaTime);
        if(Vector3.Distance(previous,transform.position)>.1f){previous=transform.position;stuckAt=Time.unscaledTime;}
        if(Time.unscaledTime-stuckAt>3)Cancel();
    }
    private void OnDisable(){Cancel();}
}

/// <summary>A brief fade to black, a move to a walkable point, and a fade back.</summary>
public static class QuickTravel
{
    public static bool Active {get;private set;}
    public static void Begin(MonoBehaviour owner,Vector3 point){if(!Active)owner.StartCoroutine(Run(owner.transform,point));}
    private static System.Collections.IEnumerator Run(Transform visitor,Vector3 point)
    {
        Active=true;
        var canvasObject=new GameObject("Quick travel fade",typeof(Canvas),typeof(UnityEngine.UI.Image));
        var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
        var veil=canvasObject.GetComponent<UnityEngine.UI.Image>();veil.color=new Color(0,0,0,0);veil.raycastTarget=false;
        ((RectTransform)veil.transform).anchorMin=Vector2.zero;((RectTransform)veil.transform).anchorMax=Vector2.one;
        for(float t=0;t<1;t+=Time.unscaledDeltaTime/.25f){veil.color=new Color(0,0,0,t);yield return null;}
        veil.color=Color.black;
        var body=visitor.GetComponent<CharacterController>();
        if(body!=null)body.enabled=false;
        float lift=body!=null?body.height*.5f-body.center.y+body.skinWidth:0f;
        visitor.position=point+Vector3.up*(lift+.05f);
        if(body!=null)body.enabled=true;
        Physics.SyncTransforms();
        // The guide arrives alongside rather than walking the impossible route.
        var guide=Object.FindAnyObjectByType<ScenarioCharacterIdentity>();
        var agent=guide!=null?guide.GetComponent<NavMeshAgent>():null;
        if(agent!=null&&agent.enabled&&NavMesh.SamplePosition(point-visitor.forward*1.6f+visitor.right*.8f,out NavMeshHit beside,2f,NavMesh.AllAreas))agent.Warp(beside.position);
        yield return new WaitForSecondsRealtime(.1f);
        for(float t=1;t>0;t-=Time.unscaledDeltaTime/.35f){veil.color=new Color(0,0,0,t);yield return null;}
        Object.Destroy(canvasObject);
        Active=false;
    }
}

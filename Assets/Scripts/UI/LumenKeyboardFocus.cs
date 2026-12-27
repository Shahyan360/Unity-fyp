using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A thin gold ring around a button that has keyboard (or programmatic) focus. It is a hollow
/// child image, so it never tints a translucent button the way a full-shape Outline copy did.
/// Mouse clicks also select buttons; those do not show the ring.
/// </summary>
public sealed class LumenKeyboardFocus : MonoBehaviour,ISelectHandler,IDeselectHandler
{
    private static readonly Color RingColour=new Color(1f,.79f,.39f,1f);
    private Image ring;
    private Image Ring()
    {
        if(ring!=null)return ring;
        var go=new GameObject("Focus ring",typeof(RectTransform),typeof(Image),typeof(LayoutElement));
        go.transform.SetParent(transform,false);
        go.GetComponent<LayoutElement>().ignoreLayout=true;
        var rect=(RectTransform)go.transform;
        rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        rect.offsetMin=new Vector2(-3f,-3f);rect.offsetMax=new Vector2(3f,3f);
        ring=go.GetComponent<Image>();
        ring.sprite=LumenUiStyle.Ring;ring.type=Image.Type.Sliced;ring.color=RingColour;ring.raycastTarget=false;
        // Match the button's corner radius, grown by the 3-unit gap.
        var own=GetComponent<Image>();
        float radius=own!=null&&own.sprite==LumenUiStyle.Rounded?16f/Mathf.Max(.01f,own.pixelsPerUnitMultiplier):12f;
        ring.pixelsPerUnitMultiplier=16f/(radius+3f);
        go.SetActive(false);
        return ring;
    }
    public void OnSelect(BaseEventData data)
    {
        if(data is PointerEventData)return;
        var shown=Ring();shown.transform.SetAsLastSibling();shown.gameObject.SetActive(true);
    }
    public void OnDeselect(BaseEventData data){if(ring!=null)ring.gameObject.SetActive(false);}
    private void OnDisable(){if(ring!=null)ring.gameObject.SetActive(false);}
}

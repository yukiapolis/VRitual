using TMPro;using UnityEngine;using UnityEngine.UI;using UnityEngine.XR.Interaction.Toolkit.UI;

public static class RitualOrientationPanel
{
    public static RectTransform Create(Transform parent,Camera camera,out TMP_Text title,out TMP_Text body,out Button next,out TMP_Text nextLabel)
    {
        var go=new GameObject("OrientationPanel",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup),typeof(TrackedDeviceGraphicRaycaster));go.transform.SetParent(parent,false);
        var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;canvas.sortingOrder=20;
        var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(900,540);rect.localScale=Vector3.one*.00135f;
        var bg=go.AddComponent<Image>();bg.color=new Color(.025f,.045f,.055f,.96f);
        title=Text(rect,"Title",new Vector2(0,180),new Vector2(800,80),42);title.fontStyle=FontStyles.Bold;
        body=Text(rect,"Instructions",new Vector2(0,5),new Vector2(790,230),32);
        var b=new GameObject("Continue",typeof(RectTransform),typeof(Image),typeof(Button));b.transform.SetParent(rect,false);var br=b.GetComponent<RectTransform>();br.sizeDelta=new Vector2(650,80);br.anchoredPosition=new Vector2(0,-175);b.GetComponent<Image>().color=new Color(.14f,.33f,.35f,1);next=b.GetComponent<Button>();nextLabel=Text(br,"Label",Vector2.zero,new Vector2(620,70),29);
        return rect;
    }
    static TMP_Text Text(Transform parent,string name,Vector2 at,Vector2 size,float font){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var t=go.AddComponent<TextMeshProUGUI>();t.rectTransform.sizeDelta=size;t.rectTransform.anchoredPosition=at;t.fontSize=font;t.alignment=TextAlignmentOptions.Center;t.color=Color.white;t.raycastTarget=false;return t;}
}

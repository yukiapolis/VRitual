using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public sealed class LobbyRolePanelProximity : MonoBehaviour
{
    public Transform guide;
    public Transform viewer;
    public float showDistance = 1.8f;
    public float hideDistance = 2.4f;
    private CanvasGroup group;
    private bool visible;
    bool available=true,requiresApproach=true;
    public void SetAvailable(bool value,bool approachRequired=true){available=value;requiresApproach=approachRequired;RefreshVisibility();}
    public bool IsVisible => visible;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        Apply(false);
        if (!guide || !viewer)
        {
            Debug.LogError("[LobbyPanel] Guide or viewer reference missing.", this);
            enabled = false;
        }
    }
    private void Update() => RefreshVisibility();
    public void RefreshVisibility()
    {
        if (!guide || !viewer) return;
        var delta = viewer.position - guide.position;
        delta.y = 0;
        Apply(available&&(!requiresApproach||delta.sqrMagnitude <= Mathf.Pow(visible ? hideDistance : showDistance, 2)));
    }
    private void Apply(bool show)
    {
        visible = show;
        if (!group) group = GetComponent<CanvasGroup>();
        group.alpha = show ? 1 : 0;
        group.interactable = show;
        group.blocksRaycasts = show;
    }
    private void OnDisable() => Apply(false);
}

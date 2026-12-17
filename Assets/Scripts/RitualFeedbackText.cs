using UnityEngine;
using TMPro;

// Noninteractive feedback remains legible when the player's hands cross it.
public sealed class RitualFeedbackText : MonoBehaviour
{
    Material owned;
    public static void Apply(TMP_Text text)
    {
        if(!text||text.GetComponent<RitualFeedbackText>())return;
        var template=Resources.Load<Material>("UI/RitualFeedbackOverlay");
        if(!template||!text.fontSharedMaterial)return;
        var helper=text.gameObject.AddComponent<RitualFeedbackText>();
        helper.owned=new Material(text.fontSharedMaterial);helper.owned.shader=template.shader;
        text.fontSharedMaterial=helper.owned;text.UpdateMeshPadding();
    }
    void OnDestroy(){if(owned)Destroy(owned);}
}

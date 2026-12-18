using System.Collections;
// Third execution of the shared choreography, with independent state and counters.
[UnityEngine.DefaultExecutionOrder(200)]
public sealed class RitualThirdBowPreview : RitualFirstBowPreview
{
    public RitualFinalConversationPreview conversation;
    protected override bool FemaleHostReturnsToSeat => true;
    protected override string Label=>"ThirdRitual";
    protected override IEnumerator WaitForPredecessor()
    {
        SetStage("WaitingForConversation");
        if(!conversation){Block("Missing third conversation");yield break;}
        while(conversation.Stage!="Complete")
        {
            if(conversation.Failure!=null){Block("Third conversation failed");yield break;}
            yield return null;
        }
    }
}

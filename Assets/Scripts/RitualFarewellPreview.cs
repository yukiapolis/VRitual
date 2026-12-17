using System.Collections;
// Same non-verbal invitation and voluntary hand tracking as greeting; longer contact.
public sealed class RitualFarewellPreview : RitualGreetingPreview
{
    public RitualThirdBowPreview thirdRitual;
    protected override string Label=>"FarewellPreview";
    protected override bool LeaveFromGreeting => true;
    protected override string StandingInstruction=>"Is it time for me to stand and say goodbye?";
    protected override bool MoveSpareChair => false;
    protected override bool AutoStart=>true;
    protected override float MaleContactHold=>4f;
    protected override float FemaleContactHold=>2f;
    protected override IEnumerator WaitBeforeSetup()
    {
        SetStage("WaitingForThirdRitual");
        if(!thirdRitual){Block("Missing third ritual");yield break;}
        while(thirdRitual.Stage!="Complete")
        {
            if(thirdRitual.Failure!=null){Block("Third ritual failed");yield break;}
            yield return null;
        }
    }
}

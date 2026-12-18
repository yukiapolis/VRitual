using System.Collections;
// Same choreography, independent execution state and metrics, gated by the completed meal.
[UnityEngine.DefaultExecutionOrder(200)]
public sealed class RitualSecondBowPreview : RitualFirstBowPreview
{
    public RitualHostMealPreview meal;
    protected override string Label=>"SecondRitual";
    protected override IEnumerator WaitForPredecessor()
    {
        SetStage("WaitingForMeal");
        if(!meal){Block("Missing meal predecessor");yield break;}
        while(meal.Stage!="Complete")
        {
            if(meal.Failure!=null){Block("Meal failed");yield break;}
            yield return null;
        }
    }
}

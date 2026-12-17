using System.Collections;
using UnityEngine;

public sealed class RitualArrivalOrientation : MonoBehaviour
{
    IEnumerator Start()
    {
        var arrival=GetComponent<RitualArrivalPlacement>();while(arrival&&!arrival.Ready){if(arrival.Failure!=null)yield break;yield return null;}
        if(!GetComponent<RitualSeatReminder>())gameObject.AddComponent<RitualSeatReminder>();
    }
}

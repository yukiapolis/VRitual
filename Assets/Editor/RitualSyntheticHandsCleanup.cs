using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor automation only: never installed on an avatar or included in a player build.
[InitializeOnLoad]
public static class RitualSyntheticHandsCleanup
{
    static readonly string[] Keys = {"Departure.Auto","Farewell.Auto","ThirdRitual.Auto","Conversation3.Auto","Drink.Auto","SecondRitual.Auto","HostMmm.Auto","FirstRitual.Auto","Wash.Auto","Greeting.Auto","Opening.Auto"};
    const string Report="/private/tmp/ritual-synthetic-hands-cleanup.txt";
    static PlayerController player;
    static FemaleHandTrackingPreview hands;
    static Behaviour[] drivers;
    static bool[] enabledBefore;
    static Vector3 leftBefore,rightBefore;
    static Quaternion leftRotationBefore,rightRotationBefore;
    static string previous;
    static RitualSyntheticHandsCleanup()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state => {
            if(state==PlayModeStateChange.ExitingPlayMode) Restore();
            if(state==PlayModeStateChange.EnteredPlayMode) { previous=null; File.WriteAllText(Report,"Editor synthetic hand cleanup; manual interactive play is excluded.\n"); }
        };
        AssemblyReloadEvents.beforeAssemblyReload += Restore;
    }
    static bool Auto => Keys.Any(k=>SessionState.GetBool(k,false));
    static void Tick()
    {
        if(!Application.isPlaying||!Auto) { Restore(); return; }
        if(!player)
        {
            player=UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            if(!player||!player.playerAnimator) { player=null; return; }
            hands=player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
            if(!hands||!hands.leftController||!hands.rightController) { player=null; return; }
            leftBefore=hands.leftController.localPosition; rightBefore=hands.rightController.localPosition;
            leftRotationBefore=hands.leftController.localRotation; rightRotationBefore=hands.rightController.localRotation;
            drivers=new[]{hands.leftController,hands.rightController}.SelectMany(t=>t.GetComponentsInChildren<Behaviour>(true)).Where(b=>b.GetType().Name.Contains("TrackedPoseDriver")).Distinct().ToArray();
            enabledBefore=drivers.Select(b=>b.enabled).ToArray();
            foreach(var driver in drivers) driver.enabled=false;
            File.AppendAllText(Report,"Captured controller poses and "+drivers.Length+" tracking driver states.\n");
        }
        // These are the only windows in which an automated test intentionally holds
        // the participant's hands at a prop or another character.
        string owner=null;
        foreach(var greeting in UnityEngine.Object.FindObjectsByType<RitualGreetingPreview>(FindObjectsSortMode.None))
            if(greeting.Stage=="AwaitShoulders"||greeting.Stage=="MaleContact") owner="Shoulders";
        var wash=UnityEngine.Object.FindFirstObjectByType<RitualWashPreview>();
        if(wash&&(wash.Stage=="PlayerWashing"||wash.Stage=="PlayerDrying")) owner="Wash";
        var meal=UnityEngine.Object.FindFirstObjectByType<RitualHostMealPreview>();
        if(meal&&RitualSession.SelectedGender!=Gender.Male&&(meal.Stage=="AwaitFoodReceive"||meal.Stage=="AwaitPieceAtMouth"||meal.Stage=="PlayerOffering"||meal.Stage=="AwaitPlayerResponse"||meal.Stage=="PlayerAcknowledged")) owner="Food";
        var drink=UnityEngine.Object.FindFirstObjectByType<RitualDrinkPreview>();
        if(drink&&(drink.Stage=="AwaitCupReceive"||drink.Stage=="PlayerHoldingCup"||drink.Stage=="AwaitCupAtMouth"||drink.Stage=="AwaitCupLowered"||drink.Stage=="PlayerFinished")) owner="Cup";
        string state=owner??"Resting";
        if(owner==null) Park();
        if(previous!=state) { File.AppendAllText(Report,"Hands "+state+(owner==null?"; both wrists returned below view":"")+"\n"); previous=state; }
    }
    static void Park()
    {
        var center=RitualArrivalPlacement.SeatPosition(player)+Vector3.up*.62f+RitualArrivalPlacement.SeatForward(player)*.22f;
        var right=RitualArrivalPlacement.SeatRight(player);
        hands.leftController.rotation=Quaternion.LookRotation(RitualArrivalPlacement.SeatForward(player),Vector3.up);
        hands.rightController.rotation=hands.leftController.rotation;
        hands.leftController.position=center-right*.22f-hands.leftController.TransformVector(hands.leftPositionOffset);
        hands.rightController.position=center+right*.22f-hands.rightController.TransformVector(hands.rightPositionOffset);
        hands.ApplyTargets(); hands.RefreshHandOwnership();
    }
    [MenuItem("Tools/VRitual/Hands/Test Synthetic Cleanup")]
    static void CheckCleanup()
    {
        if(!Application.isPlaying||!hands) throw new Exception("Start an automatic test first; requires its runtime player.");
        var h=hands;
        var originals=drivers.ToArray(); var flags=enabledBefore.ToArray();
        var lp=leftBefore; var rp=rightBefore;
        h.leftController.position=player.controlledCamera.position+Vector3.forward*.2f;
        h.rightController.position=h.leftController.position;
        Park();
        var expected=RitualArrivalPlacement.SeatPosition(player)+Vector3.up*.62f+RitualArrivalPlacement.SeatForward(player)*.22f;
        bool parked=Vector3.Distance((h.LeftTarget.position+h.RightTarget.position)*.5f,expected)<.01f;
        foreach(var key in Keys) SessionState.SetBool(key,false);
        Restore();
        bool restored=Vector3.Distance(h.leftController.localPosition,lp)<.001f&&Vector3.Distance(h.rightController.localPosition,rp)<.001f;
        for(int i=0;i<originals.Length;i++) restored &= originals[i].enabled==flags[i];
        File.AppendAllText(Report,"Focused check: raised hands parked at seated rest="+parked+"; original poses and driver flags restored="+restored+"\n");
        EditorApplication.isPlaying=false;
        if(!parked||!restored) throw new Exception("Synthetic cleanup check failed");
    }
    static void Restore()
    {
        if(hands)
        {
            hands.leftController.localPosition=leftBefore; hands.rightController.localPosition=rightBefore;
            hands.leftController.localRotation=leftRotationBefore; hands.rightController.localRotation=rightRotationBefore;
            hands.ApplyTargets();
        }
        if(drivers!=null) for(int i=0;i<drivers.Length;i++) if(drivers[i]) drivers[i].enabled=enabledBefore[i];
        if(drivers!=null) File.AppendAllText(Report,"Restored original controller poses and tracking driver settings.\n");
        player=null;hands=null;drivers=null;enabledBefore=null;previous=null;
    }
}

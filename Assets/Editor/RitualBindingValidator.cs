using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class RitualBindingValidator
{
    internal static void PositionReviewCamera(Camera camera, string marker)
    {
        var area = Object.FindFirstObjectByType<RitualSpaceBindings>();
        var pose = area ? area.transform.Find("ReviewCameras/" + marker) : null;
        if (!pose) throw new System.InvalidOperationException("Missing RitualArea review marker " + marker);
        camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
    }

    [MenuItem("Tools/VRitual/Validate Ritual Area (Read Only)")]
    static void CheckLoadedArea()
    {
        var areas = Object.FindObjectsByType<RitualSpaceBindings>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (areas.Length != 1)
        {
            Debug.LogError($"[RitualArea] Expected one binding in the loaded ritual scene, found {areas.Length}");
            return;
        }
        var space = areas[0];
        var errors = Validate(space);
        foreach (var error in errors) Debug.LogError("[RitualArea] " + error, space);
        if (errors.Count == 0)
            Debug.Log("[RitualArea] Bindings, host bones and baked routes OK. Verify crown reach in Play Mode.",space);
    }

    public static List<string> Validate(RitualSpaceBindings space)
    {
        var errors = new List<string>();
        string problem = space ? space.Problem() : "No bindings";
        if (problem != null) { errors.Add(problem); return errors; }
        if (!space.isActiveAndEnabled || !space.assist.isActiveAndEnabled) errors.Add("Area and assist must be enabled");
        var opening = space.opening;
        if (!opening.GetComponent<RitualArrivalPlacement>()) errors.Add("Missing arrival placement on opening flow");
        var meal = opening.GetComponent<RitualHostMealPreview>();
        if (!meal.response || !meal.firstRitual || meal.opening != opening)
            errors.Add("Check meal predecessor, response gate and opening");
        var props = space.GetComponent<RitualPropSet>();
        if (!UnityEditor.EditorUtility.IsPersistent(props.nutPrefab))
            errors.Add("Use the RitualNut project prefab for single servings");
        var tray = props.Resolve(props.tray,"RitualTray");
        var dock = space.Altar("TrayDock");
        foreach (var vessel in new[]{"Bowl","Cup"})
        {
            var slot = tray.Find("Slot" + vessel);
            var expected = dock.position + dock.rotation * Vector3.Scale(tray.lossyScale,slot.localPosition);
            if (Vector3.Distance(expected,space.Altar(vessel+"Dock").position) > .015f)
                errors.Add(vessel+" dock differs from projected tray slot by more than 15mm");
        }
        foreach (var marker in new[]{"Cam_Overview","Cam_BowSide","Cam_FountainTop","Cam_PlayerFP"})
            if (!space.transform.Find("ReviewCameras/"+marker)) errors.Add("Missing review marker "+marker);
        var bows = opening.GetComponentsInChildren<RitualFirstBowPreview>(true);
        if (bows.Length != 3 || !opening.GetComponentInChildren<RitualSecondBowPreview>(true) || !opening.GetComponentInChildren<RitualThirdBowPreview>(true))
            errors.Add("Expected First, Second and Third bow under opening flow");
        foreach (var bow in bows)
            if (bow.opening != opening || !bow.isActiveAndEnabled) errors.Add("Check " + bow.GetType().Name + " and opening reference");

        foreach (var rig in new[]{space.maleRig,space.femaleRig})
        {
            if ((rig.transform.lossyScale - Vector3.one).sqrMagnitude > .000001f)
                errors.Add(rig.name + ": expected unit world scale on the ceremony host");
            if (rig.GetComponent<UniversalIKController>().lookAtEyesWeight != 0f)
                errors.Add(rig.name + ": set lookAtEyesWeight to zero");
            foreach (var bone in new[]{HumanBodyBones.Spine,HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.LeftIndexProximal,
                HumanBodyBones.LeftMiddleProximal,HumanBodyBones.LeftLittleProximal})
                if (!rig.Body.GetBoneTransform(bone)) errors.Add(rig.name + " missing " + bone);
        }
        if (errors.Count > 0) return errors;
        var male = space.maleRig.Body;
        var upper = male.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var lower = male.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        var wrist = male.GetBoneTransform(HumanBodyBones.LeftHand);
        float length = Vector3.Distance(upper.position,lower.position) + Vector3.Distance(lower.position,wrist.position);
        if (Mathf.Abs(length - RitualSeatedAssist.MeasuredArmLength) > .015f)
            errors.Add($"Male arm length {length:F4} m differs from {RitualSeatedAssist.MeasuredArmLength:F4} m. Check rig scale.");
        var seat = space.Anchor("HostMaleSeat");
        if (Vector3.Dot(space.Bow.position-seat.position,seat.right) >= 0)
            errors.Add("HostFemaleBow must be on the seated host's left");
        CheckRoutes(opening.male,errors,space.Anchor("HostMaleEntrance"),seat,
            space.Anchor("SpareChairStorage"),space.Anchor("HostMaleExit"));
        CheckRoutes(opening.female,errors,space.Anchor("HostFemaleEntrance"),space.Anchor("TableApproach"),
            space.Altar("ApproachFront"),space.Altar("ApproachSide"),space.Anchor("HostFemaleSeat"),
            space.Bow,space.Anchor("ServeHost"),space.Anchor("ServePlayerMale"),
            space.Anchor("ServePlayerFemale"),space.Anchor("HostFemaleExit"));
        return errors;
    }

    static void CheckRoutes(Transform actor, List<string> errors, params Transform[] points)
    {
        var agent = actor.GetComponent<NavMeshAgent>();
        var filter = new NavMeshQueryFilter {agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
        var path = new NavMeshPath();
        Vector3? previous = null;
        foreach (var point in points)
        {
            if (!NavMesh.SamplePosition(point.position,out var hit,.2f,filter))
            {
                errors.Add(actor.name + " off mesh at " + point.name);
                continue;
            }
            if (Mathf.Abs(hit.position.y-point.position.y) > .08f)
                errors.Add("Check support height at " + point.name);
            if (previous.HasValue && (hit.position-previous.Value).sqrMagnitude > .0001f &&
                (!NavMesh.CalculatePath(previous.Value,hit.position,filter,path) || path.status != NavMeshPathStatus.PathComplete))
                errors.Add(actor.name + " cannot reach " + point.name);
            previous = hit.position;
        }
    }
}

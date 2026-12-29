using UnityEngine;

// Runtime companion to the seated elder's existing ambient voice and breathing.
[DisallowMultipleComponent, RequireComponent(typeof(LobbySocialPerception))]
public sealed class LobbyElderBehavior : MonoBehaviour
{
    LobbySocialPerception social;
    LobbySocialPose pose;
    void Awake()
    {
        social = GetComponent<LobbySocialPerception>();
        pose = new LobbySocialPose(transform);
    }
    float interest;
    void Update()
    {
        pose.Restore();
        float target = social.Phase4 && social.Encounter.Engaged ? 1 : 0;
        interest = Mathf.MoveTowards(interest, target, Time.deltaTime * (target > 0 ? 1.1f : .75f));
    }
    void OnDisable() => pose?.Restore();

    void LateUpdate()
    {
        pose.Apply(social.Viewer, interest, 0, 0, speed: 48);
    }
}

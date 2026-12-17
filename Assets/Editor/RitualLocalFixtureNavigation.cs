using System;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

// Local editor test shortcuts skip Opening.Start; initialize the agent explicitly.
public static class RitualLocalFixtureNavigation
{
    public static void Place(Transform host,Vector3 seat)
    {
        var agent=host.GetComponent<NavMeshAgent>();
        if(!agent||!host.gameObject.activeInHierarchy) throw new Exception("Local fixture host is inactive or missing its navigation agent: "+host.name);
        File.AppendAllText("/private/tmp/ritual-fixture-navigation.txt",host.name+" before: enabled="+agent.enabled+" onMesh="+agent.isOnNavMesh+"\n");
        var filter=new NavMeshQueryFilter { agentTypeID=agent.agentTypeID, areaMask=agent.areaMask };
        if(!NavMesh.SamplePosition(seat,out var hit,.4f,filter)) throw new Exception("Local fixture seat is outside the host's navigation mesh: "+host.name);
        var legacy=host.GetComponent<NPCNavController>(); if(legacy) legacy.enabled=false;
        agent.enabled=false;
        host.position=hit.position;
        agent.enabled=true;
        if(!agent.Warp(hit.position)||!agent.isOnNavMesh) throw new Exception("Could not bind local fixture host to navigation mesh: "+host.name);
        agent.isStopped=true; agent.ResetPath();
        agent.updatePosition=true; agent.updateRotation=true;
        agent.speed=.7f; agent.acceleration=1.5f; agent.angularSpeed=100; agent.stoppingDistance=.06f;
        File.AppendAllText("/private/tmp/ritual-fixture-navigation.txt",host.name+" after: enabled="+agent.enabled+" onMesh="+agent.isOnNavMesh+"\n");
    }
}

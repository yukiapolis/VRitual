using UnityEngine;
using UnityEngine.AI;

public static class RitualNavigationClearance
{
    public static BoxCollider Table(GameObject owner)
    {
        foreach(var c in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            if(c.gameObject.scene==owner.scene&&c.gameObject.activeInHierarchy&&c.name=="Table 2")return c;
        return null;
    }
    public static void Prepare(RitualOpeningPreview opening)
    {
        foreach(var host in new[]{opening.male,opening.female})
        {
            var agent=host.GetComponent<NavMeshAgent>();agent.radius=Mathf.Max(.2f,agent.radius);
            var motion=host.GetComponent<RitualHostMotion>();if(!motion)motion=host.gameObject.AddComponent<RitualHostMotion>();
            motion.Configure(agent,host==opening.male?opening.maleVisible:opening.femaleVisible);
        }
        var table=Table(opening.gameObject);if(!table)return;
        var obstacle=table.GetComponent<NavMeshObstacle>();if(obstacle)return;
        obstacle=table.gameObject.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;
        obstacle.center=table.center;
        var scale=table.transform.lossyScale;
        // Existing bake radius is .12 m; an extra .08 m keeps the .20 m agents clear.
        obstacle.size=table.size+new Vector3(.16f/Mathf.Abs(scale.x),0,.16f/Mathf.Abs(scale.z));
        obstacle.carving=true;obstacle.carveOnlyStationary=true;obstacle.carvingTimeToStationary=.1f;
    }
}

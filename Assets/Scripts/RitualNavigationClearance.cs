using UnityEngine;
using UnityEngine.AI;

public static class RitualNavigationClearance
{
    public static void Prepare(RitualOpeningPreview opening)
    {
        // The altar and step are already baked. Runtime carving would cut the dry approach.
        foreach (var host in new[]{opening.male,opening.female})
        {
            var agent = host.GetComponent<NavMeshAgent>();
            if (!host.TryGetComponent<RitualHostMotion>(out var motion))
                motion = host.gameObject.AddComponent<RitualHostMotion>();
            motion.Configure(agent, host == opening.male ? opening.maleVisible : opening.femaleVisible);
        }
    }
}

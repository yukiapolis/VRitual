using UnityEngine;

// A single, prechecked straight route for the lobby prototype.
[RequireComponent(typeof(Animator))]
public sealed class LobbyShortPatrol : MonoBehaviour
{
    public Vector3 firstPoint;
    public Vector3 secondPoint;
    public float moveSpeed = 0.65f;
    public float pauseSeconds = 2.5f;
    private Animator animator;
    private Vector3 target;
    private float pause;
    private bool headingToSecond = true;
    private bool blocked;
    private int arrivals;

    private void Start()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        target = secondPoint;
        pause = pauseSeconds;
        Debug.Log("[LobbyPatrol] Started; waiting at first endpoint.");
    }

    private void Update()
    {
        if (blocked) return;
        if (pause > 0)
        {
            pause -= Time.deltaTime;
            animator.SetBool("Walking", false);
            return;
        }
        var delta = target - transform.position;
        delta.y = 0;
        if (delta.magnitude < 0.02f)
        {
            animator.SetBool("Walking", false);
            arrivals++;
            Debug.Log($"[LobbyPatrol] Arrival {arrivals} at {(headingToSecond ? "second" : "first")} endpoint; pausing.");
            headingToSecond = !headingToSecond;
            target = headingToSecond ? secondPoint : firstPoint;
            pause = pauseSeconds;
            return;
        }
        var facing = Quaternion.LookRotation(delta.normalized);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, 100 * Time.deltaTime);
        if (Quaternion.Angle(transform.rotation, facing) > 8)
        {
            animator.SetBool("Walking", false);
            return;
        }
        var distance = Mathf.Min(moveSpeed * Time.deltaTime, delta.magnitude);
        // Stop if anything enters the checked lane rather than walking through it.
        if (Physics.SphereCast(transform.position + Vector3.up * 0.85f, 0.22f,
                delta.normalized, out var hit, distance + 0.15f, ~0, QueryTriggerInteraction.Ignore))
        {
            animator.SetBool("Walking", false);
            blocked = true;
            Debug.LogWarning($"[LobbyPatrol] Paused because lane is blocked by {hit.collider.name}.");
            return;
        }
        animator.SetBool("Walking", true);
        transform.position += delta.normalized * distance;
    }
}

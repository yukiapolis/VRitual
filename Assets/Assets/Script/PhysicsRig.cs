using UnityEngine;

public class PhysicsRig : MonoBehaviour
{
    public Transform playerhead;
    public CapsuleCollider bodyCollider;

    public float bodyHeightMin = 0.5f;
    public float bodyHeightMax = 2;

    void FixedUpdate()
    {
        bodyCollider.height = Mathf.Clamp(playerhead.localPosition.y, bodyHeightMin, bodyHeightMax);
        bodyCollider.center = new Vector3(playerhead.localPosition.x, bodyCollider.height / 2, playerhead.localPosition.z);
    }
}

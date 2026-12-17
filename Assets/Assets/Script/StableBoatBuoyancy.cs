using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class StableBoatBuoyancy : MonoBehaviour
{
    [Header("Water")]
    public WaterSurfaceURPNoise water;

    [Header("Float Points")]
    public Transform[] floatPoints;

    [Header("Buoyancy")]
    public float buoyancyForce = 25f;
    public float buoyancyDamping = 8f;
    public float maxSubmersion = 1.2f;

    [Header("Water Drag")]
    public float waterLinearDrag = 1.5f;
    public float waterAngularDrag = 2.5f;
    public float lateralResistance = 3f;

    [Header("Stability")]
    public float uprightStrength = 8f;
    public float uprightDamping = 2f;
    public float pitchStabilize = 4f;
    public float rollStabilize = 6f;

    private Rigidbody rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = new Vector3(0f, -0.5f, 0f);
    }

    private void FixedUpdate()
    {
        if (water == null || floatPoints == null || floatPoints.Length == 0)
            return;

        bool inWater = false;

        foreach (Transform point in floatPoints)
        {
            Vector3 pointPos = point.position;
            float waterHeight = water.GetWaterHeight(pointPos);
            float submersion = waterHeight - pointPos.y;

            if (submersion > 0f)
            {
                inWater = true;

                submersion = Mathf.Clamp(submersion, 0f, maxSubmersion);

                Vector3 pointVelocity = rb.GetPointVelocity(pointPos);
                float verticalVelocity = pointVelocity.y;

                float lift = (submersion * buoyancyForce) - (verticalVelocity * buoyancyDamping);

                rb.AddForceAtPosition(Vector3.up * lift, pointPos, ForceMode.Acceleration);
            }
        }

        if (inWater)
        {
            rb.linearDamping = waterLinearDrag;
            rb.angularDamping = waterAngularDrag;

            ApplyUprightTorque();
            ApplyPitchRollStabilization();
            ApplyLateralResistance();
        }
        else
        {
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
        }
    }

    private void ApplyUprightTorque()
    {
        Vector3 torqueVector = Vector3.Cross(transform.up, Vector3.up);
        Vector3 correctiveTorque =
            torqueVector * uprightStrength
            - rb.angularVelocity * uprightDamping;

        rb.AddTorque(correctiveTorque, ForceMode.Acceleration);
    }

    private void ApplyPitchRollStabilization()
    {
        Vector3 localAngularVelocity = transform.InverseTransformDirection(rb.angularVelocity);

        Vector3 stabilizeTorque = new Vector3(
            -localAngularVelocity.x * pitchStabilize,
            0f,
            -localAngularVelocity.z * rollStabilize
        );

        rb.AddRelativeTorque(stabilizeTorque, ForceMode.Acceleration);
    }

    private void ApplyLateralResistance()
    {
        Vector3 localVelocity = transform.InverseTransformDirection(rb.linearVelocity);
        float sideForce = -localVelocity.x * lateralResistance;
        rb.AddForce(transform.right * sideForce, ForceMode.Acceleration);
    }
}
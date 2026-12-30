using UnityEngine;

// Optional, visual-only R3 lap calibration. Owned and released by RitualSeatedHostHands.
// No hand targets, animator states or sequence events are set here.
internal sealed class RitualChairHandRest
{
    readonly Animator actor;
    readonly Transform hips;
    readonly Contact[] contacts = new Contact[2];

    sealed class Contact
    {
        public Transform thigh;
        public Vector3 localPalm;
        public float scale, pitch, curl, blend, slope, settle;
        public bool started;
    }

    public RitualChairHandRest(Animator visible)
    {
        actor = visible;
        hips = actor.GetBoneTransform(HumanBodyBones.Hips);
        SkinnedMeshRenderer pants = null, hem = null;
        foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!renderer.enabled || !renderer.sharedMesh) continue;
            if (renderer.name == "pants.001" && renderer.sharedMesh.name == "M_pants.001") pants = renderer;
            if (renderer.name == "clothePadme" && renderer.sharedMesh.name == "M_clothePadme") hem = renderer;
        }
        if (!hips || !pants) return;

        // Sample only once on stable sit. Store contact in the thigh frame, not world space.
        var scratch = new Mesh { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var trousers = new Surface(pants, scratch);
            var robe = hem ? new Surface(hem, scratch) : null;
            var forward = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                var hip = actor.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                var knee = actor.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                if (!hip || !knee) continue;
                float scale = Vector3.Distance(hip.position, knee.position) / .46f;
                if (scale < .1f) continue;

                // Hands_IK.csv F12: Blender hips-relative (x,y,z) -> actor (-x,z,-y), metres.
                // Keep the measured lateral and forward reach within the actual seated thigh.
                var reference = hips.position + (right * (left ? -.1721f : .1723f)
                    + forward * (left ? .4073f : .4098f)) * scale;
                var leg = knee.position - hip.position;
                float reach = Vector3.Dot(leg, forward);
                float t = reach > .15f * scale ? Mathf.Clamp(Vector3.Dot(reference - hip.position, forward) / reach, .59f, .63f) : .62f;
                var anchor = hip.position + t * leg;
                float lateral = Mathf.Clamp(Vector3.Dot(reference - anchor, right), -.006f * scale, .006f * scale);
                var palm = anchor + right * lateral;

                float Top(Vector3 point)
                {
                    float top = trousers.Top(point, scale);
                    return robe == null ? top : Mathf.Max(top, robe.Top(point, scale));
                }
                float y = Top(palm);
                if (!float.IsFinite(y)) { palm = anchor; y = Top(palm); }
                if (!float.IsFinite(y)) continue;
                float back = Top(palm - forward * (.060f * scale));
                float front = Top(palm + forward * (.065f * scale));
                // MCP midpoint is within the hand, not on its skin. Give the wrist clearance
                // over the upper thigh and follow any falloff at the front of the knee.
                float pitch = Mathf.Clamp((back - y) / (.060f * scale), .045f, .095f);
                if (float.IsFinite(back)) y = Mathf.Max(y, back - pitch * .060f * scale);
                float curl = Mathf.Clamp((y - front) / (.065f * scale), .055f, .115f);
                // The forward CSV point is past the raised hem. Support the palm
                // on the last broad part of the lap instead of bridging this edge.
                // Support both edges and fingertips, including sloping cloth.
                float outer = Top(palm + right * (.028f * scale));
                float inner = Top(palm - right * (.028f * scale));
                float slope = float.IsFinite(inner) && float.IsFinite(outer)
                    ? Mathf.Clamp((outer - inner) / (.056f * scale), -.33f, .33f) : 0f;
                for (int u = -2; u <= 2; u++)
                for (int v = -2; v <= 4; v++)
                {
                    float x = u * .021f * scale, z = v * .021f * scale;
                    var pt = palm + right * x + forward * z;
                    float support = Top(pt);
                    if (float.IsFinite(support))
                        y = Mathf.Max(y, support - x*slope + z*(z > 0 ? curl : pitch));
                }
                palm.y = y + .0165f * scale;
                // The two folds and the two hands are asymmetric. Fit the palm
                // pads to the broad support patches measured from the Unity
                // skinned R3 garment and hand surfaces in the seated pose.
                var pad = left ? new Vector3(.016f, -.009f, .054f)
                               : new Vector3(-.012f, -.0045f, .030f);
                palm += scale * (right * pad.x + Vector3.up * pad.y + forward * pad.z);
                contacts[i] = new Contact
                {
                    thigh = hip, localPalm = hip.InverseTransformPoint(palm), scale = scale,
                    pitch = pitch, curl = curl, slope = slope
                };
#if UNITY_EDITOR
                var old = hip.position + .62f * leg;
                float oldY = Top(old);
                Debug.Log($"[R3 lap] {(left ? "L" : "R")} former target above fabric={(old.y + .233f - oldY)*1000:F1}mm  new target above fabric={(palm.y - Top(palm - Vector3.up * .15f * scale))*1000:F1}mm  delta={(palm - old - Vector3.up*.233f).ToString("F3")}");
#endif
            }
        }
        finally { Object.Destroy(scratch); }
    }

    public bool TryPose(int i, Vector3 forward, Quaternion anatomy, bool entering,
        out Vector3 palm, out Quaternion rotation, out Vector3 elbow)
    {
        palm = elbow = default;
        rotation = Quaternion.identity;
        var contact = contacts[i];
        if (contact == null) return false;
        if (entering)
        {
            contact.blend = 0f;
            // Only a new sitting pose starts with both arms down. On return
            // from a prop, keep the game's native transfer without a second lift.
            contact.settle = contact.started ? 1f : 0f;
            contact.started = true;
        }
        contact.blend = Mathf.MoveTowards(contact.blend, 1f, Time.deltaTime / .28f);
        palm = contact.thigh.TransformPoint(contact.localPalm);
        // Position and solver weight both ease in. Approach from above the
        // raised hem while they converge, then leave the fabric target unchanged.
        contact.settle = Mathf.MoveTowards(contact.settle, 1f, Time.deltaTime / .95f);
        palm += Vector3.up * (.115f * contact.scale * Mathf.SmoothStep(1f, 0f, contact.settle));
        var right = Vector3.Cross(Vector3.up, forward);
        rotation = Quaternion.LookRotation(forward - Vector3.up * contact.pitch, Vector3.up - right * contact.slope) * anatomy;
        var pole = i == 0 ? new Vector3(-.2822f, .1721f, .1095f) : new Vector3(.2717f, .1795f, .1042f);
        elbow = hips.position + (right * pole.x + Vector3.up * pole.y + forward * pole.z) * contact.scale;
        return true;
    }

    public bool Drape(int i)
    {
        var c = contacts[i];
        if (c == null) return false;
        int first = (int)(i == 0 ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
        for (int finger = 0; finger < 5; finger++)
        for (int joint = 0; joint < 2; joint++)
        {
            int id = first + 3 * finger + joint;
            var a = actor.GetBoneTransform((HumanBodyBones)id);
            var b = actor.GetBoneTransform((HumanBodyBones)(id + 1));
            if (!a || !b) continue;
            var d = b.position - a.position;
            var flat = Vector3.ProjectOnPlane(d, Vector3.up);
            if (flat.sqrMagnitude < .000001f) continue;
            float bend = finger == 0 ? .035f : c.curl * (joint == 0 ? .60f : 1.35f);
            var offset = Quaternion.FromToRotation(d, flat.normalized - Vector3.up * bend);
            a.rotation = Quaternion.Slerp(Quaternion.identity, offset, c.blend) * a.rotation;
        }
        return true;
    }

    // Highest triangle under a vertical ray within a thigh-sized band. No colliders or physics.
    sealed class Surface
    {
        readonly Vector3[] points;
        readonly int[] indices;
        public Surface(SkinnedMeshRenderer renderer, Mesh scratch)
        {
            renderer.BakeMesh(scratch, false);
            points = scratch.vertices;
            indices = scratch.triangles;
            // BakeMesh(false) already carries this rig's scale through its bone matrices.
            var matrix = Matrix4x4.TRS(renderer.transform.position, renderer.transform.rotation, Vector3.one);
            for (int j = 0; j < points.Length; j++) points[j] = matrix.MultiplyPoint3x4(points[j]);
        }
        public float Top(Vector3 p, float scale)
        {
            float top = float.NegativeInfinity;
            for (int j = 0; j < indices.Length; j += 3)
            {
                var a = points[indices[j]];
                var b = points[indices[j+1]] - a;
                var c = points[indices[j+2]] - a;
                if (p.x < Mathf.Min(a.x, Mathf.Min(a.x+b.x,a.x+c.x)) || p.x > Mathf.Max(a.x, Mathf.Max(a.x+b.x,a.x+c.x))) continue;
                float det = b.x * c.z - b.z * c.x;
                if (Mathf.Abs(det) < 1e-10f) continue;
                float u = ((p.x-a.x)*c.z - (p.z-a.z)*c.x) / det;
                if (u < 0f || u > 1f) continue;
                float v = (b.x*(p.z-a.z) - b.z*(p.x-a.x)) / det;
                if (v < 0f || u + v > 1f) continue;
                float y = a.y + b.y*u + c.y*v;
                if (y > top && y >= p.y && y < p.y + .24f*scale) top = y;
            }
            return top;
        }
    }
}

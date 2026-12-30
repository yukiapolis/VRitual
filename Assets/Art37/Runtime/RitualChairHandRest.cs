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
        public float scale, pitch, roll, side, blend, settle;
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

                // Use the middle of the clothed thigh, not the free edge
                // of the hem. Frame 12 is a hips-relative Blender reference
                // in metres, mapped to local (-x,z,-y) and shortened here.
                float side = left ? -1f : 1f;
                float reach = Vector3.Dot(knee.position - hips.position, forward);
                if (reach < .20f * scale) continue;
                float length = .625f * reach;
                float width = Mathf.Min(.136f * scale, Mathf.Abs(Vector3.Dot(knee.position - hips.position, right)));
                var palm = hips.position + forward * length + right * (width * side);
                // The folded cloth rises gently towards the knees. Sample
                // the pad away from the hanging sleeves near the wrists.
                const float pitch = -.052f;
                float roll = left ? -.035f : .035f;
                float y = float.NegativeInfinity;
                for (int u = -2; u <= 2; u++)
                for (int v = 0; v <= 4; v++)
                {
                    float x = u * .014f * scale, z = (.013f * v - .051f) * scale;
                    var pt = palm + right * x + forward * z;
                    float top = trousers.Top(pt, scale);
                    if (robe != null) top = Mathf.Max(top, robe.Top(pt, scale));
                    y = Mathf.Max(y, top + roll * side * x + pitch * z);
                }
                if (!float.IsFinite(y)) continue;
                // Rest pad thickness from the R3 skinned hand surfaces.
                palm.y = y + (left ? .0292f : .0217f) * scale;
                contacts[i] = new Contact
                {
                    thigh = hip, localPalm = hip.InverseTransformPoint(palm), scale = scale,
                    side = side, pitch = pitch, roll = roll
                };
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
        var across = right * contact.side;
        var axis = forward - across * .33f - Vector3.up * contact.pitch;
        rotation = Quaternion.LookRotation(axis, Vector3.up + across * contact.roll) * anatomy;
        // A low pole close to the ribs keeps the forearm in line with the wrist.
        elbow = hips.position + (across * .233f + Vector3.up * .171f - forward * .041f) * contact.scale;
        return true;
    }

    public bool Drape(int i)
    {
        var c = contacts[i];
        if (c == null) return false;
        int first = (int)(i == 0 ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
        var hand = actor.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        var index = actor.GetBoneTransform((HumanBodyBones)(first + 3));
        var little = actor.GetBoneTransform((HumanBodyBones)(first + 12));
        var axis = ((index.position + little.position) * .5f - hand.position).normalized;
        var outwards = Vector3.ProjectOnPlane(little.position - index.position, axis).normalized;
        var up = Vector3.Cross(axis, outwards) * c.side;
        if (up.sqrMagnitude < .5f) return false;
        for (int finger = 0; finger < 5; finger++)
        {
            // Derive spread in hand space. The idle clip has markedly
            // different finger splay on the two sides.
            int id = first + 3 * finger;
            var a = actor.GetBoneTransform((HumanBodyBones)id);
            var b = actor.GetBoneTransform((HumanBodyBones)(id + 1));
            var d = actor.GetBoneTransform((HumanBodyBones)(id + 2));
            if (!a || !b || !d) continue;
            bool thumb = finger == 0;
            float spread = thumb ? -.47f : (finger - 2.5f) * -.043f;
            // Follow the crosswise fold under each hand. The little
            // fingers rest on the ridge, the index fingers slope inwards.
            float bend = finger switch
            {
                0 => .14f,
                1 => i == 0 ? .43f : .31f,
                2 => i == 0 ? .34f : .28f,
                3 => .235f,
                _ => i == 0 ? .061f : .09f
            };
            var ray = (axis + outwards * spread).normalized;
            var firstDir = (ray - up * bend).normalized;
            var secondDir = ((thumb ? axis - outwards * .22f : ray) -
                up * (thumb ? .29f : .102f + 1.33f * bend)).normalized;
            Aim(a, b.position - a.position, firstDir, c.blend);
            Aim(b, d.position - b.position, secondDir, c.blend);
        }
        return true;
    }

    static void Aim(Transform joint, Vector3 from, Vector3 to, float weight)
    {
        if (from.sqrMagnitude < .000001f) return;
        var delta = Quaternion.FromToRotation(from, to);
        joint.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * joint.rotation;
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

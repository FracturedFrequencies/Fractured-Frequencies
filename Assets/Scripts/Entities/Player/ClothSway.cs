using System.Collections.Generic;
using UnityEngine;

/// Secondary motion for the skirt / cloak.
/// The skirt trails behind when walking, swings forward when stopping, bounces with every step
/// and flares up while falling or jumping. Put this on the Hero object (next to HeroWalk).
/// Works with skinned meshes (it adds proxy bones at runtime) and with normal meshes.
/// No changes to the model or to the team's scripts.
[DefaultExecutionOrder(100)]   // run after HeroWalk so the step bounce is picked up
public class ClothSway : MonoBehaviour
{
    [Header("Skirt objects (children of Hero, by name)")]
    [SerializeField] private string[] targetNames = { "Cloak", "Cloak_Flap" };
    [SerializeField] private Transform hinge;                 // pivot (default: spine bone = hips)
    [SerializeField] private Vector3 hingeOffset = Vector3.zero;

    [Header("Spring")]
    [SerializeField] private float stiffness = 60f;   // higher = snaps back faster
    [SerializeField] private float damping = 6f;      // lower = more swinging
    [SerializeField] private float maxAngle = 25f;

    [Header("Response")]
    [SerializeField] private float velocityTilt = 2.5f;  // degrees per m/s (skirt trails behind)
    [SerializeField] private float accelKick = 8f;       // reaction to starting / stopping / step bounce
    [SerializeField] private float fallFlare = 0.05f;    // widening per m/s of falling
    [SerializeField] private float maxFlare = 0.3f;

    private class Pair { public Transform bone, pivot, proxy; }
    private readonly List<Pair> pairs = new List<Pair>();
    private readonly Dictionary<Transform, Pair> byBone = new Dictionary<Transform, Pair>();

    private Vector3 lastPos, velS, lastVelS;
    private float pitch, pitchV, roll, rollV, flare, flareV;
    private bool started;

    private void Start()
    {
        if (!hinge) hinge = FindChild("spine");
        if (!hinge) { Debug.LogWarning("ClothSway: hinge (spine) not found.", this); enabled = false; return; }

        foreach (string n in targetNames)
        {
            Transform t = FindChild(n);
            if (!t) { Debug.LogWarning("ClothSway: '" + n + "' not found.", this); continue; }

            var smr = t.GetComponent<SkinnedMeshRenderer>();
            if (smr)
            {
                Transform[] bones = smr.bones;
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i]) bones[i] = GetPair(bones[i]).proxy;
                smr.bones = bones;
                if (smr.rootBone) smr.rootBone = GetPair(smr.rootBone).proxy;
                smr.updateWhenOffscreen = true;
            }
            else
            {
                t.SetParent(GetPair(hinge).proxy, true);   // normal mesh: hang it on the hips proxy
            }
        }
        lastPos = HingePos();
    }

    private Pair GetPair(Transform bone)
    {
        if (byBone.TryGetValue(bone, out Pair p)) return p;
        p = new Pair { bone = bone };
        p.pivot = new GameObject("SwayPivot_" + bone.name).transform;
        p.pivot.SetParent(transform, false);
        p.proxy = new GameObject("SwayProxy_" + bone.name).transform;
        p.proxy.SetParent(p.pivot, false);
        pairs.Add(p);
        byBone[bone] = p;
        return p;
    }

    private Transform FindChild(string n)
    {
        string alt = n.Replace('.', '_');
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == n || t.name == alt) return t;
        return null;
    }

    private Vector3 HingePos() => hinge.position + transform.rotation * hingeOffset;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || pairs.Count == 0) return;

        // hinge motion in the hero's local frame (includes walking, step bob and jumping)
        Vector3 p = HingePos();
        Vector3 vel = (p - lastPos) / dt;
        lastPos = p;
        if (!started) { velS = lastVelS = vel; started = true; }
        velS = Vector3.Lerp(velS, vel, 1f - Mathf.Exp(-dt * 20f));
        Vector3 acc = Vector3.ClampMagnitude((velS - lastVelS) / dt, 60f);
        lastVelS = velS;

        Quaternion inv = Quaternion.Inverse(transform.rotation);
        Vector3 lv = inv * velS, la = inv * acc;

        // targets: hem trails behind the movement, flares when falling
        float tPitch = Mathf.Clamp(lv.z * velocityTilt, -maxAngle, maxAngle);
        float tRoll = Mathf.Clamp(-lv.x * velocityTilt, -maxAngle, maxAngle);
        float tFlare = Mathf.Clamp(-lv.y * fallFlare, 0f, maxFlare);

        pitchV += la.z * accelKick * dt;
        rollV -= la.x * accelKick * dt;
        flareV -= la.y * accelKick * 0.002f * dt;   // step bounce

        Spring(ref pitch, ref pitchV, tPitch, dt);
        Spring(ref roll, ref rollV, tRoll, dt);
        Spring(ref flare, ref flareV, tFlare, dt);
        pitch = Mathf.Clamp(pitch, -maxAngle, maxAngle);
        roll = Mathf.Clamp(roll, -maxAngle, maxAngle);
        flare = Mathf.Clamp(flare, -0.1f, maxFlare);

        Quaternion sway = Quaternion.Euler(pitch, 0f, roll);
        Vector3 scale = new Vector3(1f + flare, 1f - flare * 0.6f, 1f + flare);
        Vector3 hingeLocal = transform.InverseTransformPoint(p);

        foreach (Pair pr in pairs)
        {
            // pivot sits at the hips, aligned with the hero; proxy copies the real bone
            pr.pivot.localPosition = hingeLocal;
            pr.pivot.localRotation = sway;
            pr.pivot.localScale = scale;
            pr.proxy.localPosition = transform.InverseTransformPoint(pr.bone.position) - hingeLocal;
            pr.proxy.localRotation = inv * pr.bone.rotation;
            Vector3 ls = pr.bone.lossyScale, hs = transform.lossyScale;
            pr.proxy.localScale = new Vector3(ls.x / hs.x, ls.y / hs.y, ls.z / hs.z);
        }
    }

    private void Spring(ref float x, ref float v, float target, float dt)
    {
        v += (stiffness * (target - x) - damping * v) * dt;
        x += v * dt;
    }
}

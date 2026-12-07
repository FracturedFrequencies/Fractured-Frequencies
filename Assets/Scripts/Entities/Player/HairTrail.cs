using UnityEngine;

/// Makes the hair (and the weapon it holds) trail behind when the hero walks, with a soft spring.
/// Put this on the Hero object. It needs an empty object called "HairTrail" under HairPivot
/// that holds all the hair and weapon objects. HairSwing keeps rotating HairPivot for attacks;
/// this script only rotates the HairTrail child, so the two never fight.
[DefaultExecutionOrder(100)]
public class HairTrail : MonoBehaviour
{
    [SerializeField] private Transform trail;              // found by name "HairTrail" if empty
    [SerializeField] private float tiltPerSpeed = 3f;      // degrees per m/s (negative = other way)
    [SerializeField] private float maxBack = 25f;          // max lift behind the head (degrees)
    [SerializeField] private float maxSide = 20f;          // max swing to the side (degrees)
    [SerializeField] private float stiffness = 40f;        // higher = follows faster
    [SerializeField] private float damping = 7f;           // lower = more bouncy

    private Vector3 lastPos;
    private float pitch, pitchV, yaw, yawV;
    private bool started;

    private void Start()
    {
        if (!trail)
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == "HairTrail") { trail = t; break; }
        if (!trail) { Debug.LogWarning("HairTrail: no 'HairTrail' object found under Hero.", this); enabled = false; }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || !trail) return;

        Vector3 p = transform.position;
        Vector3 vel = (p - lastPos) / dt;
        lastPos = p;
        if (!started) { started = true; return; }

        // movement in the hero's own frame: z = forward, x = right
        Vector3 lv = Quaternion.Inverse(transform.rotation) * vel;
        float tPitch = Mathf.Clamp(lv.z * tiltPerSpeed, -5f, maxBack);    // forward -> hair lifts behind
        float tYaw = Mathf.Clamp(lv.x * tiltPerSpeed, -maxSide, maxSide);  // sideways -> hair swings away

        pitchV += (stiffness * (tPitch - pitch) - damping * pitchV) * dt;
        pitch += pitchV * dt;
        yawV += (stiffness * (tYaw - yaw) - damping * yawV) * dt;
        yaw += yawV * dt;

        trail.localRotation = Quaternion.Euler(pitch, yaw, 0f);
    }
}

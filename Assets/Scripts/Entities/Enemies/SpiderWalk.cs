using System.Collections.Generic;
using UnityEngine;

/// Procedural walk + front-leg attack for the crystal spider.
/// Put this on the "Spider" model object (child of the Enemy prefab). It needs the leg objects
/// Leg_L1..Leg_L4 / Leg_R1..Leg_R4 (1 = front pair), each with its origin at the hip.
/// Gait: alternating tetrapod like real spiders (L1 R2 L3 R4 step together, then R1 L2 R3 L4),
/// with a small front-to-back wave. Each leg lifts while it swings forward and pushes back on the ground.
/// Attack: the body rears up, the two front legs rise and stab down. Visual only: damage stays in the
/// team's enemy scripts. Attacks start by distance to the player, or call Attack() from code.
[DefaultExecutionOrder(100)]
public class SpiderWalk : MonoBehaviour
{
    [Header("Walk")]
    [SerializeField] private float strideLength = 0.6f;   // metres per full leg cycle (smaller = faster legs)
    [SerializeField] private float legSwing = 20f;        // forward / back (degrees)
    [SerializeField] private float legLift = 22f;         // how high a leg lifts while stepping (degrees)
    [SerializeField] private float waveDelay = 0.06f;     // front-to-back delay between legs (fraction of a cycle)
    [SerializeField] private float bob = 0.015f;          // body up / down (m)
    [SerializeField] private float fullSpeed = 3f;        // speed at which the swing is at its maximum
    [SerializeField] private float blendTime = 0.15f;     // how fast walking starts / stops

    [Header("Facing")]
    [SerializeField] private bool faceMovement = true;    // turn the model towards where it walks
    [SerializeField] private float turnSpeed = 360f;      // degrees per second

    [Header("Attack (front legs)")]
    [SerializeField] private bool autoAttack = true;      // attack when the player is close
    [SerializeField] private float attackRange = 2.0f;    // metres
    [SerializeField] private float attackCooldown = 1.2f; // seconds between attacks
    [SerializeField] private float attackDuration = 0.6f;
    [SerializeField] private float raiseAngle = 70f;      // how high the front legs rear up
    [SerializeField] private float stabAngle = 15f;       // how far they stab below rest
    [SerializeField] private float rearUp = 12f;          // body tilts back while winding up

    private class Leg
    {
        public Transform t;
        public Quaternion rest;
        public Vector3 outwardLocal;   // hip direction in the spider's own frame
        public bool left, front;
        public float offset;           // phase offset (cycles)
    }

    private readonly List<Leg> legs = new List<Leg>();
    private Transform root, player;
    private Quaternion restLocal, facing, prevFacing;
    private Vector3 restLocalPos, lastPos;
    private float phase, amount, amountVel, attackT = -1f, cooldown, findTimer;

    private void Start()
    {
        root = transform.parent ? transform.parent : transform;
        restLocal = transform.localRotation;
        restLocalPos = transform.localPosition;
        facing = prevFacing = root.rotation;
        lastPos = root.position;

        Vector3 up = root.up;
        Vector3 right = facing * Vector3.right;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Leg_") || t.name.Length < 6) continue;
            int index = t.name[t.name.Length - 1] - '0';            // 1..4, 1 = front
            Vector3 outward = Vector3.ProjectOnPlane(t.position - transform.position, up).normalized;
            var leg = new Leg
            {
                t = t,
                rest = t.localRotation,
                outwardLocal = Quaternion.Inverse(facing) * outward,
                left = Vector3.Dot(outward, right) < 0f,
                front = index == 1,
            };
            bool groupA = leg.left == (index % 2 == 1);              // L1 R2 L3 R4  vs  R1 L2 R3 L4
            leg.offset = (groupA ? 0f : 0.5f) + (index - 1) * waveDelay;
            legs.Add(leg);
        }
        if (legs.Count == 0) Debug.LogWarning("SpiderWalk: no Leg_* objects found under " + name, this);
    }

    /// Call this from the enemy script when it attacks (optional).
    public void Attack()
    {
        if (attackT >= 0f) return;
        attackT = 0f;
        cooldown = attackCooldown;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || legs.Count == 0) return;

        Vector3 up = root.up;
        Vector3 pos = root.position;
        Vector3 flat = Vector3.ProjectOnPlane((pos - lastPos) / dt, up);
        lastPos = pos;
        float speed = flat.magnitude;

        // find the player now and then (tag "Player")
        if (!player && (findTimer -= dt) <= 0f)
        {
            findTimer = 1f;
            GameObject p = GameObject.FindWithTag("Player");
            if (p) player = p.transform;
        }

        // attack trigger
        cooldown -= dt;
        Vector3 toPlayer = player ? Vector3.ProjectOnPlane(player.position - pos, up) : Vector3.zero;
        if (autoAttack && player && cooldown <= 0f && attackT < 0f && toPlayer.magnitude < attackRange)
            Attack();

        // facing: the player while attacking, otherwise the walking direction
        Quaternion target = facing;
        if (attackT >= 0f && toPlayer.sqrMagnitude > 0.01f) target = Quaternion.LookRotation(toPlayer, up);
        else if (!faceMovement) target = root.rotation;
        else if (speed > 0.1f) target = Quaternion.LookRotation(flat, up);
        facing = Quaternion.RotateTowards(facing, target, turnSpeed * dt);
        speed += Quaternion.Angle(prevFacing, facing) / dt * Mathf.Deg2Rad * 0.25f;   // turning on the spot moves legs too
        prevFacing = facing;

        // walk cycle
        amount = Mathf.SmoothDamp(amount, Mathf.Clamp01(speed / fullSpeed), ref amountVel, blendTime);
        phase = Mathf.Repeat(phase + speed / strideLength * dt, 1f);

        // attack curve: wind up (rear up) -> stab down -> recover
        float atkLift = 0f, atkSwing = 0f, pitch = 0f;
        float atkLiftR = 0f, atkSwingR = 0f;
        if (attackT >= 0f)
        {
            attackT += dt;
            float u = attackT / attackDuration;
            AttackCurve(u, out atkLift, out atkSwing, out pitch);
            AttackCurve(u - 0.08f, out atkLiftR, out atkSwingR, out _);   // right leg slightly later
            if (u >= 1.1f) attackT = -1f;
        }

        // body: facing + rear-up tilt + small bob
        Vector3 fRight = facing * Vector3.right;
        transform.rotation = Quaternion.AngleAxis(pitch, fRight) * facing * restLocal;
        float b = Mathf.Abs(Mathf.Sin(phase * 2f * Mathf.PI)) * bob * amount;
        transform.position = root.TransformPoint(restLocalPos) + up * b;

        // legs
        foreach (Leg leg in legs)
        {
            float lift, swing;
            if (leg.front && attackT >= 0f)
            {
                lift = leg.left ? atkLift : atkLiftR;
                swing = leg.left ? atkSwing : atkSwingR;
            }
            else
            {
                float p = (phase + leg.offset) * 2f * Mathf.PI;
                swing = -Mathf.Cos(p) * legSwing * amount;                    // back -> front while lifted
                lift = Mathf.Max(0f, Mathf.Sin(p)) * legLift * amount;         // lift only on the way forward
            }
            Vector3 outward = facing * leg.outwardLocal;
            Vector3 liftAxis = Vector3.Cross(outward, up).normalized;
            Quaternion q = Quaternion.AngleAxis(leg.left ? swing : -swing, up) * Quaternion.AngleAxis(lift, liftAxis);
            leg.t.rotation = q * leg.t.parent.rotation * leg.rest;
        }
    }

    private void AttackCurve(float u, out float lift, out float swing, out float pitch)
    {
        lift = swing = pitch = 0f;
        if (u <= 0f || u >= 1f) return;
        if (u < 0.5f)                                   // wind up: legs rise, body rears back
        {
            float e = Mathf.SmoothStep(0f, 1f, u / 0.5f);
            lift = raiseAngle * e; swing = 15f * e; pitch = -rearUp * e;
        }
        else if (u < 0.7f)                              // stab: fast strike down and forward
        {
            float e = Mathf.SmoothStep(0f, 1f, (u - 0.5f) / 0.2f);
            lift = Mathf.Lerp(raiseAngle, -stabAngle, e); swing = Mathf.Lerp(15f, 30f, e);
            pitch = Mathf.Lerp(-rearUp, rearUp * 0.5f, e);
        }
        else                                            // recover
        {
            float e = Mathf.SmoothStep(0f, 1f, (u - 0.7f) / 0.3f);
            lift = Mathf.Lerp(-stabAngle, 0f, e); swing = Mathf.Lerp(30f, 0f, e);
            pitch = Mathf.Lerp(rearUp * 0.5f, 0f, e);
        }
    }
}

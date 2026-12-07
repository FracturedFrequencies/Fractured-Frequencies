using System.Collections.Generic;
using UnityEngine;

/// A swarm enemy: 30-40 small members that hop about randomly on the ground in one place (e.g. the plaza).
/// - It never chases the player.
/// - When the player comes within Trigger Radius, the members hop into a Chladni pattern
///   (nodal lines of a*cos(n*pi*x)cos(m*pi*y) + b*cos(m*pi*x)cos(n*pi*y), like GroundPattern).
/// - Attack: the members FLASH (warning), then every member fires a homing light missile at the player.
///   A missile disappears when it hits the player or anything solid on the way.
/// - Fewer members = fewer missiles = weaker attack. Kill them all to clear the swarm.
/// - If the player leaves (Leave Radius) the swarm goes back to hopping around.
/// Put this on an empty GameObject where the swarm should live, and assign the member prefab
/// (a model with SwarmMember + a Collider).
public class SwarmGroup : MonoBehaviour
{
    [Header("Members")]
    [SerializeField] private GameObject memberPrefab;
    [SerializeField] private int count = 35;
    [SerializeField] private int memberHealth = 25;        // 25 = one slice per member
    [SerializeField] private float memberScale = 1.5f;     // same as the Hero / spider scale

    [Header("Areas")]
    [SerializeField] private float triggerRadius = 8f;     // player closer than this -> form + attack
    [SerializeField] private float leaveRadius = 12f;      // player further than this -> back to idle

    [Header("Idle: hopping on the ground")]
    [SerializeField] private float groundRadius = 4.5f;    // area (around Swarm) where they hop about
    [SerializeField] private float groundHeight = 0.35f;   // centre height when sitting on the ground
    [SerializeField] private float hopHeight = 0.6f;
    [SerializeField] private float hopTime = 0.45f;        // seconds per hop
    [SerializeField] private float hopDistance = 1.2f;
    [SerializeField] private Vector2 hopPause = new Vector2(0.2f, 1.5f);   // random wait between hops

    [Header("Chladni pattern")]
    [SerializeField] private float patternRadius = 6f;
    [SerializeField] private int chladniN = 1;
    [SerializeField] private int chladniM = 3;
    [SerializeField] private float chladniA = 1f;
    [SerializeField] private float chladniB = -1f;
    [SerializeField] private float patternSpin = 0f;       // degrees per second while formed (0 = still)
    [SerializeField] private float formTime = 2.5f;        // time to hop into the pattern before attacking
    [SerializeField] private Vector2 formHopPause = new Vector2(0.02f, 0.15f);

    [Header("Attack: flash, then homing light missiles")]
    [SerializeField] private float attackInterval = 3f;    // time between volleys
    [SerializeField] private float flashTime = 0.8f;       // members flash before firing (warning)
    [SerializeField] private Color flashColor = Color.white;
    [SerializeField] private float flashRate = 12f;        // flashes per second
    [SerializeField] private float fireSpread = 0.3f;      // missiles leave within this time (not all at once)
    [SerializeField] private float missileSpeed = 8f;
    [SerializeField] private float missileTurn = 240f;     // homing: degrees per second
    [SerializeField] private float launchUp = 0.8f;        // missiles first fly up/out a bit, then curve to the player
    [SerializeField] private float missileLife = 4f;       // seconds before a missile fizzles out
    [SerializeField] private float missileSize = 0.25f;    // light dot diameter
    [SerializeField] private float trailTime = 0.25f;      // length of the light trail
    [SerializeField] private Color missileColor = new Color(0.8f, 0.65f, 1f, 1f);
    [SerializeField] private int missileDamage = 2;        // per missile that hits
    [SerializeField] private float knockback = 0.3f;
    [SerializeField] private bool debugHits = false;       // log every hit in the Console

    private enum Mode { Idle, Formed }
    private class Member
    {
        public SwarmMember entity;
        public Vector3 slot;             // place in the pattern (local, flat)
        public Vector3 hopFrom, hopTo;   // hop (local, on the ground)
        public float hopT = 1f, hopWait;
        public float phase;
        public Quaternion rest;          // model's own rotation (FBX import adds -90 on X)
        public Renderer[] renderers;
        public Color[][] baseColors;     // original colours, per renderer, per material
        public float fireAt = -1f;       // time (in the volley) when this member fires
    }
    private class Missile
    {
        public Transform t;
        public TrailRenderer trail;
        public Vector3 dir;
        public float age;
        public bool active;
    }

    private readonly List<Member> members = new List<Member>();
    private readonly List<Missile> missiles = new List<Missile>();
    private Mode mode = Mode.Idle;
    private float formedTime, attackTimer, spin;
    private int volley;          // 0 = none, 1 = flashing, 2 = firing
    private float volleyT;
    private Entity playerEntity;
    private CharacterController playerController;
    private Material missileMat, trailMat;
    private MaterialPropertyBlock mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Start()
    {
        mpb = new MaterialPropertyBlock();
        List<Vector3> slots = ChladniSlots(count);
        for (int i = 0; i < count; i++)
        {
            GameObject go = memberPrefab ? Instantiate(memberPrefab, transform) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SwarmMember_" + i;
            Quaternion rest = memberPrefab ? memberPrefab.transform.localRotation : Quaternion.identity;
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * (memberPrefab ? memberScale : 0.6f);
            if (!go.GetComponent<Collider>()) go.AddComponent<SphereCollider>();
            SwarmMember e = go.GetComponent<SwarmMember>();
            if (!e) e = go.AddComponent<SwarmMember>();
            e.SetHealth(memberHealth);

            var m = new Member
            {
                entity = e,
                slot = slots[i],
                phase = Random.value * 10f,
                rest = rest,
                hopWait = Random.Range(0f, hopPause.y),
                renderers = go.GetComponentsInChildren<Renderer>(),
            };
            m.baseColors = new Color[m.renderers.Length][];
            for (int r = 0; r < m.renderers.Length; r++)
            {
                Material[] mats = m.renderers[r].sharedMaterials;
                m.baseColors[r] = new Color[mats.Length];
                for (int k = 0; k < mats.Length; k++)
                    m.baseColors[r][k] = !mats[k] ? Color.white
                        : mats[k].HasProperty(BaseColorId) ? mats[k].GetColor(BaseColorId)
                        : mats[k].HasProperty(ColorId) ? mats[k].GetColor(ColorId) : Color.white;
            }
            Vector2 g = Random.insideUnitCircle * groundRadius;
            m.hopFrom = m.hopTo = new Vector3(g.x, 0f, g.y);
            go.transform.localPosition = m.hopTo + Vector3.up * groundHeight;
            members.Add(m);
        }
        attackTimer = attackInterval;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        members.RemoveAll(m => m.entity == null);          // killed members are destroyed by Entity.Die
        if (members.Count == 0 && !AnyMissile()) { Destroy(gameObject); return; }

        Transform player = PlayerReference.Player ? PlayerReference.Player.transform : null;
        if (player && !playerEntity) playerEntity = player.GetComponentInParent<Entity>();
        if (player && !playerController) playerController = player.GetComponentInParent<CharacterController>();
        float dist = player ? Vector3.Distance(Flat(player.position), Flat(transform.position)) : float.MaxValue;

        if (mode == Mode.Idle && dist < triggerRadius) { mode = Mode.Formed; formedTime = 0f; attackTimer = formTime + 0.5f; }
        else if (mode == Mode.Formed && dist > leaveRadius) { mode = Mode.Idle; EndVolley(); }

        if (mode == Mode.Formed)
        {
            formedTime += dt;
            spin += patternSpin * dt;
            if (volley == 0)
            {
                attackTimer -= dt;
                if (attackTimer <= 0f && formedTime >= formTime && player) { volley = 1; volleyT = 0f; }
            }
            else UpdateVolley(dt, player);
        }
        UpdateMissiles(dt, player);                                  // missiles keep flying even if the swarm calms down

        // move members
        Quaternion rot = Quaternion.Euler(0f, spin, 0f);
        foreach (Member m in members)
        {
            Transform tr = m.entity.transform;
            Vector3 local = mode == Mode.Formed ? Hop(m, dt, rot * m.slot) : Hop(m, dt, null);
            Vector3 home = transform.TransformPoint(local);
            tr.position = Vector3.Lerp(tr.position, home, 1f - Mathf.Exp(-12f * dt));

            Vector3 look = (player && mode == Mode.Formed) ? player.position - tr.position
                         : transform.TransformDirection(m.hopTo - m.hopFrom);
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(look) * m.rest, 1f - Mathf.Exp(-6f * dt));
        }
    }

    // ---------------------------------------------------------------- volley: flash -> fire
    private void UpdateVolley(float dt, Transform player)
    {
        volleyT += dt;
        if (volley == 1)                                             // flashing = warning
        {
            float f = 0.5f + 0.5f * Mathf.Sin(volleyT * flashRate * Mathf.PI * 2f);
            float ramp = Mathf.Clamp01(volleyT / Mathf.Max(0.01f, flashTime));   // flashes get stronger
            foreach (Member m in members) SetFlash(m, f * (0.4f + 0.6f * ramp));
            if (volleyT < flashTime) return;
            foreach (Member m in members) { SetFlash(m, 0f); m.fireAt = Random.Range(0f, fireSpread); }
            volley = 2; volleyT = 0f;
            return;
        }

        // volley == 2: each member fires once at its own moment
        bool waiting = false;
        foreach (Member m in members)
        {
            if (m.fireAt < 0f) continue;
            if (volleyT >= m.fireAt)
            {
                if (player) Fire(m.entity.transform.position, player);
                m.fireAt = -1f;
            }
            else waiting = true;
        }
        if (!waiting) EndVolley();
    }

    private void EndVolley()
    {
        volley = 0;
        attackTimer = attackInterval;
        foreach (Member m in members) { SetFlash(m, 0f); m.fireAt = -1f; }
    }

    /// Blend the member's colours towards the flash colour (0 = normal, 1 = full flash).
    private void SetFlash(Member m, float amount)
    {
        for (int r = 0; r < m.renderers.Length; r++)
        {
            Renderer rend = m.renderers[r];
            if (!rend) continue;
            for (int k = 0; k < m.baseColors[r].Length; k++)
            {
                mpb.Clear();
                if (amount <= 0f) { rend.SetPropertyBlock(mpb, k); continue; }   // empty block = normal colours
                Color c = Color.Lerp(m.baseColors[r][k], flashColor, amount);
                mpb.SetColor(BaseColorId, c);
                mpb.SetColor(ColorId, c);
                rend.SetPropertyBlock(mpb, k);
            }
        }
    }

    // ---------------------------------------------------------------- homing missiles
    private void Fire(Vector3 from, Transform player)
    {
        Missile ms = GetMissile();
        Vector3 toPlayer = Flat(PlayerCentre(player) - from).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, toPlayer) * Random.Range(-0.8f, 0.8f);
        ms.dir = (Vector3.up * launchUp + toPlayer * 0.5f + side).normalized;   // pop up first, then curve in
        ms.t.position = from + Vector3.up * 0.3f;
        ms.age = 0f;
        ms.active = true;
        ms.t.gameObject.SetActive(true);
        ms.trail.Clear();
    }

    private void UpdateMissiles(float dt, Transform player)
    {
        foreach (Missile ms in missiles)
        {
            if (!ms.active) continue;
            ms.age += dt;
            if (player)
            {
                Vector3 want = (PlayerCentre(player) - ms.t.position).normalized;
                ms.dir = Vector3.RotateTowards(ms.dir, want, missileTurn * Mathf.Deg2Rad * dt, 0f);
            }
            float step = missileSpeed * dt;
            if (ms.age > missileLife || Blocked(ms.t.position, ms.dir, step)) { Kill(ms); continue; }   // hit a wall / crate / floor
            ms.t.position += ms.dir * step;

            if (player && HitsPlayer(ms.t.position, missileSize * 0.5f))
            {
                if (playerEntity) playerEntity.TakeDamage(missileDamage, ms.t.position, knockback);
                if (debugHits) Debug.Log("Swarm missile hit the player: -" + missileDamage, this);
                Kill(ms);
            }
        }
    }

    private void Kill(Missile ms)
    {
        ms.active = false;
        ms.t.gameObject.SetActive(false);
    }

    private bool AnyMissile()
    {
        foreach (Missile ms in missiles) if (ms.active) return true;
        return false;
    }

    private Missile GetMissile()
    {
        foreach (Missile m in missiles) if (!m.active) return m;

        if (!missileMat)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlit) unlit = Shader.Find("Sprites/Default");
            missileMat = new Material(unlit);
            if (missileMat.HasProperty(BaseColorId)) missileMat.SetColor(BaseColorId, missileColor);
            if (missileMat.HasProperty(ColorId)) missileMat.SetColor(ColorId, missileColor);
            Shader sprite = Shader.Find("Sprites/Default");
            trailMat = new Material(sprite ? sprite : unlit);
        }
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "SwarmMissile";
        Destroy(go.GetComponent<Collider>());                       // missiles never block anything
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * missileSize / Mathf.Max(0.0001f, transform.lossyScale.x);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = missileMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = trailTime;
        tr.widthMultiplier = missileSize * 0.8f;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        tr.sharedMaterial = trailMat;
        Color tail = missileColor; tail.a = 0f;
        tr.startColor = missileColor;
        tr.endColor = tail;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var ms = new Missile { t = go.transform, trail = tr };
        missiles.Add(ms);
        return ms;
    }

    /// True if something solid (not the swarm, not the player) is in the way of this step.
    private bool Blocked(Vector3 from, Vector3 dir, float dist)
    {
        RaycastHit[] hits = Physics.SphereCastAll(from, missileSize * 0.5f, dir, dist + missileSize * 0.5f, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<SwarmMember>()) continue;
            if (playerController && h.collider.transform.IsChildOf(playerController.transform.root)) continue;
            if (h.distance <= 0f && h.point == Vector3.zero) continue;   // started inside: ignore
            return true;
        }
        return false;
    }

    private Vector3 PlayerCentre(Transform player)
    {
        return playerController ? playerController.transform.TransformPoint(playerController.center) : player.position;
    }

    /// Missile touches the player's capsule.
    private bool HitsPlayer(Vector3 p, float r)
    {
        Vector3 c = PlayerCentre(PlayerReference.Player.transform);
        float radius = 0.5f, half = 1f;
        if (playerController)
        {
            Vector3 sc = playerController.transform.lossyScale;
            radius = playerController.radius * Mathf.Max(sc.x, sc.z);
            half = playerController.height * 0.5f * sc.y;
        }
        return Vector3.Distance(Flat(p), Flat(c)) < radius + r + 0.1f && Mathf.Abs(p.y - c.y) < half + r;
    }

    // ---------------------------------------------------------------- hopping + pattern
    /// Ground hop (local position). target == null: random hops inside groundRadius (idle).
    /// target set: hop towards it in big steps, then keep bouncing on the spot (pattern).
    private Vector3 Hop(Member m, float dt, Vector3? target)
    {
        if (m.hopT >= 1f)
        {
            m.hopWait -= dt;
            if (m.hopWait <= 0f)
            {
                m.hopFrom = m.hopTo;
                Vector3 next;
                if (target.HasValue)
                {
                    Vector3 dir = target.Value - m.hopFrom;
                    dir.y = 0f;
                    float step = hopDistance * 2f;                        // bigger hops while forming
                    next = dir.magnitude > step ? m.hopFrom + dir.normalized * step : target.Value;
                    bool arrived = dir.magnitude < 0.05f;
                    m.hopWait = arrived ? Random.Range(hopPause.x, hopPause.y)
                                        : Random.Range(formHopPause.x, formHopPause.y);
                }
                else
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(0.4f, 1f) * hopDistance;
                    next = m.hopFrom + new Vector3(r.x, 0f, r.y);
                    if (next.magnitude > groundRadius)                    // stay on the plaza
                        next = m.hopFrom - m.hopFrom.normalized * hopDistance;
                    m.hopWait = Random.Range(hopPause.x, hopPause.y);
                }
                next.y = 0f;
                m.hopTo = next;
                m.hopT = 0f;
            }
        }
        else m.hopT = Mathf.Min(1f, m.hopT + dt / Mathf.Max(0.05f, hopTime));

        Vector3 p = Vector3.Lerp(m.hopFrom, m.hopTo, m.hopT);
        p.y = groundHeight + Mathf.Sin(m.hopT * Mathf.PI) * hopHeight;
        return p;
    }

    /// Points on the nodal lines (value close to 0) of the Chladni function, spread out evenly.
    private List<Vector3> ChladniSlots(int n)
    {
        const int grid = 90;
        var candidates = new List<Vector2>();
        float maxV = 0f;
        var values = new float[grid, grid];
        for (int i = 0; i < grid; i++)
            for (int j = 0; j < grid; j++)
            {
                float x = i / (grid - 1f), y = j / (grid - 1f);
                float v = chladniA * Mathf.Cos(chladniN * Mathf.PI * x) * Mathf.Cos(chladniM * Mathf.PI * y)
                        + chladniB * Mathf.Cos(chladniM * Mathf.PI * x) * Mathf.Cos(chladniN * Mathf.PI * y);
                values[i, j] = v;
                maxV = Mathf.Max(maxV, Mathf.Abs(v));
            }
        float eps = 0.05f * Mathf.Max(maxV, 0.0001f);
        for (int i = 0; i < grid; i++)
            for (int j = 0; j < grid; j++)
                if (Mathf.Abs(values[i, j]) < eps)
                    candidates.Add(new Vector2(i / (grid - 1f) - 0.5f, j / (grid - 1f) - 0.5f) * 2f);

        var picked = new List<Vector2>();
        if (candidates.Count == 0)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                picked.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
        }
        else
        {
            picked.Add(candidates[candidates.Count / 2]);
            var best = new float[candidates.Count];
            for (int c = 0; c < candidates.Count; c++) best[c] = float.MaxValue;
            while (picked.Count < n)                          // farthest-point sampling = even spacing
            {
                Vector2 last = picked[picked.Count - 1];
                int bi = 0; float bd = -1f;
                for (int c = 0; c < candidates.Count; c++)
                {
                    best[c] = Mathf.Min(best[c], (candidates[c] - last).sqrMagnitude);
                    if (best[c] > bd) { bd = best[c]; bi = c; }
                }
                picked.Add(candidates[bi]);
            }
        }
        var slots = new List<Vector3>();
        foreach (Vector2 p in picked) slots.Add(new Vector3(p.x, 0f, p.y) * patternRadius);
        return slots;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;    Gizmos.DrawWireSphere(transform.position, triggerRadius);
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, leaveRadius);
        Gizmos.color = Color.cyan;   Gizmos.DrawWireSphere(transform.position, patternRadius);
        Gizmos.color = Color.green;  Gizmos.DrawWireSphere(transform.position, groundRadius);
    }
}

using UnityEngine.InputSystem;
using UnityEngine;

/// Procedural walk cycle for the hero model.
/// Put this on the Hero object (child of Player). It reads the player's speed from the
/// CharacterController and swings the rig bones (legs, arms) and bobs the body.
/// When the player attacks (PlayerActions.SliceStarted) the legs do a small step and the body twists a bit.
/// No Animator / animation clips needed; the team's PlayerController is not changed.
public class HeroWalk : MonoBehaviour
{
    [Header("Bones (found automatically by name if empty)")]
    [SerializeField] private Transform spine;
    [SerializeField] private Transform legL, legR, armL, armR;

    [Header("Walk")]
    [SerializeField] private float stepLength = 1.0f;   // metres per step (bigger = slower legs)
    [SerializeField] private float legSwing = 22f;      // degrees forward / back
    [SerializeField] private float armSwing = 16f;
    [SerializeField] private float bob = 0.03f;          // body up / down (m)
    [SerializeField] private float fullSpeed = 8f;       // speed at which the swing is at its maximum
    [SerializeField] private float blendTime = 0.2f;     // how fast walking starts / stops
    [SerializeField] private float lean = 6f;            // body leans forward when running (degrees)
    [SerializeField] private float hipSway = 4f;         // body rocks left / right with each step
    [SerializeField] private float counterTwist = 5f;    // shoulders turn against the legs
    [SerializeField] private float armDelay = 0.35f;     // arms follow the legs slightly later (radians)



    [Header("Facing")]

    [SerializeField] private bool faceMouse = true;      // face the mouse cursor (overrides faceMovement)
    [SerializeField] private float aimHold = 0.6f;       // seconds to keep facing the mouse after an attack
    [SerializeField] private bool faceMovement = true;   // turn the model towards the walking direction
    [SerializeField] private float turnSpeed = 720f;     // degrees per second
    [SerializeField] private float yawOffset = 0f;       // set to 180 if the hero walks backwards



    [Header("Attack")]
    [SerializeField] private PlayerActions playerActions;   // found automatically if empty
    [SerializeField] private float attackLegSwing = 14f;    // small step while attacking (degrees)
    [SerializeField] private float attackTwist = 12f;       // body turns into the swing (degrees)
    [SerializeField] private float attackDuration = 0.35f;

    private CharacterController controller;

    private Camera cam;
    private float aimTimer;

    private float attackTime = -1f, attackSide = 1f;
    private Quaternion restSpine, restLegL, restLegR, restArmL, restArmR;
    private Vector3 restSpinePos;
    private float phase, amount, amountVel;

    private void Awake()
    {
        controller = GetComponentInParent<CharacterController>();
        spine = spine ? spine : Find("spine");
        legL = legL ? legL : Find("leg.L");
        legR = legR ? legR : Find("leg.R");
        armL = armL ? armL : Find("arm.L");
        armR = armR ? armR : Find("arm.R");
        if (spine) { restSpine = spine.localRotation; restSpinePos = spine.localPosition; }
        if (legL) restLegL = legL.localRotation;
        if (legR) restLegR = legR.localRotation;
        if (armL) restArmL = armL.localRotation;
        if (armR) restArmR = armR.localRotation;
        if (!playerActions) playerActions = GetComponentInParent<PlayerActions>();
        if (!legL || !legR) Debug.LogWarning("HeroWalk: leg bones not found, assign them in the Inspector.", this);
    }

    private void OnEnable()
    {
        if (!playerActions) playerActions = GetComponentInParent<PlayerActions>();
        if (playerActions) playerActions.SliceStarted += OnSlice;
    }

    private void OnDisable()
    {
        if (playerActions) playerActions.SliceStarted -= OnSlice;
    }

    private void OnSlice(float tiltAngle)
    {
        attackTime = 0f;
        aimTimer = aimHold;                  // face the mouse while attacking
        attackSide = -attackSide;            // alternate the leading leg
    }

    private Transform Find(string boneName)
    {
        string alt = boneName.Replace('.', '_');
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == boneName || t.name == alt || t.name.EndsWith(":" + boneName))
                return t;
        return null;
    }

    private void LateUpdate()
    {
        Vector3 v = controller ? controller.velocity : Vector3.zero;
        float speed = new Vector2(v.x, v.z).magnitude;
        bool grounded = !controller || controller.isGrounded;


        // turn the model (not the Player) towards the mouse, or towards the walking direction
        Vector3 faceDir = Vector3.zero;
        aimTimer -= Time.deltaTime;
        if (faceMouse && aimTimer > 0f && Mouse.current != null)
        {
            if (!cam) cam = Camera.main;
            if (cam)
            {
                Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                Plane ground = new Plane(Vector3.up, transform.position);
                if (ground.Raycast(ray, out float dist)) faceDir = ray.GetPoint(dist) - transform.position;
            }
        }
        else if (faceMovement && MoveKeyHeld() && Mathf.Abs(v.y) < 0.5f && speed > 0.2f) faceDir = v;   // no turning while jumping / falling
        faceDir.y = 0f;
        if (faceDir.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(faceDir, Vector3.up) * Quaternion.Euler(0f, yawOffset, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        }


        float target = grounded ? Mathf.Clamp01(speed / fullSpeed) : 0f;
        amount = Mathf.SmoothDamp(amount, target, ref amountVel, blendTime);

        // advance the step cycle by distance travelled (two steps per cycle)
        phase += speed / (2f * stepLength) * 2f * Mathf.PI * Time.deltaTime;
        if (phase > 2f * Mathf.PI) phase -= 2f * Mathf.PI;

        float s = Mathf.Sin(phase) * amount;
        Vector3 axis = transform.right;      // swing around the hero's left-right axis

        // attack: quick small step + twist, fading out (0 -> 1 -> 0)
        float atk = 0f;
        if (attackTime >= 0f)
        {
            attackTime += Time.deltaTime;
            float t = attackTime / attackDuration;
            atk = t < 1f ? Mathf.Sin(t * Mathf.PI) * attackSide : 0f;
            if (t >= 1f) attackTime = -1f;
        }

        Swing(legL, restLegL, axis, legSwing * s + attackLegSwing * atk);
        Swing(legR, restLegR, axis, -legSwing * s - attackLegSwing * atk);

        
        float sa = Mathf.Sin(phase - armDelay) * amount;   // arms lag a little behind the legs
        Swing(armL, restArmL, axis, -armSwing * sa);       // arms opposite to legs
        Swing(armR, restArmR, axis, armSwing * sa);

        if (spine)
        {
            spine.localRotation = restSpine;

            Quaternion body =
                Quaternion.AngleAxis(lean * amount, transform.right) *                          // lean forward
                Quaternion.AngleAxis(hipSway * s, transform.forward) *                          // rock side to side
                Quaternion.AngleAxis(-counterTwist * s + attackTwist * atk, transform.up);    // twist
            spine.rotation = body * spine.rotation;
            float c = Mathf.Cos(phase);
            float up = c * c * bob * amount;    // smooth bob, highest when legs pass each other


            spine.localPosition = restSpinePos;
            spine.position += transform.up * up;
        }
    }

    private static void Swing(Transform bone, Quaternion rest, Vector3 worldAxis, float angle)
    {
        if (!bone) return;
        Quaternion parentRot = bone.parent ? bone.parent.rotation : Quaternion.identity;
        bone.rotation = Quaternion.AngleAxis(angle, worldAxis) * parentRot * rest;
    }

    // only turn towards the movement when the player is actually steering
    // (knockback also moves the controller, but should not turn the hero)
    private static bool MoveKeyHeld()
    {
        var k = Keyboard.current;
        if (k == null) return true;
        return k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed
            || k.upArrowKey.isPressed || k.downArrowKey.isPressed
            || k.leftArrowKey.isPressed || k.rightArrowKey.isPressed;
    }
}

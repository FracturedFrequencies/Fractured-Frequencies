using UnityEngine;

/// Extra flick for the weapon on every slice, so the TOP of the weapon swings more than the bottom.
/// HairSwing turns everything around the head (HairPivot), so the far end (bottom) moves most.
/// This adds a second rotation around the weapon's grip (its bottom end, where the hair holds it),
/// which throws the head of the weapon through a bigger arc.
/// Put this on the Hero object (next to HairSwing). Works with the non-unpacked Hero.fbx.
[DefaultExecutionOrder(200)]   // after HairSwing / HairTrail
public class WeaponFlick : MonoBehaviour
{
    [SerializeField] private Transform weapon;              // found by name "Weapon_Root" if empty
    [SerializeField] private PlayerActions playerActions;   // found automatically if empty
    [SerializeField] private float flickAngle = 50f;        // how far the top swings extra (degrees)
    [SerializeField] private float duration = 0.4f;         // match HairSwing Duration
    [SerializeField] private Vector3 axis = Vector3.right;  // local swing axis; try (0,0,1) or (0,1,0) if it flicks the wrong way
    [SerializeField] private bool alternateDirection = true;
    [SerializeField] private bool gripAtTop = false;        // tick if the grip is found at the wrong end

    private Vector3 restPos, gripLocal;
    private Quaternion restRot;
    private float t = -1f, side = 1f;

    private void Start()
    {
        if (!weapon)
            foreach (Transform c in GetComponentsInChildren<Transform>(true))
                if (c.name == "Weapon_Root") { weapon = c; break; }
        if (!weapon) { Debug.LogWarning("WeaponFlick: no 'Weapon_Root' found.", this); enabled = false; return; }
        restPos = weapon.localPosition;
        restRot = weapon.localRotation;

        // bounds of all weapon meshes in the weapon's own space -> grip = one end of the long axis
        bool any = false;
        Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
        foreach (MeshFilter mf in weapon.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh) continue;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = weapon.InverseTransformPoint(mf.transform.TransformPoint(c));
                min = Vector3.Min(min, p); max = Vector3.Max(max, p); any = true;
            }
        }
        if (!any) { gripLocal = Vector3.zero; return; }
        Vector3 size = max - min, mid = (min + max) * 0.5f;
        int a = size.x > size.y ? (size.x > size.z ? 0 : 2) : (size.y > size.z ? 1 : 2);
        Vector3 endA = mid, endB = mid;
        endA[a] = min[a]; endB[a] = max[a];
        bool aLower = weapon.TransformPoint(endA).y < weapon.TransformPoint(endB).y;   // grip = lower end
        gripLocal = (aLower != gripAtTop) ? endA : endB;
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

    private void OnSlice(float tilt)
    {
        t = 0f;
        if (alternateDirection) side = -side;
    }

    private void LateUpdate()
    {
        if (!weapon) return;
        weapon.localPosition = restPos;
        weapon.localRotation = restRot;
        if (t < 0f) return;

        t += Time.deltaTime / Mathf.Max(0.01f, duration);
        if (t >= 1f) { t = -1f; return; }
        float k = Mathf.Sin(t * Mathf.PI);                       // 0 -> 1 -> 0
        Vector3 grip = weapon.TransformPoint(gripLocal);
        Vector3 worldAxis = weapon.parent ? weapon.parent.TransformDirection(axis) : axis;
        weapon.RotateAround(grip, worldAxis, flickAngle * k * side);
    }
}

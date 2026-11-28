using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class PlayerActions : MonoBehaviour
{
    [Header("Abilities")]
    [SerializeField] private GroundField groundField;
    [SerializeField] private Ability[] abilities = new Ability[4];

    private readonly List<bool> actionQueue = new List<bool>();
    [SerializeField] private float actionTimer = 0.5f;
    [SerializeField] private int sliceDamage = 25;
    [SerializeField] private float sliceLength = 5f;
    [SerializeField] private float sliceWidth = 2f;
    [SerializeField] private float sliceHeight = 1.5f;
    [SerializeField] private GameObject slicePrefab;
    [SerializeField] private GameObject sliceParticlePrefab;
    [SerializeField] private GameObject bloodParticlePrefab;
    [SerializeField] private AudioClip soundSlice;
    [SerializeField] private AudioClip[] soundSliceRing;
    [SerializeField] private AudioClip soundSliceHit;
    [SerializeField] private bool drawDebugHitbox = true;
    private int groundLayerMask;
    private float lastActionTime;
    private bool abilityComboButtonReleased;
    private DamageAbility defaultDamageAbility;
    private int sliceAttackState;
    private bool isEverySecondAttack = false;
    private float lastSliceAttackTime = -Mathf.Infinity;
    private float sliceActionTimer = 0.5f;

    private void Awake()
    {
        groundLayerMask = LayerMask.GetMask("Ground");

        if (groundField == null)
        {
            groundField = FindFirstObjectByType<GroundField>();
        }

        if (groundLayerMask == 0)
        {
            Debug.LogError("PlayerActions requires a layer named 'Ground' for mouse detection.", this);
        }
    }

    private void Update()
    {
        FaceMouse();
        ConsumeActions();

        if (sliceAttackState != 0 && Time.time - lastSliceAttackTime >= sliceActionTimer)
        {
            sliceAttackState = 0;
        }
    }

    public void OnLeftClick(InputAction.CallbackContext context)
    {
        QueueAction(context, true);
    }

    public void OnRightClick(InputAction.CallbackContext context)
    {
        QueueAction(context, false);
    }

    private void QueueAction(InputAction.CallbackContext context, bool isLeftClick)
    {
        if (context.performed && Time.timeScale > 0f)
        {
            if (actionQueue.Count >= 3)
            {
                actionQueue.Clear();
                abilityComboButtonReleased = false;
            }

            lastActionTime = Time.time;
            actionQueue.Add(isLeftClick);
            if (actionQueue.Count == 3)
            {
                abilityComboButtonReleased = false;
            }
        }
        else if (context.canceled
            && actionQueue.Count >= 3
            && actionQueue[2] == isLeftClick)
        {
            abilityComboButtonReleased = true;
        }
    }

    private void ConsumeActions()
    {
        if (actionQueue.Count < 3 && Time.time - lastActionTime > actionTimer)
        {
            actionQueue.Clear();
            abilityComboButtonReleased = false;
            return;
        }
        if (actionQueue.Count == 0)
        {
            return;
        }

        if (actionQueue[0])
        {
            SliceAttack();
            actionQueue.Clear();
            abilityComboButtonReleased = false;
            return;
        }
        else if (actionQueue.Count >= 3 && abilityComboButtonReleased)
        {
            int ability = GetComboAbilityNumber();
            ActivateAbility(ability);
            actionQueue.Clear();
            abilityComboButtonReleased = false;
            return;
        }
    }

    private int GetComboAbilityNumber()
    {
        if (actionQueue[1] && !actionQueue[2])
        {
            return 2;
        }

        if (!actionQueue[1] && actionQueue[2])
        {
            return 3;
        }

        if (actionQueue[1] && actionQueue[2])
        {
            return 4;
        }

        return 1;
    }

    private void ActivateAbility(int abilityNumber)
    {
        if (groundField == null
            || !groundField.TryGetHighlightedPattern(out GroundFieldPattern pattern))
        {
            Debug.LogWarning("Cannot activate an ability without a highlighted pattern.", this);
            return;
        }

        Ability ability = GetAbility(abilityNumber);
        ability.Activate(
            pattern.FunctionParameters,
            pattern.GetEntitiesInside(),
            pattern.Center);
    }

    private Ability GetAbility(int abilityNumber)
    {
        int abilityIndex = abilityNumber - 1;

        if (abilityIndex >= 0
            && abilityIndex < abilities.Length
            && abilities[abilityIndex] != null)
        {
            return abilities[abilityIndex];
        }

        if (defaultDamageAbility == null)
        {
            defaultDamageAbility = ScriptableObject.CreateInstance<DamageAbility>();
        }

        return defaultDamageAbility;
    }

    private void OnDestroy()
    {
        if (defaultDamageAbility != null)
        {
            Destroy(defaultDamageAbility);
        }
    }

    private void SliceAttack()
    {
        lastSliceAttackTime = Time.time;

        SoundManager.Instance.PlaySound(
            soundSlice,
            transform, 1f, 0.9f, 1.1f);
        SoundManager.Instance.PlaySoundRandom(
            soundSliceRing,
            transform);

        GetSliceAttackSettings(
            out float tiltAngle,
            out float attackWidth,
            out float widthMultiplier);
        InstantiateSlice(tiltAngle, widthMultiplier);
        ApplySliceDamage(attackWidth);
    }

    private void GetSliceAttackSettings(
        out float tiltAngle,
        out float attackWidth,
        out float widthMultiplier)
    {
        int attackState = sliceAttackState;
        sliceAttackState = (sliceAttackState + 1) % 3;

        tiltAngle = attackState == 2 ? 0f : attackState == 1 ? 150f : 30f;
        if (attackState == 2)
        {
            if (isEverySecondAttack)
            {
                tiltAngle += 180f;
            }
            isEverySecondAttack = !isEverySecondAttack;
        }

        widthMultiplier = attackState == 2 ? 2f : 1f;
        attackWidth = sliceWidth * widthMultiplier;
    }

    private void InstantiateSlice(float tiltAngle, float widthMultiplier)
    {
        Quaternion sliceRotation =
            transform.rotation * Quaternion.Euler(0f, 0f, tiltAngle);

        GameObject slice = Instantiate(slicePrefab, transform.position, sliceRotation);
        slice.transform.localScale = new Vector3(
            widthMultiplier,
            slice.transform.localScale.y,
            slice.transform.localScale.z);
    }

    private void ApplySliceDamage(float attackWidth)
    {
        Vector3 hitboxCenter =
            transform.position + transform.forward * (sliceLength * 0.5f);
        Vector3 hitboxHalfExtents = new Vector3(
            attackWidth,
            sliceHeight,
            sliceLength * 0.5f);
        Collider[] hitColliders = Physics.OverlapBox(
            hitboxCenter,
            hitboxHalfExtents,
            transform.rotation);

        var hitEntities = new HashSet<Entity>();

        foreach (Collider hitCollider in hitColliders)
        {
            ProcessSliceHit(hitCollider, attackWidth, hitEntities);
        }
    }

    private void ProcessSliceHit(
        Collider hitCollider,
        float attackWidth,
        HashSet<Entity> hitEntities)
    {
        Entity entity = hitCollider.GetComponentInParent<Entity>();

        if (entity == null || entity.gameObject == gameObject)
        {
            return;
        }

        Vector3 collisionPoint = hitCollider.ClosestPoint(transform.position);
        Vector3 localHitPosition =
            transform.InverseTransformPoint(collisionPoint);

        if (!IsInsideSlice(localHitPosition, attackWidth))
        {
            return;
        }

        Vector3 direction = collisionPoint - transform.position;
        Instantiate(sliceParticlePrefab, collisionPoint, Quaternion.LookRotation(direction));
        // Instantiate(bloodParticlePrefab, collisionPoint, Quaternion.LookRotation(direction));
        // HitPause.Instance.Pause(0.15f);
        ScreenShake.Instance.Shake(0.15f, 0.5f);

        SoundManager.Instance.PlaySound(
            soundSliceHit,
            transform, 1f, 0.9f, 1.1f);

        if (hitEntities.Add(entity))
        {
            entity.TakeDamage(sliceDamage, transform.position, 1f);
        }
    }

    private bool IsInsideSlice(Vector3 localPosition, float attackWidth)
    {
        if (localPosition.z < 0f || localPosition.z > sliceLength)
        {
            return false;
        }

        float widthPosition = localPosition.x / attackWidth;
        float lengthPosition = localPosition.z / sliceLength;

        return widthPosition * widthPosition + lengthPosition * lengthPosition <= 1f;
    }

    private void FaceMouse()
    {
        if (TryGetMouseDirection(out Vector3 direction))
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    private bool TryGetMouseDirection(out Vector3 direction)
    {
        direction = Vector3.zero;

        if (Mouse.current == null || Camera.main == null)
        {
            return false;
        }

        if (!TryGetMouseGroundPoint(out Vector3 aimPoint))
        {
            return false;
        }

        direction = aimPoint - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return false;
        }

        direction = direction.normalized;
        return true;
    }

    public bool TryGetMouseGroundPoint(out Vector3 point)
    {
        point = Vector3.zero;

        if (Mouse.current == null || Camera.main == null)
        {
            return false;
        }

        Ray mouseRay = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());

        if (Physics.Raycast(
                mouseRay,
                out RaycastHit hit,
                Mathf.Infinity,
                groundLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            return true;
        }

        Plane groundPlane = new Plane(Vector3.up, transform.position);

        if (!groundPlane.Raycast(mouseRay, out float distance))
        {
            return false;
        }

        point = mouseRay.GetPoint(distance);
        return true;
    }

    private void OnDrawGizmos()
    {
        if (!drawDebugHitbox)
        {
            return;
        }

        Gizmos.color = Color.red;

        const int arcSegments = 24;
        Vector3 previousPoint = transform.position;

        for (int i = 0; i <= arcSegments; i++)
        {
            float angle = Mathf.PI * i / arcSegments;
            Vector3 localPoint = new Vector3(
                Mathf.Cos(angle) * sliceWidth,
                0f,
                Mathf.Sin(angle) * sliceLength);

            Vector3 worldPoint = transform.TransformPoint(localPoint);
            Gizmos.DrawLine(previousPoint, worldPoint);
            previousPoint = worldPoint;
        }

        Vector3 leftBase = transform.TransformPoint(new Vector3(-sliceWidth, 0f, 0f));
        Vector3 rightBase = transform.TransformPoint(new Vector3(sliceWidth, 0f, 0f));
        Gizmos.DrawLine(leftBase, rightBase);
    }

}

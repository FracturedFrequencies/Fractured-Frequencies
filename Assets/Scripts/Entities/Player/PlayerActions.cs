using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class PlayerActions : MonoBehaviour
{
    [Header("Abilities")]
    [SerializeField] private Ability[] abilities = new Ability[4];

    [Header("Ability Pattern Preview")]
    [SerializeField] private float patternHeight = 0.01f;
    [SerializeField] private GameObject patternIndicatorPrefab;
    [SerializeField] private GameObject sparkParticlePrefab;

    private readonly List<bool> actionQueue = new List<bool>();
    private readonly Dictionary<Ability, float> abilityCooldowns =
        new Dictionary<Ability, float>();
    private GroundPattern previewPattern;
    private Ability previewAbility;
    private Ability invalidPreviewAbility;
    private float previewChargeStartedAt;
    private Material runtimePatternMaterial;
    private ParticleSystem chargingSparkSystem;
    private float sparkEmissionAccumulator;
    private bool hasInvalidSparkPrefab;
    private bool hasEmittedFullChargeBurst;
    private const float SparkEmissionRate = 10f;
    private const int FullChargeSparkBurstCount = 20;
    private readonly Dictionary<Entity, GameObject> patternIndicators =
        new Dictionary<Entity, GameObject>();
    private readonly HashSet<Entity> entitiesInsidePattern = new HashSet<Entity>();
    private readonly List<Entity> entitiesToRemove = new List<Entity>();
    private Color indicatorPatternColor;
    private bool hasIndicatorPatternColor;
    [SerializeField] private float actionTimer = 0.5f;
    [Min(0f)]
    [SerializeField] private float sliceCooldown = 0.25f;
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
    [Header("Ability Selection Sounds")]
    [SerializeField] private AudioClip soundAbilityFirst;
    [SerializeField] private AudioClip soundAbilitySecond;
    [SerializeField] private AudioClip soundAbilityThird;
    [SerializeField] private bool drawDebugHitbox = true;


    public event System.Action<float> SliceStarted;


    private int groundLayerMask;
    private float lastActionTime;
    private bool abilityComboButtonReleased;
    private int sliceAttackState;
    private bool isEverySecondAttack = false;
    private float lastSliceAttackTime = -Mathf.Infinity;
    private float sliceActionTimer = 0.5f;

    private void Awake()
    {
        groundLayerMask = LayerMask.GetMask("Ground");

        if (groundLayerMask == 0)
        {
            Debug.LogError("PlayerActions requires a layer named 'Ground' for mouse detection.", this);
        }

        if (patternIndicatorPrefab == null)
        {
            Debug.LogError("PlayerActions requires a pattern indicator prefab.", this);
        }

        if (sparkParticlePrefab == null)
        {
            Debug.LogError("PlayerActions requires a spark particle prefab.", this);
            hasInvalidSparkPrefab = true;
        }
        else if (sparkParticlePrefab.GetComponent<ParticleSystem>() == null)
        {
            Debug.LogError(
                "The spark particle prefab must contain a ParticleSystem.",
                sparkParticlePrefab);
            hasInvalidSparkPrefab = true;
        }
    }

    private void Start()
    {
        if (Camera.main != null)
        {
            Camera.main.depthTextureMode |= DepthTextureMode.Depth;
        }
    }

    private void Update()
    {
        FaceMouse();
        ConsumeActions();
        UpdateAbilityPreview();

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

            PlayAbilitySelectionSound(isLeftClick);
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

    private void PlayAbilitySelectionSound(bool isLeftClick)
    {
        AudioClip clip = null;
        int selectionStep = 0;
        if (actionQueue.Count == 0)
        {
            if (!isLeftClick)
            {
                clip = soundAbilityFirst;
                selectionStep = 1;
            }
        }
        else if (!actionQueue[0])
        {
            if (actionQueue.Count == 1)
            {
                clip = soundAbilitySecond;
                selectionStep = 2;
            }
            else if (actionQueue.Count == 2)
            {
                clip = soundAbilityThird;
                selectionStep = 3;
            }
        }

        if (selectionStep == 0)
        {
            return;
        }

        if (clip == null)
        {
            Debug.LogWarning(
                "PlayerActions has no sound assigned for ability selection click "
                    + selectionStep + ".",
                this);
            return;
        }

        if (SoundManager.Instance == null)
        {
            Debug.LogError(
                "PlayerActions cannot play an ability selection sound without a SoundManager.",
                this);
            return;
        }

        SoundManager.Instance.PlaySound(clip, transform, 0.5f, 0.9f, 1.1f);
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
            return 1;
        }

        return 4;
    }

    public Ability GetAbilityInSlot(int slotIndex)
    {
        return GetAbility(slotIndex + 1);
    }

    public float GetAbilityCooldownProgress(int slotIndex)
    {
        Ability ability = GetAbilityInSlot(slotIndex);
        if (ability == null || ability.CooldownTime <= 0f)
        {
            return 1f;
        }

        if (!abilityCooldowns.TryGetValue(ability, out float nextAvailableTime)
            || Time.time >= nextAvailableTime)
        {
            return 1f;
        }

        return Mathf.Clamp01(
            1f - (nextAvailableTime - Time.time) / ability.CooldownTime);
    }

    public bool IsAbilitySlotReachable(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= 4
            || actionQueue.Count == 0
            || actionQueue[0])
        {
            return false;
        }

        if (actionQueue.Count == 1)
        {
            return true;
        }

        if (actionQueue.Count == 2)
        {
            return actionQueue[1]
                ? slotIndex < 2
                : slotIndex >= 2;
        }

        return slotIndex == GetComboAbilityNumber() - 1;
    }

    private void ActivateAbility(int abilityNumber)
    {
        Ability ability = GetAbility(abilityNumber);
        if (ability == null)
        {
            Debug.LogWarning(
                "Ability slot " + abilityNumber + " has no ability assigned.",
                this);
            return;
        }

        if (abilityCooldowns.TryGetValue(ability, out float nextAvailableTime)
            && Time.time < nextAvailableTime)
        {
            return;
        }

        if (!TryShowAbilityPattern(ability))
        {
            Debug.LogWarning("Cannot activate an ability without a ground pattern.", this);
            return;
        }

        if (previewPattern == null)
        {
            Debug.LogWarning("Cannot activate an ability without a ground pattern.", this);
            return;
        }

        ability.Activate(
            previewPattern.GetEntitiesInside(),
            previewPattern.Center,
            ability.GetCharge(Time.time - previewChargeStartedAt));
        PlayAbilityActivationSound(ability);
        abilityCooldowns[ability] = Time.time + ability.CooldownTime;
    }

    private void PlayAbilityActivationSound(Ability ability)
    {
        if (ability.ActivationSound == null)
        {
            Debug.LogWarning(
                "Ability " + ability.name + " has no activation sound assigned.",
                ability);
            return;
        }

        if (SoundManager.Instance == null)
        {
            Debug.LogError(
                "PlayerActions cannot play an ability sound without a SoundManager.",
                this);
            return;
        }

        SoundManager.Instance.PlaySound(ability.ActivationSound, transform, 1f, 0.9f, 1.1f);
    }

    private void UpdateAbilityPreview()
    {
        if (actionQueue.Count < 3 || abilityComboButtonReleased)
        {
            HideAbilityPreview();
            return;
        }

        Ability ability = GetAbility(GetComboAbilityNumber());
        if (ability == null)
        {
            HideAbilityPreview();
            return;
        }

        TryShowAbilityPattern(ability);
    }

    private bool TryShowAbilityPattern(Ability ability)
    {
        if (!TryGetMouseGroundPoint(out Vector3 mousePoint))
        {
            HideAbilityPreview();
            return false;
        }

        if (invalidPreviewAbility == ability)
        {
            return false;
        }

        Quaternion patternRotation =
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        GroundPatternSettings settings = ability.GroundPattern;

        if (previewPattern == null || previewAbility != ability)
        {
            if (settings.size <= 0f || settings.n < 0 || settings.m < 0)
            {
                Debug.LogError("Ability ground pattern settings are invalid.", ability);
                HideAbilityPreview();
                invalidPreviewAbility = ability;
                return false;
            }

            if (previewPattern == null)
            {
                previewPattern = CreateAbilityPattern();
            }

            previewPattern.Initialize(
                mousePoint,
                settings.size,
                patternHeight,
                patternRotation,
                ability.PatternColor,
                settings.n,
                settings.m,
                settings.a,
                settings.b,
                settings.density,
                settings.invertedDensity,
                GetPatternMaterial());
            previewAbility = ability;
            previewChargeStartedAt = Time.time;
            sparkEmissionAccumulator = 0f;
            hasEmittedFullChargeBurst = false;
        }
        else
        {
            previewPattern.SetPlacement(mousePoint, patternRotation, patternHeight);
        }

        float charge = ability.GetCharge(Time.time - previewChargeStartedAt);
        previewPattern.SetDensity(settings.density * charge);

        if (charge >= 1f)
        {
            UpdateChargingSparks();
            if (!hasEmittedFullChargeBurst)
            {
                EmitSparksInPattern(FullChargeSparkBurstCount);
                hasEmittedFullChargeBurst = true;
            }
        }
        else
        {
            ClearChargingSparks();
            hasEmittedFullChargeBurst = false;
        }

        UpdatePatternIndicators();
        return true;
    }

    private GroundPattern CreateAbilityPattern()
    {
        GameObject pattern = GameObject.CreatePrimitive(PrimitiveType.Plane);
        pattern.name = "Ability Ground Pattern";

        Collider patternCollider = pattern.GetComponent<Collider>();
        patternCollider.enabled = false;
        Destroy(patternCollider);

        return pattern.AddComponent<GroundPattern>();
    }

    private Material GetPatternMaterial()
    {
        if (runtimePatternMaterial == null)
        {
            Shader shader = Shader.Find("Custom/GroundPattern");

            if (shader == null)
            {
                Debug.LogError(
                    "PlayerActions could not find the Custom/GroundPattern shader.",
                    this);
                return null;
            }

            runtimePatternMaterial = new Material(shader);
        }

        return runtimePatternMaterial;
    }

    private void HideAbilityPreview()
    {
        ClearPatternIndicators();
        ClearChargingSparks();

        if (previewPattern != null)
        {
            Destroy(previewPattern.gameObject);
        }

        previewPattern = null;
        previewAbility = null;
        invalidPreviewAbility = null;
        previewChargeStartedAt = 0f;
        hasEmittedFullChargeBurst = false;
    }

    private void UpdatePatternIndicators()
    {
        if (previewPattern == null || previewAbility == null)
        {
            ClearPatternIndicators();
            return;
        }

        if (patternIndicatorPrefab == null)
        {
            ClearPatternIndicators();
            return;
        }

        Color patternColor = previewAbility.PatternColor;
        if (!hasIndicatorPatternColor || !indicatorPatternColor.Equals(patternColor))
        {
            foreach (GameObject indicator in patternIndicators.Values)
            {
                if (indicator != null)
                {
                    ApplyParticleColor(indicator, patternColor);
                }
            }

            indicatorPatternColor = patternColor;
            hasIndicatorPatternColor = true;
        }

        entitiesInsidePattern.Clear();
        List<Entity> entities = previewPattern.GetEntitiesInside();

        foreach (Entity entity in entities)
        {
            if (entity == null || !previewAbility.CanAffectTarget(entity))
            {
                continue;
            }

            entitiesInsidePattern.Add(entity);
            if (!patternIndicators.TryGetValue(entity, out GameObject indicator)
                || indicator == null)
            {
                indicator = Instantiate(patternIndicatorPrefab, entity.transform);
                patternIndicators[entity] = indicator;
                ApplyParticleColor(indicator, patternColor);
            }
        }

        entitiesToRemove.Clear();
        foreach (KeyValuePair<Entity, GameObject> indicator in patternIndicators)
        {
            if (indicator.Key == null
                || !entitiesInsidePattern.Contains(indicator.Key))
            {
                entitiesToRemove.Add(indicator.Key);
            }
        }

        foreach (Entity entity in entitiesToRemove)
        {
            GameObject indicator = patternIndicators[entity];
            if (indicator != null)
            {
                Destroy(indicator);
            }

            patternIndicators.Remove(entity);
        }
    }

    private void ApplyParticleColor(GameObject particleObject, Color patternColor)
    {
        ParticleSystem particleSystem = particleObject.GetComponent<ParticleSystem>();
        if (particleSystem == null)
        {
            Debug.LogError(
                "The particle prefab must contain a ParticleSystem.",
                particleObject);
            return;
        }

        ParticleSystem.ColorOverLifetimeModule colorModule =
            particleSystem.colorOverLifetime;
        if (!colorModule.enabled)
        {
            Debug.LogError(
                "The particle system must enable Color over Lifetime.",
                particleSystem);
            return;
        }

        ParticleSystem.MinMaxGradient original = colorModule.color;
        if (original.mode != ParticleSystemGradientMode.Gradient
            || original.gradient == null)
        {
            Debug.LogError(
                "The particle system Color over Lifetime must use a gradient.",
                particleSystem);
            return;
        }

        Gradient sourceGradient = original.gradient;
        Gradient gradient = new Gradient();
        GradientColorKey[] colorKeys = sourceGradient.colorKeys;
        Color opaquePatternColor = new Color(
            patternColor.r,
            patternColor.g,
            patternColor.b,
            1f);

        for (int i = 0; i < colorKeys.Length; i++)
        {
            Color stopColor = colorKeys[i].color;
            bool isWhite = Mathf.Approximately(stopColor.r, 1f)
                && Mathf.Approximately(stopColor.g, 1f)
                && Mathf.Approximately(stopColor.b, 1f);
            colorKeys[i].color = isWhite
                ? Color.white
                : opaquePatternColor;
        }

        gradient.SetKeys(colorKeys, sourceGradient.alphaKeys);
        gradient.mode = sourceGradient.mode;
        colorModule.color = new ParticleSystem.MinMaxGradient(gradient);
    }

    private void UpdateChargingSparks()
    {
        if (chargingSparkSystem == null)
        {
            if (hasInvalidSparkPrefab)
            {
                return;
            }

            GameObject sparkObject = Instantiate(sparkParticlePrefab);
            chargingSparkSystem = sparkObject.GetComponent<ParticleSystem>();
            if (chargingSparkSystem == null)
            {
                Debug.LogError(
                    "The spark particle prefab must contain a ParticleSystem.",
                    sparkObject);
                Destroy(sparkObject);
                hasInvalidSparkPrefab = true;
                return;
            }

            chargingSparkSystem.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = chargingSparkSystem.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = chargingSparkSystem.emission;
            emission.enabled = false;

            ApplyParticleColor(sparkObject, previewAbility.PatternColor);
            chargingSparkSystem.Play();
        }

        chargingSparkSystem.transform.SetPositionAndRotation(
            previewPattern.Center + Vector3.up * 0.05f,
            previewPattern.transform.rotation * Quaternion.Euler(-90f, 0f, 0f));

        sparkEmissionAccumulator += Time.deltaTime * SparkEmissionRate;
        int particlesToEmit = Mathf.FloorToInt(sparkEmissionAccumulator);
        sparkEmissionAccumulator -= particlesToEmit;

        EmitSparksInPattern(particlesToEmit);
    }

    private void EmitSparksInPattern(int count)
    {
        if (chargingSparkSystem == null)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            if (!TryGetRandomSparkPosition(out Vector3 position))
            {
                continue;
            }

            ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = false
            };
            chargingSparkSystem.Emit(emitParams, 1);
        }
    }

    private bool TryGetRandomSparkPosition(out Vector3 position)
    {
        GroundPatternSettings settings = previewAbility.GroundPattern;
        float halfSize = settings.size * 0.5f;

        for (int attempt = 0; attempt < 32; attempt++)
        {
            Vector3 localOffset = new Vector3(
                Random.Range(-halfSize, halfSize),
                0f,
                Random.Range(-halfSize, halfSize));
            Vector3 candidate = previewPattern.Center
                + previewPattern.transform.rotation * localOffset;

            if (previewPattern.IsInsidePatternArea(candidate))
            {
                position = candidate + Vector3.up * 0.05f;
                return true;
            }
        }

        position = Vector3.zero;
        return false;
    }

    private void ClearChargingSparks()
    {
        if (chargingSparkSystem != null)
        {
            ParticleSystem.MainModule main = chargingSparkSystem.main;
            main.stopAction = ParticleSystemStopAction.Destroy;
            chargingSparkSystem.Stop(
                true,
                ParticleSystemStopBehavior.StopEmitting);
        }

        chargingSparkSystem = null;
        sparkEmissionAccumulator = 0f;
    }

    private void ClearPatternIndicators()
    {
        foreach (GameObject indicator in patternIndicators.Values)
        {
            if (indicator != null)
            {
                Destroy(indicator);
            }
        }

        patternIndicators.Clear();
        entitiesInsidePattern.Clear();
        entitiesToRemove.Clear();
        hasIndicatorPatternColor = false;
    }

    private Ability GetAbility(int abilityNumber)
    {
        int abilityIndex = abilityNumber - 1;

        if (abilities != null
            && abilityIndex >= 0
            && abilityIndex < abilities.Length
            && abilities[abilityIndex] != null)
        {
            return abilities[abilityIndex];
        }

        return null;
    }

    private void OnDestroy()
    {
        HideAbilityPreview();

        if (runtimePatternMaterial != null)
        {
            Destroy(runtimePatternMaterial);
        }
    }

    private void OnDisable()
    {
        HideAbilityPreview();
    }

    private void SliceAttack()
    {
        if (Time.time - lastSliceAttackTime < Mathf.Max(0f, sliceCooldown))
        {
            return;
        }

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

        SliceStarted?.Invoke(tiltAngle);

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



                // before the game window has the mouse, its position is (0,0) = screen corner:
        // don't turn the player towards that corner at the start
        if (!Application.isFocused || Mouse.current.position.ReadValue() == Vector2.zero)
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

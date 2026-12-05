using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(CharacterController))]
public class Spider : Entity
{
    private enum State
    {
        Patrolling,
        Chasing,
        Circling,
        Lunging,
        Retreating
    }

    [SerializeField] private float gravityMultiplier = 10f;
    [SerializeField] private float patrolRadius = 8f;
    [SerializeField] private float detectionDistance = 12f;
    [SerializeField] private float attackRange = 3f;
    [SerializeField] private float attackRangeHysteresis = 1f;
    [SerializeField] private float circleDistance = 2.5f;
    [SerializeField] private float circleDuration = 1.5f;
    [SerializeField] private float circleAngularSpeed = 120f;
    [SerializeField] private float destinationRefreshInterval = 0.25f;
    [SerializeField] private float navMeshSampleRadius = 2f;
    [SerializeField] private float lungeSpeed = 10f;
    [SerializeField] private float lungeDuration = 1f;
    [SerializeField] private Vector3 damageColliderOffset = new Vector3(0f, 1f, 0.8f);
    [SerializeField] private float damageColliderRadius = 0.5f;
    [SerializeField] private int attackDamage = 10;
    [SerializeField] private float attackKnockback = 1f;
    [SerializeField] private float patrolArrivalDistance = 0.5f;

    private NavMeshAgent agent;
    private CharacterController characterController;
    private SphereCollider damageCollider;
    private Transform player;
    private Entity playerEntity;
    private State state;
    private float normalSpeed;
    private float gravity;
    private float stateStartTime;
    private float nextDestinationUpdate;
    private float circleAngle;
    private bool hasPatrolDestination;
    private bool hasDamagedPlayer;
    private Vector3 retreatDestination;

    private const float GravityAcceleration = -9.81f;

    private void Awake()
    {
        Attributes = new Attributes(100);
        agent = GetComponent<NavMeshAgent>();
        characterController = GetComponent<CharacterController>();
        agent.updatePosition = false;
        agent.updateRotation = false;
        normalSpeed = agent.speed;

        GameObject damageColliderObject = new GameObject("Lunge Damage Sphere");
        damageColliderObject.transform.SetParent(transform, false);
        damageColliderObject.transform.localPosition = damageColliderOffset;
        damageCollider = damageColliderObject.AddComponent<SphereCollider>();
        damageCollider.isTrigger = true;
        damageCollider.radius = damageColliderRadius;
        damageCollider.enabled = false;
    }

    private void Start()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject == null)
        {
            Debug.LogError("Spider could not find a GameObject tagged Player.", this);
            enabled = false;
            return;
        }

        player = playerObject.transform;
        playerEntity = playerObject.GetComponent<Entity>();
        if (playerEntity == null)
        {
            Debug.LogError("Spider's Player-tagged GameObject must have an Entity component.", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        if (damageCollider != null)
        {
            damageCollider.enabled = false;
        }
    }

    private void Update()
    {
        bool isOnNavMesh = agent.isOnNavMesh;
        if (isOnNavMesh && player != null)
        {
            UpdateBehavior();
        }

        Vector3 movement = isOnNavMesh ? agent.desiredVelocity : Vector3.zero;
        Vector3 facingDirection = new Vector3(movement.x, 0f, movement.z);
        if (facingDirection.sqrMagnitude > 0f)
        {
            transform.rotation = Quaternion.LookRotation(facingDirection);
        }

        if (characterController.isGrounded && gravity < 0f)
        {
            gravity = 0f;
        }
        else
        {
            gravity += GravityAcceleration * gravityMultiplier * Time.deltaTime;
        }

        movement.y = gravity;
        characterController.Move(movement * Time.deltaTime);

        if (isOnNavMesh)
        {
            agent.nextPosition = transform.position;
        }
    }

    private void UpdateBehavior()
    {
        float playerDistance = HorizontalDistance(transform.position, player.position);

        switch (state)
        {
            case State.Patrolling:
                if (playerDistance <= detectionDistance)
                {
                    if (playerDistance <= attackRange)
                    {
                        BeginCircling();
                    }
                    else
                    {
                        BeginChasing();
                    }
                }
                else
                {
                    UpdatePatrol();
                }
                break;

            case State.Chasing:
                if (playerDistance > detectionDistance)
                {
                    BeginPatrolling();
                }
                else if (playerDistance <= attackRange)
                {
                    BeginCircling();
                }
                else
                {
                    agent.SetDestination(player.position);
                }
                break;

            case State.Circling:
                if (playerDistance > detectionDistance)
                {
                    BeginPatrolling();
                }
                else if (playerDistance > attackRange + attackRangeHysteresis)
                {
                    BeginChasing();
                }
                else
                {
                    UpdateCircling();
                }
                break;

            case State.Lunging:
                UpdateLunge();
                break;

            case State.Retreating:
                UpdateRetreat();
                break;
        }
    }

    private void UpdatePatrol()
    {
        if (hasPatrolDestination &&
            (agent.pathPending || (agent.hasPath && agent.remainingDistance > patrolArrivalDistance)))
        {
            return;
        }

        if (Time.time < nextDestinationUpdate)
        {
            return;
        }

        nextDestinationUpdate = Time.time + destinationRefreshInterval;
        hasPatrolDestination = false;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * patrolRadius;
            Vector3 candidate = transform.position + new Vector3(offset.x, 0f, offset.y);
            if (TrySampleNavMesh(candidate, out Vector3 patrolPoint) &&
                agent.SetDestination(patrolPoint))
            {
                hasPatrolDestination = true;
                break;
            }
        }
    }

    private void BeginPatrolling()
    {
        state = State.Patrolling;
        agent.speed = normalSpeed;
        hasPatrolDestination = false;
        nextDestinationUpdate = 0f;
        agent.ResetPath();
    }

    private void BeginChasing()
    {
        state = State.Chasing;
        agent.speed = normalSpeed;
        hasPatrolDestination = false;
        agent.SetDestination(player.position);
    }

    private void BeginCircling()
    {
        state = State.Circling;
        stateStartTime = Time.time;
        nextDestinationUpdate = 0f;
        agent.speed = normalSpeed;
        Vector3 fromPlayer = transform.position - player.position;
        circleAngle = Mathf.Atan2(fromPlayer.z, fromPlayer.x) * Mathf.Rad2Deg;
    }

    private void UpdateCircling()
    {
        if (Time.time - stateStartTime >= circleDuration)
        {
            BeginLunge();
            return;
        }

        circleAngle += circleAngularSpeed * Time.deltaTime;
        if (Time.time < nextDestinationUpdate)
        {
            return;
        }

        nextDestinationUpdate = Time.time + destinationRefreshInterval;
        float angleRadians = circleAngle * Mathf.Deg2Rad;
        Vector3 offset = new Vector3(Mathf.Cos(angleRadians), 0f, Mathf.Sin(angleRadians));
        Vector3 target = player.position + offset * circleDistance;
        if (TrySampleNavMesh(target, out Vector3 circlePoint))
        {
            agent.SetDestination(circlePoint);
        }
    }

    private void BeginLunge()
    {
        state = State.Lunging;
        stateStartTime = Time.time;
        hasDamagedPlayer = false;
        damageCollider.enabled = true;
        agent.speed = lungeSpeed;
        agent.SetDestination(player.position);
    }

    private void UpdateLunge()
    {
        if (TryDamagePlayer())
        {
            BeginRetreat();
            return;
        }

        if (Time.time - stateStartTime >= lungeDuration)
        {
            BeginRetreat();
            return;
        }

        agent.SetDestination(player.position);
    }

    private void BeginRetreat()
    {
        state = State.Retreating;
        damageCollider.enabled = false;
        agent.speed = normalSpeed;
        nextDestinationUpdate = 0f;
        Vector3 awayFromPlayer = transform.position - player.position;
        awayFromPlayer.y = 0f;
        if (awayFromPlayer.sqrMagnitude == 0f)
        {
            awayFromPlayer = -transform.forward;
        }

        retreatDestination = player.position + awayFromPlayer.normalized * circleDistance;
        UpdateRetreatDestination();
    }

    private void UpdateRetreat()
    {
        if (Time.time >= nextDestinationUpdate)
        {
            UpdateRetreatDestination();
        }

        if (!agent.pathPending &&
            HorizontalDistance(transform.position, retreatDestination) <= patrolArrivalDistance)
        {
            BeginCircling();
        }
    }

    private void UpdateRetreatDestination()
    {
        nextDestinationUpdate = Time.time + destinationRefreshInterval;
        Vector3 awayFromPlayer = retreatDestination - player.position;
        awayFromPlayer.y = 0f;
        if (awayFromPlayer.sqrMagnitude == 0f)
        {
            awayFromPlayer = -transform.forward;
        }

        Vector3 target = player.position + awayFromPlayer.normalized * circleDistance;
        if (TrySampleNavMesh(target, out Vector3 retreatPoint))
        {
            retreatDestination = retreatPoint;
        }
        else
        {
            retreatDestination = target;
        }

        agent.SetDestination(retreatDestination);
    }

    private bool TryDamagePlayer()
    {
        if (hasDamagedPlayer)
        {
            return false;
        }

        Vector3 scale = damageCollider.transform.lossyScale;
        float colliderScale = Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.y),
            Mathf.Abs(scale.z));
        Collider[] overlappingColliders = Physics.OverlapSphere(
            damageCollider.transform.position,
            damageCollider.radius * colliderScale,
            Physics.AllLayers,
            QueryTriggerInteraction.Collide);

        foreach (Collider overlappingCollider in overlappingColliders)
        {
            if (overlappingCollider.GetComponentInParent<Entity>() == playerEntity)
            {
                hasDamagedPlayer = true;
                playerEntity.TakeDamage(attackDamage, transform.position, attackKnockback);
                return true;
            }
        }

        return false;
    }

    private bool TrySampleNavMesh(Vector3 position, out Vector3 sampledPosition)
    {
        if (NavMesh.SamplePosition(
                position,
                out NavMeshHit hit,
                navMeshSampleRadius,
                agent.areaMask))
        {
            sampledPosition = hit.position;
            return true;
        }

        sampledPosition = position;
        return false;
    }

    private static float HorizontalDistance(Vector3 first, Vector3 second)
    {
        first.y = 0f;
        second.y = 0f;
        return Vector3.Distance(first, second);
    }

    private void OnDrawGizmos()
    {
        Color previousColor = Gizmos.color;
        Gizmos.color = Color.red;
        Vector3 scale = transform.lossyScale;
        float radiusScale = Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Abs(scale.y),
            Mathf.Abs(scale.z));
        Gizmos.DrawWireSphere(
            transform.TransformPoint(damageColliderOffset),
            damageColliderRadius * radiusScale);
        Gizmos.color = previousColor;
    }
}

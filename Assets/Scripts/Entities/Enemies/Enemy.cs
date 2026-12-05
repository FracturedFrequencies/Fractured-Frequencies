using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(CharacterController))]
public class Enemy : Entity
{
    [SerializeField] private float gravityMultiplier = 10f;

    private NavMeshAgent agent;
    private CharacterController characterController;
    private Transform player;
    private float gravity;
    private const float GravityAcceleration = -9.81f;

    void Awake()
    {
        Attributes = new Attributes(100);
        agent = GetComponent<NavMeshAgent>();
        agent.updatePosition = false;
        agent.updateRotation = false;
        characterController = GetComponent<CharacterController>();
    }

    void Start()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject == null)
        {
            Debug.LogError("Enemy could not find a GameObject tagged Player.", this);
            enabled = false;
            return;
        }

        player = playerObject.transform;
    }

    void Update()
    {
        bool isOnNavMesh = agent.isOnNavMesh;
        if (isOnNavMesh)
        {
            agent.SetDestination(player.position);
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
}

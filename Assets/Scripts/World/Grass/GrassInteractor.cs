using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes grass bend away from this object and leaves a flattened trail while it moves.
/// GrassField adds one to the object tagged "Player" automatically, but it can also be
/// put on enemies, rolling boxes, etc.
/// </summary>
public class GrassInteractor : MonoBehaviour
{
    public static readonly List<GrassInteractor> Active = new List<GrassInteractor>();

    [Tooltip("Blades inside this radius bend away from the object (m).")]
    [Min(0.05f)] public float radius = 0.8f;
    [Tooltip("Width of the flattened trail left behind while moving (m).")]
    [Min(0f)] public float trailRadius = 0.45f;
    [Tooltip("Extra offset from the feet. Leave at zero when a CharacterController is present.")]
    public Vector3 footOffset = Vector3.zero;

    CharacterController characterController;
    Vector3 lastFootPosition;

    public Vector3 Velocity { get; private set; }

    /// <summary>Only grounded interactors leave a trail (no trail while jumping).</summary>
    public bool IsGrounded
    {
        get { return characterController == null || characterController.isGrounded; }
    }

    /// <summary>Bottom of the character, where the feet touch the grass.</summary>
    public Vector3 FootPosition
    {
        get
        {
            if (characterController != null)
            {
                Vector3 centre = characterController.transform.TransformPoint(characterController.center);
                float halfHeight = characterController.height * 0.5f * characterController.transform.lossyScale.y;
                return centre + Vector3.down * halfHeight + footOffset;
            }
            return transform.position + footOffset;
        }
    }

    void Awake()
    {
        characterController = GetComponentInParent<CharacterController>();
        if (characterController == null) characterController = GetComponentInChildren<CharacterController>();
    }

    void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
        lastFootPosition = FootPosition;
        Velocity = Vector3.zero;
    }

    void OnDisable()
    {
        Active.Remove(this);
    }

    void Update()
    {
        Vector3 foot = FootPosition;
        float dt = Time.deltaTime;
        if (dt > 0f) Velocity = (foot - lastFootPosition) / dt;
        lastFootPosition = foot;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 0.3f, 0.8f);
        Gizmos.DrawWireSphere(FootPosition, radius);
    }
}

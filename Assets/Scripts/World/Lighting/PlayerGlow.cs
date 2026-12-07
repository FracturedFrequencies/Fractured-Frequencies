using UnityEngine;

/// <summary>
/// Warm, steady pool of light around the player's feet (optionally with rings pulsing outwards), so the eye is
/// drawn to the player. The glow is drawn by the village shaders (ground, grass, houses, water)
/// through PlayerGlow.hlsl, so it needs no extra light and nothing on the player prefab.
/// Put it on any object in the scene; it follows the object tagged "Player" (or the target set here).
/// </summary>
public class PlayerGlow : MonoBehaviour
{
    [Tooltip("Leave empty to follow the object tagged Player.")]
    public Transform target;

    [Header("Glow")]
    public Color color = new Color(1f, 0.86f, 0.62f);
    [Range(0f, 4f)] public float intensity = 1.5f;
    [Tooltip("Radius of the pool of light (m).")]
    [Min(0.5f)] public float radius = 3.5f;
    [Tooltip("Gentle brightening and dimming of the glow (0 = steady).")]
    [Range(0f, 0.5f)] public float breathing = 0f;
    [Min(0.1f)] public float breathingSpeed = 1.5f;

    [Header("Pulse ring")]
    [Tooltip("Rings per second expanding from the player's feet (0 = no rings).")]
    [Range(0f, 2f)] public float ringsPerSecond = 0f;
    [Min(0.01f)] public float ringWidth = 0.25f;
    [Range(0f, 2f)] public float ringStrength = 0f;

    static readonly int PosId = Shader.PropertyToID("_PlayerGlowPos");
    static readonly int ColorId = Shader.PropertyToID("_PlayerGlowColor");
    static readonly int RingId = Shader.PropertyToID("_PlayerGlowRing");

    CharacterController characterController;

    void OnEnable()
    {
        FindTarget();
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(PosId, Vector4.zero);
        Shader.SetGlobalVector(ColorId, Vector4.zero);
        Shader.SetGlobalVector(RingId, Vector4.zero);
    }

    void FindTarget()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) target = player.transform;
        }
        characterController = target != null ? target.GetComponentInParent<CharacterController>() : null;
    }

    Vector3 FeetPosition()
    {
        if (characterController != null)
        {
            Transform t = characterController.transform;
            Vector3 centre = t.TransformPoint(characterController.center);
            return centre + Vector3.down * (characterController.height * 0.5f * t.lossyScale.y);
        }
        return target.position;
    }

    void LateUpdate()
    {
        if (target == null)
        {
            FindTarget();
            if (target == null) return;
        }

        float pulse = 1f + Mathf.Sin(Time.time * breathingSpeed) * breathing;
        Vector3 feet = FeetPosition();
        Color c = color * intensity * pulse;

        Shader.SetGlobalVector(PosId, new Vector4(feet.x, feet.y, feet.z, radius));
        Shader.SetGlobalVector(ColorId, new Vector4(c.r, c.g, c.b, 1f));
        Shader.SetGlobalVector(RingId, new Vector4(ringsPerSecond, ringWidth, ringStrength, 0f));
    }

    void OnDrawGizmosSelected()
    {
        Transform t = target != null ? target : transform;
        Gizmos.color = color;
        Gizmos.DrawWireSphere(t.position, radius);
    }
}

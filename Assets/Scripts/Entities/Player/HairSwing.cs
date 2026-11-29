using System.Collections;
using UnityEngine;

/// Swings the hair (and the weapon tied to its tip) when the player slices.
/// Put this on the Hero object; assign HairPivot = empty at the hair tie that
/// holds all Hair_* objects and Weapon_Root as children.
public class HairSwing : MonoBehaviour
{
    [SerializeField] private Transform hairPivot;
    [SerializeField] private PlayerActions playerActions;

    [Header("Swing")]
    [SerializeField] private float duration = 0.5f;     // whole swing incl. return
    [SerializeField] private float windUpAngle = 120f;    // pull back before the strike
    [SerializeField] private float strikeAngle = 120f;   // sweep forward
    [SerializeField] private bool alternateDirection = true;

    private Quaternion restRotation;
    private Coroutine routine;
    private bool flip;

    private void Awake()
    {
        if (playerActions == null)
            playerActions = GetComponentInParent<PlayerActions>();
        restRotation = hairPivot.localRotation;
    }

    private void OnEnable()
    {
        if (playerActions != null)
            playerActions.SliceStarted += OnSlice;
    }

    private void OnDisable()
    {
        if (playerActions != null)
            playerActions.SliceStarted -= OnSlice;
    }

    private void OnSlice(float tiltAngle)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Swing(tiltAngle));
    }

    private IEnumerator Swing(float tiltAngle)
    {
        // Same plane as the slice effect: the player's up axis, tilted around forward.
        Transform player = playerActions.transform;
        Vector3 axisWorld = player.rotation * Quaternion.Euler(0f, 0f, tiltAngle) * Vector3.up;
        Vector3 axis = hairPivot.parent.InverseTransformDirection(axisWorld);

        float dir = (alternateDirection && flip) ? -1f : 1f;
        flip = !flip;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;   // scaled time: freezes during HitPause
            float angle = SwingAngle(Mathf.Clamp01(t)) * dir;
            hairPivot.localRotation = Quaternion.AngleAxis(angle, axis) * restRotation;
            yield return null;
        }

        hairPivot.localRotation = restRotation;
        routine = null;
    }

    // 0-25 %: wind up, 25-55 %: fast strike, 55-100 %: ease back to rest
    private float SwingAngle(float t)
    {
        if (t < 0.25f)
            return -windUpAngle * Mathf.SmoothStep(0f, 1f, t / 0.25f);
        if (t < 0.55f)
            return Mathf.Lerp(-windUpAngle, strikeAngle, Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.30f));
        return Mathf.Lerp(strikeAngle, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f));
    }
}

using System.Collections.Generic;
using UnityEngine;

public abstract class Ability : ScriptableObject
{
    [SerializeField]
    private Color patternColor = new Color(0f, 0f, 0f, 0.35f);

    [Min(0f)]
    [SerializeField]
    private float chargeTime;

    [Min(0f)]
    [SerializeField]
    private float cooldownTime = 1f;

    [SerializeField]
    private AudioClip activationSound;

    public abstract GroundPatternSettings GroundPattern { get; }

    public AudioClip ActivationSound
    {
        get { return activationSound; }
    }

    public Color PatternColor
    {
        get { return patternColor; }
    }

    public float ChargeTime
    {
        get { return Mathf.Max(0f, chargeTime); }
    }

    public float CooldownTime
    {
        get { return Mathf.Max(0f, cooldownTime); }
    }

    public float GetCharge(float elapsedTime)
    {
        float normalizedChargeTime = ChargeTime <= 0f
            ? 1f
            : Mathf.Clamp01(elapsedTime / ChargeTime);
        return 1f - Mathf.Pow(1f - normalizedChargeTime, 3f);
    }

    public void Activate(
        IReadOnlyList<Entity> targets,
        Vector3 areaOrigin,
        float charge)

    {
        foreach (Entity target in targets)
        {
            if (!CanAffectTarget(target))
            {
                continue;
            }

            ApplyToTarget(target, areaOrigin, Mathf.Clamp01(charge));
        }
    }

    public bool CanAffectTarget(Entity target)
    {
        return target != null && ShouldAffectTarget(target);
    }

    protected virtual bool ShouldAffectTarget(Entity target)
    {
        return true;
    }

    protected abstract void ApplyToTarget(
        Entity target,
        Vector3 areaOrigin,
        float charge);
}

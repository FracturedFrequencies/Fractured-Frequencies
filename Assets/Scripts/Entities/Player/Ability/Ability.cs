using System.Collections.Generic;
using UnityEngine;

public abstract class Ability : ScriptableObject
{
    [SerializeField]
    private Color patternColor = new Color(0f, 0f, 0f, 0.35f);

    [Min(0f)]
    [SerializeField]
    private float chargeTime;

    public abstract GroundPatternSettings GroundPattern { get; }

    public Color PatternColor
    {
        get { return patternColor; }
    }

    public float ChargeTime
    {
        get { return Mathf.Max(0f, chargeTime); }
    }

    public void Activate(
        IReadOnlyList<Entity> targets,
        Vector3 areaOrigin)

    {
        foreach (Entity target in targets)
        {
            if (!CanAffectTarget(target))
            {
                continue;
            }

            ApplyToTarget(target, areaOrigin);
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
        Vector3 areaOrigin);
}

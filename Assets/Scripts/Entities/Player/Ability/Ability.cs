using System.Collections.Generic;
using UnityEngine;

public abstract class Ability : ScriptableObject
{
    [SerializeField]
    private Color patternColor = new Color(0f, 0f, 0f, 0.35f);

    public abstract GroundPatternSettings GroundPattern { get; }

    public Color PatternColor
    {
        get { return patternColor; }
    }

    public void Activate(
        IReadOnlyList<Entity> targets,
        Vector3 areaOrigin)

    {
        foreach (Entity target in targets)
        {
            if (target == null || !ShouldAffectTarget(target))
            {
                continue;
            }

            ApplyToTarget(target, areaOrigin);
        }
    }

    protected virtual bool ShouldAffectTarget(Entity target)
    {
        return true;
    }

    protected abstract void ApplyToTarget(
        Entity target,
        Vector3 areaOrigin);
}

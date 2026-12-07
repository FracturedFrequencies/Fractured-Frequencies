using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "Damage Ability",
    menuName = "Fractured Frequencies/Abilities/Damage")]
public class DamageAbility : Ability
{
    [Header("Ground Pattern")]
    [SerializeField]
    private GroundPatternSettings groundPattern =
        new GroundPatternSettings
        {
            size = 10f,
            n = 1,
            m = 7,
            a = 1f,
            b = 1f,
            density = 0.5f,
            invertedDensity = true
        };

    [SerializeField] private int damage = 50;
    [SerializeField] private bool onlyAffectPlayer = false;

    public override GroundPatternSettings GroundPattern
    {
        get { return groundPattern; }
    }

    protected override bool ShouldAffectTarget(Entity target)
    {
        return (target is Player) == onlyAffectPlayer;
    }

    protected override void ApplyToTarget(
        Entity target,
        Vector3 areaOrigin,
        float charge)
    {
        ScreenShake.Instance.Shake(0.15f, 0.5f);
        target.TakeDamage(Mathf.RoundToInt(damage * charge), areaOrigin, 0);
    }
}

using UnityEngine;

public class Player : Entity
{
    public override void TakeDamage(int damage, Vector3 origin, float knockbackMultiplier)
    {
        if (damage > 0)
        {
            ScreenShake.Instance.Shake(0.15f, 0.5f);
        }

        base.TakeDamage(damage, origin, knockbackMultiplier);
    }

    void Awake()
    {
        Attributes = new Attributes(100);
        PlayerReference.SetPlayer(this);
        if (GetComponent<PlayerHealthHUD>() == null)
        {
            gameObject.AddComponent<PlayerHealthHUD>();
        }
    }
}

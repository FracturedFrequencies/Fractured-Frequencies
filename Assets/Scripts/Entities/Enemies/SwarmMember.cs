using UnityEngine;

/// One member of a swarm. It is a normal Entity, so the player's slice damages and kills it
/// with the team's existing TakeDamage / Die code (flash, sounds, Destroy).
/// Movement is controlled by SwarmGroup; this script only holds the health.
/// Put it on the member prefab together with a Collider (SphereCollider is fine).
public class SwarmMember : Entity
{
    [SerializeField] private int maxHealth = 25;   // 25 = one slice kills one member

    private void Awake()
    {
        Attributes = new Attributes(maxHealth);
    }

    /// Called by SwarmGroup so every member of a group can share one health value.
    public void SetHealth(int hp)
    {
        maxHealth = hp;
        Attributes = new Attributes(hp);
    }
}

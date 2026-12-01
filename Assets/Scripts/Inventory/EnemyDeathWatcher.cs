using UnityEngine;

namespace FracturedFrequencies.Inventory {
    /// <summary>
    /// Added to each enemy at runtime by EnemyKeyDrops. Reports a death when the enemy is destroyed with health &lt;= 0;
    /// quitting the game or unloading the scene does not count.
    /// </summary>
    [AddComponentMenu("")] // runtime only, hidden from the Add Component menu
    public class EnemyDeathWatcher : MonoBehaviour {
        private static bool quitting;
        private Attributes attributes; // plain C# object, still readable while the enemy is being destroyed
        private EnemyKeyDrops owner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            quitting = false;
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
        }

        private static void OnQuit() => quitting = true;

        public void Init(Attributes attributes, EnemyKeyDrops owner) {
            this.attributes = attributes;
            this.owner = owner;
        }

        private void OnDestroy() {
            if (quitting || !gameObject.scene.isLoaded) return;
            if (owner == null || attributes == null) return;
            if (attributes.health <= 0) owner.OnEnemyDied();
        }
    }
}

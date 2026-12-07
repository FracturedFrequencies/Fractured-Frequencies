using System.Collections.Generic;
using FracturedFrequencies.Pattern;
using UnityEngine;

namespace FracturedFrequencies.Inventory {
    /// <summary>
    /// When an enemy dies, one key (chord + colour) from the drop list goes straight into the player's KeyInventory.
    /// Works without changing Enemy / Entity: every enemy gets a small EnemyDeathWatcher that notices when it is
    /// destroyed with health &lt;= 0. Put it on the player (KeyInventoryBootstrap does this automatically).
    /// </summary>
    [RequireComponent(typeof(KeyInventory))]
    public class EnemyKeyDrops : MonoBehaviour {
        [Tooltip("The 4 kinds of drops, each with its own figure. One is picked at random when an enemy dies.")]
        [SerializeField] private List<ChladniPattern> dropTable = new List<ChladniPattern> {
            new ChladniPattern("C major", new Color(0.40f, 0.80f, 1.00f), 60, 64, 67),
            new ChladniPattern("A minor", new Color(1.00f, 0.56f, 0.81f), 57, 60, 64),
            new ChladniPattern("G major", new Color(0.95f, 0.62f, 0.25f), 55, 59, 62),
            new ChladniPattern("E minor", new Color(0.55f, 0.85f, 0.55f), 52, 55, 59),
        };
        [SerializeField, Range(0f, 1f)] private float dropChance = 1f;
        [Tooltip("On = a chord the bag already holds is not collected again.")]
        [SerializeField] private bool skipDuplicates = false;
        [Tooltip("Seconds between looks for newly spawned enemies.")]
        [SerializeField] private float scanInterval = 0.25f;

        private KeyInventory inventory;
        private float nextScan;

        private void Awake() {
            inventory = GetComponent<KeyInventory>();
        }

        private void Update() {
            if (Time.time < nextScan) return;
            nextScan = Time.time + scanInterval;

            foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                if (enemy.Attributes != null && enemy.GetComponent<EnemyDeathWatcher>() == null)
                    enemy.gameObject.AddComponent<EnemyDeathWatcher>().Init(enemy.Attributes, this);
            }
        }

        internal void OnEnemyDied() {
            if (dropTable.Count == 0 || Random.value > dropChance) return;

            ChladniPattern key = PickKey();
            if (key == null) return; // every chord is already in the bag
            if (!inventory.TryAdd(key.Clone()))
                Debug.Log($"Key '{key.name}' dropped, but the bag is full.");
        }

        private ChladniPattern PickKey() {
            var choices = new List<ChladniPattern>();
            foreach (ChladniPattern candidate in dropTable) {
                if (candidate == null || candidate.IsEmpty) continue;
                if (skipDuplicates && InBag(candidate)) continue;
                choices.Add(candidate);
            }
            return choices.Count > 0 ? choices[Random.Range(0, choices.Count)] : null;
        }

        private bool InBag(ChladniPattern key) {
            foreach (ChladniPattern held in inventory.Keys)
                if (held.Matches(key)) return true;
            return false;
        }
    }
}

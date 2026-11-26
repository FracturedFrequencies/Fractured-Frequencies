using UnityEngine;
using UnityEngine.SceneManagement;

namespace FracturedFrequencies.Inventory {
    /// <summary>
    /// Adds KeyInventory, KeyInteractor, KeyInventoryHUD, EnemyKeyDrops and KeyInventoryPanel to the Player automatically
    /// whenever a scene loads (also after Restart), so the inventory and its UI work without editing any scene or prefab.
    /// Components already on the Player (with your Inspector settings) are kept.
    /// </summary>
    public static class KeyInventoryBootstrap {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize() {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AttachToPlayer();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToPlayer();

        private static void AttachToPlayer() {
            var player = Object.FindFirstObjectByType<Player>();
            if (player == null) {
                Debug.LogWarning("KeyInventoryBootstrap: no Player in the scene, inventory UI not created.");
                return;
            }

            GameObject go = player.gameObject;
            if (!go.TryGetComponent(out KeyInventory _)) go.AddComponent<KeyInventory>();
            if (!go.TryGetComponent(out KeyInteractor _)) go.AddComponent<KeyInteractor>();
            if (!go.TryGetComponent(out KeyInventoryHUD _)) go.AddComponent<KeyInventoryHUD>();
            if (!go.TryGetComponent(out EnemyKeyDrops _)) go.AddComponent<EnemyKeyDrops>();
            if (!go.TryGetComponent(out KeyInventoryPanel _)) go.AddComponent<KeyInventoryPanel>();
        }
    }
}

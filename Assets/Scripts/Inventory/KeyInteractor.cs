using FracturedFrequencies.Pattern;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FracturedFrequencies.Inventory {
    /// <summary>
    /// Press E near a ChladniField:
    /// - field has a key  -> take it into the KeyInventory, the field goes neutral;
    /// - field is empty   -> put the selected key from the KeyInventory into the field.
    /// Put it on the player next to KeyInventory.
    /// </summary>
    [RequireComponent(typeof(KeyInventory))]
    public class KeyInteractor : MonoBehaviour {
        [Tooltip("How far from the edge of a field the player can still use it (metres, flat on the ground).")]
        [SerializeField] private float interactRange = 1.5f;
        [SerializeField] private Key interactKey = Key.E;

        public enum Action { None, Take, Insert, BagFull, NoKey }

        /// <summary>Nearest field in range (null if none). Used by the HUD for the prompt.</summary>
        public ChladniField Target { get; private set; }
        public Action TargetAction { get; private set; }

        /// <summary>Label of the interact key for UI prompts, e.g. "E".</summary>
        public string InteractKeyLabel => interactKey.ToString();

        /// <summary>Raised when the player presses interact near a field (also for BagFull / NoKey, so the UI can react).</summary>
        public event System.Action<Action> Used;

        private KeyInventory inventory;

        private void Awake() {
            inventory = GetComponent<KeyInventory>();
        }

        private void Update() {
            Target = FindNearestField();
            TargetAction = GetAction(Target);

            if (Time.timeScale > 0f && InteractPressed()) Interact();
        }

        private void Interact() {
            switch (TargetAction) {
                case Action.Take:
                    ChladniPattern taken = Target.Take();
                    if (taken != null) inventory.TryAdd(taken);
                    break;
                case Action.Insert:
                    if (Target.Insert(inventory.Selected)) inventory.RemoveSelected();
                    break;
            }
            if (TargetAction != Action.None) Used?.Invoke(TargetAction);
        }

        private Action GetAction(ChladniField field) {
            if (field == null) return Action.None;
            if (field.CanTake) return inventory.IsFull ? Action.BagFull : Action.Take;
            if (field.CanInsert) return inventory.Selected != null ? Action.Insert : Action.NoKey;
            return Action.None;
        }

        private ChladniField FindNearestField() {
            ChladniField best = null;
            float bestDistance = float.MaxValue;
            foreach (ChladniField field in ChladniField.All) {
                if (field == null || (!field.CanTake && !field.CanInsert)) continue;
                float distance = field.FlatDistanceTo(transform.position);
                if (distance <= interactRange && distance < bestDistance) {
                    bestDistance = distance;
                    best = field;
                }
            }
            return best;
        }

        private bool InteractPressed() {
            return Keyboard.current != null && Keyboard.current[interactKey].wasPressedThisFrame;
        }
    }
}

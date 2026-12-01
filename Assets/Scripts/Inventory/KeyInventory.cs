using System;
using System.Collections.Generic;
using FracturedFrequencies.Pattern;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FracturedFrequencies.Inventory {
    /// <summary>
    /// The player's bag of keys. A key is a ChladniPattern: a chord (MIDI notes) plus a colour.
    /// Number keys 1..9 choose the selected key, which is the one put into a field.
    /// Put it on the player together with KeyInteractor.
    /// </summary>
    public class KeyInventory : MonoBehaviour {
        [SerializeField, Min(1)] private int capacity = 8;
        [Tooltip("Keys the player starts with (also shows the current content while playing).")]
        [SerializeField] private List<ChladniPattern> keys = new List<ChladniPattern>();
        [SerializeField] private bool numberKeysSelect = true;

        /// <summary>Raised whenever a key is added, removed or selected.</summary>
        public event Action Changed;
        /// <summary>Raised after TryCombine made a new key (after Changed).</summary>
        public event Action<ChladniPattern> Combined;

        public IReadOnlyList<ChladniPattern> Keys => keys;
        public int Capacity => capacity;
        public int Count => keys.Count;
        public bool IsFull => keys.Count >= capacity;
        public int SelectedIndex { get; private set; }
        public ChladniPattern Selected => SelectedIndex < keys.Count ? keys[SelectedIndex] : null;

        private void Awake() {
            keys.RemoveAll(k => k == null || k.IsEmpty);
            if (keys.Count > capacity) keys.RemoveRange(capacity, keys.Count - capacity);
        }

        private void Update() {
            if (Time.timeScale <= 0f || keys.Count == 0) return;

            if (numberKeysSelect && Keyboard.current != null) {
                for (int i = 0; i < Mathf.Min(capacity, 9); i++) {
                    if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame && i < keys.Count) Select(i);
                }
            }
        }

        /// <summary>Adds a key and selects it. Returns false when the bag is full.</summary>
        public bool TryAdd(ChladniPattern key) {
            if (key == null || key.IsEmpty || IsFull) return false;
            keys.Add(key);
            SelectedIndex = keys.Count - 1;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Removes the selected key from the bag and returns it (null if the bag is empty).</summary>
        public ChladniPattern RemoveSelected() {
            if (keys.Count == 0) return null;
            ChladniPattern key = keys[SelectedIndex];
            keys.RemoveAt(SelectedIndex);
            SelectedIndex = Mathf.Clamp(SelectedIndex, 0, Mathf.Max(0, keys.Count - 1));
            Changed?.Invoke();
            return key;
        }

        /// <summary>
        /// Combines the keys at the given slots into one new key (see KeyCombiner): the ingredients are used up,
        /// the new key is added and selected. Returns false if the combination does not make a new chord.
        /// </summary>
        public bool TryCombine(IList<int> indices, out ChladniPattern result) {
            result = null;
            if (indices == null) return false;
            var slots = new List<int>();
            foreach (int i in indices)
                if (i >= 0 && i < keys.Count && !slots.Contains(i)) slots.Add(i);
            if (slots.Count < 2) return false;
            slots.Sort();

            var parts = new List<ChladniPattern>();
            foreach (int i in slots) parts.Add(keys[i]);
            result = KeyCombiner.Combine(parts);
            if (result == null) return false;

            for (int k = slots.Count - 1; k >= 0; k--) keys.RemoveAt(slots[k]);
            keys.Add(result);
            SelectedIndex = keys.Count - 1;
            Changed?.Invoke();
            Combined?.Invoke(result);
            return true;
        }

        /// <summary>Selects slot [index], wrapping around.</summary>
        public void Select(int index) {
            if (keys.Count == 0) { SelectedIndex = 0; return; }
            int wrapped = ((index % keys.Count) + keys.Count) % keys.Count;
            if (wrapped == SelectedIndex) return;
            SelectedIndex = wrapped;
            Changed?.Invoke();
        }
    }
}

using System.Collections.Generic;
using FracturedFrequencies.Inventory.UI;
using FracturedFrequencies.Pattern;
using UnityEngine;
using UnityEngine.UI;
using static FracturedFrequencies.Inventory.UI.UITheme;

namespace FracturedFrequencies.Inventory {
    /// <summary>
    /// Inventory UI, built in code at runtime (no scene or prefab edits). Soft, floating style:
    /// - a row of glowing circles at the bottom, one per key, showing the key's Chladni figure in its colour;
    ///   empty slots are tiny dots; the selected key floats, breathes and its name is shown above the row;
    /// - "+ C major" rises from a slot when a key is collected;
    /// - near a field a light prompt appears ("(E)  Take · C major"), which sways on "Bag is full" / "Needs a key".
    /// Put it on the player next to KeyInventory and KeyInteractor (KeyInventoryBootstrap does this).
    /// </summary>
    [RequireComponent(typeof(KeyInventory))]
    public class KeyInventoryHUD : MonoBehaviour {
        [Header("Layout (reference resolution 1920 x 1080)")]
        [SerializeField] private float slotSize = 72f;
        [SerializeField] private float slotSpacing = 26f;
        [SerializeField] private float bottomMargin = 56f;
        [SerializeField] private int sortingOrder = 50;

        private class Slot {
            public RectTransform root, body;
            public Image glow, fill, ring, dot;
            public RawImage icon, bloom;
            public Text number;
            public float pop;
        }

        private KeyInventory inventory;
        private KeyInteractor interactor;
        private GameObject canvasObject;
        private readonly List<Slot> slots = new List<Slot>();
        private int lastCount;

        private Text keyName;
        private CanvasGroup keyNameGroup;

        private RectTransform prompt;
        private CanvasGroup promptGroup;
        private RectTransform promptGlyph;
        private Text promptGlyphText, promptText;
        private Image promptDot;
        private Vector2 promptBase;
        private KeyInteractor.Action shownAction = (KeyInteractor.Action)(-1);
        private ChladniPattern shownKey;
        private float sway;

        private Text toast;
        private float toastTime;
        private Vector2 toastStart;

        private void Awake() {
            inventory = GetComponent<KeyInventory>();
            interactor = GetComponent<KeyInteractor>();
            Build();
            lastCount = inventory.Count;
        }

        private void OnEnable() {
            inventory.Changed += Refresh;
            inventory.Combined += OnCombined;
            if (interactor != null) interactor.Used += OnUsed;
            if (canvasObject != null) canvasObject.SetActive(true);
            Refresh();
        }

        private void OnDisable() {
            inventory.Changed -= Refresh;
            inventory.Combined -= OnCombined;
            if (interactor != null) interactor.Used -= OnUsed;
            if (canvasObject != null) canvasObject.SetActive(false);
        }

        private void OnDestroy() {
            if (canvasObject != null) Destroy(canvasObject);
        }

        private void Update() {
            float dt = Time.unscaledDeltaTime;
            float smooth = 1f - Mathf.Exp(-12f * dt);

            for (int i = 0; i < slots.Count; i++) {
                Slot s = slots[i];
                bool has = i < inventory.Count;
                bool selected = has && i == inventory.SelectedIndex;

                // Selected key floats and breathes; a new key pops in.
                s.pop = Mathf.MoveTowards(s.pop, 0f, dt * 2.5f);
                float scale = (selected ? 1.14f : 1f) + 0.25f * s.pop * s.pop;
                float lift = selected ? 6f + 3f * Mathf.Sin(Time.unscaledTime * 2f) : 0f;
                float k = Mathf.Lerp(s.body.localScale.x, scale, smooth);
                s.body.localScale = new Vector3(k, k, 1f);
                s.body.anchoredPosition = new Vector2(0f, Mathf.Lerp(s.body.anchoredPosition.y, lift, smooth));

                if (has) {
                    Color tint = inventory.Keys[i].tint;
                    float glow = (selected ? 0.55f : 0.22f) * (0.75f + 0.25f * Breath(2.2f, i));
                    s.glow.color = A(tint, glow + 0.3f * s.pop);
                    // Additive glow on the figure: bright on every key, brightest on the selected one
                    float bright = (selected ? 1f : 0.55f) * (0.8f + 0.2f * Breath(2.2f, i)) + 0.5f * s.pop;
                    s.bloom.color = A(Color.white, Mathf.Clamp01(bright));
                }
            }

            keyNameGroup.alpha = Mathf.MoveTowards(keyNameGroup.alpha, inventory.Selected != null ? 1f : 0f, dt * 4f);
            UpdatePrompt(dt);
            UpdateToast(dt);
        }

        // ------------------------------------------------------------------ state -> UI

        private void Refresh() {
            if (slots.Count == 0) return;

            if (inventory.Count > lastCount && inventory.SelectedIndex < slots.Count) {
                slots[inventory.SelectedIndex].pop = 1f;
                ShowToast(inventory.Selected, slots[inventory.SelectedIndex].root);
            }
            lastCount = inventory.Count;

            for (int i = 0; i < slots.Count; i++) {
                Slot s = slots[i];
                bool has = i < inventory.Count;
                bool selected = has && i == inventory.SelectedIndex;

                s.icon.enabled = s.bloom.enabled = s.glow.enabled = s.fill.enabled = s.ring.enabled = has;
                s.dot.enabled = !has;
                if (has) {
                    s.icon.texture = ChladniIcon.Get(inventory.Keys[i]);
                    s.bloom.texture = ChladniIcon.GetBloom(inventory.Keys[i]);
                }
                s.ring.color = A(Warm, selected ? 0.9f : 0.35f);
                s.number.color = A(Warm, selected ? 0.8f : 0.3f);
            }

            ChladniPattern current = inventory.Selected;
            if (current != null) {
                keyName.text = Spaced(current.name.ToUpperInvariant());
                keyNameGroup.alpha = 0.2f; // quick fade-in on every change
            }
        }

        private void UpdatePrompt(float dt) {
            KeyInteractor.Action action = interactor != null ? interactor.TargetAction : KeyInteractor.Action.None;
            ChladniPattern key = action == KeyInteractor.Action.Take ? interactor.Target.Current
                               : action == KeyInteractor.Action.Insert ? inventory.Selected
                               : null;

            if (action != shownAction || key != shownKey) {
                shownAction = action;
                shownKey = key;
                SetPrompt(action, key);
            }

            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, action != KeyInteractor.Action.None ? 1f : 0f, dt * 5f);
            sway = Mathf.MoveTowards(sway, 0f, dt * 2f);
            float bob = 2f * Mathf.Sin(Time.unscaledTime * 1.6f);
            prompt.anchoredPosition = promptBase + new Vector2(Mathf.Sin(sway * 30f) * 10f * sway, bob);
            promptGlyph.localScale = Vector3.one * (1f + 0.06f * Breath(2.4f));
        }

        private void SetPrompt(KeyInteractor.Action action, ChladniPattern key) {
            bool warning = action == KeyInteractor.Action.BagFull || action == KeyInteractor.Action.NoKey;
            switch (action) {
                case KeyInteractor.Action.Take: promptText.text = "Take  ·  " + key.name; break;
                case KeyInteractor.Action.Insert: promptText.text = "Insert  ·  " + key.name; break;
                case KeyInteractor.Action.BagFull: promptText.text = "Your hands are full"; break;
                case KeyInteractor.Action.NoKey: promptText.text = "It waits for a key"; break;
                default: return; // keep the old text while fading out
            }

            promptText.color = warning ? Candle : Warm;
            promptGlyphText.text = interactor.InteractKeyLabel;
            promptDot.enabled = key != null;
            if (key != null) promptDot.color = A(key.tint, 1f);

            // Lay the pieces out in a centred line: (E)  •  text
            const float glyph = 36f, gap = 14f, dot = 10f;
            float textWidth = promptText.preferredWidth;
            float total = glyph + gap + (key != null ? dot + gap : 0f) + textWidth;
            float x = -total * 0.5f;
            promptGlyph.anchoredPosition = new Vector2(x + glyph * 0.5f, 0f);
            x += glyph + gap;
            if (key != null) {
                promptDot.rectTransform.anchoredPosition = new Vector2(x + dot * 0.5f, 0f);
                x += dot + gap;
            }
            promptText.rectTransform.anchoredPosition = new Vector2(x + textWidth * 0.5f, 0f);
            promptText.rectTransform.sizeDelta = new Vector2(textWidth + 4f, 30f);
        }

        private void OnCombined(ChladniPattern key) {
            if (inventory.SelectedIndex >= slots.Count) return;
            slots[inventory.SelectedIndex].pop = 1f;
            ShowToast(key, slots[inventory.SelectedIndex].root);
        }

        private void OnUsed(KeyInteractor.Action action) {
            if (action == KeyInteractor.Action.BagFull || action == KeyInteractor.Action.NoKey) sway = 1f;
        }

        /// <summary>"+ C major" drifts up from the slot that just got a key.</summary>
        private void ShowToast(ChladniPattern key, RectTransform slot) {
            if (key == null) return;
            toast.text = "+  " + key.name;
            toast.color = A(Color.Lerp(key.tint, Warm, 0.35f), 1f);
            toastStart = (Vector2)toast.rectTransform.parent.InverseTransformPoint(slot.position) + new Vector2(0f, slotSize * 0.5f + 16f);
            toastTime = 1f;
        }

        private void UpdateToast(float dt) {
            toastTime = Mathf.MoveTowards(toastTime, 0f, dt / 1.6f);
            float t = 1f - toastTime;
            toast.rectTransform.anchoredPosition = toastStart + new Vector2(0f, 46f * (1f - (1f - t) * (1f - t)));
            Color c = toast.color;
            c.a = toastTime > 0f ? Mathf.Clamp01(toastTime * 1.6f) : 0f;
            toast.color = c;
        }

        // ------------------------------------------------------------------ building

        private void Build() {
            Canvas canvas = NewCanvas("KeyInventoryUI", null, sortingOrder, false);
            canvasObject = canvas.gameObject;
            Transform root = canvas.transform;

            int count = inventory.Capacity;
            float rowWidth = count * slotSize + (count - 1) * slotSpacing;

            // Soft shade behind the row so the light reads over a bright scene. No box.
            Image shade = NewImage("Shade", root, UIShapes.SoftGlow, A(Night, 0.45f));
            Place(shade.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, bottomMargin + slotSize * 0.5f), new Vector2(rowWidth + 320f, slotSize * 2.6f));

            RectTransform row = NewRect("KeyRow", root);
            Place(row, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, bottomMargin), new Vector2(rowWidth, slotSize));
            for (int i = 0; i < count; i++) {
                float x = -rowWidth * 0.5f + slotSize * 0.5f + i * (slotSize + slotSpacing);
                slots.Add(NewSlot(row, i, x));
            }

            // Name of the selected key, above the row
            keyName = NewText("KeyName", root, "", 17, A(Warm, 0.95f), TextAnchor.MiddleCenter);
            Place(keyName.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, bottomMargin + slotSize + 30f), new Vector2(600f, 26f));
            keyNameGroup = keyName.gameObject.AddComponent<CanvasGroup>();
            keyNameGroup.alpha = 0f;

            // Controls, quiet, below the row
            string keyLabel = interactor != null ? interactor.InteractKeyLabel : "E";
            Text hint = NewText("Controls", root, $"{keyLabel}   interact            1 – {count}   choose            Tab   combine", 13, A(Warm, 0.5f), TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(600f, 20f));

            // Toast
            toast = NewText("Toast", row, "", 19, Warm, TextAnchor.MiddleCenter);
            Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 28f));
            toast.color = Color.clear;

            // Prompt: (E) • Take · C major, floating above the key name
            prompt = NewRect("Prompt", root);
            promptBase = new Vector2(0f, bottomMargin + slotSize + 86f);
            Place(prompt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), promptBase, new Vector2(10f, 40f));
            promptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
            promptGroup.alpha = 0f;
            promptGroup.blocksRaycasts = false;

            Image promptShade = NewImage("Shade", prompt, UIShapes.SoftGlow, A(Night, 0.5f));
            Center(promptShade.rectTransform, Vector2.zero, new Vector2(520f, 110f));

            promptGlyph = NewRect("Glyph", prompt);
            Center(promptGlyph, Vector2.zero, new Vector2(36f, 36f));
            Image glyphGlow = NewImage("Glow", promptGlyph, UIShapes.SoftGlow, A(Warm, 0.45f));
            Center(glyphGlow.rectTransform, Vector2.zero, new Vector2(76f, 76f));
            Image glyphDisc = NewImage("Disc", promptGlyph, UIShapes.Circle, A(Warm, 0.95f));
            UITheme.Stretch(glyphDisc.rectTransform);
            promptGlyphText = NewText("Key", promptGlyph, "E", 17, Dusk, TextAnchor.MiddleCenter, light: false);
            promptGlyphText.GetComponent<Shadow>().enabled = false;
            UITheme.Stretch(promptGlyphText.rectTransform);

            promptDot = NewImage("Dot", prompt, UIShapes.Circle, Warm);
            Center(promptDot.rectTransform, Vector2.zero, new Vector2(10f, 10f));

            promptText = NewText("Text", prompt, "", 21, Warm, TextAnchor.MiddleCenter);
            Center(promptText.rectTransform, Vector2.zero, new Vector2(10f, 30f));
        }

        private Slot NewSlot(Transform parent, int index, float x) {
            var s = new Slot();
            s.root = NewRect("Slot " + (index + 1), parent);
            Place(s.root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(slotSize, slotSize));

            s.body = NewRect("Body", s.root);
            Center(s.body, Vector2.zero, new Vector2(slotSize, slotSize));

            s.glow = NewImage("Glow", s.body, UIShapes.SoftGlow, Color.clear);
            Center(s.glow.rectTransform, Vector2.zero, Vector2.one * slotSize * 2f);
            s.fill = NewImage("Fill", s.body, UIShapes.Circle, A(Night, 0.35f));
            Center(s.fill.rectTransform, Vector2.zero, Vector2.one * slotSize);
            s.icon = NewRaw("Icon", s.body, null, Color.white);
            Center(s.icon.rectTransform, Vector2.zero, Vector2.one * slotSize * 0.86f);
            s.bloom = NewBloom("IconBloom", s.body);
            Center(s.bloom.rectTransform, Vector2.zero, Vector2.one * slotSize * 0.86f);
            s.ring = NewImage("Ring", s.body, UIShapes.Ring, A(Warm, 0.35f));
            Center(s.ring.rectTransform, Vector2.zero, Vector2.one * slotSize);
            s.dot = NewImage("EmptyDot", s.body, UIShapes.Circle, A(Warm, 0.35f));
            Center(s.dot.rectTransform, Vector2.zero, new Vector2(7f, 7f));

            s.number = NewText("Number", s.root, (index + 1).ToString(), 12, A(Warm, 0.3f), TextAnchor.MiddleCenter);
            Center(s.number.rectTransform, new Vector2(0f, -slotSize * 0.5f - 14f), new Vector2(24f, 18f));
            return s;
        }
    }
}

using System.Collections.Generic;
using FracturedFrequencies.Inventory.UI;
using FracturedFrequencies.Menus;
using FracturedFrequencies.Pattern;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static FracturedFrequencies.Inventory.UI.UITheme;

namespace FracturedFrequencies.Inventory {
    /// <summary>
    /// The opened bag (Tab): all keys as large circles of light. Click keys to choose them (two or more);
    /// the circle on the right previews the key they would make together. "Combine" uses them up and adds the new key.
    /// The game is paused while the panel is open. Tab or Esc closes it.
    /// Put it on the player next to KeyInventory (KeyInventoryBootstrap does this).
    /// </summary>
    [RequireComponent(typeof(KeyInventory))]
    public class KeyInventoryPanel : MonoBehaviour {
        public static bool AnyOpen => openCount > 0;
        /// <summary>True while a panel is open or on the frame Esc closed one, so the pause menu leaves that Esc alone.</summary>
        public static bool EscapeConsumed => AnyOpen || escapeFrame == Time.frameCount;

        private static int openCount;
        private static int escapeFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            openCount = 0;
            escapeFrame = -1;
        }

        [SerializeField] private Key toggleKey = Key.Tab;
        [Header("Layout (reference resolution 1920 x 1080)")]
        [SerializeField] private float itemSize = 100f;
        [SerializeField] private float itemSpacing = 48f;
        [SerializeField] private int columns = 4;
        [SerializeField] private int sortingOrder = 80; // above the key row (50), below the pause menu (100)

        public bool IsOpen { get; private set; }

        private class Item {
            public RectTransform root, body, orb;
            public Image glow, fill, ring, dot, orbGlow, orbCore;
            public RawImage icon, bloom;
            public Text label;
            public Button button;
            public HoverFlag hover;
        }

        private KeyInventory inventory;
        private GameObject canvasObject;
        private CanvasGroup group;
        private RectTransform content;
        private readonly List<Item> items = new List<Item>();
        private readonly List<int> chosen = new List<int>();

        private RawImage resultIcon, resultBloom;
        private Image resultGlow, resultRing, resultFill;
        private Text resultName, resultNotes, resultHint;
        private CanvasGroup combineGroup;
        private Button combineButton;
        private ChladniPattern preview, lastResult;
        private float flash, fade;

        private float previousTimeScale = 1f;
        private CursorLockMode previousLock;
        private bool previousCursorVisible;

        private void Awake() {
            inventory = GetComponent<KeyInventory>();
            Build();
        }

        private void OnEnable() {
            inventory.Changed += OnInventoryChanged;
            if (canvasObject != null) canvasObject.SetActive(true);
        }

        private void OnDisable() {
            inventory.Changed -= OnInventoryChanged;
            if (IsOpen) Close();
            if (canvasObject != null) canvasObject.SetActive(false);
        }

        private void OnDestroy() {
            if (canvasObject != null) Destroy(canvasObject);
        }

        private void Update() {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null) {
                if (keyboard[toggleKey].wasPressedThisFrame) {
                    if (IsOpen) Close();
                    else TryOpen();
                } else if (IsOpen && keyboard.escapeKey.wasPressedThisFrame) {
                    escapeFrame = Time.frameCount;
                    Close();
                }
            }
            Animate(Time.unscaledDeltaTime);
        }

        // ------------------------------------------------------------------ open / close

        private void TryOpen() {
            if (Time.timeScale <= 0f) return; // paused (pause menu, hit pause, ...)
            if (PauseMenu.Instance != null && PauseMenu.Instance.IsPaused) return;

            IsOpen = true;
            openCount++;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            previousLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            chosen.Clear();
            lastResult = null;
            RefreshItems();
            RefreshAltar();
            group.blocksRaycasts = true;
            group.interactable = true;
        }

        private void Close() {
            if (!IsOpen) return;
            IsOpen = false;
            openCount = Mathf.Max(0, openCount - 1);
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursorVisible;

            chosen.Clear();
            group.blocksRaycasts = false;
            group.interactable = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // ------------------------------------------------------------------ choosing and combining

        private void Toggle(int index) {
            if (index >= inventory.Count) return;
            if (chosen.Contains(index)) chosen.Remove(index);
            else chosen.Add(index);
            lastResult = null;
            RefreshAltar();
        }

        private void Combine() {
            if (!inventory.TryCombine(new List<int>(chosen), out ChladniPattern result)) return;
            chosen.Clear();
            lastResult = result;
            flash = 1f;
            RefreshItems();
            RefreshAltar();
        }

        private void OnInventoryChanged() {
            chosen.Clear(); // slot numbers moved
            RefreshItems();
            RefreshAltar();
        }

        // ------------------------------------------------------------------ state -> UI

        private void RefreshItems() {
            for (int i = 0; i < items.Count; i++) {
                Item it = items[i];
                bool has = i < inventory.Count;
                it.icon.enabled = it.bloom.enabled = it.fill.enabled = it.ring.enabled = it.glow.enabled = has;
                it.dot.enabled = !has;
                it.button.interactable = has;
                it.label.text = has ? inventory.Keys[i].name : "";
                if (has) {
                    it.icon.texture = ChladniIcon.Get(inventory.Keys[i]);
                    it.bloom.texture = ChladniIcon.GetBloom(inventory.Keys[i]);
                }
            }
        }

        private void RefreshAltar() {
            var parts = new List<ChladniPattern>();
            foreach (int i in chosen)
                if (i < inventory.Count) parts.Add(inventory.Keys[i]);
            preview = parts.Count >= 2 ? KeyCombiner.Combine(parts) : null;

            ChladniPattern shown = preview ?? lastResult;
            resultIcon.enabled = resultBloom.enabled = shown != null;
            if (shown != null) {
                resultIcon.texture = ChladniIcon.Get(shown, 192);
                resultBloom.texture = ChladniIcon.GetBloom(shown, 128);
                resultName.text = Spaced(shown.name);
                resultNotes.text = KeyCombiner.NotesText(shown);
            } else {
                resultName.text = "";
                resultNotes.text = "";
            }

            if (lastResult != null && parts.Count == 0) resultHint.text = "A new resonance";
            else if (parts.Count < 2) resultHint.text = "Choose two or more resonances";
            else if (preview == null) resultHint.text = "These already sing as one";
            else resultHint.text = "";

            bool canCombine = preview != null;
            combineGroup.alpha = canCombine ? 1f : 0.25f;
            combineGroup.interactable = canCombine;
            combineGroup.blocksRaycasts = canCombine;
        }

        private void Animate(float dt) {
            fade = Mathf.MoveTowards(fade, IsOpen ? 1f : 0f, dt * 6f);
            group.alpha = fade;
            float t = fade * fade * (3f - 2f * fade);
            float s = Mathf.Lerp(0.96f, 1f, t);
            content.localScale = new Vector3(s, s, 1f);
            if (fade <= 0f) return;

            float smooth = 1f - Mathf.Exp(-12f * dt);
            for (int i = 0; i < items.Count; i++) {
                Item it = items[i];
                bool has = i < inventory.Count;
                bool isChosen = has && chosen.Contains(i);
                bool hovered = has && it.hover.Hovered;

                float scale = hovered ? 1.08f : 1f;
                float lift = isChosen ? 12f + 3f * Mathf.Sin(Time.unscaledTime * 2f + i) : 0f;
                float k = Mathf.Lerp(it.body.localScale.x, scale, smooth);
                it.body.localScale = new Vector3(k, k, 1f);
                it.body.anchoredPosition = new Vector2(0f, Mathf.Lerp(it.body.anchoredPosition.y, lift, smooth));

                if (has) {
                    Color tint = inventory.Keys[i].tint;
                    float glow = (isChosen ? 0.7f : hovered ? 0.45f : 0.25f) * (0.8f + 0.2f * Breath(2.2f, i));
                    it.glow.color = A(tint, glow);
                    it.bloom.color = A(Color.white, (isChosen ? 1f : hovered ? 0.8f : 0.55f) * (0.85f + 0.15f * Breath(2.2f, i)));
                    it.ring.color = isChosen ? A(Candle, 0.95f) : A(Warm, hovered ? 0.8f : 0.4f);
                    it.label.color = A(Warm, isChosen || hovered ? 0.95f : 0.6f);
                }
                float orb = isChosen ? 1f : 0f;
                it.orbCore.color = A(Warm, Mathf.MoveTowards(it.orbCore.color.a, orb, dt * 5f));
                it.orbGlow.color = A(Candle, it.orbCore.color.a * (0.55f + 0.35f * Breath(2.6f, i)));
            }

            // The altar breathes; it flares up when a key is made.
            flash = Mathf.MoveTowards(flash, 0f, dt * 1.2f);
            ChladniPattern shown = preview ?? lastResult;
            Color altar = shown != null ? shown.tint : Warm;
            float b = Breath(1.6f);
            resultGlow.color = A(altar, (shown != null ? 0.45f + 0.15f * b : 0.08f) + 0.6f * flash);
            resultBloom.color = A(Color.white, Mathf.Clamp01(0.8f + 0.2f * b + flash));
            resultRing.color = A(shown != null ? altar : Warm, 0.5f + 0.3f * b * (shown != null ? 1f : 0.3f));
            float ringScale = 1f + 0.02f * b + 0.12f * flash;
            resultRing.rectTransform.localScale = new Vector3(ringScale, ringScale, 1f);
            resultIcon.color = new Color(1f, 1f, 1f, preview != null ? 0.85f : 1f);
        }

        // ------------------------------------------------------------------ building

        private void Build() {
            Canvas canvas = NewCanvas("KeyPanelUI", null, sortingOrder, true);
            canvasObject = canvas.gameObject;
            Transform root = canvas.transform;

            RectTransform layer = NewRect("Overlay", root);
            Stretch(layer);
            Image dim = NewImage("Dim", layer, null, A(Night, 0.5f));
            dim.raycastTarget = true; // blocks clicks on the game
            Stretch(dim.rectTransform);
            Image vignette = NewImage("Vignette", layer, UIShapes.Vignette, A(Night, 0.8f));
            Stretch(vignette.rectTransform);
            group = layer.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            content = NewRect("Content", layer);
            Center(content, Vector2.zero, new Vector2(1200f, 660f));

            Text title = NewText("Title", content, Spaced("RESONANCES"), 34, Warm, TextAnchor.MiddleCenter);
            Center(title.rectTransform, new Vector2(0f, 280f), new Vector2(800f, 50f));
            Image line = NewImage("Line", content, UIShapes.FadeLine, A(Warm, 0.55f));
            Center(line.rectTransform, new Vector2(0f, 248f), new Vector2(320f, 2f));

            // The bag: a grid of circles on the left
            int count = inventory.Capacity;
            int cols = Mathf.Max(1, Mathf.Min(columns, count));
            int rows = Mathf.CeilToInt(count / (float)cols);
            float cell = itemSize + itemSpacing;
            var gridCenter = new Vector2(-250f, 30f);
            for (int i = 0; i < count; i++) {
                int col = i % cols, row = i / cols;
                var pos = gridCenter + new Vector2((col - (cols - 1) * 0.5f) * cell, -(row - (rows - 1) * 0.5f) * (cell + 24f));
                items.Add(NewItem(content, i, pos));
            }

            Text arrow = NewText("Arrow", content, "→", 34, A(Warm, 0.3f), TextAnchor.MiddleCenter, light: false);
            Center(arrow.rectTransform, new Vector2(115f, 60f), new Vector2(60f, 50f));

            // The altar on the right: shows what the chosen keys make
            var altar = new Vector2(340f, 60f);
            Image halo = NewImage("Halo", content, UIShapes.SoftGlow, A(Warm, 0.06f));
            Center(halo.rectTransform, altar, new Vector2(460f, 460f));
            resultGlow = NewImage("Glow", content, UIShapes.SoftGlow, Color.clear);
            Center(resultGlow.rectTransform, altar, new Vector2(380f, 380f));
            resultFill = NewImage("Fill", content, UIShapes.Circle, A(Night, 0.35f));
            Center(resultFill.rectTransform, altar, new Vector2(200f, 200f));
            resultIcon = NewRaw("Icon", content, null, Color.white);
            Center(resultIcon.rectTransform, altar, new Vector2(176f, 176f));
            resultBloom = NewBloom("IconBloom", content);
            Center(resultBloom.rectTransform, altar, new Vector2(176f, 176f));
            resultRing = NewImage("Ring", content, UIShapes.Ring, A(Warm, 0.5f));
            Center(resultRing.rectTransform, altar, new Vector2(200f, 200f));

            resultName = NewText("Name", content, "", 22, Warm, TextAnchor.MiddleCenter);
            Center(resultName.rectTransform, altar + new Vector2(0f, -132f), new Vector2(420f, 30f));
            resultNotes = NewText("Notes", content, "", 14, A(Warm, 0.55f), TextAnchor.MiddleCenter);
            Center(resultNotes.rectTransform, altar + new Vector2(0f, -160f), new Vector2(420f, 20f));
            resultHint = NewText("Hint", content, "", 16, A(Candle, 0.85f), TextAnchor.MiddleCenter);
            Center(resultHint.rectTransform, altar + new Vector2(0f, -188f), new Vector2(420f, 24f));

            RectTransform combineRoot = NewRect("CombineGroup", content);
            Center(combineRoot, altar + new Vector2(0f, -238f), new Vector2(320f, 52f));
            combineGroup = combineRoot.gameObject.AddComponent<CanvasGroup>();
            combineButton = NewOption(combineRoot, "Combine", Vector2.zero, Combine);
            NewOption(content, "Close", altar + new Vector2(0f, -290f), Close);

            Text footer = NewText("Footer", content, "click to choose            Tab   close", 13, A(Warm, 0.45f), TextAnchor.MiddleCenter);
            Center(footer.rectTransform, new Vector2(0f, -318f), new Vector2(600f, 20f));
        }

        private Item NewItem(Transform parent, int index, Vector2 position) {
            var it = new Item();
            Image hit = NewImage("Key " + (index + 1), parent, null, Color.clear); // invisible, catches the mouse
            hit.raycastTarget = true;
            it.root = hit.rectTransform;
            Center(it.root, position, new Vector2(itemSize + 20f, itemSize + 20f));

            it.body = NewRect("Body", it.root);
            Center(it.body, Vector2.zero, new Vector2(itemSize, itemSize));
            it.glow = NewImage("Glow", it.body, UIShapes.SoftGlow, Color.clear);
            Center(it.glow.rectTransform, Vector2.zero, Vector2.one * itemSize * 2f);
            it.fill = NewImage("Fill", it.body, UIShapes.Circle, A(Night, 0.35f));
            Center(it.fill.rectTransform, Vector2.zero, Vector2.one * itemSize);
            it.icon = NewRaw("Icon", it.body, null, Color.white);
            Center(it.icon.rectTransform, Vector2.zero, Vector2.one * itemSize * 0.86f);
            it.bloom = NewBloom("IconBloom", it.body);
            Center(it.bloom.rectTransform, Vector2.zero, Vector2.one * itemSize * 0.86f);
            it.ring = NewImage("Ring", it.body, UIShapes.Ring, A(Warm, 0.4f));
            Center(it.ring.rectTransform, Vector2.zero, Vector2.one * itemSize);
            it.dot = NewImage("EmptyDot", it.body, UIShapes.Circle, A(Warm, 0.3f));
            Center(it.dot.rectTransform, Vector2.zero, new Vector2(8f, 8f));

            // Orb of light above a chosen key
            it.orb = NewRect("Orb", it.body);
            Center(it.orb, new Vector2(0f, itemSize * 0.5f + 18f), new Vector2(10f, 10f));
            it.orbGlow = NewImage("Glow", it.orb, UIShapes.SoftGlow, Color.clear);
            Center(it.orbGlow.rectTransform, Vector2.zero, new Vector2(38f, 38f));
            it.orbCore = NewImage("Core", it.orb, UIShapes.Circle, A(Warm, 0f));
            Center(it.orbCore.rectTransform, Vector2.zero, new Vector2(7f, 7f));

            it.label = NewText("Name", it.root, "", 15, A(Warm, 0.6f), TextAnchor.MiddleCenter);
            Center(it.label.rectTransform, new Vector2(0f, -itemSize * 0.5f - 20f), new Vector2(itemSize + 40f, 22f));

            it.button = hit.gameObject.AddComponent<Button>();
            it.button.transition = Selectable.Transition.None;
            it.button.navigation = new Navigation { mode = Navigation.Mode.None };
            int captured = index;
            it.button.onClick.AddListener(() => Toggle(captured));
            it.hover = hit.gameObject.AddComponent<HoverFlag>();
            return it;
        }

        /// <summary>Floating text option with an orb of light beside it when hovered / selected (same as the pause menu).</summary>
        private static Button NewOption(Transform parent, string label, Vector2 position, UnityAction onClick) {
            Image hit = NewImage(label, parent, null, Color.clear);
            hit.raycastTarget = true;
            Center(hit.rectTransform, position, new Vector2(300f, 48f));

            Image back = NewImage("Glow", hit.transform, UIShapes.SoftGlow, Color.clear);
            Center(back.rectTransform, Vector2.zero, new Vector2(360f, 84f));
            Text text = NewText("Label", hit.transform, label, 24, A(Warm, 0.55f), TextAnchor.MiddleCenter);
            Center(text.rectTransform, Vector2.zero, new Vector2(300f, 36f));
            RectTransform orb = NewRect("Orb", hit.transform);
            Center(orb, Vector2.zero, new Vector2(10f, 10f));
            Image glow = NewImage("Glow", orb, UIShapes.SoftGlow, Color.clear);
            Center(glow.rectTransform, Vector2.zero, new Vector2(40f, 40f));
            Image core = NewImage("Core", orb, UIShapes.Circle, Color.clear);
            Center(core.rectTransform, Vector2.zero, new Vector2(7f, 7f));

            var button = hit.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            hit.gameObject.AddComponent<MenuOption>().Init(text, orb, glow, core, back);
            return button;
        }
    }
}

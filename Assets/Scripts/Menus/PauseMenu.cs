using FracturedFrequencies.Core;
using FracturedFrequencies.Inventory.UI;
using FracturedFrequencies.Pattern;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static FracturedFrequencies.Inventory.UI.UITheme;

namespace FracturedFrequencies.Menus {
    /// <summary>
    /// Pause menu: Esc (or P, or the pause button at the top right) pauses the game and shows
    /// Resume / Restart / Quit. Pausing goes through GameManager.Pause() / Resume() (Core), Restart reloads the scene.
    /// Created automatically when the game starts and kept across scene reloads; no scene setup needed.
    /// The UI is built in code in the shared soft, floating style (UITheme): no panel, the world dims,
    /// a breathing orb of light above the title, and the options float as text with a light beside the chosen one.
    /// </summary>
    public class PauseMenu : MonoBehaviour {
        public static PauseMenu Instance { get; private set; }
        public bool IsPaused { get; private set; }

        private const int SortingOrder = 100; // above the inventory UI (50)

        private Image orbGlow;
        private CanvasGroup overlay;
        private RectTransform panel;
        private Button resumeButton;
        private float fade;
        private CursorLockMode previousLock;
        private bool previousCursorVisible;
        private bool restarting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() {
            if (Instance != null) return;
            var go = new GameObject("[PauseMenu]");
            DontDestroyOnLoad(go);
            go.AddComponent<PauseMenu>();
        }

        private void Awake() {
            Instance = this;
            EnsureEventSystem();
            Build();
            SceneManager.sceneLoaded += OnSceneLoaded;
            MarkPlaying();
        }

        private void OnDestroy() {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
            if (IsPaused) Resume();
            MarkPlaying();
        }

        /// <summary>
        /// GameManager.Pause() only works in the Playing state, and nothing switches Boot -> Playing yet,
        /// so do it here once a scene is running.
        /// </summary>
        private static void MarkPlaying() {
            if (ServiceLocator.TryGet(out GameManager manager)
                && (manager.State == GameState.Boot || manager.State == GameState.Loading))
                manager.ChangeState(GameState.Playing);
        }

        private void Update() {
            Keyboard keyboard = Keyboard.current;
            bool panelHasEsc = Inventory.KeyInventoryPanel.EscapeConsumed; // Esc closes the inventory panel first
            if (keyboard != null && !panelHasEsc && (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame)) {
                if (IsPaused) Resume();
                else Pause();
            }

            // Fade with unscaled time, the game clock is stopped while paused.
            fade = Mathf.MoveTowards(fade, IsPaused ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            overlay.alpha = fade;
            overlay.blocksRaycasts = IsPaused;
            overlay.interactable = IsPaused;
            float t = fade * fade * (3f - 2f * fade);
            float scale = Mathf.Lerp(0.94f, 1f, t);
            panel.localScale = new Vector3(scale, scale, 1f);
            if (fade > 0f) {
                float b = Breath(1.8f);
                orbGlow.color = A(Candle, 0.55f + 0.35f * b);
                orbGlow.rectTransform.localScale = Vector3.one * (0.9f + 0.2f * b);
            }
        }

        // ------------------------------------------------------------------ actions

        public void Pause() {
            if (IsPaused || Inventory.KeyInventoryPanel.AnyOpen) return;

            if (ServiceLocator.TryGet(out GameManager manager)) {
                MarkPlaying();
                if (manager.State != GameState.Playing) return; // e.g. GameOver: nothing to pause
                manager.Pause();
            } else {
                Time.timeScale = 0f;
            }

            IsPaused = true;
            previousLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }

        public void Resume() {
            if (!IsPaused) return;

            if (ServiceLocator.TryGet(out GameManager manager)) manager.Resume();
            Time.timeScale = 1f;

            IsPaused = false;
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursorVisible;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>Fades to black (ScreenFader), then reloads the current scene, which fades back in.</summary>
        public void Restart() {
            if (ScreenFader.Instance != null) {
                if (restarting) return;
                restarting = true;
                ScreenFader.Instance.FadeOutThen(ReloadScene);
            } else {
                ReloadScene();
            }
        }

        private void ReloadScene() {
            restarting = false;
            Resume();
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        public void Quit() {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ building

        private void EnsureEventSystem() {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
            es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void Build() {
            Transform root = NewCanvas("PauseUI", transform, SortingOrder, true).transform;

            // Pause button, top right: a small ring of light with "II"
            Image hit = NewImage("PauseButton", root, UIShapes.Circle, A(Night, 0.3f));
            hit.raycastTarget = true;
            Place(hit.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-56f, -56f), new Vector2(50f, 50f));
            Image hitGlow = NewImage("Glow", hit.transform, UIShapes.SoftGlow, A(Warm, 0.18f));
            Center(hitGlow.rectTransform, Vector2.zero, new Vector2(110f, 110f));
            hitGlow.transform.SetAsFirstSibling();
            Image hitRing = NewImage("Ring", hit.transform, UIShapes.Ring, Color.white);
            Stretch(hitRing.rectTransform);
            Text bars = NewText("Icon", hit.transform, "II", 18, Warm, TextAnchor.MiddleCenter, light: false);
            Stretch(bars.rectTransform);
            Text escHint = NewText("Hint", hit.transform, "Esc", 11, A(Warm, 0.5f), TextAnchor.MiddleCenter);
            Center(escHint.rectTransform, new Vector2(0f, -40f), new Vector2(60f, 16f));
            var pauseButton = hit.gameObject.AddComponent<Button>();
            pauseButton.targetGraphic = hitRing;
            ColorBlock colors = pauseButton.colors;
            colors.normalColor = A(Warm, 0.65f);
            colors.highlightedColor = Warm;
            colors.pressedColor = Candle;
            colors.selectedColor = A(Warm, 0.65f);
            colors.fadeDuration = 0.12f;
            pauseButton.colors = colors;
            pauseButton.navigation = new Navigation { mode = Navigation.Mode.None };
            pauseButton.onClick.AddListener(Pause);

            // Overlay: the world dims into the night, darker at the edges. No panel.
            RectTransform layer = NewRect("Overlay", root);
            Stretch(layer);
            Image dim = NewImage("Dim", layer, null, A(Night, 0.42f));
            dim.raycastTarget = true; // blocks clicks on the game while paused
            Stretch(dim.rectTransform);
            Image vignette = NewImage("Vignette", layer, UIShapes.Vignette, A(Night, 0.85f));
            Stretch(vignette.rectTransform);
            overlay = layer.gameObject.AddComponent<CanvasGroup>();
            overlay.alpha = 0f;
            overlay.blocksRaycasts = false;
            overlay.interactable = false;

            panel = NewRect("Content", layer);
            Center(panel, Vector2.zero, new Vector2(600f, 600f));

            // Light above the title: a breathing orb inside a faint Chladni figure
            Image halo = NewImage("Halo", panel, UIShapes.SoftGlow, A(Warm, 0.10f));
            Center(halo.rectTransform, new Vector2(0f, 120f), new Vector2(560f, 560f));
            RawImage emblem = NewRaw("Emblem", panel, ChladniIcon.Get(new ChladniPattern("Pause", Warm, 57, 60, 64), 256), new Color(1f, 1f, 1f, 0.28f));
            Center(emblem.rectTransform, new Vector2(0f, 150f), new Vector2(230f, 230f));
            orbGlow = NewImage("OrbGlow", panel, UIShapes.SoftGlow, A(Candle, 0.8f));
            Center(orbGlow.rectTransform, new Vector2(0f, 205f), new Vector2(90f, 90f));
            Image orbCore = NewImage("Orb", panel, UIShapes.Circle, Warm);
            Center(orbCore.rectTransform, new Vector2(0f, 205f), new Vector2(9f, 9f));

            Text title = NewText("Title", panel, Spaced("PAUSED"), 40, Warm, TextAnchor.MiddleCenter);
            Center(title.rectTransform, new Vector2(0f, 128f), new Vector2(560f, 56f));
            Image line = NewImage("Line", panel, UIShapes.FadeLine, A(Warm, 0.6f));
            Center(line.rectTransform, new Vector2(0f, 92f), new Vector2(280f, 2f));

            // Options: floating text, an orb of light marks the chosen one
            resumeButton = NewOption("Resume", new Vector2(0f, 20f), Resume);
            NewOption("Restart", new Vector2(0f, -42f), Restart);
            NewOption("Quit", new Vector2(0f, -104f), Quit);

            Text footer = NewText("Footer", panel, "Esc   resume", 13, A(Warm, 0.45f), TextAnchor.MiddleCenter);
            Center(footer.rectTransform, new Vector2(0f, -186f), new Vector2(300f, 20f));
        }

        private Button NewOption(string label, Vector2 position, UnityAction onClick) {
            Image hit = NewImage(label, panel, null, Color.clear); // invisible, catches the mouse
            hit.raycastTarget = true;
            Center(hit.rectTransform, position, new Vector2(320f, 52f));

            Image back = NewImage("Glow", hit.transform, UIShapes.SoftGlow, Color.clear);
            Center(back.rectTransform, Vector2.zero, new Vector2(380f, 90f));

            Text text = NewText("Label", hit.transform, label, 26, A(Warm, 0.55f), TextAnchor.MiddleCenter);
            Center(text.rectTransform, Vector2.zero, new Vector2(320f, 40f));

            RectTransform orb = NewRect("Orb", hit.transform);
            Center(orb, Vector2.zero, new Vector2(10f, 10f));
            Image glow = NewImage("Glow", orb, UIShapes.SoftGlow, Color.clear);
            Center(glow.rectTransform, Vector2.zero, new Vector2(40f, 40f));
            Image core = NewImage("Core", orb, UIShapes.Circle, Color.clear);
            Center(core.rectTransform, Vector2.zero, new Vector2(7f, 7f));

            var button = hit.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // MenuOption does the animation
            button.onClick.AddListener(onClick);
            hit.gameObject.AddComponent<MenuOption>().Init(text, orb, glow, core, back);
            return button;
        }
    }
}

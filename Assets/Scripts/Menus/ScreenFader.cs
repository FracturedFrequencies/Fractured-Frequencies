using System;
using System.Collections;
using FracturedFrequencies.Inventory.UI; // ChladniIcon
using FracturedFrequencies.Pattern;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static FracturedFrequencies.Inventory.UI.UITheme;

namespace FracturedFrequencies.Menus {
    /// <summary>
    /// Black screen fades:
    /// - game start: black with the game title, then the title fades and the scene fades in;
    /// - every later scene load (e.g. Restart): the scene fades in from black;
    /// - FadeOutThen(action): fade to black, then run the action (used by Restart before reloading).
    /// Created automatically before the first scene loads and kept across scene loads. Uses unscaled time.
    /// </summary>
    public class ScreenFader : MonoBehaviour {
        public static ScreenFader Instance { get; private set; }
        public bool IsFading => routine != null;

        [SerializeField] private string title = "FRACTURED FREQUENCIES";
        [SerializeField] private float introTitleIn = 0.6f;
        [SerializeField] private float introHold = 0.9f;
        [SerializeField] private float introFadeIn = 1.4f;
        [SerializeField] private float loadFadeIn = 0.8f;
        [SerializeField] private float fadeOut = 0.45f;

        private const int SortingOrder = 200; // above pause menu (100) and inventory UI (50)
        private static readonly Color Black = new Color(0.03f, 0.035f, 0.08f, 1f); // deep night blue, not pure black

        private CanvasGroup screen;   // the black layer
        private CanvasGroup titleGroup;
        private Image orbGlow;
        private Coroutine routine;
        private bool introRunning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create() {
            if (Instance != null) return;
            var go = new GameObject("[ScreenFader]");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenFader>();
        }

        private void Awake() {
            Instance = this;
            Build();
            SceneManager.sceneLoaded += OnSceneLoaded;
            routine = StartCoroutine(Intro());
        }

        private void OnDestroy() {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
            if (introRunning) return; // the first scene is handled by the intro
            Run(Fade(0f, loadFadeIn, null));
        }

        /// <summary>Fade to black, then run the action (e.g. load a scene). The next scene load fades back in.</summary>
        public void FadeOutThen(Action action) {
            Run(Fade(1f, fadeOut, action));
        }

        private void Run(IEnumerator next) {
            if (routine != null) StopCoroutine(routine);
            introRunning = false;
            titleGroup.alpha = 0f;
            routine = StartCoroutine(next);
        }

        private IEnumerator Intro() {
            introRunning = true;
            screen.alpha = 1f;
            screen.blocksRaycasts = true;
            titleGroup.alpha = 0f;

            yield return Tween(introTitleIn, t => titleGroup.alpha = t);
            yield return new WaitForSecondsRealtime(introHold);
            yield return Tween(introFadeIn, t => {
                titleGroup.alpha = 1f - Mathf.Clamp01(t * 2f); // title goes first
                screen.alpha = 1f - t;
            });

            screen.blocksRaycasts = false;
            introRunning = false;
            routine = null;
        }

        private IEnumerator Fade(float target, float duration, Action then) {
            float start = screen.alpha;
            screen.blocksRaycasts = true;
            yield return Tween(duration, t => screen.alpha = Mathf.Lerp(start, target, t));
            screen.alpha = target;
            screen.blocksRaycasts = target > 0.5f;
            routine = null;
            then?.Invoke();
        }

        /// <summary>Calls step(t) with a smoothed t from 0 to 1 over the duration (unscaled time).</summary>
        private static IEnumerator Tween(float duration, Action<float> step) {
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime) {
                float t = time / duration;
                step(t * t * (3f - 2f * t));
                yield return null;
            }
            step(1f);
        }

        private void Update() {
            // The orb above the title breathes while the title is visible.
            if (titleGroup == null || titleGroup.alpha <= 0f) return;
            float b = Breath(1.6f);
            orbGlow.color = A(Candle, 0.55f + 0.35f * b);
            orbGlow.rectTransform.localScale = Vector3.one * (0.85f + 0.25f * b);
        }

        // ------------------------------------------------------------------ building

        private void Build() {
            Transform root = NewCanvas("FaderUI", transform, SortingOrder, true).transform;

            Image black = NewImage("Night", root, null, Black);
            black.raycastTarget = true;
            Stretch(black.rectTransform);
            screen = black.gameObject.AddComponent<CanvasGroup>();

            RectTransform titleRoot = NewRect("Title", black.transform);
            Stretch(titleRoot);
            titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
            titleGroup.blocksRaycasts = false;

            Image halo = NewImage("Halo", titleRoot, UIShapes.SoftGlow, A(Warm, 0.07f));
            Center(halo.rectTransform, new Vector2(0f, 60f), new Vector2(900f, 900f));
            RawImage emblem = NewRaw("Emblem", titleRoot, ChladniIcon.Get(new ChladniPattern("Title", Warm, 57, 60, 64), 256), new Color(1f, 1f, 1f, 0.12f));
            Center(emblem.rectTransform, new Vector2(0f, 40f), new Vector2(360f, 360f));

            orbGlow = NewImage("OrbGlow", titleRoot, UIShapes.SoftGlow, A(Candle, 0.8f));
            Center(orbGlow.rectTransform, new Vector2(0f, 120f), new Vector2(130f, 130f));
            Image orb = NewImage("Orb", titleRoot, UIShapes.Circle, Warm);
            Center(orb.rectTransform, new Vector2(0f, 120f), new Vector2(11f, 11f));

            Text text = NewText("Text", titleRoot, Spaced(title), 38, Warm, TextAnchor.MiddleCenter);
            Center(text.rectTransform, new Vector2(0f, 20f), new Vector2(1400f, 60f));

            Image line = NewImage("Line", titleRoot, UIShapes.FadeLine, A(Warm, 0.55f));
            Center(line.rectTransform, new Vector2(0f, -22f), new Vector2(340f, 2f));
        }
    }
}

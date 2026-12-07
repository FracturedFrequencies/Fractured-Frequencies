using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static FracturedFrequencies.Inventory.UI.UITheme;

namespace FracturedFrequencies.Menus {
    /// <summary>
    /// Animation for one floating text option in a menu: when selected (keyboard) or hovered (mouse),
    /// the text brightens, a small light orb appears beside it and a soft glow fades in behind it.
    /// Hovering also selects it, so mouse and keyboard always agree. Added in code by PauseMenu.
    /// </summary>
    [AddComponentMenu("")]
    public class MenuOption : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler {
        private Text label;
        private RectTransform orb;
        private Image orbGlow, orbCore, backGlow;
        private bool active;
        private float amount;

        public void Init(Text label, RectTransform orb, Image orbGlow, Image orbCore, Image backGlow) {
            this.label = label;
            this.orb = orb;
            this.orbGlow = orbGlow;
            this.orbCore = orbCore;
            this.backGlow = backGlow;
            Apply();
        }

        public void OnSelect(BaseEventData eventData) => active = true;
        public void OnDeselect(BaseEventData eventData) => active = false;

        public void OnPointerEnter(PointerEventData eventData) {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        private void OnDisable() {
            active = false;
            amount = 0f;
            Apply();
        }

        private void Update() {
            amount = Mathf.MoveTowards(amount, active ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            Apply();
        }

        private void Apply() {
            if (label == null) return;
            float t = amount * amount * (3f - 2f * amount);
            float breath = Breath(2.4f);

            label.color = A(Warm, Mathf.Lerp(0.55f, 1f, t));
            float s = Mathf.Lerp(1f, 1.06f, t);
            label.rectTransform.localScale = new Vector3(s, s, 1f);

            // The orb sits just left of the text and drifts in from further left.
            float left = -label.preferredWidth * 0.5f * s - 24f - 10f * (1f - t);
            orb.anchoredPosition = new Vector2(left, 0f);
            orbGlow.color = A(Candle, t * (0.55f + 0.3f * breath));
            orbCore.color = A(Warm, t);
            backGlow.color = A(Warm, t * 0.10f);
        }
    }
}

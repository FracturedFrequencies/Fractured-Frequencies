using UnityEngine;
using UnityEngine.EventSystems;

namespace FracturedFrequencies.Inventory.UI {
    /// <summary>Remembers whether the mouse is over this UI element. Added in code.</summary>
    [AddComponentMenu("")]
    public class HoverFlag : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
        public bool Hovered { get; private set; }
        public void OnPointerEnter(PointerEventData eventData) => Hovered = true;
        public void OnPointerExit(PointerEventData eventData) => Hovered = false;
        private void OnDisable() => Hovered = false;
    }
}

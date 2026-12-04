using UnityEngine;
using UnityEngine.EventSystems;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Every kit button shrinks to 0.9 over 0.2 s while pressed and grows back on release (D1d, Q2 OWNER 2026-12-04;
    /// Strike Force's UIButtonTouchScaler). Only the look: the touch area is the layout rect and stays put.
    /// </summary>
    public sealed class PressShrink : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float Pressed = 0.9f, Seconds = 0.2f;
        float target = 1;

        public void OnPointerDown(PointerEventData e) => target = Pressed;
        public void OnPointerUp(PointerEventData e) => target = 1;
        public void OnPointerExit(PointerEventData e) => target = 1;
        void OnDisable() { target = 1; transform.localScale = Vector3.one; }

        void Update()
        {
            var s = Mathf.MoveTowards(transform.localScale.x, target, (1 - Pressed) / Seconds * Time.unscaledDeltaTime);
            transform.localScale = new Vector3(s, s, 1);
        }
    }
}

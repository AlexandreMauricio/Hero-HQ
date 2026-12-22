using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Every kit button shrinks to 0.9 over 0.2 s while pressed and grows back on release (D1d, Q2 OWNER 2026-12-04;
    /// Strike Force's UIButtonTouchScaler). Only the look: the touch area is the layout rect and stays put.
    /// The inked buttons also get <see cref="Dark"/> of their brightness (01 Vision <i>Ink look</i>, step 5).
    /// </summary>
    public sealed class PressShrink : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float Pressed = 0.9f, Seconds = 0.2f, Dark = 0.86f;
        /// <summary>Also darkens every picture and word in it while pressed.</summary>
        public bool Darkens;
        float target = 1;

        public void OnPointerDown(PointerEventData e) => target = Pressed;
        public void OnPointerUp(PointerEventData e) => target = 1;
        public void OnPointerExit(PointerEventData e) => target = 1;
        void OnDisable() { target = 1; Look(1); }

        /// <summary>The button at this scale, <see cref="Pressed"/> to 1. Public so a test or a still can hold it down.</summary>
        public void Look(float scale)
        {
            transform.localScale = new Vector3(scale, scale, 1);
            if (!Darkens) return;
            var light = Mathf.Lerp(Dark, 1, Mathf.InverseLerp(Pressed, 1, scale));
            foreach (var graphic in GetComponentsInChildren<Graphic>()) graphic.canvasRenderer.SetColor(new Color(light, light, light, 1));
        }

        void Update()
        {
            var s = Mathf.MoveTowards(transform.localScale.x, target, (1 - Pressed) / Seconds * Time.unscaledDeltaTime);
            if (s != transform.localScale.x) Look(s);
        }
    }
}

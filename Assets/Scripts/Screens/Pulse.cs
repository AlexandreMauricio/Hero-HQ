using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// A gentle 1 s pulse (D1e, 02 GDD 17.3.1 *ULT ready*): the graphic's alpha breathes between <see cref="Low"/> and full,
    /// and, with <see cref="Turn"/> on, the object also turns slowly (the ready Ultimate button). Only the look.
    /// </summary>
    public sealed class Pulse : MonoBehaviour
    {
        public const float Seconds = 1, DegreesPerSecond = 30;
        /// <summary>The alpha at the pulse's lowest (17.15's floor ring breathes less).</summary>
        public float Low = 0.35f;
        public bool Turn;
        Graphic graphic;
        float t;

        void Awake() => graphic = GetComponent<Graphic>();

        void OnDisable()
        {
            t = 0;
            transform.localRotation = Quaternion.identity;
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (graphic != null)
            {
                var c = graphic.color;
                c.a = Mathf.Lerp(Low, 1, 0.5f + 0.5f * Mathf.Cos(t * 2 * Mathf.PI / Seconds));
                graphic.color = c;
            }
            if (Turn) transform.localRotation = Quaternion.Euler(0, 0, -t * DegreesPerSecond);
        }
    }
}

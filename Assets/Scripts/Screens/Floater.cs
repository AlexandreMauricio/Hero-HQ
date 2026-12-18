using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// A short-lived thing on screen (a floating number, the banner, the off-look flash): it lives for
    /// <see cref="seconds"/>, drifts up by <see cref="rise"/> reference pixels while it does, fades out if
    /// <see cref="fade"/> is on, then destroys itself. A MonoBehaviour (a C# script Unity runs on an object each frame:
    /// see the Glossary) because something has to count the time; everything else on the screen is plain C#.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class Floater : MonoBehaviour
    {
        public float seconds = 1f;
        public float rise;
        public bool fade = true;
        /// <summary>B93: the share of its life a fading float stays at full strength.</summary>
        public const float FadeFrom = 0.75f;

        float age;
        Vector2 start;
        RectTransform rect;
        CanvasGroup group;

        void Update()
        {
            if (rect == null)
            {
                rect = (RectTransform)transform;
                group = GetComponent<CanvasGroup>();
                start = rect.anchoredPosition;
            }
            age += Time.deltaTime;
            var t = seconds > 0 ? Mathf.Clamp01(age / seconds) : 1;
            rect.anchoredPosition = start + new Vector2(0, rise * t);
            // B93: fully readable for the first FadeFrom of its life, then gone quickly (a long slow fade left a smeared ghost).
            if (fade) group.alpha = t < FadeFrom ? 1 : 1 - (t - FadeFrom) / (1 - FadeFrom);
            if (age >= seconds) Destroy(gameObject);
        }
    }
}

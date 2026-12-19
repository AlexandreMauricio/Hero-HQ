using System;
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
        /// <summary>B93: end by shrinking away, fully opaque, instead of fading (for lettered floats with an ink edge).</summary>
        public bool shrink;
        /// <summary>B93: the share of its life a fading float stays whole; after it, the float shrinks away fully opaque.</summary>
        public const float FadeFrom = 0.85f;

        /// <summary>B100: how far what it floats over has moved from its place this frame; null for something that stays put.</summary>
        public Func<Vector2> Carry;

        float age;
        Vector2 start;
        Vector3 size;
        RectTransform rect;
        CanvasGroup group;

        void LateUpdate() => Advance(Time.deltaTime);   // late: the hero it goes with has already moved this frame

        /// <summary>Ends within <paramref name="left"/> seconds from now, sooner if its life is nearly over (B109).</summary>
        public void EndIn(float left) => seconds = Mathf.Min(seconds, age + left);

        /// <summary>Lets <paramref name="passed"/> seconds of game time pass.</summary>
        public void Advance(float passed)
        {
            if (rect == null)
            {
                rect = (RectTransform)transform;
                group = GetComponent<CanvasGroup>();
                start = rect.anchoredPosition;
                size = rect.localScale;
            }
            age += passed;
            var t = seconds > 0 ? Mathf.Clamp01(age / seconds) : 1;
            rect.anchoredPosition = start + new Vector2(0, rise * t) + (Carry != null ? Carry() : Vector2.zero);
            // B93 (card 88): never half see-through. A lettered float is its text plus eight ink copies (InkEdge); at part
            // alpha every copy shows through the others, the smeared ghost QA saw. So it stays whole, then shrinks away.
            var end = t < FadeFrom ? 1 : 1 - (t - FadeFrom) / (1 - FadeFrom);
            if (shrink) rect.localScale = size * end;
            else if (fade) group.alpha = end;
            if (age >= seconds) Destroy(gameObject);
        }
    }
}

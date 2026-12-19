using System;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The Ultimate button's fill burst (UI Kit 93.5, OWNER 2026-12-19): the rail is away while charge is gained, so the first
    /// time it comes back for a hero who has filled up, the button starts at the charge last shown, fills, flashes pale gold,
    /// sends out one thin ring and settles. Only the look: taps work all through, and any redraw of the buttons ends it.
    /// </summary>
    public sealed class UltBurst : MonoBehaviour
    {
        public const float FillSeconds = 0.25f, Seconds = 0.5f;
        /// <summary>The ring's way out, in px across, and how big the tag pops at the flash.</summary>
        public const float RingFrom = 190, RingTo = 256, TagPop = 1.14f;

        public Image Flash, Ring;
        public RectTransform Tag;
        /// <summary>Draws the charging button at a charge of 0–1; draws the ready button.</summary>
        public Action<float> DrawCharge;
        public Action DrawReady;
        /// <summary>The fill starts, its wait for the rail over: the charge sound plays with it (93.5).</summary>
        public Action Started;

        float from, age;
        bool full;

        public bool Playing => enabled;

        /// <summary>Starts from a charge of 0–1, after <paramref name="wait"/> seconds at it (the rail's slide).</summary>
        public void Play(float from, float wait)
        {
            this.from = from;
            age = -wait;
            full = false;
            enabled = true;
            DrawCharge(from);
        }

        /// <summary>Ends now; the button is drawn by whoever stopped it.</summary>
        public void Stop()
        {
            enabled = false;
            Flash.gameObject.SetActive(false);
            Ring.gameObject.SetActive(false);
            Tag.localScale = Vector3.one;
        }

        void Update() => Advance(Time.deltaTime);

        public void Advance(float passed)
        {
            if (!enabled) return;
            if (age < 0 && age + passed >= 0) Started?.Invoke();
            age += passed;
            if (age < FillSeconds)
            {
                DrawCharge(Mathf.Lerp(from, 1, Mathf.Clamp01(age / FillSeconds)));
                return;
            }
            if (!full)
            {
                full = true;
                DrawReady();
                Flash.gameObject.SetActive(true);
                Ring.gameObject.SetActive(true);
            }
            var t = Mathf.Clamp01((age - FillSeconds) / (Seconds - FillSeconds));
            var left = (1 - t) * (1 - t);
            Flash.color = new Color(1, 0.99f, 0.92f, 0.85f * left);
            Ring.color = new Color(1, 0.94f, 0.7f, 1 - t);
            Ring.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(RingFrom, RingTo, 1 - left);
            Tag.localScale = Vector3.one * Mathf.Lerp(1, TagPop, left);
            if (t >= 1) Stop();
        }
    }
}

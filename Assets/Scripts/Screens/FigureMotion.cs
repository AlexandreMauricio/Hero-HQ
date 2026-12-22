using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The battle moments of 01 Vision <i>Battle animation</i> (OWNER 2026-12-17, approach A): the one still picture per hero
    /// moved by code, no new art. It sits on a figure's box (<see cref="HeroFigure.Root"/>, its pivot on the feet) and does
    /// the parts that change the picture's shape and colour:
    /// <list type="bullet">
    /// <item><b>Idle breathe</b>: a slow, small squash from the feet (taller and a hair narrower, then back), every standing hero,
    /// each at its own phase so the team doesn't breathe in step.</item>
    /// <item><b>Hit flash</b>: a hot red copy of the hero's shape over it, bright at once and fading.</item>
    /// <item><b>Ultimate wind-up</b>: a crouch (shorter and wider) with a gold glow over the shape, before the cut-in.</item>
    /// </list>
    /// The lunge and the recoil slide the whole hero (ring, plate, marks too) and are the <see cref="Mover.Nudge"/> of each
    /// part (<see cref="HeroFigure.Lunge"/>, <see cref="HeroFigure.Hit"/>). It counts <c>Time.deltaTime</c>, so a pause or a
    /// faster game clock (<c>Time.timeScale</c>) changes it with the rest of the fight. <see cref="Advance"/> is public so a
    /// test can move time without a frame.
    /// </summary>
    public sealed class FigureMotion : MonoBehaviour
    {
        /// <summary>The starting values (02 GDD tuning, tuned by feel); <see cref="Tune"/> reads them from tuning.json.</summary>
        public sealed class Timing
        {
            public float BreatheSeconds = 2.4f, BreatheSquash = 0.015f;
            public float LungeSeconds = 0.5f, LungePixels = 80, LungeOutShare = 0.35f;
            public float HitSeconds = 0.3f, RecoilPixels = 16, FlashAlpha = 0.7f;
            public float WindUpSeconds = 0.3f, WindUpCrouch = 0.1f, WindUpGlow = 0.2f;

            /// <summary>The <c>anim_*</c> names of tuning.json over these defaults (a missing name keeps its default).</summary>
            public static Timing From(IReadOnlyDictionary<string, double> tuning)
            {
                var t = new Timing();
                if (tuning == null) return t;
                float Get(string name, float fallback) => tuning.TryGetValue(name, out var v) ? (float)v : fallback;
                t.BreatheSeconds = Get("anim_breathe_seconds", t.BreatheSeconds);
                t.BreatheSquash = Get("anim_breathe_squash", t.BreatheSquash);
                t.LungeSeconds = Get("anim_lunge_seconds", t.LungeSeconds);
                t.LungePixels = Get("anim_lunge_pixels", t.LungePixels);
                t.LungeOutShare = Get("anim_lunge_out_share", t.LungeOutShare);
                t.HitSeconds = Get("anim_hit_seconds", t.HitSeconds);
                t.RecoilPixels = Get("anim_recoil_pixels", t.RecoilPixels);
                t.WindUpSeconds = Get("anim_windup_seconds", t.WindUpSeconds);
                t.WindUpCrouch = Get("anim_windup_crouch", t.WindUpCrouch);
                return t;
            }

            /// <summary>When the lunge reaches the enemy: the hit is shown from here.</summary>
            public float LungeReach => LungeSeconds * LungeOutShare;
        }

        /// <summary>The timings every figure uses; the battle screen sets them from tuning.json at the fight's start.</summary>
        public static Timing Tune = new Timing();

        RectTransform rect;
        Image overlay;           // the hero's shape in one colour, over it: white for the flash, gold for the wind-up
        float age, phase;
        float flashAge = -1, windUpAge = -1;
        static readonly Color WindUpGold = new Color32(0xFF, 0xD2, 0x4A, 0xFF);
        // The hit flash: a hot pale red, not white; white on the pale floor read as the hero fading out (card 84 round 1).
        public static readonly Color HitRed = new Color32(0xFF, 0x6E, 0x64, 0xFF);

        /// <summary>Sets the box up: the overlay copies <paramref name="shape"/> (the picture, or the placeholder's box).</summary>
        /// <param name="bending">This figure's own materials when it breathes by bending its drawing (card 111), else null.</param>
        public void Setup(Image overlayImage, float phaseSeconds, Material[] bending = null)
        {
            this.bending = bending;
            rect = (RectTransform)transform;
            overlay = overlayImage;
            overlay.raycastTarget = false;
            overlay.enabled = false;
            phase = phaseSeconds;
        }

        Material[] bending;
        /// <summary>The drawing on show is the one that breathes; the quick moves' drawings are held still.</summary>
        public bool Bends = true;
        static readonly int Rise = Shader.PropertyToID("_Rise"), Sway = Shader.PropertyToID("_Sway");

        // The breath of a hero with drawings: the picture itself bends (FigureLook.shader), the boots stay still. In px of the
        // drawing, from the approved mock-up: the chest rises 4, and the braid, the coat's back and its front swing a little late.
        void Bend(float breath)
        {
            float At(float lag) => Bends ? Mathf.Sin(2 * Mathf.PI * (breath - lag)) : 0;
            var sway = new Vector4(1.2f * At(0.08f), 6.7f * At(0.22f), 5.9f * At(0.28f), 4.4f * At(0.34f));
            foreach (var material in bending)
            {
                material.SetFloat(Rise, 4.1f * At(0));
                material.SetVector(Sway, sway);
            }
        }

        void OnDestroy()
        {
            if (bending == null) return;
            foreach (var material in bending)
                if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
        }

        /// <summary>The red flash of a hit, starting now.</summary>
        public void Flash() => flashAge = 0;

        /// <summary>The Ultimate's wind-up (crouch and glow), starting now; it lets go by itself when the lunge starts.</summary>
        public void WindUp() => windUpAge = 0;

        /// <summary>Ends the wind-up's crouch at once (the lunge springs out of it).</summary>
        public void Release() => windUpAge = -1;

        /// <summary>The wind-up is showing.</summary>
        public bool WindingUp => windUpAge >= 0;

        void Update() => Advance(Time.deltaTime);

        public void Advance(float seconds)
        {
            var t = Tune;
            age += seconds;

            // Breathe: up to BreatheSquash taller, half that narrower, a sine over BreatheSeconds.
            var breath = t.BreatheSeconds > 0 ? (age + phase) / t.BreatheSeconds : 0;
            var squash = bending == null ? t.BreatheSquash * Mathf.Sin(2 * Mathf.PI * breath) : 0;
            if (bending != null) Bend(breath);
            var sy = 1 + squash;
            var sx = 1 - squash * 0.5f;

            var glow = 0f;
            if (windUpAge >= 0)
            {
                windUpAge += seconds;
                // eased in over the wind-up, then held until the lunge releases it
                var k = Mover.Ease(t.WindUpSeconds > 0 ? windUpAge / t.WindUpSeconds : 1);
                if (bending == null)   // the wind-up drawing has its own crouch
                {
                    sy *= 1 - t.WindUpCrouch * k;
                    sx *= 1 + t.WindUpCrouch * 0.5f * k;
                }
                glow = t.WindUpGlow * k;
            }
            rect.localScale = new Vector3(sx, sy, 1);

            var flash = 0f;
            if (flashAge >= 0)
            {
                flashAge += seconds;
                var k = t.HitSeconds > 0 ? flashAge / t.HitSeconds : 1;
                if (k >= 1) flashAge = -1;
                else flash = t.FlashAlpha * (1 - k) * (1 - k);
            }

            if (overlay == null) return;
            var colour = flash >= glow ? HitRed : WindUpGold;
            colour.a = Mathf.Max(flash, glow);
            overlay.color = colour;
            overlay.enabled = colour.a > 0.01f;
        }
    }
}

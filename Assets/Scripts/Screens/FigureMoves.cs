using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The quick moves of a hero who has drawings for them (01 Vision <i>Battle animation</i>, OWNER 2026-12-21; card 111): a few
    /// drawings each, held and swapped, choppy on purpose. A move is a list of <see cref="Step"/>s; this plays them on the game
    /// clock and tells the figure which drawing to show and where. Between moves the hero stands on the <c>ready</c> drawing,
    /// which <see cref="FigureMotion"/> bends smoothly.
    ///
    /// Only the drawing travels. The figure's box, floor disc, plate and touch shape stay on the hero's square all through.
    /// The timings are the approved mock-ups' (the GIFs <i>Thordis Inked …</i> in the vault), places in px of a figure 330 tall.
    /// </summary>
    public sealed class FigureMoves : MonoBehaviour
    {
        /// <summary>The drawing a hero stands on; a hero has moves when this one exists.</summary>
        public const string Ready = "ready";

        /// <summary>One held drawing.</summary>
        public readonly struct Step
        {
            public Step(string drawing, float x, float seconds, float way = 0, bool trail = false, bool lands = false,
                        float hook = -1, float loose = 0, bool pulls = false, bool fades = false)
            {
                Drawing = drawing; X = x; Seconds = seconds; Way = way; Trail = trail; Lands = lands; Hook = hook; Loose = loose; Pulls = pulls; Fades = fades;
            }

            public string Drawing { get; }
            /// <summary>How far in front of its own square (behind it when negative), for a figure 330 tall.</summary>
            public float X { get; }
            public float Seconds { get; }
            /// <summary>The share of the way to the target: 0 at home, 1 beside it.</summary>
            public float Way { get; }
            /// <summary>A faint copy of the drawing before it, half-way behind: speed.</summary>
            public bool Trail { get; }
            /// <summary>The blow lands as this step starts: the fight's hit is shown from here.</summary>
            public bool Lands { get; }
            /// <summary>Where the thrown anchor is, from the hand (0) to the target, or where it drops (1); below 0 there is none.</summary>
            public float Hook { get; }
            /// <summary>How loose its chain hangs, 0 (tight) to 1.</summary>
            public float Loose { get; }
            /// <summary>The target is jerked toward the thrower as this step starts.</summary>
            public bool Pulls { get; }
            /// <summary>The drawing fades out over this step.</summary>
            public bool Fades { get; }
        }

        public static readonly Step[] WindUp = { new Step("windup", -14, 0.06f), new Step("windup", -24, float.PositiveInfinity) };

        /// <summary>Wind-up, strike at the target, follow-through, home. 0.52 s from leaving to back in place (01 Vision: about 0.5).</summary>
        public static readonly Step[] Attack =
        {
            new Step("windup", -14, 0.06f), new Step("windup", -24, 0.17f),
            new Step("strike", 0, 0.04f, 0.47f, trail: true), new Step("strike", 0, 0.05f, 0.96f, trail: true, lands: true), new Step("strike", 0, 0.14f, 1),
            new Step("follow", 0, 0.19f, 1),
            new Step(Ready, 0, 0.05f, 0.64f, trail: true), new Step(Ready, 0, 0.05f, 0.21f),
        };
        /// <summary>Where the strike starts in <see cref="Attack"/>: an Ultimate has already wound up before its cut-in.</summary>
        const int StrikeStep = 2;

        /// <summary>The anchor thrown on its chain, the target dragged, the anchor caught.</summary>
        public static readonly Step[] Throw =
        {
            new Step("spin", -8, 0.07f), new Step("spin", -14, 0.07f), new Step("spin", -10, 0.2f),
            new Step("throw", 24, 0.04f, hook: 0.35f), new Step("throw", 24, 0.04f, hook: 0.75f),
            new Step("throw", 26, 0.21f, hook: 1, lands: true),
            new Step("pull", -2, 0.07f, hook: 1, pulls: true), new Step("pull", -8, 0.06f, hook: 1), new Step("pull", -12, 0.23f, hook: 1),
            new Step("pull", -12, 0.04f, hook: 0.62f), new Step("pull", -12, 0.04f, hook: 0.2f),
            new Step("catch", 0, 0.4f),
        };
        /// <summary>The same throw dodged (B126): the anchor drops to the floor between the teams and comes straight back on a loose chain.</summary>
        public static readonly Step[] ThrowShort =
        {
            Throw[0], Throw[1], Throw[2],
            new Step("throw", 24, 0.04f, hook: 0.45f), new Step("throw", 24, 0.04f, hook: 0.85f, loose: 0.3f),
            new Step("throw", 26, 0.24f, hook: 1, loose: 1, lands: true),
            new Step("pull", -2, 0.05f, hook: 0.8f, loose: 0.9f), new Step("pull", -8, 0.05f, hook: 0.5f, loose: 0.7f), new Step("pull", -8, 0.05f, hook: 0.22f, loose: 0.4f),
            new Step("catch", 0, 0.3f),
        };

        public static readonly Step[] Hit =
        {
            new Step("hit1", -14, 0.04f), new Step("hit1", -30, 0.05f), new Step("hit1", -40, 0.13f),
            new Step("hit2", -62, 0.05f), new Step("hit2", -74, 0.05f), new Step("hit2", -78, 0.24f),
            new Step(Ready, -40, 0.05f, trail: true), new Step(Ready, -12, 0.05f),
        };

        public static readonly Step[] Dodge =
        {
            new Step("dodge1", -36, 0.04f, trail: true), new Step("dodge1", -70, 0.05f, trail: true), new Step("dodge1", -78, 0.23f),
            new Step("dodge2", -42, 0.07f), new Step("dodge2", -26, 0.17f), new Step(Ready, -10, 0.05f),
        };

        /// <summary>Knocked out: she falls, lies there a moment and fades, so the square ends empty as for every hero (OWNER 2026-12-03).</summary>
        public static readonly Step[] Fall =
        {
            new Step("fall", -50, 0.06f, trail: true), new Step("fall", -62, 0.17f), new Step("down", -70, 0.6f), new Step("down", -70, 0.3f, fades: true),
        };

        public static readonly Step[] Win = { new Step("win1", 0, 0.42f), new Step("win2", 4, float.PositiveInfinity) };
        /// <summary>How long the battle stays on screen for the win before the result comes up.</summary>
        public const float WinSeconds = 1.4f;

        HeroFigure figure;
        Step[] steps;
        int at;
        float age;

        /// <summary>A move with an end is still going (a held wind-up or win is not waited for).</summary>
        public bool Playing => steps != null && !float.IsPositiveInfinity(steps[steps.Length - 1].Seconds);
        /// <summary>The step on show, or null while the hero stands ready.</summary>
        public Step? Now => steps == null ? (Step?)null : steps[at];

        public void Setup(HeroFigure owner) => figure = owner;

        /// <summary>Starts a move over whatever was playing; returns the seconds until its blow lands (0: it has none).</summary>
        public float Play(Step[] move, bool woundUp = false)
        {
            steps = move;
            at = woundUp ? StrikeStep : 0;
            age = 0;
            Show();
            var until = 0f;
            for (var i = at; i < move.Length; i++)
            {
                if (move[i].Lands) return until;
                until += move[i].Seconds;
            }
            return 0;
        }

        /// <summary>Back to the ready drawing at once.</summary>
        public void Rest()
        {
            steps = null;
            figure.ShowReady();
        }

        void Show() => figure.ShowStep(steps[at], steps[at].Trail && at > 0 ? steps[at - 1] : new Step(Ready, 0, 0));

        void Update() => Advance(Time.deltaTime);

        /// <summary>Lets <paramref name="seconds"/> of game time pass. Public so a test can move time without a frame.</summary>
        public void Advance(float seconds)
        {
            if (steps == null) return;
            age += seconds;
            while (age >= steps[at].Seconds)
            {
                age -= steps[at].Seconds;
                if (++at == steps.Length) { Rest(); return; }
                Show();
            }
            figure.FollowStep(steps[at], age / steps[at].Seconds);
        }
    }
}

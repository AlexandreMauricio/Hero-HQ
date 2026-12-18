using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using NUnit.Framework;
using UnityEngine;
using static HeroHQ.Tests.TestFights;

namespace HeroHQ.Tests
{
    // Card 84: the battle moments of 01 Vision "Battle animation" (OWNER 2026-12-17). Time is moved by hand (Advance), no frames.
    public class FigureMotionTests
    {
        GameObject root;
        BattleView view;
        Fight fight;

        [SetUp]
        public void Build()
        {
            FigureMotion.Tune = new FigureMotion.Timing();
            root = new GameObject("FigureMotionTests");
            view = new BattleView();
            view.Build(root.transform);
            fight = NewFight(new[] { ("p0", 100), ("p1", 120), ("p2", 90), ("p3", 80), ("p4", 70) },
                             new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) });
            view.ShowFight(fight, fight.Data.Board);
        }

        [TearDown]
        public void Clear() => Object.DestroyImmediate(root);

        static void Pass(HeroFigure f, float seconds, float step = 0.02f)
        {
            for (var t = 0f; t < seconds; t += step)
            {
                f.Motion.Advance(step);
                foreach (var part in new[] { f.Root, f.Ground, f.Marks, f.PlateRoot })
                    if (part.TryGetComponent<Mover>(out var m)) m.Advance(step);
            }
        }

        [Test]
        public void TheTimingsComeFromTuningJson_AndTheGivenStartingValues()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            var data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                     Read("tuning.json"), Read("teams.json"), Read("board.json"));
            var t = FigureMotion.Timing.From(data.Tuning);
            Assert.AreEqual(0.5f, t.LungeSeconds, 1e-4, "about 0.5 s from lunge to back in place");
            Assert.AreEqual(0.3f, t.WindUpSeconds, 1e-4, "about 0.3 s wind-up");
            Assert.AreEqual(80, t.LungePixels, 1e-4);
            Assert.AreEqual(0.5f, FigureMotion.Timing.From(new Dictionary<string, double>()).LungeSeconds, 1e-4, "a missing name keeps its default");
        }

        [Test]
        public void EveryStandingHeroBreathes_FromTheFeet_NotInStep()
        {
            var scales = new List<float>();
            foreach (var f in view.Figures.Values)
            {
                Pass(f, 0.5f);
                Assert.AreNotEqual(1f, f.Root.localScale.y, "breathing");
                Assert.AreEqual(0f, f.Root.pivot.y, "squashed from the feet");
                scales.Add(f.Root.localScale.y);
            }
            Assert.Greater(scales.Distinct().Count(), 1, "the team doesn't breathe in step");
        }

        [Test]
        public void ALunge_GoesTowardTheMiddle_WithRingAndPlate_AndIsBackInHalfASecond()
        {
            foreach (var f in new[] { view.Figures[fight.Players[0]], view.Figures[fight.Enemies[0]] })
            {
                var toward = f.Who.Side == Side.Player ? 1 : -1;
                var root0 = f.Root.anchoredPosition; var plate0 = f.PlateRoot.anchoredPosition; var ring0 = f.Ground.anchoredPosition;
                f.Lunge();
                Pass(f, FigureMotion.Tune.LungeReach);
                var moved = f.Root.anchoredPosition - root0;
                Assert.Greater(moved.x * toward, 50, "out toward the middle at the reach");
                Assert.AreEqual(moved, f.PlateRoot.anchoredPosition - plate0, "the plate goes with it");
                Assert.AreEqual(moved, f.Ground.anchoredPosition - ring0, "the ring goes with it");
                Pass(f, FigureMotion.Tune.LungeSeconds - FigureMotion.Tune.LungeReach + 0.05f);
                Assert.AreEqual(root0, f.Root.anchoredPosition, "back in place");
            }
        }

        [Test]
        public void AHit_FlashesRed_AndRecoilsAwayFromTheMiddle_ThenIsOver()
        {
            var f = view.Figures[fight.Enemies[1]];
            var overlay = f.Root.Find("Overlay").GetComponent<UnityEngine.UI.Image>();
            var root0 = f.Root.anchoredPosition;
            f.Hit();
            Pass(f, 0.06f);
            Assert.IsTrue(overlay.enabled);
            Assert.Greater(overlay.color.a, 0.4f);
            Assert.AreEqual(FigureMotion.HitRed.g, overlay.color.g, 1e-3, "the hit's red");
            Assert.Greater(f.Root.anchoredPosition.x, root0.x, "the rival is pushed right, away from the middle");
            Pass(f, FigureMotion.Tune.HitSeconds);
            Assert.IsFalse(overlay.enabled);
            Assert.AreEqual(root0, f.Root.anchoredPosition);
        }

        [Test]
        public void AWindUp_CrouchesAndGlows_UntilTheLungeReleasesIt()
        {
            var f = view.Figures[fight.Players[0]];
            var overlay = f.Root.Find("Overlay").GetComponent<UnityEngine.UI.Image>();
            f.WindUp();
            Pass(f, FigureMotion.Tune.WindUpSeconds + 0.2f);
            Assert.Less(f.Root.localScale.y, 0.93f, "crouched");
            Assert.IsTrue(overlay.enabled, "glowing");
            f.Lunge();
            Pass(f, 0.04f);
            Assert.IsFalse(f.Motion.WindingUp);
            Assert.Greater(f.Root.localScale.y, 0.97f, "springs up out of the crouch");
        }

        [Test]
        public void AFallenHero_StopsMoving()
        {
            var f = view.Figures[fight.Players[1]];
            f.ShowKnockedOut();
            Assert.IsFalse(f.Motion.enabled);
            Assert.AreEqual(Vector3.one, f.Root.localScale);
            var at = f.Root.anchoredPosition;
            f.Lunge(); f.Hit();
            Pass(f, 0.2f);
            Assert.AreEqual(at, f.Root.anchoredPosition);
        }
    }
}

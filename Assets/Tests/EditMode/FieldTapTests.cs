using System;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Screens;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using static HeroHQ.Tests.TestFights;

namespace HeroHQ.Tests
{
    // P2b-09 (03 Architecture 8.2 B4): which hero a finger on the field means, 02 GDD 17.3.1 *Taps on the field* (OWNER
    // 2026-11-19, UX/UI grill Q4–Q5). First FieldTap alone on hand-made shapes, then S14's automated part through the real
    // screen: taps and holds go in at a field point (x from the middle, y down from the screen's top), as a finger would.
    public class FieldTapTests
    {
        // ---- FieldTap alone ----------------------------------------------------------------------------------------

        // A shape in field points (y grows downward): a body box and a plate box, with places in the drawing order.
        static FieldTap.Shape S(Rect body, Rect plate, int bodyOrder = 0, int plateOrder = 0) =>
            new FieldTap.Shape { Body = body, Plate = plate, BodyOrder = bodyOrder, PlateOrder = plateOrder };

        static readonly Rect FarAway = new Rect(5000, 5000, 1, 1);

        static FieldTap.Result Decide(Vector2 at, FieldTap.Shape[] shapes, params FieldTap.Shape[] pickable) =>
            FieldTap.Decide(at, shapes, s => pickable.Contains(s));

        [Test]
        public void Step1_AFingerOnAPickableHerosBodyOrPlate_PicksThem()
        {
            var hero = S(new Rect(0, 100, 80, 200), new Rect(-50, -30, 180, 120));
            var shapes = new[] { hero };
            foreach (var at in new[] { new Vector2(40, 200), new Vector2(120, 0) })   // on the body; on the plate beside the head
            {
                var result = Decide(at, shapes, hero);
                Assert.AreEqual(FieldTap.Outcome.Pick, result.Outcome, at.ToString());
                Assert.AreSame(hero, result.Shape);
            }
        }

        [Test]
        public void Step1_TwoPickableUnderTheFinger_TheOneDrawnOnTop_APlateOverAnyBody()
        {
            var far = S(new Rect(0, 0, 100, 200), FarAway, bodyOrder: 0, plateOrder: 0);
            var near = S(new Rect(50, 50, 100, 200), FarAway, bodyOrder: 1, plateOrder: 1);
            Assert.AreSame(near, Decide(new Vector2(75, 100), new[] { far, near }, far, near).Shape, "the nearer body is on top");

            // A far hero's plate over a near hero's body: the plate wins, though its hero is drawn first.
            var plated = S(FarAway, new Rect(50, 50, 180, 120), bodyOrder: 0, plateOrder: 0);
            Assert.AreSame(plated, Decide(new Vector2(75, 100), new[] { plated, near }, plated, near).Shape, "plates are over every figure");

            var nearerPlate = S(FarAway, new Rect(60, 60, 180, 120), bodyOrder: 2, plateOrder: 5);
            Assert.AreSame(nearerPlate, Decide(new Vector2(75, 100), new[] { plated, nearerPlate }, plated, nearerPlate).Shape,
                           "two plates: the one drawn later");
        }

        [Test]
        public void Step1_APickableHeroCoveredByANearerOneYouCantPick_IsStillPicked()
        {
            var behind = S(new Rect(0, 0, 100, 200), FarAway, bodyOrder: 0);
            var inFront = S(new Rect(50, 50, 100, 200), FarAway, bodyOrder: 1);
            var result = Decide(new Vector2(75, 100), new[] { behind, inFront }, behind);
            Assert.AreEqual(FieldTap.Outcome.Pick, result.Outcome);
            Assert.AreSame(behind, result.Shape, "its touch shape counts even where a nearer figure covers it");
        }

        [Test]
        public void Step2_AFingerOnlyOnHeroesYouCantPick_ShakesTheTopOne_AndNeverJumpsToAnother()
        {
            var under = S(new Rect(0, 0, 100, 200), FarAway, bodyOrder: 0);
            var over = S(new Rect(50, 50, 100, 200), FarAway, bodyOrder: 1);
            var pickableClose = S(new Rect(160, 50, 80, 200), FarAway, bodyOrder: 2);   // 20 px away from the finger
            var result = Decide(new Vector2(140, 100), new[] { under, over, pickableClose }, pickableClose);
            Assert.AreEqual(FieldTap.Outcome.Shake, result.Outcome);
            Assert.AreSame(over, result.Shape, "the top one shakes");
        }

        [Test]
        public void Step3_BareGround_GoesToTheNearestPickableHero_MeasuredToTheEdgeOfTheShape_Within120()
        {
            // A wide plate's edge is nearer than a narrow body whose middle is nearer.
            var narrow = S(new Rect(300, 0, 20, 200), FarAway);          // its edge 100 px from the finger, its middle 110
            var wide = S(FarAway, new Rect(-200, 0, 180, 120));          // its edge 220 px away: out of reach
            var plate = S(FarAway, new Rect(205, 0, 300, 30));           // its left edge 5 px away, its middle 155
            var shapes = new[] { narrow, wide, plate };
            Assert.AreSame(plate, Decide(new Vector2(200, 10), shapes, narrow, wide, plate).Shape, "the edge, not the middle");

            var lone = S(new Rect(0, 0, 100, 200), FarAway);
            Assert.AreSame(lone, Decide(new Vector2(220, 100), new[] { lone }, lone).Shape, "120 px from the edge still picks");
            Assert.AreEqual(FieldTap.Outcome.Pick, Decide(new Vector2(219, 100), new[] { lone }, lone).Outcome);
            var beyond = Decide(new Vector2(221, 100), new[] { lone }, lone);
            Assert.AreEqual(FieldTap.Outcome.Nothing, beyond.Outcome, "121 px: empty field, the skill is taken back");
            Assert.IsNull(beyond.Shape);
            Assert.AreEqual(120, FieldTap.Reach, "17.3.1 Q5");
        }

        [Test]
        public void Step3_BareGround_NeverGoesToAHeroYouCantPick()
        {
            var cantPick = S(new Rect(0, 0, 100, 200), FarAway);         // 5 px from the finger
            var mayPick = S(new Rect(205, 0, 100, 200), FarAway);        // 100 px
            var result = Decide(new Vector2(105, 100), new[] { cantPick, mayPick }, mayPick);
            Assert.AreEqual(FieldTap.Outcome.Pick, result.Outcome);
            Assert.AreSame(mayPick, result.Shape);
            Assert.AreEqual(FieldTap.Outcome.Nothing, Decide(new Vector2(105, 100), new[] { cantPick, mayPick }).Outcome,
                            "with nobody to pick, bare ground is empty field");
        }

        [Test]
        public void Step4_AHoldCountsEveryHero()
        {
            var under = S(new Rect(0, 0, 100, 200), FarAway, bodyOrder: 0);
            var over = S(new Rect(50, 50, 100, 200), FarAway, bodyOrder: 1);
            var shapes = new[] { under, over };
            var held = FieldTap.Decide(new Vector2(75, 100), shapes, _ => true);
            Assert.AreEqual(FieldTap.Outcome.Pick, held.Outcome);
            Assert.AreSame(over, held.Shape, "the top one, whoever may be picked");
            Assert.AreSame(under, FieldTap.Decide(new Vector2(-60, 100), shapes, _ => true).Shape, "bare ground: the nearest within 120");
        }

        // ---- S14's automated part, through the real screen ---------------------------------------------------------

        GameObject root;
        BattleScreen screen;
        BattleView View => screen.View;

        [SetUp]
        public void BuildScreen()
        {
            root = new GameObject("FieldTapTests");
            screen = root.AddComponent<BattleScreen>();
            screen.BuildView();
        }

        [TearDown]
        public void DestroyScreen() => UnityEngine.Object.DestroyImmediate(root);

        // Both sides 3-2 (F1 F3 F5 · B2 B4): e0, e1, e2 in front, e3 and e4 covered behind them; p0 opens the fight.
        Fight AtP0(Action<string, JObject> edit = null)
        {
            var fight = NewFight(
                new[] { ("p0", 130), ("p1", 100), ("p2", 90), ("p3", 80), ("p4", 70) },
                new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) }, edit: edit);
            View.ShowFight(fight, fight.Data.Board);
            fight.AdvanceToChoice();
            screen.BeginYourTurn(fight);
            return fight;
        }

        // A point on this hero's body (or plate) that is in no other hero's touch shape: a finger plainly on them.
        Vector2 OnlyOn(Fighter hero)
        {
            var shapes = View.Shapes();
            var mine = shapes.Single(s => s.Who == hero);
            foreach (var box in new[] { mine.Body, mine.Plate })
                for (var y = box.yMin + 2; y < box.yMax; y += 4)
                    for (var x = box.xMin + 2; x < box.xMax; x += 4)
                    {
                        var at = new Vector2(x, y);
                        if (shapes.All(s => s == mine || !s.Contains(at))) return at;
                    }
            Assert.Fail($"{hero} has no spot of its own");
            return default;
        }

        Rect BodyOf(Fighter hero) => View.Shapes().Single(s => s.Who == hero).Body;

        [Test]
        public void ATapOnAGlowingEnemy_CommitsTheBasicOnThem()
        {
            var fight = AtP0();
            screen.TapButton(Button.Basic);
            View.TapField(OnlyOn(fight.Enemies[1]));
            Assert.AreEqual(Button.Basic, screen.Committed?.Button);
            Assert.AreSame(fight.Enemies[1], screen.Committed?.Target);
        }

        [Test]
        public void ATapOnACoveredBackEnemy_ShakesIt_SaysWhy_AndCommitsNothing()
        {
            var fight = AtP0();
            screen.TapButton(Button.Basic);
            var covered = fight.Enemies[3];
            View.TapField(OnlyOn(covered));
            Assert.IsNull(screen.Committed, "nothing committed");
            Assert.AreEqual(Button.Basic, screen.Armed, "the skill stays armed");
            Assert.AreEqual(BattleScreen.FrontRowFirst, View.InfoStrip.text, "the info strip says why");
            Assert.IsTrue(View.Figures[covered].Root.GetComponent<Mover>().Moving, "it shakes");
            Assert.IsFalse(View.Figures[fight.Enemies[0]].Root.TryGetComponent<Mover>(out _), "the tap never jumps to another hero");
        }

        [Test]
        public void BareGroundWithin120OfAGlowingEnemy_PicksThem()
        {
            var fight = AtP0();
            screen.TapButton(Button.Basic);
            var near = fight.Enemies[2];                                  // F5: the nearest rival, at the middle's edge
            var body = BodyOf(near);
            View.TapField(new Vector2(body.xMin - 110, body.center.y));   // 110 px toward the middle from its body
            Assert.AreSame(near, screen.Committed?.Target);
        }

        [Test]
        public void BareGroundFartherThan120FromEveryGlowingEnemy_TakesTheSkillBack()
        {
            var fight = AtP0();
            screen.TapButton(Button.Basic);
            var body = BodyOf(fight.Enemies[2]);
            var at = new Vector2(body.xMin - 130, body.center.y);
            Assert.IsTrue(View.Shapes().All(s => !s.Contains(at)), "set-up: bare ground");
            View.TapField(at);
            Assert.IsNull(screen.Committed);
            Assert.IsNull(screen.Armed, "empty field takes the armed skill back (17.5)");
        }

        [Test]
        public void ANoChoiceSkill_ATapOnAnOutlinedHeroCommits_OnOneItDoesntTouch_ItShakes()
        {
            var fight = AtP0((id, h) =>
            {
                if (id == "p0") h["special"]["pieces"] = JArray.Parse("[{ do: 'effect', target: 'self', effect: 'offense_up', turns: 1 }]");
            });
            screen.TapButton(Button.Special);
            View.TapField(OnlyOn(fight.Enemies[0]));
            Assert.IsNull(screen.Committed, "only the outlined hero (self) counts");
            Assert.IsTrue(View.Figures[fight.Enemies[0]].Root.GetComponent<Mover>().Moving, "a hero you can't pick shakes (17.3.1 Q4)");
            View.TapField(OnlyOn(fight.Players[0]));
            Assert.AreEqual(Button.Special, screen.Committed?.Button);
        }

        [Test]
        public void AHoldOnTheField_OpensTheCardOfTheHeroUnderTheFinger_EvenOneYouCantPick_AndCommitsNothing()
        {
            var fight = AtP0();
            screen.TapButton(Button.Basic);
            var covered = fight.Enemies[3];
            View.PressField(OnlyOn(covered));
            View.FieldHold.Tick(Hold.Seconds);
            Assert.AreSame(covered, screen.CardOf, "every hero counts for a hold");
            Assert.IsTrue(View.Card.Visible);
            View.FieldHold.Release();
            View.FieldButton.onClick.Invoke();   // the click that ends a hold is part of the hold
            Assert.IsFalse(View.Card.Visible);
            Assert.IsNull(screen.Committed);
            Assert.AreEqual(Button.Basic, screen.Armed);
            Assert.IsFalse(View.Figures[covered].Root.TryGetComponent<Mover>(out _), "a hold shakes nobody");
        }

        [Test]
        public void AShortPressOnTheField_IsATap_ThroughTheFieldsButton()
        {
            var fight = AtP0();
            screen.TapButton(Button.Basic);
            View.PressField(OnlyOn(fight.Enemies[0]));
            View.FieldHold.Tick(0.2f);
            View.FieldHold.Release();
            View.FieldButton.onClick.Invoke();
            Assert.AreSame(fight.Enemies[0], screen.Committed?.Target);
        }

        [Test]
        public void TheTouchShapes_FollowTheFigure_AStepIncluded_AndAFallenHeroHasNone()
        {
            var fight = AtP0();
            var acting = fight.Players[0];
            var before = BodyOf(acting);
            var plate = View.Shapes().Single(s => s.Who == acting).Plate;
            View.ShowActing(acting);
            foreach (var mover in View.Field.GetComponentsInChildren<Mover>()) mover.Advance(1);
            Assert.AreEqual(before.y + HeroFigure.StepDown, BodyOf(acting).y, 1e-3, "the acting hero's shape steps with it, down (17.17)");
            Assert.AreEqual(before.x, BodyOf(acting).x, 1e-3);
            Assert.AreEqual(plate.y + HeroFigure.StepDown, View.Shapes().Single(s => s.Who == acting).Plate.y, 1e-3, "and its plate's");

            View.Figures[fight.Enemies[0]].ShowKnockedOut();
            Assert.IsFalse(View.Shapes().Any(s => s.Who == fight.Enemies[0]), "a fallen hero can't be tapped or held");
        }
    }
}

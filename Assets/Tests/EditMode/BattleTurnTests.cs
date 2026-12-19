using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using static HeroHQ.Tests.TestFights;
using Look = HeroHQ.Screens.BattleView.ButtonLook;

namespace HeroHQ.Tests
{
    // P2a-09 (03 Architecture 7.7): your turn. The taps are BattleScreen's plain methods (TapButton, TapHero, TapEmpty),
    // called here without a mouse; the screen is built in EditMode under a throwaway object and nothing is played.
    // 02 GDD 17.5 and 17.9: S7 (no single tap commits early), S6 (hit chips), S8 (glow, dim, shield, the reason), S9 (buttons).
    public class BattleTurnTests
    {
        GameObject root;
        BattleScreen screen;
        BattleView View => screen.View;

        [SetUp]
        public void BuildScreen()
        {
            root = new GameObject("BattleTurnTests");
            screen = root.AddComponent<BattleScreen>();
            screen.BuildView();
        }

        [TearDown]
        public void DestroyScreen() => UnityEngine.Object.DestroyImmediate(root);

        static void Pieces(JObject hero, string button, params string[] pieces) =>
            hero[button]["pieces"] = JArray.Parse("[" + string.Join(",", pieces) + "]");

        // The test heroes (TestData): Basic = one chosen enemy, Special = a chosen enemy and their neighbours (cooldown 2),
        // Ultimate = all enemies (no choice). Both sides 3-2: e0, e1, e2 in front; e3 behind e0 + e1, e4 behind e1 + e2.
        // p0 is the fastest, so the fight opens on p0's turn. Nobody dodges unless a test says so: no chips by default.
        Fight AtP0(Action<string, JObject> edit = null)
        {
            var fight = NewFight(
                new[] { ("p0", 130), ("p1", 100), ("p2", 90), ("p3", 80), ("p4", 70) },
                new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) }, edit: edit);
            View.ShowFight(fight, fight.Data.Board);
            fight.AdvanceToChoice();
            Assert.AreSame(fight.Players[0], fight.Acting, "set-up: p0 acts first");
            return fight;
        }

        HeroFigure F(Fighter hero) => View.Figures[hero];
        Look LookOf(Button b) => View.Buttons[(int)b].Look;

        static IEnumerable<Fighter> All(Fight fight) => fight.Players.Concat(fight.Enemies);

        void AssertGlow(Fight fight, params Fighter[] glowing)
        {
            foreach (var hero in All(fight))
                Assert.AreEqual(glowing.Contains(hero), F(hero).Glow.activeSelf, $"{hero}'s glow");
        }

        void AssertDim(Fight fight, params Fighter[] dimmed)
        {
            foreach (var hero in All(fight))
                Assert.AreEqual(dimmed.Contains(hero), F(hero).Dimmed, $"{hero}'s dim");
        }

        void AssertOutlined(Fight fight, params Fighter[] outlined)
        {
            foreach (var hero in All(fight))
                Assert.AreEqual(outlined.Contains(hero), F(hero).AimOutline.activeSelf, $"{hero}'s aiming outline");
        }

        void AssertNothingShowing(Fight fight)
        {
            AssertGlow(fight);
            AssertDim(fight);
            AssertOutlined(fight);
            foreach (var hero in All(fight)) Assert.IsFalse(F(hero).HitChip.activeSelf, $"{hero}'s hit chip");
        }

        // ---- S7: arm, then commit; no single tap commits early ---------------------------------------------------

        [Test]
        public void OneHeroSkill_ArmingCommitsNothing_GlowsWhoMayBeChosen_AndTheFirstTapOnOneCommits()
        {
            var fight = AtP0();
            var e = fight.Enemies;
            screen.BeginYourTurn(fight);
            AssertNothingShowing(fight);

            screen.TapButton(Button.Basic);
            Assert.AreEqual(Button.Basic, screen.Armed);
            Assert.IsNull(screen.Committed, "arming alone commits nothing");
            AssertGlow(fight, e[0], e[1], e[2]);
            AssertDim(fight, e[3], e[4]);   // only the side the skill picks from is dimmed (reading R27)
            AssertOutlined(fight);
            Assert.AreEqual(Hint(fight.Acting.Hero.Basic), View.InfoStrip.text, "B4: the gold name leads it");

            screen.TapHero(e[1]);
            Assert.AreEqual(Button.Basic, screen.Committed.Value.Button);
            Assert.AreSame(e[1], screen.Committed.Value.Target);
            AssertNothingShowing(fight);
            foreach (var b in View.Buttons) Assert.AreEqual(Look.Hidden, b.Look, $"{b.Kind} hidden while it plays back (P2b-04)");
            Assert.IsFalse(View.ButtonsShown);
            Assert.IsFalse(View.ButtonsTakeTaps, "no tap reaches them from the moment you commit");
            Assert.AreEqual(new Vector2(0, -BattleView.RailDrop), View.RailBox.GetComponent<Mover>().Home, "sliding out");
        }

        [Test]
        public void AreaSkill_TheFirstTapAims_AnotherReAims_TheSameHeroAgainCommits()
        {
            var fight = AtP0();
            var e = fight.Enemies;
            screen.BeginYourTurn(fight);

            screen.TapButton(Button.Special);
            AssertGlow(fight, e[0], e[1], e[2]);
            AssertOutlined(fight);

            screen.TapHero(e[1]);
            Assert.IsNull(screen.Committed, "the first tap only aims");
            Assert.AreSame(e[1], screen.Aimed);
            AssertOutlined(fight, e[1], e[3], e[4]);   // e1 on F3 and its neighbours B2, B4 (P2b-07, Q7; was e0, e1, e2)
            AssertGlow(fight, e[0], e[1], e[2]);       // still glowing: another tap re-aims

            screen.TapHero(e[0]);
            Assert.IsNull(screen.Committed, "tapping another hero re-aims");
            Assert.AreSame(e[0], screen.Aimed);
            AssertOutlined(fight, e[0], e[3]);   // F1 and B2 (P2b-07, Q7; was e0, e1)

            screen.TapHero(e[0]);
            Assert.AreEqual(Button.Special, screen.Committed.Value.Button);
            Assert.AreSame(e[0], screen.Committed.Value.Target);
        }

        [Test]
        public void AreaSkill_AimedThenTheArmedButton_Commits()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Special);
            screen.TapHero(fight.Enemies[2]);
            Assert.IsNull(screen.Committed);
            screen.TapButton(Button.Special);
            Assert.AreEqual(Button.Special, screen.Committed.Value.Button);
            Assert.AreSame(fight.Enemies[2], screen.Committed.Value.Target);
        }

        [Test]
        public void NoChoiceSkill_ArmingOutlinesEveryoneItTouches_NothingDims_ATapOnAnyOutlinedHeroCommits()
        {
            var fight = AtP0();
            fight.Players[0].Charge = 100;
            screen.BeginYourTurn(fight);

            screen.TapButton(Button.Ultimate);
            Assert.IsNull(screen.Committed);
            AssertOutlined(fight, fight.Enemies.ToArray());
            AssertGlow(fight);
            AssertDim(fight);

            screen.TapHero(fight.Players[1]);
            Assert.IsNull(screen.Committed, "a hero the skill doesn't touch does nothing");
            Assert.AreEqual(Button.Ultimate, screen.Armed);

            // OWNER 2026-11-18 (2a feedback): the tap on an outlined hero is the committing tap.
            screen.TapHero(fight.Enemies[3]);
            Assert.AreEqual(Button.Ultimate, screen.Committed.Value.Button);
            Assert.IsNull(screen.Committed.Value.Target);
            AssertNothingShowing(fight);
        }

        [Test]
        public void NoChoiceSkill_TheArmedButtonAgainStillCommits()
        {
            var fight = AtP0();
            fight.Players[0].Charge = 100;
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Ultimate);
            Assert.IsNull(screen.Committed, "arming alone commits nothing");
            screen.TapButton(Button.Ultimate);
            Assert.AreEqual(Button.Ultimate, screen.Committed.Value.Button);
            Assert.IsNull(screen.Committed.Value.Target);
        }

        [Test]
        public void NoChoiceSkill_OnYourOwnSide_AnAllyTapCommits_AHeroItDoesntTouchDoesNot()
        {
            var fight = AtP0((id, h) =>
            {
                if (id == "p0") Pieces(h, "special", "{ do: 'effect', target: 'self', effect: 'offense_up', turns: 1 }");
            });
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Special);
            screen.TapHero(fight.Enemies[0]);
            screen.TapHero(fight.Players[2]);
            Assert.IsNull(screen.Committed, "only the outlined hero (self) counts");
            screen.TapHero(fight.Players[0]);
            Assert.AreEqual(Button.Special, screen.Committed.Value.Button);
        }

        [Test]
        public void AnotherButtonReArms_TheArmedOneAgainTakesItBack_AndSoDoesTheEmptyField()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);

            screen.TapHero(fight.Enemies[0]);
            Assert.IsNull(screen.Armed, "a hero's tap with nothing armed does nothing");
            Assert.IsNull(screen.Committed);

            screen.TapButton(Button.Basic);
            screen.TapButton(Button.Special);
            Assert.AreEqual(Button.Special, screen.Armed, "another button re-arms");
            screen.TapButton(Button.Special);
            Assert.IsNull(screen.Armed, "the armed button again takes it back (nothing aimed yet)");
            AssertNothingShowing(fight);

            screen.TapButton(Button.Basic);
            screen.TapEmpty();
            Assert.IsNull(screen.Armed, "the empty field takes it back");

            screen.TapButton(Button.Special);
            screen.TapHero(fight.Enemies[1]);
            screen.TapEmpty();
            Assert.IsNull(screen.Armed);
            Assert.IsNull(screen.Aimed);
            Assert.IsNull(screen.Committed);
            AssertNothingShowing(fight);
            Assert.AreEqual(BattleView.StartHint, View.InfoStrip.text, "B4: back to the start hint");
        }

        [Test]
        public void UnusableButtons_ArmNothing()
        {
            var fight = AtP0();
            fight.Players[0].Cooldown = 2;
            fight.Players[0].Charge = 50;
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Special);
            Assert.IsNull(screen.Armed, "the Special is on cooldown");
            screen.TapButton(Button.Ultimate);
            Assert.IsNull(screen.Armed, "the Ultimate is under 100");
        }

        [Test]
        public void ClarityFix2_AWaitingSpecial_DimmedIcon_NextTurnPill_ATapShakesAndSaysWhen()
        {
            var fight = AtP0();
            fight.Players[0].Cooldown = 1;
            screen.BeginYourTurn(fight);
            var special = View.Buttons[1];
            Assert.AreEqual(Look.Waiting, LookOf(Button.Special));
            Assert.AreEqual("", special.State.text, "no lone number for one turn");
            Assert.AreEqual(special.Emblem.sprite != null, special.Emblem.gameObject.activeSelf, "the icon stays (with the kit), so you see which skill");
            Assert.AreEqual(BattleView.WaitingEmblem, special.Emblem.color, "dimmed");
            Assert.IsTrue(special.WaitPill.activeSelf);
            Assert.AreEqual("NEXT TURN", special.WaitText.text);
            Assert.IsFalse(View.Buttons[0].WaitPill.activeSelf, "only the waiting button has a pill");

            screen.TapButton(Button.Special);
            Assert.IsNull(screen.Armed, "it arms nothing");
            StringAssert.Contains(fight.Options[1].Skill.Name + ": ready next turn.", View.InfoStrip.text);
            Assert.IsTrue(special.Ui.GetComponent<Mover>().Moving, "the button shakes");

            fight.Players[0].Cooldown = 2;
            screen.BeginYourTurn(fight);
            Assert.AreEqual("2", special.State.text, "two or more: the number stays big");
            Assert.AreEqual("2 TURNS", special.WaitText.text);
            screen.TapButton(Button.Special);
            StringAssert.Contains(": ready in 2 turns.", View.InfoStrip.text);
        }

        [Test]
        public void ClarityFix1_ThePointer_OnYourChoosingHeroOnly_OffWhenYouCommit()
        {
            var fight = AtP0();
            View.ShowActing(fight.Acting);
            var mine = View.Figures[fight.Acting];
            Assert.IsTrue(mine.ActingFloor.activeSelf, "the gold floor ring");
            Assert.IsFalse(mine.Shadow.activeSelf, "in place of the blue disc");
            screen.BeginYourTurn(fight);
            Assert.IsTrue(mine.Pointer.activeSelf, "the pointer while you choose");
            foreach (var f in View.Figures.Values.Where(f => f != mine)) Assert.IsFalse(f.Pointer.activeSelf || f.ActingFloor.activeSelf, f.Who.ToString());
            screen.TapButton(Button.Basic);
            screen.TapHero(fight.Enemies[0]);
            Assert.IsFalse(mine.Pointer.activeSelf, "gone once you commit");
            var pointer = (RectTransform)mine.Pointer.transform;
            var plate = (RectTransform)mine.Plate.transform;
            Assert.Greater(pointer.anchoredPosition.y, plate.anchoredPosition.y + plate.sizeDelta.y, "over the plate");

            View.ShowActing(fight.Enemies[0]);
            var rival = View.Figures[fight.Enemies[0]];
            Assert.IsTrue(rival.Ring.activeSelf, "the enemy keeps the outline");
            Assert.IsFalse(rival.ActingFloor.activeSelf, "no gold ring on enemy turns");
            Assert.IsTrue(mine.Shadow.activeSelf, "the blue disc comes back");
        }

        [Test]
        public void ClarityFix2_ThePill_FitsItsWords_AndStaysOnTheScreen()
        {
            var fight = AtP0();
            fight.Players[0].Cooldown = 1;
            screen.BeginYourTurn(fight);
            var b = View.Buttons[1];
            var pill = (RectTransform)b.WaitPill.transform;
            Assert.LessOrEqual(b.WaitText.preferredWidth, pill.sizeDelta.x - 2 * BattleView.PillEdge, "the words fit");
            Assert.Less(pill.anchoredPosition.y, 0, "under the round's middle, over its foot");
            Assert.LessOrEqual(-pill.anchoredPosition.y + BattleView.PillHeight / 2, b.Diameter / 2 + BattleView.PillHeight, "not far below the round");
        }

        // ---- S8: who may be chosen, the shield and the reason ------------------------------------------------------

        [Test]
        public void ACoveredHerosTap_CommitsNothing_AndTheInfoStripSaysFrontRowFirst()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);

            screen.TapHero(fight.Enemies[3]);
            Assert.IsNull(screen.Committed);
            Assert.AreEqual(Button.Basic, screen.Armed, "still armed");
            Assert.AreEqual(BattleScreen.FrontRowFirst, screen.Reason);
            Assert.AreEqual("Front row first.", View.InfoStrip.text);

            screen.TapHero(fight.Players[1]);
            Assert.IsNull(screen.Committed, "your own hero can't be chosen for a Basic either");
            Assert.IsNull(screen.Reason, "no reason for the other side");
            Assert.AreEqual(Hint(fight.Acting.Hero.Basic), View.InfoStrip.text, "B4: the gold name leads it");
        }

        [Test]
        public void UnderTaunt_OnlyTheTauntingHeroGlows_AnotherTapSaysWhy_AndTheTaunterCommits()
        {
            var fight = AtP0();
            var e = fight.Enemies;
            Effects.Apply(e[2], "taunt", 1);
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);
            AssertGlow(fight, e[2]);
            AssertDim(fight, e[0], e[1], e[3], e[4]);

            screen.TapHero(e[0]);
            Assert.IsNull(screen.Committed);
            Assert.AreEqual("E2 has Taunt: pick them.", View.InfoStrip.text);
            screen.TapHero(e[3]);
            Assert.AreEqual("E2 has Taunt: pick them.", View.InfoStrip.text, "Taunt wins over the lane rule");

            screen.TapHero(e[2]);
            Assert.AreSame(e[2], screen.Committed.Value.Target);
        }

        [Test]
        public void TwoTaunters_TheReasonNamesBoth()
        {
            var fight = AtP0();
            Effects.Apply(fight.Enemies[0], "taunt", 1);
            Effects.Apply(fight.Enemies[2], "taunt", 1);
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);
            screen.TapHero(fight.Enemies[1]);
            Assert.AreEqual("E0 and E2 have Taunt: pick them.", View.InfoStrip.text);
        }

        [Test]
        public void Shields_EqualTargetingCovered_OnBothSides_AndGoWhenTheLastCoverFalls()
        {
            var fight = AtP0();
            foreach (var hero in All(fight))
                Assert.AreEqual(Targeting.Covered(fight, hero), F(hero).Shield.activeSelf, $"{hero}'s shield at the start");
            Assert.IsTrue(F(fight.Enemies[3]).Shield.activeSelf && F(fight.Players[4]).Shield.activeSelf, "set-up");

            foreach (var down in new[] { fight.Enemies[0], fight.Enemies[1] })
            {
                down.KnockedOut = true;
                down.Health = 0;
            }
            View.SyncAfterAction(fight, new Playback(fight));
            Assert.IsFalse(F(fight.Enemies[3]).Shield.activeSelf, "e3's lane (e0, e1) is open");
            Assert.IsTrue(F(fight.Enemies[4]).Shield.activeSelf, "e4 is still covered by e2");
            foreach (var hero in All(fight).Where(h => !h.KnockedOut))
                Assert.AreEqual(Targeting.Covered(fight, hero), F(hero).Shield.activeSelf, $"{hero}'s shield after the knockouts");
        }

        [Test]
        public void ASkillThatReachesTheBackRow_CoveredHeroesGlow_AndKeepTheirShield()
        {
            var fight = AtP0((id, h) =>
            {
                if (id == "p0") Pieces(h, "basic", "{ do: 'damage', target: 'enemy', power: 100, reaches_back_row: true }");
            });
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);
            AssertGlow(fight, fight.Enemies.ToArray());
            AssertDim(fight);
            Assert.IsTrue(F(fight.Enemies[3]).Shield.activeSelf);
            screen.TapHero(fight.Enemies[4]);
            Assert.AreSame(fight.Enemies[4], screen.Committed.Value.Target);
        }

        [Test]
        public void AnAllySkill_GlowsYourWholeSide_AndCommitsOnTheFirstTap()
        {
            var fight = AtP0((id, h) =>
            {
                if (id == "p0") Pieces(h, "special", "{ do: 'heal', target: 'ally', percent: 20 }");
            });
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Special);
            AssertGlow(fight, fight.Players.ToArray());
            AssertDim(fight);
            screen.TapHero(fight.Players[3]);
            Assert.AreSame(fight.Players[3], screen.Committed.Value.Target);
        }

        // ---- S6: the hit chips -------------------------------------------------------------------------------------

        // Every figure's chip, against Options: shown only on the heroes listed, and then exactly "Hit (100 - miss) %".
        void AssertChips(Fight fight, Button button, params Fighter[] chipped)
        {
            var miss = fight.Options[(int)button].MissChance;
            foreach (var hero in All(fight))
            {
                var shown = F(hero).HitChip.activeSelf;
                Assert.AreEqual(chipped.Contains(hero), shown, $"{hero}'s chip");
                if (shown) Assert.AreEqual(HeroFigure.HitWords(100 - miss[hero]), F(hero).HitText.text, $"{hero}'s chip text");
            }
        }

        static void Dodge(Fight fight, params (int enemy, int dodge)[] dodges)
        {
            foreach (var (enemy, dodge) in dodges) fight.Enemies[enemy].DodgeChance = dodge;
        }

        [Test]
        public void HitChips_OneHeroSkill_OnEveryGlowingEnemy_Hit100Included_TheNumberFromOptions()
        {
            var fight = AtP0();
            Dodge(fight, (0, 15), (2, 22), (3, 25));   // e3 dodges too, but is covered: no glow, no chip
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);
            AssertChips(fight, Button.Basic, fight.Enemies[0], fight.Enemies[1], fight.Enemies[2]);
            Assert.AreEqual("Hit 85 %", F(fight.Enemies[0]).HitText.text);
            Assert.AreEqual("Hit 100 %", F(fight.Enemies[1]).HitText.text, "OWNER 2026-11-17: no dodge still shows its chip");
            Assert.AreEqual("Hit 78 %", F(fight.Enemies[2]).HitText.text);
        }

        [Test]
        public void HitChips_AreaSkill_OnTheOutlinedOnesOnceAimed_NoChoiceSkill_OnEveryEnemyItTouches_Hit100Included()
        {
            var fight = AtP0();
            fight.Players[0].Charge = 100;
            Dodge(fight, (0, 10), (1, 20), (3, 30), (4, 5));
            screen.BeginYourTurn(fight);

            screen.TapButton(Button.Special);
            AssertChips(fight, Button.Special);                                   // nothing aimed yet: glow only
            screen.TapHero(fight.Enemies[2]);
            AssertChips(fight, Button.Special, fight.Enemies[2], fight.Enemies[4]);   // F5 and B4 outlined (P2b-07, Q7; was e1, e2); e2 doesn't dodge: "Hit 100 %"
            Assert.AreEqual("Hit 100 %", F(fight.Enemies[2]).HitText.text);
            screen.TapHero(fight.Enemies[2]);                                    // the same hero again commits
            Assert.IsTrue(screen.Committed.HasValue, "set-up");
            AssertChips(fight, Button.Special);                                   // chips go with the commit

            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Ultimate);
            AssertChips(fight, Button.Ultimate, fight.Enemies.ToArray());
        }

        [Test]
        public void NoChips_OnCantMissSkills_HealsOrBuffs()
        {
            var fight = AtP0((id, h) =>
            {
                if (id != "p0") return;
                Pieces(h, "basic", "{ do: 'damage', target: 'enemy', power: 100, cant_miss: true }");
                Pieces(h, "special", "{ do: 'heal', target: 'ally', percent: 20 }");
                Pieces(h, "ultimate", "{ do: 'effect', target: 'self', effect: 'offense_up', turns: 1 }");
            });
            fight.Players[0].Charge = 100;
            Dodge(fight, (0, 20), (1, 20), (2, 20), (3, 20), (4, 20));
            screen.BeginYourTurn(fight);

            foreach (var b in new[] { Button.Basic, Button.Special, Button.Ultimate })
            {
                screen.TapEmpty();
                screen.TapButton(b);
                Assert.AreEqual(b, screen.Armed, "set-up");
                AssertChips(fight, b);
            }
            AssertOutlined(fight, fight.Players[0]);   // the self buff outlines p0
        }

        [Test]
        public void NoChips_OnACantMissNoChoiceSkill_ThoughEveryEnemyIsOutlined()
        {
            var fight = AtP0((id, h) =>
            {
                if (id == "p0") Pieces(h, "ultimate", "{ do: 'damage', target: 'all_enemies', power: 100, cant_miss: true }");
            });
            fight.Players[0].Charge = 100;
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Ultimate);
            AssertOutlined(fight, fight.Enemies.ToArray());
            AssertChips(fight, Button.Ultimate);   // OWNER 2026-11-18: "can't miss" shows no chip
        }

        // ---- S9: the buttons -------------------------------------------------------------------------------------

        [Test]
        public void Buttons_ShowTheSkill_AndTheirState_FromOptionsAndTheActingHero()
        {
            var fight = AtP0();
            View.ShowActing(fight.Acting);
            Assert.AreEqual("", View.TurnLine.text, "R42 b: the buttons are away, so the corner says it and the left line does not");
            screen.BeginYourTurn(fight);
            Assert.AreEqual("P0'S TURN", View.TurnLine.text, "on your own turn the rail's title stays, in capitals (B4)");
            Assert.AreEqual(BattleView.StartHint, View.InfoStrip.text, "B4: the start hint while nothing is armed");
            Assert.AreEqual(Look.Ready, LookOf(Button.Basic));
            Assert.AreEqual(Look.Ready, LookOf(Button.Special));
            Assert.AreEqual(Look.Charging, LookOf(Button.Ultimate));
            Assert.AreEqual("ULTIMATE <color=#FFD23F>0</color>", View.Buttons[2].TagText.text, "UI Kit 93.4: the charge in the tag, its number gold");

            fight.Players[0].Cooldown = 2;
            fight.Players[0].Charge = 62.7;
            screen.BeginYourTurn(fight);
            Assert.AreEqual(Look.Waiting, LookOf(Button.Special));
            Assert.AreEqual("2", View.Buttons[1].State.text, "the turns left");
            Assert.AreEqual(Look.Charging, LookOf(Button.Ultimate));
            Assert.AreEqual("ULTIMATE <color=#FFD23F>62</color>", View.Buttons[2].TagText.text, "the charge, rounded down");
            Assert.AreEqual(0.627f, View.Buttons[2].Fill.fillAmount, 0.001f, "B4: gold fills the glass that far");

            fight.Players[0].Charge = 100;
            screen.BeginYourTurn(fight);
            Assert.AreEqual(Look.UltimateReady, LookOf(Button.Ultimate));
            Assert.AreEqual("", View.Buttons[2].State.text, "no number");
            Assert.AreEqual("ULTIMATE", View.Buttons[2].TagText.text);

            screen.TapButton(Button.Basic);
            Assert.AreEqual(Look.Armed, LookOf(Button.Basic));
            Assert.IsTrue(View.Buttons[0].Outline.activeSelf);
            Assert.Greater(View.Buttons[0].Rect.anchoredPosition.y, View.Buttons[1].Rect.anchoredPosition.y, "armed is raised");

            foreach (var b in View.Buttons)
                Assert.GreaterOrEqual(b.Diameter, 144, "17.1: a must-press button is at least 144 px (the round, B11: 152 / 176)");
        }

        // ---- P2b-02: the symbols and the target mark on a button (02 GDD 17.5) -------------------------------------

        [Test]
        public void ThreeOrMoreKinds_ShowTheFirst_ThenHowManyMore_ThenTheDots()   // UI Kit 93.11
        {
            var fight = AtP0((id, h) =>
            {
                if (id != "p0") return;
                Pieces(h, "ultimate", "{ do: 'damage', target: 'all_enemies', power: 100 }",
                                      "{ do: 'effect', target: 'all_enemies', effect: 'offense_down', turns: 2 }",
                                      "{ do: 'meter', target: 'self', percent: 10 }",
                                      "{ do: 'effect', target: 'all_allies', effect: 'ward', turns: 2 }");
            });
            screen.BeginYourTurn(fight);
            var row = View.Buttons[2].SymbolRow;
            CollectionAssert.AreEqual(new[] { "Damage", "More", "Target mark" }, row.Cast<Transform>().Select(t => t.name));
            var count = row.Find("More").GetComponentInChildren<UnityEngine.UI.Text>();
            Assert.AreEqual("+3", count.text);
            Assert.AreEqual(32, count.fontSize);
            Assert.LessOrEqual(count.preferredWidth, BattleView.BadgeSize, "the words fit the badge");
            var ends = new[] { "Damage", "Target mark" }.Select(n => (RectTransform)row.Find(n)).ToArray();
            Assert.AreEqual(0, ends[0].anchoredPosition.x - ends[0].sizeDelta.x / 2 + ends[1].anchoredPosition.x + ends[1].sizeDelta.x / 2, 0.01f, "centred on the button");
        }

        [Test]
        public void Buttons_ShowASymbolPerKindOfPiece_AndTheTargetMark_OneDotThreeDotsAllDots()
        {
            var fight = AtP0((id, h) =>
            {
                if (id != "p0") return;
                Pieces(h, "basic", "{ do: 'damage', target: 'enemy', power: 100 }");
                Pieces(h, "special", "{ do: 'damage', target: 'enemy_and_neighbours', power: 100 }",
                                     "{ do: 'effect', target: 'enemy', effect: 'stun' }");
                Pieces(h, "ultimate", "{ do: 'damage', target: 'all_enemies', power: 100 }",
                                      "{ do: 'effect', target: 'self', effect: 'offense_up', turns: 2 }");
            });
            screen.BeginYourTurn(fight);
            var (basic, special, ultimate) = (View.Buttons[0], View.Buttons[1], View.Buttons[2]);

            CollectionAssert.AreEqual(new[] { EffectLook.Symbol.Damage }, basic.Symbols);
            Assert.AreEqual(EffectLook.Reach.One, basic.Reach);
            Assert.AreEqual(1, basic.Dots.Count, "one dot");

            CollectionAssert.AreEqual(new[] { EffectLook.Symbol.Damage, EffectLook.Symbol.BadEffect }, special.Symbols);
            Assert.AreEqual(EffectLook.Reach.Three, special.Reach);
            Assert.AreEqual(3, special.Dots.Count, "three dots");

            CollectionAssert.AreEqual(new[] { EffectLook.Symbol.Damage, EffectLook.Symbol.Buff }, ultimate.Symbols);
            Assert.AreEqual(EffectLook.Reach.All, ultimate.Reach);
            Assert.AreEqual(5, ultimate.Dots.Count, "all dots");
            // B4 badges: one per symbol and the mark's chip, 48 apart, arcing (the middle highest), over the rim.
            Assert.AreEqual(2, basic.SymbolRow.childCount, "one symbol badge and the mark, nothing else");
            Assert.AreEqual(3, special.SymbolRow.childCount);
            Assert.AreEqual(46, special.SymbolRow.Find("BadEffect").GetComponent<RectTransform>().sizeDelta.x, 0.01f, "badges 46 px");
            Assert.AreEqual(BattleView.MarkWidth(5), ultimate.SymbolRow.Find("Target mark").GetComponent<RectTransform>().sizeDelta.x, 0.01f);
            // B21: the five-dot chip keeps the still's gap from the badge before it; nothing overlaps.
            var markRect = ultimate.SymbolRow.Find("Target mark").GetComponent<RectTransform>();
            var buff = ultimate.SymbolRow.Find("Buff").GetComponent<RectTransform>();
            var gap = (markRect.anchoredPosition.x - markRect.sizeDelta.x / 2) - (buff.anchoredPosition.x + buff.sizeDelta.x / 2);
            Assert.AreEqual(BattleView.MarkGap, gap, 0.01f, "B21: a gap between the dots pill and the badge before it");
            foreach (var dots in new[] { 1, 3, 5 })
                for (var n = 2; n <= 4; n++)
                {
                    // 93.11: shifted, the row (first badge to the chip's right edge) is centred on the button
                    var shift = BattleView.RowShift(n, BattleView.MarkWidth(dots));
                    var left = BattleView.BadgeAt(0, n, BattleView.UltimateD).x - BattleView.BadgeSize / 2 - shift;
                    var right = BattleView.MarkAt(n, BattleView.MarkWidth(dots), BattleView.UltimateD).x + BattleView.MarkWidth(dots) / 2 - shift;
                    Assert.AreEqual(0, left + right, 0.01f, $"{n} slots, {dots} dots: centred");
                    if (n <= 3) Assert.LessOrEqual(right - left, 180.01f, "93.11: the widest row");
                    var at = BattleView.MarkAt(n, BattleView.MarkWidth(dots), BattleView.UltimateD);
                    var before = BattleView.BadgeAt(n - 2, n, BattleView.UltimateD);
                    Assert.GreaterOrEqual(at.x - BattleView.MarkWidth(dots) / 2 - (before.x + BattleView.BadgeSize / 2), 2 - 0.01f, $"{dots} dots, {n} slots: no overlap");
                }
            var mid = special.SymbolRow.Find("BadEffect").GetComponent<RectTransform>().anchoredPosition;
            var first = special.SymbolRow.Find("Damage").GetComponent<RectTransform>().anchoredPosition;
            Assert.AreEqual(48, mid.x - first.x, 0.01f, "48 apart");
            Assert.AreEqual(10, mid.y - first.y, 0.01f, "the middle one 10 px higher");
            Assert.AreEqual(BattleView.UltimateD / 2 - 5, mid.y, 0.01f, "every row level: the middle badge 5 px under the Ultimate's rim top");
            Assert.AreEqual(basic.SymbolRow.position.y, ultimate.SymbolRow.position.y, 0.01f, "the rows at one height");
        }

        [Test]
        public void ChargingUltimate_B4_IsTheLiveRound_GoldRisingInside_ChargeInTheTag_PaleFlameLifted()
        {
            var fight = AtP0();
            fight.Players[0].Charge = 0;
            screen.BeginYourTurn(fight);
            var ultimate = View.Buttons[2];
            Assert.AreEqual(Look.Charging, ultimate.Look);
            Assert.AreEqual("btn_skill", BattleView.SkillSprite(Look.Charging, Button.Ultimate), "the live round, not the grey one");
            Assert.AreEqual("", ultimate.State.text, "no big number");
            Assert.IsTrue(ultimate.Fill.gameObject.activeSelf);
            Assert.AreEqual(0, ultimate.Fill.fillAmount, 0.001f);
            Assert.AreEqual(0.70f * BattleView.UltimateD, ultimate.Fill.rectTransform.sizeDelta.x, 0.01f, "the glass face");
            Assert.IsTrue(ultimate.ChargeTrack.gameObject.activeSelf, "the track shows at 0");
            Assert.AreEqual(0.45f, ultimate.ChargeTrack.color.a, 0.01f);
            Assert.AreEqual(BattleView.ChargingEmblem, ultimate.Emblem.color, "pale steel flame");
            Assert.AreEqual(10, ultimate.Emblem.rectTransform.anchoredPosition.y, 0.01f, "lifted 10 px over the tag");
            Assert.AreEqual(0.50f * BattleView.UltimateD, ultimate.Emblem.rectTransform.sizeDelta.x, 0.01f);
            // Ready again: the gold fill and the track go; the round itself is gold.
            fight.Players[0].Charge = 100;
            screen.BeginYourTurn(fight);
            Assert.IsFalse(ultimate.ChargeTrack.gameObject.activeSelf);
            Assert.IsFalse(ultimate.Fill.gameObject.activeSelf);
            Assert.AreEqual(Color.white, ultimate.Emblem.color);
            Assert.AreEqual(BattleView.UltFlame * BattleView.UltimateD, ultimate.Emblem.rectTransform.sizeDelta.x, 0.01f);
        }

        // UI Kit 93.4 and 93.8 (OWNER 2026-12-19): gold when ready and when armed, the tag always there and never lifting.
        [Test]
        public void TheUltimate_IsGoldReadyAndArmed_ItsTagStaysPut_DisarmingAndUsingGoBack()
        {
            DestroyScreen();   // built again with the kit loaded
            BuildScreen();
            screen.uiArt = HeroHQ.Screens.Editor.BattleSceneBuilder.UiArt();
            screen.BuildView();
            try
            {
                var fight = AtP0();
                fight.Players[0].Charge = 100;
                screen.BeginYourTurn(fight);
                var b = View.Buttons[2];
                void Looks(string round, string flame, string tag, string words, bool pulses)
                {
                    Assert.AreEqual(round, b.Frame.sprite.name);
                    Assert.AreEqual(flame, b.Emblem.sprite.name);
                    Assert.AreEqual(tag, b.Tag.sprite.name);
                    Assert.AreEqual(words, b.TagText.text);
                    Assert.AreEqual(pulses, b.Glow.GetComponent<Pulse>().enabled);
                    Assert.AreEqual(-70, b.Tag.rectTransform.anchoredPosition.y, 0.01f, "level with NEXT TURN");
                    Assert.AreSame(b.Ui.transform, b.Tag.transform.parent, "outside the lift");
                    Assert.LessOrEqual(b.TagText.preferredWidth, b.Tag.rectTransform.sizeDelta.x - 2 * 8, "the words fit");
                    Assert.Less(b.Tag.rectTransform.sizeDelta.x / 2 + 20, BattleView.GapSpecialUltimate / 2 + 60, "clear of NEXT TURN");
                }
                Looks("btn_ult_ready", "emblem_flame_navy", "tag_ult_gold", "ULTIMATE", true);
                screen.TapButton(Button.Ultimate);
                Assert.AreEqual(Look.Armed, LookOf(Button.Ultimate));
                Looks("btn_ult_armed", "emblem_flame_navy", "tag_ult_gold", "ULTIMATE", false);
                Assert.IsTrue(b.Glow.gameObject.activeSelf, "armed stays gold");
                Assert.AreEqual(BattleView.ArmedLift, b.Lift.anchoredPosition.y, 0.01f);
                screen.TapEmpty();
                Looks("btn_ult_ready", "emblem_flame_navy", "tag_ult_gold", "ULTIMATE", true);
                fight.Players[0].Charge = 0;
                screen.BeginYourTurn(fight);
                Looks("btn_skill", "emblem_flame", "tag_dark", "ULTIMATE <color=#FFD23F>0</color>", true);
                Assert.IsFalse(b.Glow.gameObject.activeSelf);
                Assert.IsNull(View.Buttons[0].Tag);
                Assert.IsNull(View.Buttons[1].Tag, "the Ultimate only");
            }
            finally { BattleView.SetUiArt(null); }
        }

        // UI Kit 93.5 (OWNER 2026-12-19): the button fills, flashes and settles, once per fill.
        [Test]
        public void TheFillBurst_PlaysOncePerFill_OnYourTurnOnly_AndATapEndsIt()
        {
            var fight = AtP0();
            var burst = View.Buttons[2].Burst;
            var p0 = fight.Players[0];
            void Turn(double charge)
            {
                p0.Charge = charge;
                View.ShowActing(p0);
                screen.BeginYourTurn(fight);
            }
            Turn(62);
            Assert.IsFalse(burst.Playing, "not full yet");
            View.HideButtons();
            View.ShowActing(fight.Enemies[0]);
            View.ShowEvent(Charged(p0, 100), new Playback(fight), 0.4f);
            Assert.IsFalse(burst.Playing, "never on an enemy's turn");

            Turn(100);
            Assert.IsTrue(burst.Playing, "filled since it was last shown");
            Assert.AreEqual(0.62f, View.Buttons[2].Fill.fillAmount, 0.001f, "it starts at the charge last shown");
            Assert.AreEqual(Look.UltimateReady, LookOf(Button.Ultimate), "and takes taps as ready");
            burst.Advance(BattleView.RailSlideSeconds + UltBurst.FillSeconds / 2);
            Assert.AreEqual(0.81f, View.Buttons[2].Fill.fillAmount, 0.001f, "half-way");
            burst.Advance(UltBurst.FillSeconds / 2 + 0.001f);
            Assert.AreEqual("ULTIMATE", View.Buttons[2].TagText.text, "full");
            Assert.IsTrue(burst.Flash.gameObject.activeSelf && burst.Ring.gameObject.activeSelf);
            burst.Advance(UltBurst.Seconds - UltBurst.FillSeconds);
            Assert.IsFalse(burst.Playing || burst.Flash.gameObject.activeSelf || burst.Ring.gameObject.activeSelf, "0.5 s in all");
            Assert.AreEqual(Vector3.one, burst.Tag.localScale);
            Assert.LessOrEqual(BattleView.SkillCentreY + 800 + UltBurst.RingTo / 2, 1080, "the ring stays on the screen");

            View.HideButtons();
            Turn(100);
            Assert.IsFalse(burst.Playing, "still full, not used: once per fill");

            // Used and filled again before the rail came back: a new fill, from where the use left it.
            View.HideButtons();
            View.ShowEvent(Charged(p0, 0), new Playback(fight), 0.4f);
            Turn(100);
            Assert.IsTrue(burst.Playing, "a new fill");
            Assert.AreEqual(0, View.Buttons[2].Fill.fillAmount, 0.001f);
            screen.TapButton(Button.Ultimate);
            Assert.IsFalse(burst.Playing, "a tap ends it");
            Assert.AreEqual(Look.Armed, LookOf(Button.Ultimate), "and arms at once");
            Assert.IsFalse(View.Buttons[2].Fill.gameObject.activeSelf);
        }

        static FightEvent Charged(Fighter who, double charge)
        {
            var e = new FightEvent(FightEventKind.ChargeChanged, who);
            typeof(FightEvent).GetProperty(nameof(FightEvent.Charge)).SetValue(e, charge);
            return e;
        }

        [Test]
        public void Buttons_ASelfSkill_ShowsARingNotADot()
        {
            var fight = AtP0((id, h) =>
            {
                if (id == "p0") Pieces(h, "basic", "{ do: 'effect', target: 'self', effect: 'defense_up', turns: 2 }");
            });
            screen.BeginYourTurn(fight);
            var basic = View.Buttons[0];

            CollectionAssert.AreEqual(new[] { EffectLook.Symbol.Buff }, basic.Symbols);
            Assert.AreEqual(EffectLook.Reach.Self, basic.Reach);
            Assert.AreEqual(1, basic.Dots.Count);
            StringAssert.Contains("Ring", basic.Dots[0].sprite.texture.name, "self is a hollow ring, not a dot");
            StringAssert.Contains("Rounded", View.Buttons[1].Dots[0].sprite.texture.name, "a target is a filled dot");
        }

        [Test]
        public void Buttons_HiddenWhenNotChoosing_KeepTheirFaceWhileTheyLeave_AndComeBackWithTheNextChoice()
        {
            // P2b-04 (17.3.1): hidden, not greyed. They keep what they showed while they slide out (a blank grey button
            // sliding away would look wrong); the next choice redraws them.
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            Assert.IsTrue(View.Buttons.All(b => b.Symbols.Count > 0 && b.Dots.Count > 0), "set-up: every button has them");

            View.HideButtons();
            Assert.IsTrue(View.Buttons.All(b => b.Look == Look.Hidden));
            Assert.IsTrue(View.Buttons.All(b => b.Symbols.Count > 0), "still drawn while they leave");

            screen.BeginYourTurn(fight);
            Assert.IsTrue(View.ButtonsShown);
            Assert.IsTrue(View.Buttons.All(b => b.Look != Look.Hidden && b.Symbols.Count > 0 && b.Dots.Count > 0), "back with the next choice");
        }

        [Test]
        public void TheButtons_AreOnScreenOnlyWhileYourHeroChooses_SlidingInAndOutInTwoTenths()
        {
            var fight = AtP0();
            var box = View.RailBox.GetComponent<Mover>();
            var away = new Vector2(0, -BattleView.RailDrop);
            Assert.IsFalse(View.ButtonsShown, "a fight starts with them away");
            Assert.IsFalse(View.ButtonsTakeTaps);
            Assert.AreEqual(away, View.RailBox.anchoredPosition, "put away at once, not slid");
            Assert.AreEqual(0.2f, BattleView.RailSlideSeconds, "17.15 B95");

            screen.BeginYourTurn(fight);
            Assert.IsTrue(View.ButtonsShown);
            Assert.IsTrue(View.ButtonsTakeTaps);
            Assert.AreEqual(Vector2.zero, box.Home, "sliding in");
            box.Advance(0.1f);
            Assert.Greater(View.RailBox.anchoredPosition.y, away.y, "on the way");
            Assert.Less(View.RailBox.anchoredPosition.y, 0, "not there yet");
            box.Advance(0.11f);
            Assert.AreEqual(Vector2.zero, View.RailBox.anchoredPosition, "in");
            screen.TapButton(Button.Basic);                       // arming redraws them; nothing slides again
            Assert.IsFalse(box.Moving);

            screen.TapHero(fight.Enemies[0]);                     // commits
            Assert.IsFalse(View.ButtonsShown);
            Assert.IsFalse(View.ButtonsTakeTaps, "no tap reaches them from the moment you commit");
            box.Advance(0.21f);
            Assert.AreEqual(away, View.RailBox.anchoredPosition, "out");
        }

        [Test]
        public void OutsideYourChoice_TheWholeRailIsOffTheScreen_AndTakesNoTap()
        {
            // 17.15 B95 (OWNER 2026-12-19): no band at all while nobody of yours chooses; the rail leaves with its words on.
            var fight = AtP0();
            Assert.IsNull(View.BottomBand.Find("Acting corner"), "the old slanted corner is removed");
            Assert.AreEqual(1, View.BottomBand.childCount, "everything in the band is in the box that slides");
            var corners = new Vector3[4];
            void Away(string when)
            {
                View.RailBox.GetComponent<Mover>().Advance(1);
                Assert.IsFalse(View.RailBox.GetComponent<CanvasGroup>().blocksRaycasts, when + ": no tap reaches it");
                ((RectTransform)View.Canvas.transform).GetWorldCorners(corners);
                var bottom = corners[0].y;
                foreach (var g in View.RailBox.GetComponentsInChildren<UnityEngine.UI.Graphic>())
                {
                    g.rectTransform.GetWorldCorners(corners);
                    Assert.LessOrEqual(corners.Max(c => c.y), bottom, $"{when}: {g.name} is under the screen's bottom edge");
                }
            }
            Away("nobody acting");
            View.ShowActing(fight.Enemies[0]);
            Away("a rival's turn");
            screen.BeginYourTurn(fight);
            Assert.AreEqual(Vector2.zero, View.RailBox.GetComponent<Mover>().Home, "your choice: the rail comes up");
            screen.TapButton(Button.Basic);
            var hint = View.InfoStrip.text;
            screen.TapHero(fight.Enemies[0]);
            Assert.AreEqual(hint, View.InfoStrip.text, "it leaves with its words, not as an empty band");
            Away("committed, your hero plays");
            View.ShowActing(null);
            Away("at the result");
        }

        // B29 option 2 (OWNER 2026-12-10): the acting hero's body in front of every other body; the rest far to near; plates stay above all.
        [Test]
        public void TheActingHerosFigure_IsDrawnInFront_TheRestFarToNear()
        {
            var fight = AtP0();
            foreach (var acting in new[] { fight.Players[0], fight.Enemies[0] })
            {
                View.ShowActing(acting);
                var bodies = View.Figures.Values.OrderBy(f => f.Root.GetSiblingIndex()).ToList();
                Assert.AreSame(View.Figures[acting], bodies.Last(), "the acting hero last");
                for (int i = 1; i < bodies.Count - 1; i++)
                    Assert.GreaterOrEqual(bodies[i - 1].Rest.y, bodies[i].Rest.y, "the others far to near");
                Assert.AreSame(View.Figures[acting].Root.parent, bodies[0].Root.parent);
                Assert.Greater(View.Figures[acting].PlateRoot.parent.GetSiblingIndex(), View.Figures[acting].Root.parent.GetSiblingIndex(), "plates above figures");
                // B41: in one canvas Unity's batching drew a nearer body over the acting one; a nested canvas per body
                // (no sorting override) makes the bodies draw in exactly this order.
                foreach (var body in bodies)
                    Assert.IsFalse(body.Root.GetComponent<Canvas>().overrideSorting, "each body its own canvas, in the hierarchy's order");
            }
        }

        // B54 (QA 2026-12-14): while your hero waits for a skill choice its body is still the last drawn.
        [Test]
        public void B54_WhileChoosing_TheActingBodyIsLast()
        {
            var fight = AtP0();
            View.ShowActing(fight.Acting);
            screen.BeginYourTurn(fight);
            var bodies = View.Figures.Values.OrderBy(f => f.Root.GetSiblingIndex()).ToList();
            Assert.AreSame(View.Figures[fight.Acting], bodies.Last(), "the acting hero last while choosing");
        }

        [Test]
        public void TheRail_ComesBackWithTheStartHint_NotTheLastSkillsWords()
        {
            var fight = AtP0();
            View.ShowActing(fight.Acting);
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);
            screen.TapHero(fight.Enemies[0]);
            View.ShowActing(fight.Enemies[0]);
            View.ShowActing(fight.Players[0]);
            screen.BeginYourTurn(fight);
            Assert.AreEqual("P0'S TURN", View.TurnLine.text);
            Assert.AreEqual("", View.SkillName.text);
            Assert.AreEqual(BattleView.StartHint, View.InfoStrip.text);
        }

        [Test]
        public void ANewFight_StartsWithTheButtonsAway_EvenIfTheLastOneWasQuitMidSlide()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);                          // sliding in, never finished
            View.ShowFight(fight, fight.Data.Board);
            Assert.IsFalse(View.ButtonsShown);
            Assert.IsFalse(View.RailBox.GetComponent<Mover>().Moving);
            Assert.AreEqual(new Vector2(0, -BattleView.RailDrop), View.RailBox.anchoredPosition);
        }

        [Test]
        public void ATapOnAHeroYouCantPick_ShakesItAndDoesNothingElse_AndThePickableOnesDontShake()
        {
            var fight = AtP0();
            var e = fight.Enemies;
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);                       // e3 and e4 are covered by the front row
            var covered = F(e[3]);
            Assert.IsFalse(covered.Root.TryGetComponent<Mover>(out _), "nothing has moved it yet");

            screen.TapHero(e[3]);
            Assert.AreEqual(BattleScreen.FrontRowFirst, screen.Reason);
            Assert.IsNull(screen.Committed, "nothing committed");
            var mover = covered.Root.GetComponent<Mover>();
            Assert.IsTrue(mover.Moving, "it shakes");
            mover.Advance(0.025f);
            Assert.AreNotEqual(covered.Rest, covered.Root.anchoredPosition, "off its square mid-shake");
            mover.Advance(1);
            Assert.AreEqual(covered.Rest, covered.Root.anchoredPosition, "back on its square");
            Assert.IsFalse(F(e[1]).Root.TryGetComponent<Mover>(out _), "nobody else moved");
        }

        [Test]
        public void ButtonSymbols_ReDrawOnlyWhenTheSkillChanges()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            var before = View.Buttons[0].SymbolRow.GetChild(0);
            screen.TapButton(Button.Basic);                     // arming redraws the button's look, not its symbols
            Assert.AreSame(before, View.Buttons[0].SymbolRow.GetChild(0));
        }

        [Test]
        public void NoWordInTheBattle_IsThickenedByCode()   // card 106: the label font is already extra bold; Unity's made-up bold smears it (the cut-in lettering's bold italic is only its fallback without Bangers)
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);
            View.ShowBanner("Strix uses Mark");
            View.ShowCard(HeroCard.Of(fight.Data, fight.Players[0], true));
            foreach (var text in View.Canvas.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                Assert.That(text.fontStyle, Is.Not.EqualTo(FontStyle.Bold), text.name + ": " + text.text);
        }

        [Test]
        public void ButtonBadges_B4_SitOverTheRim_ClearOfTheNumber_AndInsideTheScreen()
        {
            var fight = AtP0();
            fight.Players[0].Cooldown = 2;
            screen.BeginYourTurn(fight);
            foreach (var b in View.Buttons)
            {
                var centre = Within(b, b.Rect).center;
                foreach (RectTransform badge in b.SymbolRow)
                {
                    var r = Within(b, badge);
                    Assert.Greater(r.yMax, centre.y + b.Diameter / 2, $"{b.Kind}: {badge.name} breaks over the rim");
                    if (b.State.text != "") Assert.Greater(r.yMin, centre.y - 2 + b.State.fontSize * 0.36f, $"{b.Kind}: {badge.name} over the number's glyphs (cap height about 0.72 em)");
                    // the band's right edge is the safe area's right − 90: nothing of the group past it
                    var fromRight = ((RectTransform)b.Rect.parent).anchoredPosition.x + (r.xMax - centre.x);
                    Assert.LessOrEqual(fromRight, 0, $"{b.Kind}: {badge.name} past the band's right");
                }
            }
        }

        [Test]
        public void SkillButtons_B4_CentresGapsSizes_NoNames()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            Assert.AreEqual(new[] { 152f, 152f, 176f }, View.Buttons.Select(b => b.Diameter).ToArray());
            var roots = View.Buttons.Select(b => (RectTransform)b.Rect.parent).ToList();
            Assert.AreEqual(new Vector2(196, 196), roots[0].sizeDelta, "D + 2 x 22");
            Assert.AreEqual(new Vector2(220, 220), roots[2].sizeDelta);
            Assert.AreEqual(198, roots[1].anchoredPosition.x - roots[0].anchoredPosition.x, 0.01f, "Basic to Special 198");
            Assert.AreEqual(220, roots[2].anchoredPosition.x - roots[1].anchoredPosition.x, 0.01f, "Special to Ultimate 220");
            Assert.AreEqual(-124, roots[2].anchoredPosition.x, 0.01f, "the Ultimate's centre 214 in from the screen's right");
            Assert.IsTrue(roots.All(r => Mathf.Approximately(r.anchoredPosition.y, -152)), "one centre line at y 952");
            foreach (var root in roots)   // the Ultimate's tag says its kind, not its name (OWNER 2026-12-19)
                Assert.IsEmpty(root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Where(t => t.text.Length > 3 && !t.text.StartsWith("ULTIMATE")), "no names on the buttons");
            var basic = View.Buttons[0];
            screen.TapButton(Button.Basic);
            Assert.AreEqual(12, basic.Rect.anchoredPosition.y, 0.01f, "armed lifts 12 px");
        }

        [Test]
        public void TheRail_B4_ArmedName_LeadsTheHint_InGold_AndTheSentenceLosesIt()
        {
            var fight = AtP0();
            View.ShowActing(fight.Acting);
            screen.BeginYourTurn(fight);
            Assert.IsFalse(View.SkillName.gameObject.activeSelf, "no name before arming");
            Assert.IsTrue(View.RailFace.gameObject.activeInHierarchy, "the face on the rail");
            screen.TapButton(Button.Basic);
            var skill = fight.Options[0].Skill;
            Assert.AreEqual(skill.Name.ToUpperInvariant(), View.SkillName.text);
            Assert.AreEqual(BattleView.SkillGold, View.SkillName.color);
            Assert.AreEqual(Hint(skill), View.InfoStrip.text);
            var title = View.TurnLine.rectTransform;
            var name = View.SkillName.rectTransform;
            Assert.AreEqual(title.anchoredPosition.x + title.sizeDelta.x + 26, name.anchoredPosition.x, 0.01f, "26 px after the title");
            Assert.AreEqual(name.anchoredPosition.x + name.sizeDelta.x + 12, View.InfoStrip.rectTransform.offsetMin.x, 0.01f, "the hint 12 px after");
        }

        // Fit test (every screen, each width), B20: the rail is laid out by the view's own code in the band the device
        // draws (the screen less the 90 px margins), with the device's fonts and styles, and the hint is measured in that
        // box at the size the view chose: the first clause on one line at 2340 and wider, two at most at 1920 (listed),
        // never under 32 px; Return to Sender on one line at 1920 (QA 2026-12-09).
        [Test]
        public void TheRail_B4_EveryRealSkill_FitsItsWords_AtEveryWidth()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            View.TurnLine.font = HeroHQ.Screens.Editor.BattleSceneBuilder.LetteringFont();
            View.SkillName.font = HeroHQ.Screens.Editor.BattleSceneBuilder.LabelFont();
            View.InfoStrip.font = HeroHQ.Screens.Editor.BattleSceneBuilder.SentenceFont();
            var misses = new List<string>();
            var twoLines = new List<string>();
            foreach (var width in new[] { 1920f, 2340f, 2400f, 2520f })
                foreach (var hero in Real().Heroes.Values)
                    foreach (var skill in new[] { hero.Basic, hero.Special, hero.Ultimate })
                    {
                        View.TurnLine.text = $"{hero.ShortName}'s turn".ToUpperInvariant();
                        View.SkillName.text = skill.Name.ToUpperInvariant();
                        View.InfoStrip.text = Hint(skill);
                        View.LayoutRail(width - 2 * 90);
                        var box = View.InfoStrip.rectTransform.sizeDelta;
                        var size = View.InfoStrip.fontSize;
                        Assert.GreaterOrEqual(size, BattleView.HintMin);
                        var gen = View.InfoStrip.cachedTextGeneratorForLayout;
                        gen.Populate(View.InfoStrip.text, View.InfoStrip.GetGenerationSettings(new Vector2(box.x, 0)));
                        var lines = gen.lineCount;
                        var name = $"{hero.ShortName} {skill.Name} at {width} ({size} px in {box.x:0})";
                        // Measured in the box the phone draws (B20). B18's approved Shield Wall words still take three lines at
                        // 1920 and two at 2340 (measured 2026-12-09): named here, back with the owner.
                        var known = hero.ShortName == "Halvard" && skill.Name == "Shield Wall";
                        if (!known && (lines > 2 || (lines > 1 && width != 1920f))) misses.Add($"{name}: {lines} lines");
                        else if (lines > 1) twoLines.Add(name);
                    }
            Assert.IsEmpty(misses, string.Join("; ", misses));
            Assert.IsFalse(twoLines.Any(n => n.StartsWith("Skipjack Return to Sender")), "B20: Return to Sender on one line at 1920");
            TestContext.WriteLine("Two lines at 1920: " + (twoLines.Count == 0 ? "none" : string.Join("; ", twoLines)));
        }

        [Test]
        public void TheRailHint_IsInThePlainSans()
        {
            var other = new GameObject("Plain sans");
            try
            {
                var built = other.AddComponent<BattleScreen>();
                built.sentenceFont = HeroHQ.Screens.Editor.BattleSceneBuilder.SentenceFont();
                built.BuildView();
                StringAssert.Contains("Barlow-Medium", built.View.InfoStrip.font.name, "B20: plain Barlow, as the still");
            }
            finally { UnityEngine.Object.DestroyImmediate(other); BattleView.SentenceFont = null; }
        }

        [Test]
        public void TheSeed_ShowsOnlyInDebugBuilds()
        {
            Assert.AreEqual(Debug.isDebugBuild, View.Seed.gameObject.activeSelf, "debug text never in a release build");
        }

        // B4: the hint without the skill's name (the gold name leads it).
        internal static string Hint(SkillDef skill) => BattleView.RailClause(BattleView.RailHintOf(skill), skill.Name);

        // A box's place inside its button (x from the left, y up from the bottom), whatever the canvas scale.
        static Rect Within(BattleView.SkillButton b, RectTransform box)
        {
            var corners = new Vector3[4];
            box.GetLocalCorners(corners);
            var low = (Vector2)b.Rect.InverseTransformPoint(box.TransformPoint(corners[0]));
            var high = (Vector2)b.Rect.InverseTransformPoint(box.TransformPoint(corners[2]));
            var origin = -Vector2.Scale(b.Rect.pivot, b.Rect.sizeDelta);   // the button's left-bottom corner in its own space
            return Rect.MinMaxRect(low.x - origin.x, low.y - origin.y, high.x - origin.x, high.y - origin.y);
        }

        [Test]
        public void TheTurnLine_SaysTheShortName_WhenTheHeroHasOne()
        {
            var fight = AtP0((id, h) =>
            {
                if (id == "p0") { h["name"] = "Pelagia Stormborn"; h["short_name"] = "Pelagia"; }
            });
            View.ShowActing(fight.Acting);
            screen.BeginYourTurn(fight);
            Assert.AreEqual("PELAGIA'S TURN", View.TurnLine.text, "the left line, on your own choice");
        }

        [Test]
        public void OnAnEnemysTurn_TheButtonsAreHidden_AndNoTapDoesAnything()
        {
            var fight = AtP0();
            screen.BeginYourTurn(fight);
            screen.TapButton(Button.Basic);
            screen.TapHero(fight.Enemies[0]);
            var first = screen.Committed.Value;
            fight.Act(first);
            fight.AdvanceToChoice();
            Assert.AreEqual(Side.Enemy, fight.Acting.Side, "set-up: e0 is next");

            Assert.Throws<InvalidOperationException>(() => screen.BeginYourTurn(fight));
            screen.TapButton(Button.Basic);
            screen.TapHero(fight.Players[0]);
            screen.TapEmpty();
            Assert.IsNull(screen.Armed);
            Assert.AreSame(first.Target, screen.Committed.Value.Target, "nothing new committed");
            foreach (var b in View.Buttons) Assert.AreEqual(Look.Hidden, b.Look, "hidden, not greyed (P2b-04)");
            Assert.IsFalse(View.ButtonsShown);
            Assert.IsFalse(View.ButtonsTakeTaps, "no tap reaches a hidden button");
        }

        // ---- the real fight, played through the taps ---------------------------------------------------------------

        static GameData real;
        static GameData Real()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));
        }

        [Test]
        public void TheGreekStrike_PlayedThroughTheTaps_EveryShape_TheTapsGiveTheChoiceTheyWereAimedAt()
        {
            // Your side taps what EnemyAI would pick, through the screen, with exactly 17.5's taps for each shape; the
            // enemy side plays by EnemyAI. Each commit must equal the choice aimed at, no earlier tap may commit, and the
            // glow must equal Options' choosable list every time (S8). Five seeds, so all three shapes come up.
            var data = Real();
            var players = data.Teams["greek_strike"];
            var enemies = data.Teams["enemy_crew"];
            var shapes = new HashSet<string>();

            for (var seed = 1; seed <= 5; seed++)
            {
                var fight = Fight.Create(data, players, enemies, seed);
                var playback = new Playback(fight);
                View.ShowFight(fight, fight.Data.Board);
                playback.Apply(fight.StartEvents);
                for (var turn = 0; turn < MaxTurns && fight.Outcome == Outcome.Going; turn++)
                {
                    playback.Apply(fight.AdvanceToChoice());
                    if (fight.Acting == null) break;
                    var choice = EnemyAI.Choose(fight);
                    if (fight.Acting.Side == Side.Player)
                    {
                        screen.BeginYourTurn(fight);
                        var option = fight.Options[(int)choice.Button];
                        screen.TapButton(choice.Button);
                        Assert.IsNull(screen.Committed, $"seed {seed}: arming committed");
                        foreach (var hero in All(fight).Where(h => !h.KnockedOut))
                            Assert.AreEqual(option.Choosable.Contains(hero), F(hero).Glow.activeSelf, $"seed {seed}: {hero}'s glow");

                        var area = option.Skill.Pieces.Any(p => p.Target == "enemy_and_neighbours");
                        if (!option.NeedsChoice)
                        {
                            shapes.Add("no choice");
                            screen.TapButton(choice.Button);
                        }
                        else
                        {
                            shapes.Add(area ? "area" : "one hero");
                            screen.TapHero(choice.Target);
                            if (area)
                            {
                                Assert.IsNull(screen.Committed, $"seed {seed}: the area skill's first tap committed");
                                screen.TapHero(choice.Target);
                            }
                        }
                        Assert.IsTrue(screen.Committed.HasValue, $"seed {seed}: {fight.Acting}'s {choice.Button} never committed");
                        Assert.AreEqual(choice.Button, screen.Committed.Value.Button);
                        Assert.AreSame(option.NeedsChoice ? choice.Target : null, screen.Committed.Value.Target);
                        choice = screen.Committed.Value;
                    }
                    playback.Apply(fight.Act(choice));
                    View.SyncAfterAction(fight, playback);
                }
                Assert.AreNotEqual(Outcome.Going, fight.Outcome, $"seed {seed}: the fight should end");
            }
            CollectionAssert.AreEquivalent(new[] { "one hero", "area", "no choice" }, shapes, "all three shapes played");
        }
    }
}

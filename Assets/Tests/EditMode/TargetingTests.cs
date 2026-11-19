using System;
using System.Linq;
using HeroHQ.Rules;
using NUnit.Framework;
using static HeroHQ.Tests.TestFights;

namespace HeroHQ.Tests
{
    // P1-08 (03 Architecture 4.12): who a skill may or must hit. 02 GDD 11 test 15 (targeting part) and
    // 02 GDD 10.6 questions 9 and 10. Slots are 0..4 in square order (F1 → F5, then B1 → B5). P2b-07: on the board
    // (02 GDD 2 *The board*); the test fights stand on Q12's 3-2 (F1, F3, F5 · B2, B4) unless a test names squares.
    public class TargetingTests
    {
        // ---- set-up helpers -----------------------------------------------------------------------------

        /// <summary>Everyone slow and equal, so nobody acts unless a test asks. Players p0..p4, enemies e0..e4.</summary>
        static Fight NewTestFight(string[] playerSquares = null, string[] enemySquares = null) => NewFight(
            new[] { ("p0", 100), ("p1", 100), ("p2", 100), ("p3", 100), ("p4", 100) },
            new[] { ("e0", 100), ("e1", 100), ("e2", 100), ("e3", 100), ("e4", 100) },
            playerSquares: playerSquares, enemySquares: enemySquares);

        /// <summary>Both sides on the squares written "F1 F3 F5 B2 B4" (in square order).</summary>
        static Fight On(string squares) => NewTestFight(squares.Split(' '), squares.Split(' '));

        /// <summary>The enemy standing on <paramref name="square"/>.</summary>
        static Fighter Enemy(Fight fight, string square) => fight.Enemies.Single(f => f.Square == square);

        /// <summary>The slot numbers of a list of fighters, as a plain array (so a test reads "slots 0, 1, 2").</summary>
        static int[] Slots(System.Collections.Generic.IEnumerable<Fighter> fighters) => fighters.Select(f => f.Slot).ToArray();

        static Fighter Knock(Fighter f)
        {
            f.KnockedOut = true;
            f.Health = 0;
            return f;
        }

        // ---- squares and rows (P2b-07; 02 GDD 2 *The board*) -----------------------------------------------

        // P2b-07 replaces P2a-01's lane-map tests (Create_GivesEachBackHeroTheFrontSlotsCoveringThem…, ACopyOfTheFight_KeepsTheCover,
        // Create_PutsTheFirstSlotsInFront…): a fighter now carries its square, and the row is read from it (F front, B back).
        [TestCase("F1 F3 F5 B2 B4", new[] { Row.Front, Row.Front, Row.Front, Row.Back, Row.Back })]
        [TestCase("F2 F4 B1 B3 B5", new[] { Row.Front, Row.Front, Row.Back, Row.Back, Row.Back })]
        [TestCase("F1 F2 F3 F4 F5", new[] { Row.Front, Row.Front, Row.Front, Row.Front, Row.Front })]
        [TestCase("B1 B2 B3 B4 B5", new[] { Row.Back, Row.Back, Row.Back, Row.Back, Row.Back })]
        public void Create_PutsEachHeroOnTheirSquare_AndTheRowIsReadFromIt(string squares, Row[] expected)
        {
            var fight = On(squares);

            foreach (var team in new[] { fight.Players, fight.Enemies })
            {
                Assert.AreEqual(squares.Split(' '), team.Select(f => f.Square).ToArray());
                Assert.AreEqual(new[] { 0, 1, 2, 3, 4 }, Slots(team), "slots follow square order");
                Assert.AreEqual(expected, team.Select(f => f.Row).ToArray());
            }
        }

        [Test]
        public void ACopyOfTheFight_KeepsTheSquares()
        {
            var copy = NewTestFight().Copy();
            Assert.AreEqual(new[] { "F1", "F3", "F5", "B2", "B4" }, copy.Enemies.Select(f => f.Square).ToArray());
            Assert.IsTrue(Targeting.Covered(copy, copy.Players[4]));
        }

        [Test]
        public void Create_GivesEveryFighterTheirMaxHealth_AndStartsFull()
        {
            var fight = NewTestFight();

            Assert.IsTrue(fight.Players.Concat(fight.Enemies).All(f => f.MaxHealth == 1000000 && f.Health == f.MaxHealth));
        }

        [Test]
        public void Copy_KeepsRowAndMaxHealth()
        {
            var fight = On("F1 B1 B2 B3 B4");

            var copy = fight.Copy();

            Assert.AreEqual(Row.Back, copy.Enemies[3].Row);
            Assert.AreEqual(1000000, copy.Enemies[3].MaxHealth);
        }

        // ---- a chosen enemy: front row first (02 GDD 2, 7.2) -------------------------------------------

        [Test]
        public void Choosable_FrontRowFirst_WhileAFrontRowHeroStands()
        {
            var fight = NewTestFight();

            Assert.AreEqual(new[] { 0, 1, 2 }, Slots(Targeting.Choosable(fight, fight.Players[0], reachesBackRow: false)));
        }

        [Test]
        public void Choosable_WorksTheSameForTheEnemySide_AgainstTheirOpponents()
        {
            var fight = NewTestFight(ThreeTwo, TwoThree);

            // an enemy acting aims at the players' 3-2: slots 0, 1, 2
            Assert.AreEqual(new[] { 0, 1, 2 }, Slots(Targeting.Choosable(fight, fight.Enemies[0], false)));
            // a player acting aims at the enemies' 2-3: slots 0, 1
            Assert.AreEqual(new[] { 0, 1 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_OneStandingFrontHero_IsTheOnlyChoice()
        {
            var fight = NewTestFight();
            Knock(fight.Enemies[0]);
            Knock(fight.Enemies[2]);

            Assert.AreEqual(new[] { 1 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_FrontRowDown_OpensTheBackRow()
        {
            var fight = NewTestFight();
            foreach (var f in fight.Enemies.Take(3)) Knock(f);

            Assert.AreEqual(new[] { 3, 4 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_ReachesTheBackRow_MeansEveryStandingEnemy()
        {
            var fight = NewTestFight();
            Knock(fight.Enemies[1]);

            Assert.AreEqual(new[] { 0, 2, 3, 4 }, Slots(Targeting.Choosable(fight, fight.Players[0], reachesBackRow: true)));
        }

        [Test]
        public void Choosable_LeavesOutKnockedOutHeroes()
        {
            var fight = NewTestFight();
            Knock(fight.Enemies[0]);

            Assert.AreEqual(new[] { 1, 2 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        // ---- cover on the board (P2b-07; 02 GDD 2, OWNER 2026-11-18 board grill Q6; 02 GDD 11 test 15) ----------
        // The three tests below kept their expectations through P2b-07: on Q12's squares the owner's worked example gives the
        // same answers as 2a's lane map did. Renamed from Choosable_3to2_F1AndF2Down_B4CanBePicked_B5Cannot and
        // Choosable_3to2_F1AndF3Down_NeitherBackHeroCanBePicked, whose names used 2a's slot names.

        [Test]
        public void Choosable_Test15_F1AndF3Down_OpensB2_ButB4IsStillCoveredByF5()
        {
            var fight = NewTestFight();
            Knock(Enemy(fight, "F1"));
            Knock(Enemy(fight, "F3"));

            // F5 still stands: it is pickable, B2 (covered by F1 + F2 + F3, F2 empty) is open, B4 (F3 + F4 + F5) is not
            Assert.AreEqual(new[] { 2, 3 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_Test15_F1AndF5Down_F3AloneCoversBothBackHeroes()
        {
            var fight = NewTestFight();
            Knock(Enemy(fight, "F1"));
            Knock(Enemy(fight, "F5"));

            // the middle hero touches B2 and B4: only they can be picked
            Assert.AreEqual(new[] { 1 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_Test15_F3Down_KeepsB2AndB4Covered()
        {
            var fight = NewTestFight();
            Knock(Enemy(fight, "F3"));

            Assert.AreEqual(new[] { 0, 2 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_Test15_ABackHeroWithNobodyInFront_IsOpenFromTheStart()
        {
            // B3 is covered by F2; B4 (F3 + F4 + F5) and B5 (F4 + F5) have empty squares in front: an empty square covers nothing
            var fight = On("F1 F2 B3 B4 B5");

            Assert.AreEqual(new[] { 0, 1, 3, 4 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
            Assert.IsFalse(Targeting.Covered(fight, Enemy(fight, "B4")));
            Assert.IsTrue(Targeting.Covered(fight, Enemy(fight, "B3")));
        }

        [Test]
        public void Choosable_Test15_AllFiveBehind_AreAllOpen_AndAllFiveInFront_AreAllPickable()
        {
            // Q5: a placement that protects nobody simply protects nobody
            var back = On("B1 B2 B3 B4 B5");
            Assert.AreEqual(new[] { 0, 1, 2, 3, 4 }, Slots(Targeting.Choosable(back, back.Players[0], false)));
            var front = On("F1 F2 F3 F4 F5");
            Assert.AreEqual(new[] { 0, 1, 2, 3, 4 }, Slots(Targeting.Choosable(front, front.Players[0], false)));
        }

        [Test]
        public void Choosable_Test15_AKnockedOutHerosSquareStaysEmpty_AndNobodyMovesOntoIt()
        {
            var fight = NewTestFight();
            var squares = fight.Enemies.Select(f => f.Square).ToArray();
            Knock(Enemy(fight, "F3"));

            Assert.AreEqual(squares, fight.Enemies.Select(f => f.Square).ToArray(), "every hero keeps their square");
            Assert.IsFalse(Targeting.Opponents(fight, fight.Players[0]).Any(f => f.Square == "F3"), "F3 is empty");
        }

        [Test]
        public void Choosable_TheCoverRuleWorksTheSameForTheEnemySide()
        {
            var fight = NewTestFight();
            Knock(fight.Players[0]);
            Knock(fight.Players[1]);

            Assert.AreEqual(new[] { 2, 3 }, Slots(Targeting.Choosable(fight, fight.Enemies[0], false)));
        }

        [Test]
        public void Choosable_AReachingSkill_StillPicksAnyone_BehindACoveringHero()
        {
            var fight = NewTestFight();

            Assert.AreEqual(new[] { 0, 1, 2, 3, 4 }, Slots(Targeting.Choosable(fight, fight.Players[0], reachesBackRow: true)));
        }

        // P2b-07 replaces 2a's lane-map version of this test (a map per formation) with 02 GDD 2's cover table (Q6):
        // each back square with exactly the front squares covering it, the rest of the five on other back squares.
        [TestCase("B1", "F1 F2", "F1 F2 B1 B4 B5")]
        [TestCase("B2", "F1 F2 F3", "F1 F2 F3 B2 B5")]
        [TestCase("B3", "F2 F3 F4", "F2 F3 F4 B1 B3")]
        [TestCase("B4", "F3 F4 F5", "F3 F4 F5 B1 B4")]
        [TestCase("B5", "F4 F5", "F4 F5 B1 B2 B5")]
        public void Covered_WhileAnyCoveringHeroStands_AndOpenWhenAllAreDown(string backSquare, string covering, string squares)
        {
            var fight = On(squares);
            var back = Enemy(fight, backSquare);
            var cover = covering.Split(' ');
            Assert.IsTrue(Targeting.Covered(fight, back), $"{backSquare} covered at the start");

            for (var k = 0; k < cover.Length - 1; k++)
            {
                Knock(Enemy(fight, cover[k]));
                Assert.IsTrue(Targeting.Covered(fight, back), $"{backSquare} still covered by {cover[cover.Length - 1]}");
            }
            Knock(Enemy(fight, cover[cover.Length - 1]));
            Assert.IsFalse(Targeting.Covered(fight, back), $"{backSquare} open once {covering} are down");
            CollectionAssert.Contains(Targeting.Choosable(fight, fight.Players[0], false).ToList(), back);
        }

        [Test]
        public void Covered_IsFalse_ForFrontRowHeroes_AndForKnockedOutHeroes()
        {
            var fight = NewTestFight();
            foreach (var front in fight.Enemies.Take(3)) Assert.IsFalse(Targeting.Covered(fight, front));

            Knock(fight.Enemies[4]);
            Assert.IsFalse(Targeting.Covered(fight, fight.Enemies[4]), "a fallen back-row hero is not covered, they are gone");
        }

        [Test]
        public void Covered_LooksAtTheHeroesOwnSide()
        {
            var fight = NewTestFight();
            Knock(fight.Players[0]);
            Knock(fight.Players[1]);

            Assert.IsFalse(Targeting.Covered(fight, fight.Players[3]), "their own B4 is open");
            Assert.IsTrue(Targeting.Covered(fight, fight.Enemies[3]), "the other side's B4 still has its cover");
        }

        // ---- Taunt comes before the front row (02 GDD 7.2) ----------------------------------------------

        [Test]
        public void Choosable_ATauntingBackRowHero_MustBePicked()
        {
            var fight = NewTestFight();
            Effects.Apply(fight.Enemies[4], "taunt", 1);

            Assert.AreEqual(new[] { 4 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_Taunt_AlsoOverridesReachesTheBackRow()
        {
            var fight = NewTestFight();
            Effects.Apply(fight.Enemies[0], "taunt", 1);

            Assert.AreEqual(new[] { 0 }, Slots(Targeting.Choosable(fight, fight.Players[0], reachesBackRow: true)));
        }

        [Test]
        public void Choosable_TwoTaunters_AreBothChoices_InAnyRow()
        {
            var fight = NewTestFight();
            Effects.Apply(fight.Enemies[1], "taunt", 1);
            Effects.Apply(fight.Enemies[3], "taunt", 1);

            Assert.AreEqual(new[] { 1, 3 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_TauntOnTheActorsOwnSide_ChangesNothing()
        {
            var fight = NewTestFight();
            Effects.Apply(fight.Players[4], "taunt", 1);

            Assert.AreEqual(new[] { 0, 1, 2 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        [Test]
        public void Choosable_AKnockedOutTaunter_NoLongerForcesAnything()
        {
            var fight = NewTestFight();
            Effects.Apply(fight.Enemies[4], "taunt", 1);
            Knock(fight.Enemies[4]);
            Effects.LoseAll(fight.Enemies[4]);

            Assert.AreEqual(new[] { 0, 1, 2 }, Slots(Targeting.Choosable(fight, fight.Players[0], false)));
        }

        // ---- neighbours: every standing hero on a touching square, diagonals included (02 GDD 2 Q7; test 15) -----
        // P2b-07 changes these on purpose (2a: the hero above and below in the same row, jumping a fallen one). Replaced:
        // Neighbours_AreNextToThemInTheSameRow, Neighbours_SkipKnockedOutHeroes_AcrossTheGap (Q7: never jump an empty
        // square), Neighbours_AloneInARow_HasNone and Neighbours_NeverCrossTheRows_WhateverTheFormation.

        // On the 3-2 (F1, F3, F5 · B2, B4) every front hero touches only back heroes: spreading out limits splash (Q12).
        [TestCase("F1", new[] { "B2" })]
        [TestCase("F3", new[] { "B2", "B4" })]
        [TestCase("F5", new[] { "B4" })]
        [TestCase("B2", new[] { "F1", "F3" })]
        [TestCase("B4", new[] { "F3", "F5" })]
        public void Neighbours_AreTheStandingHeroesOnTouchingSquares_OnThe3to2(string square, string[] expected)
        {
            var fight = NewTestFight();

            Assert.AreEqual(expected, Targeting.Neighbours(fight, Enemy(fight, square)).Select(f => f.Square).ToArray());
        }

        [Test]
        public void Neighbours_Test15_AimedAtF3_AlsoHitF2F4B2B3B4_WhenTheyStand()
        {
            // A side has five heroes, so F3 can have four neighbours at most in a fight; the full board's five (F2, F4, B2,
            // B3, B4) is BoardTests' Touch table. Here: F3 with F2, F4, B2 and B4, then F3 with B2, B3, B4 and F4.
            var fight = On("F2 F3 F4 B2 B4");
            Assert.AreEqual(new[] { "F2", "F4", "B2", "B4" }, Targeting.Neighbours(fight, Enemy(fight, "F3")).Select(f => f.Square).ToArray());

            fight = On("F3 F4 B2 B3 B4");
            Assert.AreEqual(new[] { "F4", "B2", "B3", "B4" }, Targeting.Neighbours(fight, Enemy(fight, "F3")).Select(f => f.Square).ToArray());
        }

        [Test]
        public void Neighbours_Test15_AimedAtB1_AlsoHitB2F1F2()
        {
            var fight = On("F1 F2 B1 B2 B5");

            Assert.AreEqual(new[] { "F1", "F2", "B2" }, Targeting.Neighbours(fight, Enemy(fight, "B1")).Select(f => f.Square).ToArray());
        }

        [Test]
        public void Neighbours_Test15_NeverJumpAnEmptySquare()
        {
            // F1, F2, F3 in a column: with F2 down, F1 and F3 are no longer neighbours (2a jumped the gap; Q7 doesn't)
            var fight = On("F1 F2 F3 B1 B2");
            Knock(Enemy(fight, "F2"));

            Assert.AreEqual(new[] { "B1", "B2" }, Targeting.Neighbours(fight, Enemy(fight, "F1")).Select(f => f.Square).ToArray());
            Assert.AreEqual(new[] { "B2" }, Targeting.Neighbours(fight, Enemy(fight, "F3")).Select(f => f.Square).ToArray());
        }

        [Test]
        public void Neighbours_WithNobodyOnATouchingSquare_HasNone()
        {
            var fight = On("F1 F3 F5 B3 B5");
            Knock(Enemy(fight, "B5"));

            Assert.IsEmpty(Targeting.Neighbours(fight, Enemy(fight, "F1")));
        }

        [Test]
        public void Neighbours_Test15_ACoveredNeighbour_IsStillHit()
        {
            // Q8: the shield stops a back hero being picked, not being hit as a neighbour
            var fight = NewTestFight();
            Assert.IsTrue(Targeting.Covered(fight, Enemy(fight, "B2")) && Targeting.Covered(fight, Enemy(fight, "B4")), "set-up");

            var hit = Targeting.Targets(fight, fight.Players[0], "enemy_and_neighbours", Enemy(fight, "F3"));

            Assert.AreEqual(new[] { "F3", "B2", "B4" }, hit.Select(f => f.Square).ToArray());
        }

        // ---- the eight targets of 02 GDD 7.2 ------------------------------------------------------------

        [Test]
        public void Targets_Enemy_IsTheChosenHeroAlone()
        {
            var fight = NewTestFight();
            var actor = fight.Players[0];

            var hit = Targeting.Targets(fight, actor, "enemy", fight.Enemies[1]);

            Assert.AreEqual(new[] { 1 }, Slots(hit));
        }

        [Test]
        public void Targets_EnemyAndNeighbours_IsTheChosenHeroAndThoseOnTouchingSquares_InSlotOrder()
        {
            // P2b-07 (Q7), changed on purpose: aimed at F3 (slot 1) on the 3-2 it hits B2 and B4 (slots 3, 4); 2a hit slots 0, 1, 2
            var fight = NewTestFight();

            var hit = Targeting.Targets(fight, fight.Players[0], "enemy_and_neighbours", fight.Enemies[1]);

            Assert.AreEqual(new[] { 1, 3, 4 }, Slots(hit));
        }

        [Test]
        public void Targets_EnemyAndNeighbours_ChosenAtTheEdge_HasOneNeighbour()
        {
            // P2b-07 (Q7), changed on purpose: F1's only standing neighbour on the 3-2 is B2 (slot 3); 2a hit slot 1
            var fight = NewTestFight();

            var hit = Targeting.Targets(fight, fight.Players[0], "enemy_and_neighbours", fight.Enemies[0]);

            Assert.AreEqual(new[] { 0, 3 }, Slots(hit));
        }

        [Test]
        public void Targets_AllEnemies_IgnoreRowsAndTaunt_AndSkipKnockedOutHeroes()
        {
            var fight = NewTestFight();
            Effects.Apply(fight.Enemies[0], "taunt", 1);
            Knock(fight.Enemies[2]);

            var hit = Targeting.Targets(fight, fight.Players[0], "all_enemies", null);

            Assert.AreEqual(new[] { 0, 1, 3, 4 }, Slots(hit));
            Assert.IsTrue(hit.All(f => f.Side == Side.Enemy));
        }

        [Test]
        public void Targets_AllEnemies_ForAnEnemyActing_IsThePlayersSide()
        {
            var fight = NewTestFight();

            var hit = Targeting.Targets(fight, fight.Enemies[0], "all_enemies", null);

            Assert.AreEqual(new[] { 0, 1, 2, 3, 4 }, Slots(hit));
            Assert.IsTrue(hit.All(f => f.Side == Side.Player));
        }

        [Test]
        public void Targets_Self_IsTheActor()
        {
            var fight = NewTestFight();
            var actor = fight.Players[3];

            Assert.AreSame(actor, Targeting.Targets(fight, actor, "self", null).Single());
        }

        // ---- the enemy who acts next: the turn bar, a skipped turn included (10.6 q. 10) ----------------

        /// <summary>The enemy in the back row (slot 4) is much faster than the rest, so it is first on the bar.</summary>
        static Fight FastBackRowEnemy() => NewFight(
            new[] { ("p0", 50), ("p1", 50), ("p2", 50), ("p3", 50), ("p4", 50) },
            new[] { ("e0", 100), ("e1", 100), ("e2", 100), ("e3", 100), ("e4", 300) });

        [Test]
        public void Targets_NextEnemy_IsTheFirstEnemyOnTheBar_BackRowOrNot()
        {
            var fight = FastBackRowEnemy();

            var hit = Targeting.Targets(fight, fight.Players[0], "next_enemy", null);

            Assert.AreSame(fight.Enemies[4], hit.Single());
            Assert.AreSame(fight.Enemies[4], fight.PredictTurns(1)[0].Who, "it is the bar's first portrait");
        }

        [Test]
        public void Targets_NextEnemy_IgnoresTaunt()
        {
            var fight = FastBackRowEnemy();
            Effects.Apply(fight.Enemies[0], "taunt", 1);

            var hit = Targeting.Targets(fight, fight.Players[0], "next_enemy", null);

            Assert.AreSame(fight.Enemies[4], hit.Single());
        }

        [Test]
        public void Targets_NextEnemy_CountsATurnThatWillBeSkipped()
        {
            var fight = FastBackRowEnemy();
            Effects.Apply(fight.Enemies[4], "stun", 0);
            Assert.IsTrue(fight.PredictTurns(1)[0].Skipped, "set-up: the bar marks the stunned turn as skipped");

            var hit = Targeting.Targets(fight, fight.Players[0], "next_enemy", null);

            Assert.AreSame(fight.Enemies[4], hit.Single(), "what the bar shows is what the skill hits");
        }

        [Test]
        public void Targets_NextEnemy_PlayersAreFirstOnTheBar_StillFindsTheFirstEnemy()
        {
            // Players are much faster: the bar starts with players, so the search goes past them.
            var fight = NewFight(
                new[] { ("p0", 300), ("p1", 280), ("p2", 260), ("p3", 240), ("p4", 220) },
                new[] { ("e0", 100), ("e1", 90), ("e2", 80), ("e3", 70), ("e4", 60) });

            var hit = Targeting.Targets(fight, fight.Players[0], "next_enemy", null);

            var firstEnemyOnTheBar = fight.PredictTurns(40).First(t => t.Who.Side == Side.Enemy).Who;
            Assert.AreSame(firstEnemyOnTheBar, hit.Single());
            Assert.AreEqual(0, hit.Single().Slot);
        }

        [Test]
        public void Targets_NextEnemy_ForAnEnemyActing_IsTheFirstPlayerOnTheBar()
        {
            var fight = NewFight(
                new[] { ("p0", 50), ("p1", 50), ("p2", 50), ("p3", 300), ("p4", 50) },
                new[] { ("e0", 100), ("e1", 100), ("e2", 100), ("e3", 100), ("e4", 100) });

            var hit = Targeting.Targets(fight, fight.Enemies[0], "next_enemy", null);

            Assert.AreSame(fight.Players[3], hit.Single());
        }

        [Test]
        public void Targets_NextEnemy_WhileAHeroIsChoosing_SkipsThemAndTheirSide()
        {
            // p0 is first and is choosing now; the first ENEMY on the bar is e2 (the faster of the two enemies).
            var fight = NewFight(
                new[] { ("p0", 300), ("p1", 50), ("p2", 50), ("p3", 50), ("p4", 50) },
                new[] { ("e0", 100), ("e1", 100), ("e2", 150), ("e3", 100), ("e4", 100) });
            fight.AdvanceToChoice();
            Assert.AreSame(fight.Players[0], fight.Acting, "set-up");

            var hit = Targeting.Targets(fight, fight.Acting, "next_enemy", null);

            Assert.AreSame(fight.Enemies[2], hit.Single());
        }

        [Test]
        public void Targets_NextEnemy_DoesNotChangeTheFight()
        {
            var fight = FastBackRowEnemy();
            var metersBefore = fight.Players.Concat(fight.Enemies).Select(f => f.Meter).ToArray();

            Targeting.Targets(fight, fight.Players[0], "next_enemy", null);

            Assert.AreEqual(metersBefore, fight.Players.Concat(fight.Enemies).Select(f => f.Meter).ToArray());
        }

        // ---- allies: "ally" includes the hero in a skill, the other four in a trigger (10.6 q. 9) -------

        [Test]
        public void Allies_InASkill_IncludeTheHero_StandingOnly()
        {
            var fight = NewTestFight();
            Knock(fight.Players[1]);

            Assert.AreEqual(new[] { 0, 2, 3, 4 }, Slots(Targeting.Allies(fight, fight.Players[0], includeSelf: true)));
        }

        [Test]
        public void Allies_InATrigger_AreTheOtherFour()
        {
            var fight = NewTestFight();

            Assert.AreEqual(new[] { 0, 1, 3, 4 }, Slots(Targeting.Allies(fight, fight.Players[2], includeSelf: false)));
        }

        [Test]
        public void Targets_Ally_IsTheChosenAlly_AndMayBeTheHeroThemselves()
        {
            var fight = NewTestFight();
            var actor = fight.Players[0];

            Assert.AreSame(actor, Targeting.Targets(fight, actor, "ally", actor).Single());
            Assert.AreSame(fight.Players[3], Targeting.Targets(fight, actor, "ally", fight.Players[3]).Single());
        }

        [Test]
        public void Targets_AllAllies_InASkill_IncludeTheHero_InSlotOrder()
        {
            var fight = NewTestFight();

            var hit = Targeting.Targets(fight, fight.Players[2], "all_allies", null);

            Assert.AreEqual(new[] { 0, 1, 2, 3, 4 }, Slots(hit));
        }

        [Test]
        public void Targets_AllAllies_InATrigger_AreTheOtherFour_AndNotTheKnockedOut()
        {
            var fight = NewTestFight();
            Knock(fight.Players[4]);

            var hit = Targeting.Targets(fight, fight.Players[2], "all_allies", null, inTrigger: true);

            Assert.AreEqual(new[] { 0, 1, 3 }, Slots(hit));
        }

        [Test]
        public void Targets_AllAllies_ForAnEnemyActing_IsTheEnemySide()
        {
            var fight = NewTestFight();

            var hit = Targeting.Targets(fight, fight.Enemies[0], "all_allies", null);

            Assert.IsTrue(hit.All(f => f.Side == Side.Enemy));
            Assert.AreEqual(5, hit.Count);
        }

        // ---- the most hurt ally: lowest Health %, ties to the lowest slot (10.6 q. 9) -------------------

        static void SetHealth(Fighter f, int health, int max)
        {
            f.MaxHealth = max;
            f.Health = health;
        }

        [Test]
        public void MostHurtAlly_IsTheLowestHealthPercent_NotTheLowestHealth()
        {
            var fight = NewTestFight();
            SetHealth(fight.Players[0], 400, 400);        // 100 %
            SetHealth(fight.Players[1], 100, 200);        // 50 %: the most hurt, though 100 Health is not the lowest number
            SetHealth(fight.Players[2], 60, 100);         // 60 %
            SetHealth(fight.Players[3], 900, 1000);       // 90 %
            SetHealth(fight.Players[4], 70, 100);         // 70 %

            var hit = Targeting.Targets(fight, fight.Players[0], "most_hurt_ally", null);

            Assert.AreEqual(new[] { 1 }, Slots(hit));
        }

        [Test]
        public void MostHurtAlly_Tie_GoesToTheLowestSlot_EvenWithDifferentMaxHealth()
        {
            var fight = NewTestFight();
            SetHealth(fight.Players[0], 1000, 1000);
            SetHealth(fight.Players[1], 1000, 1000);
            SetHealth(fight.Players[2], 500, 1000);       // 50 %
            SetHealth(fight.Players[3], 250, 500);        // 50 %
            SetHealth(fight.Players[4], 100, 200);        // 50 %

            var hit = Targeting.Targets(fight, fight.Players[0], "most_hurt_ally", null);

            Assert.AreEqual(new[] { 2 }, Slots(hit));
        }

        [Test]
        public void MostHurtAlly_InASkill_CanBeTheHeroThemselves()
        {
            var fight = NewTestFight();
            SetHealth(fight.Players[3], 100, 1000);

            var hit = Targeting.Targets(fight, fight.Players[3], "most_hurt_ally", null);

            Assert.AreEqual(new[] { 3 }, Slots(hit));
        }

        [Test]
        public void MostHurtAlly_InATrigger_IsAnotherHero_EvenWhenTheHeroIsTheMostHurt()
        {
            var fight = NewTestFight();
            SetHealth(fight.Players[3], 100, 1000);
            SetHealth(fight.Players[1], 600, 1000);

            var hit = Targeting.Targets(fight, fight.Players[3], "most_hurt_ally", null, inTrigger: true);

            Assert.AreEqual(new[] { 1 }, Slots(hit));
        }

        [Test]
        public void MostHurtAlly_AtFightStart_InATrigger_IsTheOtherAllyInTheLowestSlot()
        {
            // Ibis's Ward at fight start (02 GDD 10.4, 10.6 q. 5): everyone is at full Health, so the tie rule decides.
            var fight = NewTestFight();

            Assert.AreEqual(new[] { 1 }, Slots(Targeting.Targets(fight, fight.Players[0], "most_hurt_ally", null, inTrigger: true)));
            Assert.AreEqual(new[] { 0 }, Slots(Targeting.Targets(fight, fight.Players[3], "most_hurt_ally", null, inTrigger: true)));
        }

        [Test]
        public void MostHurtAlly_IgnoresKnockedOutHeroes()
        {
            var fight = NewTestFight();
            SetHealth(fight.Players[1], 0, 1000);
            Knock(fight.Players[1]);
            SetHealth(fight.Players[2], 900, 1000);

            var hit = Targeting.Targets(fight, fight.Players[0], "most_hurt_ally", null);

            Assert.AreEqual(new[] { 2 }, Slots(hit));
        }

        // ---- wrong use ----------------------------------------------------------------------------------

        [Test]
        public void Targets_ChosenTargetMissing_Throws()
        {
            var fight = NewTestFight();

            Assert.Throws<ArgumentException>(() => Targeting.Targets(fight, fight.Players[0], "enemy", null));
            Assert.Throws<ArgumentException>(() => Targeting.Targets(fight, fight.Players[0], "ally", null));
            Assert.Throws<ArgumentException>(() => Targeting.Targets(fight, fight.Players[0], "enemy_and_neighbours", null));
        }

        [Test]
        public void Targets_UnknownTarget_Throws()
        {
            var fight = NewTestFight();

            Assert.Throws<ArgumentException>(() => Targeting.Targets(fight, fight.Players[0], "everyone", null));
        }
    }
}

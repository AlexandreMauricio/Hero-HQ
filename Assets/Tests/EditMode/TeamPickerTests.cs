using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using NUnit.Framework;
using UnityEngine;

namespace HeroHQ.Tests
{
    // P2b-10 (03 Architecture 8.3 C1; 02 GDD 17.2, OWNER board grill Q13–Q17): team select's placing rules, plain C#, against
    // the REAL heroes (eight of them, so a sixth hero is possible). Every case of 17.2's "Building the team" is a test: hold and
    // put down, swap, move, let go, the x, drag (= tap, tap), never a sixth hero, never a hero twice, Start fight and "Pick N
    // more", the default leader and the crown, the shields (the fight's own function), and a team that fights like teams.json.
    public class TeamPickerTests
    {
        static GameData data;
        [OneTimeSetUp]
        public void LoadOnce()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
        }

        static TeamPicker New() => new TeamPicker(data);

        /// <summary>Taps each hero's roster card, then their square: the owner's tap-tap.</summary>
        static TeamPicker Placed(params (string hero, string square)[] team)
        {
            var picker = New();
            foreach (var (hero, square) in team)
            {
                Assert.IsTrue(picker.TapRoster(hero), "set-up: " + hero);
                Assert.IsTrue(picker.TapSquare(square), "set-up: " + square);
            }
            return picker;
        }

        static string Show(TeamPicker p) => string.Join(" ", p.Squares.Select(s => s + "=" + p.HeroAt(s)));

        // five of the eight, on the Greek strike's squares (02 GDD 10.1): the first five of the roster are Skipjack, Strix, Kal, Halvard, Thordis
        static TeamPicker Five() => Placed(("skipjack", "F1"), ("strix", "F3"), ("kal", "F5"), ("halvard", "B2"), ("thordis", "B4"));

        // ---- the start ------------------------------------------------------------------------------------------------

        [Test]
        public void ItStartsEmpty_TheRosterIsEveryHero_InTheFilesOrder()
        {
            var p = New();
            Assert.AreEqual(0, p.Count);
            Assert.IsEmpty(p.Placed);
            Assert.IsNull(p.Held);
            Assert.IsNull(p.Leader);
            Assert.IsEmpty(p.Bonuses);
            Assert.IsEmpty(p.Shielded);
            Assert.IsFalse(p.CanStart);
            Assert.AreEqual(new[] { "skipjack", "strix", "kal", "halvard", "thordis", "ibis", "hori", "doc_nefer" }, p.Roster.ToArray());
            Assert.AreEqual(data.Heroes.Keys.ToArray(), p.Roster.ToArray(), "the roster is heroes.json");
        }

        [Test]
        public void ToTeam_RefusesUntilFiveArePlaced()
        {
            var p = Placed(("skipjack", "F1"), ("strix", "F3"), ("kal", "F5"), ("halvard", "B2"));
            Assert.Throws<InvalidOperationException>(() => p.ToTeam());
            Assert.DoesNotThrow(() => Five().ToTeam());
        }

        // ---- holding and putting down ---------------------------------------------------------------------------------

        [Test]
        public void TapRosterThenASquare_PutsTheHeroThere_AndEmptiesTheHand()
        {
            var p = New();
            Assert.IsTrue(p.TapRoster("kal"));
            Assert.AreEqual("kal", p.Held, "the card lights up");
            Assert.IsNull(p.HeldFrom, "held from the roster");
            Assert.IsTrue(p.TapSquare("B3"));
            Assert.AreEqual("kal", p.HeroAt("B3"));
            Assert.AreEqual("B3", p.SquareOf("kal"));
            Assert.IsNull(p.Held);
        }

        [Test]
        public void TapTheHeldRosterCardAgain_LetsGo()
        {
            var p = New();
            p.TapRoster("kal");
            Assert.IsTrue(p.TapRoster("kal"));
            Assert.IsNull(p.Held);
            Assert.AreEqual(0, p.Count);
        }

        [Test]
        public void TapAnotherRosterCard_HoldsThatOneInstead()
        {
            var p = New();
            p.TapRoster("kal");
            p.TapRoster("ibis");
            Assert.AreEqual("ibis", p.Held);
        }

        [Test]
        public void ARosterCardOfAPlacedHero_DoesNothing_TheyAreOnTheBoard()
        {
            var p = Placed(("kal", "F1"));
            Assert.IsFalse(p.TapRoster("kal"));
            Assert.IsNull(p.Held);
            Assert.AreEqual("F1", p.SquareOf("kal"));
            p.TapRoster("ibis");
            Assert.IsFalse(p.TapRoster("kal"), "and while holding another one, the hold stays");
            Assert.AreEqual("ibis", p.Held);
        }

        [Test]
        public void TapAnEmptySquareWithNothingHeld_DoesNothing()
        {
            var p = Placed(("kal", "F1"));
            Assert.IsFalse(p.TapSquare("F2"));
            Assert.IsNull(p.Held);
            Assert.AreEqual(1, p.Count);
        }

        [Test]
        public void TapAnUnknownSquare_DoesNothing()
        {
            var p = New();
            p.TapRoster("kal");
            foreach (var bad in new[] { null, "", "F6", "f1", "C1" })
                Assert.IsFalse(p.TapSquare(bad), bad ?? "null");
            Assert.AreEqual("kal", p.Held);
            Assert.AreEqual(0, p.Count);
        }

        // ---- swaps, moves, let go, the x --------------------------------------------------------------------------------

        [Test]
        public void ARosterHeroOnATakenSquare_Swaps_TheOtherGoesBackToTheRoster()
        {
            var p = Placed(("kal", "F1"));
            p.TapRoster("ibis");
            Assert.IsTrue(p.TapSquare("F1"));
            Assert.AreEqual("ibis", p.HeroAt("F1"));
            Assert.IsFalse(p.IsPlaced("kal"), "Kal is back in the roster");
            Assert.AreEqual(1, p.Count);
            Assert.IsTrue(p.TapRoster("kal"), "and can be picked again");
        }

        [Test]
        public void TapAPlacedHero_PicksThemUp_ThenAnEmptySquareMovesThem()
        {
            var p = Placed(("kal", "F1"));
            Assert.IsTrue(p.TapSquare("F1"));
            Assert.AreEqual("kal", p.Held);
            Assert.AreEqual("F1", p.HeldFrom);
            Assert.IsTrue(p.TapSquare("B4"));
            Assert.AreEqual("B4", p.SquareOf("kal"));
            Assert.IsNull(p.HeroAt("F1"), "the old square is empty");
            Assert.IsNull(p.Held);
        }

        [Test]
        public void MovingAPlacedHeroOntoATakenSquare_Swaps_TheOtherGoesToTheOldSquare()
        {
            var p = Placed(("kal", "F1"), ("ibis", "B4"));
            p.TapSquare("F1");
            Assert.IsTrue(p.TapSquare("B4"));
            Assert.AreEqual("ibis", p.HeroAt("F1"));
            Assert.AreEqual("kal", p.HeroAt("B4"));
            Assert.AreEqual(2, p.Count);
        }

        [Test]
        public void TapTheHeldPlacedHeroAgain_LetsGo_NothingMoves()
        {
            var p = Placed(("kal", "F1"));
            p.TapSquare("F1");
            Assert.IsTrue(p.TapSquare("F1"));
            Assert.IsNull(p.Held);
            Assert.AreEqual("F1", p.SquareOf("kal"));
        }

        [Test]
        public void TheX_SendsAHeroBackToTheRoster_AndEmptiesTheHandIfTheyWereHeld()
        {
            var p = Placed(("kal", "F1"), ("ibis", "B4"));
            p.TapSquare("F1");                       // holding Kal
            Assert.IsTrue(p.Remove("F1"));
            Assert.IsFalse(p.IsPlaced("kal"));
            Assert.IsNull(p.Held);
            Assert.AreEqual(1, p.Count);
            Assert.IsFalse(p.Remove("F1"), "nothing there now");
            Assert.IsFalse(p.Remove("F9"));
        }

        // ---- never a sixth hero, never a hero twice -------------------------------------------------------------------------

        [Test]
        public void NeverASixthHero_AnEmptySquareRefusesIt_AndTheHeroStaysInYourHand()
        {
            var p = Five();
            Assert.IsTrue(p.CanStart);
            p.TapRoster("ibis");
            Assert.IsFalse(p.TapSquare("F2"), "an empty square would make a sixth hero");
            Assert.AreEqual(5, p.Count);
            Assert.IsFalse(p.IsPlaced("ibis"));
            Assert.AreEqual("ibis", p.Held, "still held: tap a taken square to swap instead");
            Assert.IsTrue(p.TapSquare("F1"), "a taken square swaps, which stays five");
            Assert.AreEqual(5, p.Count);
            Assert.AreEqual("ibis", p.HeroAt("F1"));
            Assert.IsFalse(p.IsPlaced("skipjack"));
        }

        [Test]
        public void NeverASixthHero_ADropOnAnEmptySquareIsRefused_TooAndLetsGo()
        {
            var p = Five();
            Assert.IsFalse(p.Drop("ibis", "F2"));
            Assert.AreEqual(5, p.Count);
            Assert.IsFalse(p.IsPlaced("ibis"));
            Assert.IsNull(p.Held);
        }

        [Test]
        public void NeverAHeroTwice_AMovedHeroLeavesTheirOldSquare()
        {
            var p = Placed(("kal", "F1"));
            p.Drop("kal", "B2");
            Assert.AreEqual(1, p.Count);
            Assert.IsNull(p.HeroAt("F1"));
            Assert.AreEqual("B2", p.SquareOf("kal"));
        }

        // ---- drag (Q16): the same result as tap, tap ----------------------------------------------------------------------

        [Test]
        public void Drop_OfARosterCard_PlacesThem_AndSwapsATakenSquare()
        {
            var p = Placed(("kal", "F1"));
            Assert.IsTrue(p.Drop("ibis", "B3"));
            Assert.AreEqual("ibis", p.HeroAt("B3"));
            Assert.IsTrue(p.Drop("hori", "F1"));
            Assert.AreEqual("hori", p.HeroAt("F1"));
            Assert.IsFalse(p.IsPlaced("kal"), "Kal went back to the roster");
        }

        [Test]
        public void Drop_OfAPlacedHero_MovesThem_AndSwapsATakenSquare()
        {
            var p = Placed(("kal", "F1"), ("ibis", "B3"));
            Assert.IsTrue(p.Drop("kal", "F4"));
            Assert.AreEqual("F4", p.SquareOf("kal"));
            Assert.IsTrue(p.Drop("kal", "B3"));
            Assert.AreEqual("B3", p.SquareOf("kal"));
            Assert.AreEqual("F4", p.SquareOf("ibis"), "Ibis took Kal's old square");
        }

        [Test]
        public void DropAnywhereElse_LetsGo_NothingChanges()
        {
            var p = Placed(("kal", "F1"));
            p.TapRoster("ibis");
            var before = Show(p);
            Assert.IsFalse(p.Drop("ibis", null));
            Assert.IsFalse(p.Drop("kal", "nowhere"));
            Assert.IsFalse(p.Drop("kal", "F1"), "onto their own square");
            Assert.AreEqual(before, Show(p));
            Assert.IsNull(p.Held, "a drag ends with an empty hand");
        }

        [Test]
        public void Drop_IsTheSameAsTapTap_OnManyRandomBoards()
        {
            var rng = new System.Random(2026);
            for (var round = 0; round < 400; round++)
            {
                // two pickers walked into the same random state, then one Drop against one tap-tap
                var a = New();
                var b = New();
                for (var i = 0; i < rng.Next(0, 9); i++)
                {
                    var hero = a.Roster[rng.Next(a.Roster.Count)];
                    var square = Board.Squares[rng.Next(10)];
                    a.Drop(hero, square);
                    b.Drop(hero, square);
                }
                Assert.AreEqual(Show(a), Show(b), "set-up");

                var who = a.Roster[rng.Next(a.Roster.Count)];
                var where = Board.Squares[rng.Next(10)];
                var changedA = a.Drop(who, where);

                bool changedB;
                if (b.IsPlaced(who)) { b.TapSquare(b.SquareOf(who)); changedB = b.TapSquare(where); }
                else { b.TapRoster(who); changedB = b.TapSquare(where); }

                Assert.AreEqual(Show(a), Show(b), $"{who} → {where}");
                if (b.SquareOf(who) != where || !changedB || changedA)   // onto their own square, tap-tap "lets go" and Drop changes nothing
                    Assert.AreEqual(changedA, changedB, $"{who} → {where}: changed");
            }
        }

        [Test]
        public void WhateverIsTapped_TheTeamIsNeverMoreThanFive_NeverHasAHeroTwice_AndTheHandIsValid()
        {
            var rng = new System.Random(7);
            var p = New();
            for (var i = 0; i < 3000; i++)
            {
                var hero = p.Roster[rng.Next(p.Roster.Count)];
                var square = Board.Squares[rng.Next(10)];
                switch (rng.Next(6))
                {
                    case 0: p.TapRoster(hero); break;
                    case 1: p.TapSquare(square); break;
                    case 2: p.Drop(hero, square); break;
                    case 3: p.Remove(square); break;
                    case 4: p.MakeLeader(hero); break;
                    default: p.TapSquare(square); p.TapSquare(Board.Squares[rng.Next(10)]); break;
                }

                Assert.LessOrEqual(p.Count, 5, "step " + i);
                Assert.AreEqual(p.Placed.Count, p.Placed.Values.Distinct().Count(), "a hero twice, step " + i);
                Assert.IsTrue(p.Placed.Keys.All(Board.IsSquare), "step " + i);
                Assert.IsTrue(p.Placed.Values.All(data.Heroes.ContainsKey), "step " + i);
                Assert.AreEqual(p.CanStart, p.Count == 5);
                if (p.Held != null && p.IsPlaced(p.Held)) Assert.AreEqual(p.SquareOf(p.Held), p.HeldFrom);
                if (p.Count == 0) Assert.IsNull(p.Leader); else Assert.IsTrue(p.IsPlaced(p.Leader), "the leader stands on the board, step " + i);
            }
        }

        // ---- Start fight and "Pick N more" ----------------------------------------------------------------------------------

        [Test]
        public void StartFight_IsGreyWithPickNMore_UntilFiveArePlaced()
        {
            var p = New();
            Assert.AreEqual("Pick 5 more", p.StartLabel);
            p.Drop("kal", "F1");
            p.Drop("ibis", "F2");
            p.Drop("hori", "F3");
            Assert.AreEqual("Pick 2 more", p.StartLabel);
            Assert.AreEqual(2, p.Missing);
            Assert.IsFalse(p.CanStart);
            p.Drop("halvard", "B1");
            Assert.AreEqual("Pick 1 more", p.StartLabel);
            p.Drop("strix", "B2");
            Assert.IsTrue(p.CanStart);
            Assert.AreEqual("Start fight", p.StartLabel);
            Assert.AreEqual(0, p.Missing);
            p.Remove("B2");
            Assert.IsFalse(p.CanStart, "taking one off greys it again");
        }

        [Test]
        public void AnyFiveSquares_MayHoldTheTeam_AllFrontAndAllBackIncluded()
        {
            var allFront = Placed(("kal", "F1"), ("ibis", "F2"), ("hori", "F3"), ("halvard", "F4"), ("strix", "F5"));
            var allBack = Placed(("kal", "B1"), ("ibis", "B2"), ("hori", "B3"), ("halvard", "B4"), ("strix", "B5"));
            Assert.IsTrue(allFront.CanStart);
            Assert.IsTrue(allBack.CanStart);
            Assert.DoesNotThrow(() => allFront.ToTeam());
            Assert.DoesNotThrow(() => allBack.ToTeam());
        }

        // ---- the leader and the crown ---------------------------------------------------------------------------------------

        [Test]
        public void TheDefaultLeader_IsTheFirstPlacedHeroInSquareOrder_FrontColumnFirst()
        {
            var p = Placed(("kal", "B1"), ("ibis", "F4"));
            Assert.AreEqual("ibis", p.Leader, "F4 comes before B1");
            p.Drop("hori", "F2");
            Assert.AreEqual("hori", p.Leader, "the default moves with the squares");
            p.Remove("F2");
            Assert.AreEqual("ibis", p.Leader);
        }

        [Test]
        public void MakeLeader_ChangesTheLeader_AndAnUnplacedHeroCantLead()
        {
            var p = Placed(("kal", "F1"), ("ibis", "F4"));
            Assert.IsTrue(p.MakeLeader("ibis"));
            Assert.AreEqual("ibis", p.Leader);
            Assert.IsFalse(p.MakeLeader("hori"), "in the roster");
            Assert.AreEqual("ibis", p.Leader);
            p.Drop("ibis", "B5");
            Assert.AreEqual("ibis", p.Leader, "a moved leader keeps the crown");
        }

        [Test]
        public void MakeLeader_LeavesTheHeroOnTheirSquare_EmptiesTheHand_AndLeaderChosenTellsDefaultFromChosen()
        {
            // P2b-11b (02 GDD 17.2, OWNER grill Q7): the leader spot moves only the crown.
            var p = Placed(("kal", "F1"), ("ibis", "B4"));
            Assert.AreEqual("kal", p.Leader);
            Assert.IsFalse(p.LeaderChosen, "only the default");
            Assert.IsTrue(p.TapSquare("B4"), "lift Ibis");
            Assert.AreEqual("ibis", p.Held);
            Assert.IsTrue(p.MakeLeader(p.Held), "tap, then the spot");
            Assert.AreEqual("ibis", p.Leader);
            Assert.IsTrue(p.LeaderChosen);
            Assert.AreEqual("B4", p.SquareOf("ibis"), "stays on their square");
            Assert.IsNull(p.Held, "the hand is empty");

            Assert.IsTrue(p.TapRoster("hori"));
            Assert.IsFalse(p.MakeLeader(p.Held), "a roster hero can't lead");
            Assert.AreEqual("hori", p.Held, "nothing changed");
            Assert.IsFalse(p.MakeLeader(null));
            Assert.AreEqual("ibis", p.Leader);
        }

        [Test]
        public void ALeaderWhoGoesBackToTheRoster_LosesTheCrown_EvenWhenPlacedAgain()
        {
            var p = Placed(("kal", "F1"), ("ibis", "F4"));
            p.MakeLeader("ibis");
            p.Remove("F4");
            Assert.AreEqual("kal", p.Leader);
            p.Drop("ibis", "F4");
            Assert.AreEqual("kal", p.Leader, "Ibis is not leader any more");

            p.MakeLeader("kal");
            p.Drop("hori", "F1");                       // swaps Kal out
            Assert.AreEqual("hori", p.Leader, "the new first placed hero");
        }

        [Test]
        public void ASwapBetweenTwoPlacedHeroes_KeepsTheCrownOnItsHero()
        {
            var p = Placed(("kal", "F1"), ("ibis", "F4"));
            p.MakeLeader("ibis");
            p.Drop("kal", "F4");
            Assert.AreEqual("ibis", p.Leader);
            Assert.AreEqual("F1", p.SquareOf("ibis"));
        }

        // ---- shields ----------------------------------------------------------------------------------------------------------

        [Test]
        public void Shields_AreTheCoverOfTheFrontSquares_AndMoveWithThem()
        {
            // 02 GDD 2 Q12's 2–3: F2, F4 cover B1, B3, B5 (B1 ← F1 + F2, B3 ← F2 + F3 + F4, B5 ← F4 + F5)
            var p = Placed(("halvard", "F2"), ("hori", "F4"), ("skipjack", "B1"), ("strix", "B3"), ("kal", "B5"));
            Assert.AreEqual(new[] { "B1", "B3", "B5" }, p.Shielded.ToArray());
            Assert.IsFalse(p.IsShielded("F2"), "a front hero is never shielded");

            p.Remove("F4");
            Assert.AreEqual(new[] { "B1", "B3" }, p.Shielded.ToArray(), "B5 was covered by F4 + F5, and F5 is empty");
            p.Remove("F2");
            Assert.IsEmpty(p.Shielded, "nobody in front");
        }

        [Test]
        public void AnEmptySquare_IsNeverShielded_AndAllBackTeamsHaveNoShields()
        {
            var p = Placed(("halvard", "F1"));
            Assert.IsFalse(p.IsShielded("B1"), "nobody stands there");
            var allBack = Placed(("kal", "B1"), ("ibis", "B2"), ("hori", "B3"), ("halvard", "B4"), ("strix", "B5"));
            Assert.IsEmpty(allBack.Shielded);
        }

        [Test]
        public void TheShieldsShown_AreTheOnesTheFightHas_ForEveryRealTeamAndFiftyRandomOnes()
        {
            void Check(TeamPicker picker)
            {
                var fight = Fight.Create(data, picker.ToTeam(), data.Teams["enemy_crew"], 1);
                foreach (var f in fight.Players)
                    Assert.AreEqual(Targeting.Covered(fight, f), picker.IsShielded(f.Square), $"{f.Hero.Id} on {f.Square}");
            }

            foreach (var team in data.Teams.Values)
            {
                var p = New();
                foreach (var pair in team.Placed) p.Drop(pair.Value, pair.Key);
                Check(p);
            }

            var rng = new System.Random(11);
            for (var i = 0; i < 50; i++)
            {
                var p = New();
                var squares = Board.Squares.OrderBy(_ => rng.Next()).Take(5).ToList();
                var heroes = p.Roster.OrderBy(_ => rng.Next()).Take(5).ToList();
                for (var k = 0; k < 5; k++) p.Drop(heroes[k], squares[k]);
                Check(p);
            }
        }

        // ---- the team it makes ----------------------------------------------------------------------------------------------

        [Test]
        public void ToTeam_NamesTheSquaresAndTheLeader_InSquareOrder()
        {
            var p = Five();
            p.MakeLeader("thordis");
            var team = p.ToTeam();
            Assert.AreEqual("thordis", team.Leader);
            Assert.AreEqual(new[] { "F1", "F3", "F5", "B2", "B4" }, team.Squares.ToArray());
            Assert.AreEqual(new[] { "skipjack", "strix", "kal", "halvard", "thordis" }, team.Slots.ToArray());
        }

        [Test]
        public void ToTeam_IsACopy_LaterTapsDontChangeIt()
        {
            var p = Five();
            var team = p.ToTeam();
            p.Remove("F1");
            Assert.AreEqual(5, team.Placed.Count);
        }

        [Test]
        public void ATeamPickedByTaps_FightsExactlyLikeTheSameTeamInTeamsJson()
        {
            // the Greek strike: Halvard F2, Hori F4 · Skipjack B1, Strix B3, Kal B5, leader Skipjack (teams.json, 02 GDD 10.1)
            var p = Placed(("kal", "B5"), ("halvard", "F2"), ("strix", "B3"), ("hori", "F4"), ("skipjack", "B1"));
            Assert.AreEqual("halvard", p.Leader, "the default is the first in square order");
            p.MakeLeader("skipjack");
            var picked = p.ToTeam();
            var fromData = data.Teams["greek_strike"];
            CollectionAssert.AreEquivalent(fromData.Placed, picked.Placed);
            Assert.AreEqual(fromData.Leader, picked.Leader);

            foreach (var seed in new[] { 1, 2, 3 })
            {
                var a = TestFights.Play(data, picked, data.Teams["enemy_crew"], seed);
                var b = TestFights.Play(data, fromData, data.Teams["enemy_crew"], seed);
                Assert.AreEqual(b.Text, a.Text, "the same events, seed " + seed);
                Assert.AreEqual(b.Fight.Outcome, a.Fight.Outcome);
            }
        }

        [Test]
        public void EveryRealTeam_MadeByDrops_FightsLikeItsJsonTwin()
        {
            foreach (var team in data.Teams.Values.Where(t => t.Kind == "target"))
            {
                var p = New();
                foreach (var pair in team.Placed) p.Drop(pair.Value, pair.Key);
                p.MakeLeader(team.Leader);
                var a = Fight.Create(data, p.ToTeam(), data.Teams["enemy_crew"], 5);
                var b = Fight.Create(data, team, data.Teams["enemy_crew"], 5);
                Assert.AreEqual(b.StartEvents.Select(e => e.ToString()).ToArray(), a.StartEvents.Select(e => e.ToString()).ToArray(), team.Id);
                Assert.AreEqual(b.Players.Select(f => (f.Square, f.Hero.Id, f.MaxHealth, f.Damage, f.Armor, f.Speed, f.Meter)).ToArray(),
                                a.Players.Select(f => (f.Square, f.Hero.Id, f.MaxHealth, f.Damage, f.Armor, f.Speed, f.Meter)).ToArray(), team.Id);
            }
        }

        // ---- the bonus list the picker gives ----------------------------------------------------------------------------------

        [Test]
        public void TheBonuses_AreInSquareOrder_AndFollowTheLeaderAndTheSquares()
        {
            var p = Placed(("kal", "B5"), ("halvard", "F2"), ("strix", "B3"), ("hori", "F4"), ("skipjack", "B1"));
            p.MakeLeader("skipjack");
            CollectionAssert.AreEqual(new[] { "halvard", "hori", "skipjack", "strix", "kal" }, p.Bonuses.Select(b => b.Hero.Id).ToArray());
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 2, 1 }, p.Bonuses.Select(b => b.Badge).ToArray(),
                                      "02 GDD 17.2's worked example, with " + "Kits grill round 4 Q1 (OWNER 2026-11-27): Hori's Dodge per Hero ally and Strix's Crit per Outlaw ally are ON here; 02 GDD 17.2's example predates them");

            p.MakeLeader("halvard");
            CollectionAssert.AreEqual(new[] { 1, 2, 2, 1, 0 }, p.Bonuses.Select(b => b.Badge).ToArray(),
                                      "Halvard leads: his row (Health and Armor) counts once for each Hero (Halvard, Hori, Skipjack; Hori's and Skipjack's Dodge rows are a second; 17.16); Strix's Outlaw line (Kal); Kal none");
        }

        // ---- the picker has no Unity in it ----------------------------------------------------------------------------------

        [Test]
        public void TheTeamPickerFile_HasNoUnityCode()
        {
            var text = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Screens", "TeamPicker.cs"));
            StringAssert.DoesNotContain("UnityEngine", text);
            StringAssert.DoesNotContain("MonoBehaviour", text);
        }

        // B45 (OWNER 2026-12-10): the last squad and leader survive a restart; heroes no longer owned are dropped.
        [Test]
        public void ASavedTeam_ComesBackOnTheSameSquares_WithTheSameLeader()
        {
            var a = New();
            var heroes = a.Roster.Take(5).ToList();
            var squares = new[] { "F1", "F3", "F5", "B2", "B4" };
            for (var i = 0; i < 5; i++) a.Drop(heroes[i], squares[i]);
            a.MakeLeader(heroes[3]);
            var b = New();
            b.Restore(a.Saved());
            CollectionAssert.AreEqual(a.Placed.OrderBy(p => p.Key).ToList(), b.Placed.OrderBy(p => p.Key).ToList());
            Assert.AreEqual(heroes[3], b.Leader);
            Assert.IsTrue(b.LeaderChosen);
            Assert.IsTrue(b.CanStart);
        }

        [Test]
        public void ASavedHero_NoLongerOwned_IsDropped_AndSoIsTheirCrown()
        {
            var a = New();
            a.Restore("gone_hero|F1=gone_hero,F2=" + a.Roster[0] + ",Z9=" + a.Roster[1]);
            Assert.AreEqual(1, a.Count, "only the owned hero on a real square");
            Assert.AreEqual(a.Roster[0], a.HeroAt("F2"));
            Assert.IsFalse(a.LeaderChosen, "the missing leader's crown goes; the default leads");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("garbage")]
        [TestCase("|")]
        public void NothingSaved_OrABrokenLine_StartsEmpty(string saved)
        {
            var a = New();
            a.Restore(saved);
            Assert.AreEqual(0, a.Count);
        }
    }
}

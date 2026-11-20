using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Tests
{
    // P2b-11 (03 Architecture 8.10, 8.3 C3 + C4; 02 GDD 17.2, 17.3.1 *Team select*): the team select view drawn over the battle,
    // driving TeamPicker, and the flow team select → fight → result → team select in the one scene. Taps, drops and holds are
    // called as methods (no mouse), as the battle's tap tests do; the placing rules themselves are TeamPickerTests'.
    public class TeamSelectViewTests
    {
        GameObject root;
        BattleScreen screen;
        TeamSelectView View => screen.TeamSelect;
        TeamPicker Picker => screen.Picker;

        static GameData real;
        static GameData Real()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));
        }

        [SetUp]
        public void Open()
        {
            Time.timeScale = 1;
            root = new GameObject("TeamSelectViewTests");
            screen = root.AddComponent<BattleScreen>();
            screen.cutInArt = BattleSceneBuilder.CutInArt();
            screen.BuildView();
            screen.Data = Real();
            screen.ShowTeamSelect();
        }

        [TearDown]
        public void Close()
        {
            Time.timeScale = 1;
            if (root != null) Object.DestroyImmediate(root);
        }

        Vector2 Ring(string square) => View.Places()[square].feet;

        // The Greek strike as teams.json places it, by tap, tap; then its leader's crown.
        TeamDef PlaceGreekStrike()
        {
            var team = Real().Teams["greek_strike"];
            foreach (var pair in team.Placed)
            {
                View.TapRoster(pair.Value);
                View.TapBoard(Ring(pair.Key));
            }
            View.TapCrown(team.Leader);
            return team;
        }

        TeamSelectView.Card CardOf(string hero) => View.Cards.Single(c => c.Hero == hero);

        // ---- the first open, the roster, Start fight -----------------------------------------------------------------

        [Test]
        public void TheFirstOpen_IsEmpty_TheRosterShowsTheEightHeroes_AndStartFightIsGreyWithPick5More()
        {
            Assert.IsTrue(View.Visible);
            Assert.AreEqual(0, Picker.Count, "starts empty (Q13)");
            CollectionAssert.AreEqual(Real().Heroes.Keys.ToList(), View.Cards.Select(c => c.Hero).ToList(), "the eight of heroes.json, in its order");
            Assert.AreEqual(8, View.Cards.Count);
            foreach (var card in View.Cards)
            {
                Assert.AreEqual(Real().Heroes[card.Hero].ShortName, card.Name.text);
                Assert.AreEqual(1f, card.Group.alpha, "nobody placed: nobody dimmed");
                Assert.GreaterOrEqual(card.Rect.sizeDelta.y, 144f, "a roster card is a button: at least 144 px (17.1)");
                Assert.GreaterOrEqual(card.Rect.sizeDelta.x, 144f);
            }
            Assert.AreEqual(10, View.Empty.Count, "ten dashed rings");
            Assert.AreEqual("Pick 5 more", View.StartText.text);
            Assert.AreNotEqual(BattleView.Green, View.StartFrame.color, "grey, not green");
            Assert.AreEqual(BattleView.MissGrey, View.StartText.color);

            View.StartButton.onClick.Invoke();
            Assert.IsFalse(screen.StartPressed, "grey: nothing starts");
        }

        [Test]
        public void APlacedHero_IsDimmedInTheRoster_WithTheirSquaresName()
        {
            View.TapRoster("kal");
            Assert.AreEqual(BattleView.Gold, CardOf("kal").Frame.color, "held: lit");
            View.TapBoard(Ring("B5"));

            var kal = CardOf("kal");
            Assert.AreEqual("B5", Picker.SquareOf("kal"));
            Assert.Less(kal.Group.alpha, 1f, "dimmed");
            Assert.AreEqual("B5", kal.Note.text);
            Assert.AreEqual(1f, CardOf("strix").Group.alpha);
            Assert.AreEqual("Pick 4 more", View.StartText.text);
        }

        [Test]
        public void StartFight_TurnsGreenAtFive_AndStartsAFightOfTheTeamAsPlaced()
        {
            var team = PlaceGreekStrike();
            Assert.AreEqual("Start fight", View.StartText.text);
            Assert.AreEqual(BattleView.Green, View.StartFrame.color);

            View.StartButton.onClick.Invoke();
            Assert.IsTrue(screen.StartPressed);
            var picked = Picker.ToTeam();
            Assert.AreEqual(team.Leader, picked.Leader);
            CollectionAssert.AreEqual(team.Squares, picked.Squares);
            CollectionAssert.AreEqual(team.Slots, picked.Slots);
        }

        // ---- the board: 0.9 scale, your side only, name tags ---------------------------------------------------------

        [Test]
        public void TheBoard_IsTheBattlesDrawing_At0Point9_YourSideOnly_BackOnTheLeft()
        {
            var board = Real().Board;
            var places = View.Places();
            CollectionAssert.AreEquivalent(Board.Squares, places.Keys);
            foreach (var a in Board.Squares)
            {
                Assert.AreEqual((float)board[a].Scale * 0.9f, places[a].scale, 1e-4, a + ": the battle's scale x 0.9");
                foreach (var b in Board.Squares)
                {
                    // Distances between two feet points are the battle's (board.json's `at`) times 0.9: the same drawing, smaller.
                    var battle = new Vector2((float)(board[a].At[0] - board[b].At[0]), (float)(board[a].At[1] - board[b].At[1]));
                    var here = places[a].feet - places[b].feet;
                    Assert.AreEqual(battle.magnitude * 0.9f, here.magnitude, 0.01f, $"{a}–{b}");
                }
            }
            Assert.Less(places["B3"].feet.x, places["F3"].feet.x, "back column on the left, front toward the middle");
            Assert.Less(places["F1"].feet.y, places["F5"].feet.y, "square 1 is far (higher)");
        }

        [Test]
        public void EveryFigureRingAndNameTag_StaysInsideTheBoardBox_WithAllTenSquaresFilledInTurn()
        {
            // Any square may hold a hero (Q5): place the eight on eight squares, then move them to the last two, and check every
            // tag and figure each time.
            var heroes = Real().Heroes.Keys.ToList();
            var half = View.Board.sizeDelta.x / 2;
            foreach (var squares in new[] { Board.Squares.Take(5), Board.Squares.Skip(5) })
            {
                foreach (var placed in Picker.Squares.ToList()) View.TapRemove(placed);
                var i = 0;
                foreach (var square in squares)
                {
                    View.TapRoster(heroes[i++]);
                    View.TapBoard(Ring(square));
                }
                Assert.AreEqual(5, Picker.Count);
                foreach (var square in squares)
                {
                    var (feet, scale) = View.Places()[square];
                    var figure = View.Figures[square];
                    Assert.AreEqual(HeroFigure.BaseHeight * scale, figure.Height, 1e-3);
                    var tag = View.Tags[square].Rect;
                    var tagTop = -tag.anchoredPosition.y - TeamSelectView.TagHeight;   // down from the board's top
                    Assert.GreaterOrEqual(tagTop, 0f, square + ": the tag fits under the board's top");
                    Assert.LessOrEqual(Mathf.Abs(tag.anchoredPosition.x) + TeamSelectView.TagWidth / 2, half, square + ": tag inside across");
                    Assert.LessOrEqual(feet.y + HeroFigure.RingSize(figure.Height).y / 2, View.Board.sizeDelta.y, square + ": ring above the board's bottom");
                    Assert.IsFalse(figure.Plate.activeInHierarchy, square + ": no plate before a fight, a name tag instead");
                }
            }
            Assert.LessOrEqual(TeamSelectView.Top + 2 * TeamSelectView.CardHeight + TeamSelectView.CardRowGap, TeamSelectView.BoardTop,
                               "the roster sits above the board");
            Assert.LessOrEqual(TeamSelectView.BoardTop + TeamSelectView.BoardHeight, 1080f - 24, "inside the safe area's bottom (17.1)");
        }

        [Test]
        public void TheNameTag_HasClassBadge_ShortName_CrownOnTheLeaderOnly_TheBadgeNumber_AndTheX()
        {
            var team = PlaceGreekStrike();
            var bonuses = Picker.Bonuses.ToDictionary(b => b.Hero.Id);
            foreach (var pair in View.Tags)
            {
                var tag = pair.Value;
                Assert.AreEqual(Real().Heroes[tag.Hero].ShortName, tag.Name.text);
                Assert.GreaterOrEqual(tag.Name.fontSize, 32, "tags at least 32 px (17.1)");
                Assert.AreEqual(bonuses[tag.Hero].Badge.ToString(), tag.Number.text, "the badge is TeamPicker's");
                Assert.AreEqual(tag.Hero == team.Leader ? 1f : 0.3f, tag.Crown.color.a, 1e-3, "one crown is lit");
                Assert.IsNotNull(tag.RemoveButton);
            }
            // 17.2's worked example: Skipjack 2, Strix 1, Kal 1, Halvard 0, Hori 0.
            Assert.AreEqual("2", View.Tags["B1"].Number.text);
            Assert.AreEqual("0", View.Tags["F2"].Number.text);
        }

        [Test]
        public void Shields_AreTeamPickersShields_AndMoveWithTheFrontHeroes()
        {
            PlaceGreekStrike();
            foreach (var pair in View.Figures)
                Assert.AreEqual(Picker.IsShielded(pair.Key), pair.Value.Shield.activeSelf, pair.Key);
            Assert.IsTrue(View.Figures["B3"].Shield.activeSelf, "set-up: Strix is covered");

            View.Tags["F2"].RemoveButton.onClick.Invoke();
            View.Tags["F4"].RemoveButton.onClick.Invoke();
            Assert.AreEqual(3, Picker.Count, "the x sends them back to the roster");
            foreach (var pair in View.Figures) Assert.IsFalse(pair.Value.Shield.activeSelf, pair.Key + ": nobody in front, no shield");
        }

        [Test]
        public void TappingAnotherCrown_MakesThemLeader_AndTheListsFirstLineNamesThem()
        {
            PlaceGreekStrike();
            View.Tags["B3"].CrownButton.onClick.Invoke();
            Assert.AreEqual("strix", Picker.Leader);
            Assert.AreEqual(1f, View.Tags["B3"].Crown.color.a, 1e-3);
            StringAssert.StartsWith("Leader: Strix.", View.Lines[0].Text.text);
        }

        // ---- taps and drops go to the nearest ring within 120 px -------------------------------------------------------

        [Test]
        public void ATapGoesToTheNearestRingCentre_Within120Px_EmptyOrNot_AndFartherDoesNothing()
        {
            foreach (var square in Board.Squares)
            {
                var ring = Ring(square);
                Assert.AreEqual(square, View.SquareAt(ring), "on the ring's centre");
                Assert.AreEqual(square, View.SquareAt(ring + new Vector2(0, 30)), "a little below it: still the nearest");
            }
            // Far from every ring and nobody placed: nothing.
            var corner = new Vector2(-View.Board.sizeDelta.x / 2 + 5, 5);
            Assert.Greater(Board.Squares.Min(s => Vector2.Distance(corner, Ring(s))), 120f, "set-up");
            Assert.IsNull(View.SquareAt(corner));
            View.TapRoster("kal");
            View.TapBoard(corner);
            Assert.AreEqual(0, Picker.Count, "nothing placed");
            Assert.AreEqual("kal", Picker.Held, "and Kal is still in your hand");
        }

        [Test]
        public void AFarFrontSquareBehindANearBackHero_CanStillBeFilled_ByItsRing()
        {
            // 17.3.1: F1 can stand almost hidden behind a standing B5; its ring centre is still F1's.
            View.TapRoster("halvard");
            View.TapBoard(Ring("B5"));
            View.TapRoster("hori");
            View.TapBoard(Ring("F1"));
            Assert.AreEqual("hori", Picker.HeroAt("F1"));
            Assert.AreEqual("halvard", Picker.HeroAt("B5"));
        }

        [Test]
        public void ATapOnAPlacedHerosHeadOrTag_MeansTheirSquare_AndPicksThemUp_AndTheListJumpsToTheirBlock()
        {
            PlaceGreekStrike();
            var (feet, scale) = View.Places()["F4"];
            var head = feet - new Vector2(0, HeroFigure.BaseHeight * scale - 10);
            Assert.Greater(Board.Squares.Min(s => Vector2.Distance(head, Ring(s))), 120f, "set-up: far from every ring");
            Assert.AreEqual("F4", View.SquareAt(head));

            View.TapBoard(head);
            Assert.AreEqual("hori", Picker.Held, "picked up");
            Assert.IsTrue(View.Figures["F4"].SpotRing.activeSelf, "lit while held");
            Assert.IsTrue(View.ListScrolls, "set-up");
            Assert.AreEqual(Mathf.Min(View.BlockTops["F4"] - 8, View.ListHeightNow - TeamSelectView.ViewportHeight),
                                View.ListContent.anchoredPosition.y, 1, "the list jumps to Hori's block");
        }

        [Test]
        public void ADrop_EndsWhereTapTapWouldHaveEnded_ForEveryPoint()
        {
            // Two pickers side by side: one gets tap, tap; the other the same hero dropped at the same point.
            var points = Board.Squares.Select(Ring).Concat(Board.Squares.Select(s => Ring(s) + new Vector2(40, -50)))
                                      .Append(new Vector2(-View.Board.sizeDelta.x / 2 + 5, 5)).ToList();
            foreach (var point in points)
            {
                foreach (var placed in Picker.Squares.ToList()) Picker.Remove(placed);
                // a starting team with one hero on F3, so drops also swap
                Picker.Drop("ibis", "F3");
                var other = new TeamPicker(Real());
                other.Drop("ibis", "F3");
                View.Redraw();

                other.TapRoster("thordis");
                if (View.SquareAt(point) != null) other.TapSquare(View.SquareAt(point));

                CardOf("thordis").Drag.Begin(Vector2.zero);
                Assert.AreEqual("thordis", View.Dragging);
                View.Drop(View.Dragging, point);

                CollectionAssert.AreEquivalent(other.Placed, Picker.Placed, $"at {point}");
                Assert.IsNull(View.Dragging);
                Assert.IsFalse(View.Ghost.gameObject.activeSelf);
            }
        }

        [Test]
        public void ADragOffTheBoard_LetsGo_AndAPlacedHerosRosterCardCantBeDragged()
        {
            View.TapRoster("kal");
            View.TapBoard(Ring("B5"));
            CardOf("kal").Drag.Begin(Vector2.zero);
            Assert.IsFalse(CardOf("kal").Drag.Dragging, "Kal is on the board: the card does nothing (R48 a)");
            Assert.IsNull(View.Dragging);

            CardOf("strix").Drag.Begin(Vector2.zero);
            Assert.AreEqual("strix", View.Dragging);
            View.Drop("strix", new Vector2(0, -400));   // above the board, far from every ring
            Assert.IsFalse(Picker.IsPlaced("strix"));
            Assert.IsNull(Picker.Held, "let go");
        }

        [Test]
        public void ADrag_IsNeverAlsoATapOrAHold()
        {
            var card = CardOf("hori");
            card.Hold.Press();
            card.Drag.Press();
            card.Drag.Begin(Vector2.zero);
            Assert.IsFalse(card.Hold.Waiting, "the hold stopped counting");
            card.Hold.Tick(1f);
            Assert.IsFalse(card.Hold.Fired, "no card");
            card.Drag.End(Vector2.zero);
            card.Button.onClick.Invoke();   // the click Unity may send when the finger lifts
            Assert.IsNull(Picker.Held, "the drag's click did not also tap");
            card.Drag.Press();
            card.Button.onClick.Invoke();
            Assert.AreEqual("hori", Picker.Held, "the next real tap still works");
        }

        // ---- holds: the hero card, nothing placed ---------------------------------------------------------------------

        [Test]
        public void AHold_OnARosterCard_OpensTheHeroCard_AndPlacesNothing()
        {
            var card = CardOf("thordis");
            card.Hold.Press();
            card.Hold.Tick(Hold.Seconds + 0.01f);
            Assert.IsTrue(screen.View.Card.Visible);
            Assert.AreEqual("Thordis", screen.View.Card.Showing.Name);
            card.Hold.Release();
            card.Button.onClick.Invoke();
            Assert.IsFalse(screen.View.Card.Visible, "closes on release");
            Assert.IsNull(Picker.Held, "the hold did not tap");
            Assert.AreEqual(0, Picker.Count);
        }

        [Test]
        public void AHold_OnAPlacedHero_ShowsThisTeamsFinalStats_AndTheLeaderSkill_LikeTheFight()
        {
            var team = PlaceGreekStrike();
            screen.HoldTeamHero("skipjack");
            var shown = screen.View.Card.Showing;
            Assert.IsTrue(shown.IsLeader);
            var fight = Fight.Create(Real(), team, Real().Teams[BattleScreen.EnemyTeam], 1);
            var inFight = HeroCard.Of(Real(), fight.Players.Single(p => p.Hero.Id == "skipjack"), true);
            CollectionAssert.AreEqual(inFight.Stats, shown.Stats, "the same final numbers the fight uses");
            screen.EndHold();
            CollectionAssert.AreEquivalent(team.Placed, Picker.Placed, "nothing moved");
        }

        [Test]
        public void OnTheBoard_AHoldOpensThatHerosCard_AndAShortPressTapsTheSquare()
        {
            PlaceGreekStrike();
            View.PressBoard(Ring("B3"));
            View.BoardHold.Tick(Hold.Seconds + 0.01f);
            Assert.IsTrue(screen.View.Card.Visible);
            Assert.AreEqual("Strix", screen.View.Card.Showing.Name);
            View.BoardHold.Release();
            View.BoardButton.onClick.Invoke();
            Assert.IsFalse(screen.View.Card.Visible);
            Assert.IsNull(Picker.Held, "the hold picked nobody up");

            View.PressBoard(Ring("B3"));
            View.BoardButton.onClick.Invoke();
            Assert.AreEqual("strix", Picker.Held, "a short press is a tap on B3");
        }

        // ---- K2 (owner's first look, 2026-11-20): a hold on Kal opened Halvard's card ---------------------------------

        // The hero whose body (0.38 H wide, feet to head) is under a board point, the nearest (drawn on top) first; null for none.
        string BodyUnder(Vector2 point) => Picker.Squares
            .OrderByDescending(s => View.Places()[s].feet.y)
            .Where(s =>
            {
                var (feet, scale) = View.Places()[s];
                var h = HeroFigure.BaseHeight * scale;
                var w = HeroFigure.BodyShare * h;
                return new Rect(feet.x - w / 2, feet.y - h, w, h).Contains(point);
            })
            .Select(Picker.HeroAt).FirstOrDefault();

        void Place(TeamDef team)
        {
            foreach (var placed in Picker.Squares.ToList()) Picker.Remove(placed);
            foreach (var pair in team.Placed) Picker.Drop(pair.Value, pair.Key);
            View.Redraw();
        }

        static IEnumerable<string> TargetTeams => new[] { "greek_strike", "healing_wall", "outlaw_burn", "enemy_crew" };

        [Test]
        public void AHoldOnAHerosBody_OpensThatHerosCard_NotTheHeroOnARingBehindThem([ValueSource(nameof(TargetTeams))] string teamId)
        {
            Place(Real().Teams[teamId]);
            foreach (var square in Picker.Squares.ToList())
            {
                var (feet, scale) = View.Places()[square];
                foreach (var share in new[] { 0.2f, 0.5f, 0.8f })
                {
                    var point = feet - new Vector2(0, share * HeroFigure.BaseHeight * scale);
                    var expected = BodyUnder(point);   // the hero itself, or a nearer one standing over it
                    Assert.IsNotNull(expected, "set-up: the point is on a body");
                    View.PressBoard(point);
                    View.BoardHold.Tick(Hold.Seconds + 0.01f);
                    Assert.IsTrue(screen.View.Card.Visible, $"{teamId}: a hold on {Picker.HeroAt(square)}@{square} at {share} H opens a card");
                    Assert.AreEqual(Real().Heroes[expected].Name, screen.View.Card.Showing.Name,
                                    $"{teamId}: a hold on {Picker.HeroAt(square)}@{square} at {share} H");
                    View.BoardHold.Release();
                    View.BoardButton.onClick.Invoke();   // the click after the hold does nothing
                    Assert.IsNull(Picker.Held);
                }
            }
        }

        [Test]
        public void TheOwnersCase_AHoldOnABackHeroInFrontOfF1_IsThatHero()
        {
            // The Healing wall: Halvard on F1 stands behind Doc Nefer on B4; F1's ring is the nearest to Doc Nefer's chest.
            Place(Real().Teams["healing_wall"]);
            Assert.AreEqual("halvard", Picker.HeroAt("F1"));
            Assert.AreEqual("doc_nefer", Picker.HeroAt("B4"));
            var (feet, scale) = View.Places()["B4"];
            var chest = feet - new Vector2(0, 0.5f * HeroFigure.BaseHeight * scale);
            Assert.AreEqual("F1", View.SquareAt(chest), "set-up: the nearest ring to her chest is F1's");

            View.PressBoard(chest);
            View.BoardHold.Tick(Hold.Seconds + 0.01f);
            Assert.AreEqual("Doc Nefer", screen.View.Card.Showing.Name);
            View.BoardHold.Release();
        }

        [Test]
        public void WithNothingHeld_ATapOnAHerosBody_PicksThatHeroUp_AndWithAHeroHeld_ItStillGoesToTheNearestRing()
        {
            Place(Real().Teams["healing_wall"]);
            var (feet, scale) = View.Places()["B4"];
            var chest = feet - new Vector2(0, 0.5f * HeroFigure.BaseHeight * scale);

            View.TapBoard(chest);
            Assert.AreEqual("doc_nefer", Picker.Held, "picked up the hero under the finger");
            View.TapBoard(chest);
            Assert.AreEqual("halvard", Picker.HeroAt("B4"), "holding Doc Nefer, the same tap chooses F1's ring: a swap with Halvard (17.3.1)");
            Assert.AreEqual("doc_nefer", Picker.HeroAt("F1"));
        }

        // ---- the bonus list --------------------------------------------------------------------------------------------

        [Test]
        public void TheList_IsTeamPickersBonuses_InSquareOrder_InSkillTextsWords_OnGreenOffGrey()
        {
            PlaceGreekStrike();
            var expected = new List<string>();
            var leader = Real().Heroes[Picker.Leader];
            expected.Add($"Leader: {leader.Name}. {SkillText.LeaderSentence(leader.Leader)}");
            foreach (var b in Picker.Bonuses)
            {
                var square = Picker.Squares[b.Slot];
                expected.Add($"{square}  {b.Hero.Name}  [{b.Badge}]" + (b.Hero.Id == Picker.Leader ? "  (leader)" : ""));
                foreach (var line in b.Lines)
                    expected.Add(SkillText.LineText(line) + (line.AtTheMoment ? "" : line.On ? "  ON" : "  OFF"));
                foreach (var trigger in b.Triggers) expected.Add(SkillText.LineText(trigger));
                if (b.Lines.Count == 0 && b.Triggers.Count == 0) expected.Add("Nothing switches on.");
            }
            CollectionAssert.AreEqual(expected, View.Lines.Select(l => l.Text.text).ToList());
            foreach (var line in View.Lines)
            {
                Assert.GreaterOrEqual(line.Text.fontSize, 40, "bonus lines at least 40 px (17.1)");
                if (line.Text.text.EndsWith("  ON")) Assert.AreEqual(TeamSelectView.OnGreen, line.Text.color);
                if (line.Text.text.EndsWith("  OFF")) Assert.AreEqual(BattleView.MissGrey, line.Text.color);
            }
            // 17.2's example: Kal's Damage per Tech ally is OFF in the Greek strike.
            Assert.IsTrue(View.Lines.Any(l => l.Square == "B5" && l.Text.text.EndsWith("  OFF")));
        }

        [Test]
        public void TheList_ScrollsWhenTallerThanItsPanel_AndItsLinesDoNotOverlap()
        {
            PlaceGreekStrike();
            Assert.Greater(View.ListHeightNow, TeamSelectView.ViewportHeight, "five heroes' lines at 40 px are taller than the panel");
            Assert.IsTrue(View.ListScrolls);
            Assert.AreSame(View.ListContent, View.Scroll.content);
            Assert.IsTrue(View.Scroll.vertical);
            Assert.IsFalse(View.Scroll.horizontal);
            for (int i = 1; i < View.Lines.Count; i++)
            {
                var above = View.Lines[i - 1];
                Assert.GreaterOrEqual(View.Lines[i].Top, above.Top + above.Text.rectTransform.sizeDelta.y, $"line {i} below line {i - 1}");
            }
            foreach (var line in View.Lines)
                Assert.LessOrEqual(line.Text.preferredHeight, line.Text.rectTransform.sizeDelta.y + 0.5f, line.Text.text + ": its wrapped rows fit");
        }

        // ---- the gear on team select -------------------------------------------------------------------------------------

        [Test]
        public void TheGear_OnTeamSelect_ShowsCutInsOnly_WithClose()
        {
            screen.OpenSettings();
            var settings = screen.View.Settings;
            Assert.IsTrue(settings.IsOpen);
            Assert.IsFalse(settings.QuitButton.gameObject.activeSelf, "no fight to quit");
            Assert.IsFalse(settings.PausedNote.gameObject.activeSelf, "no fight to pause");
            Assert.AreEqual(SettingsPanel.CloseWords, settings.ResumeText.text);
            View.TapRoster("kal");
            screen.HoldTeamHero("kal");
            Assert.IsFalse(screen.View.Card.Visible, "nothing under the panel answers");
            settings.ResumeButton.onClick.Invoke();
            Assert.IsFalse(settings.IsOpen);
            Assert.AreEqual(1f, Time.timeScale);
        }

        // ---- the flow (C4) -------------------------------------------------------------------------------------------------

        [Test]
        public void QuitFight_ComesBackToTeamSelect_WithTheSameFiveOnTheSameSquares_AndTheSameLeader()
        {
            var team = PlaceGreekStrike();
            View.Tags["B5"].CrownButton.onClick.Invoke();   // Kal leads now
            screen.StartFight();
            View.Hide();
            screen.View.ShowFight(Fight.Create(Real(), Picker.ToTeam(), Real().Teams[BattleScreen.EnemyTeam], 1), Real().Board);
            Assert.IsFalse(View.Visible, "set-up: in the fight");

            screen.QuitFight();

            Assert.IsTrue(View.Visible, "back to team select");
            Assert.IsFalse(screen.StartPressed, "waiting for Start fight again");
            CollectionAssert.AreEquivalent(team.Placed, Picker.Placed);
            Assert.AreEqual("kal", Picker.Leader);
            Assert.AreEqual(1f, View.Tags["B5"].Crown.color.a, 1e-3);
            Assert.AreEqual("Start fight", View.StartText.text);
        }

        [Test]
        public void BackToTeamSelect_AfterTheResult_TheResultIsGone_AndTheTeamIsKept()
        {
            var team = PlaceGreekStrike();
            View.Hide();
            screen.View.ShowFight(Fight.Create(Real(), Picker.ToTeam(), Real().Teams[BattleScreen.EnemyTeam], 1), Real().Board);
            screen.View.ShowEnd(Outcome.Won, 40, 3, 5, screen.PlayAgain);
            Assert.IsTrue(screen.View.End.activeSelf, "set-up");

            screen.ShowTeamSelect();   // what the loop does after Play again

            Assert.IsFalse(screen.View.End.activeSelf);
            Assert.IsTrue(View.Visible);
            Assert.AreEqual(View.Root.transform.parent.childCount - 1, screen.View.Card.Root.transform.GetSiblingIndex(),
                            "the hero card stays over team select");
            Assert.AreEqual(screen.View.Card.Root.transform.GetSiblingIndex() - 1, View.Root.transform.GetSiblingIndex(),
                            "team select is over the battle and the result");
            CollectionAssert.AreEquivalent(team.Placed, Picker.Placed);
            Assert.AreEqual(team.Leader, Picker.Leader);
        }
    }
}

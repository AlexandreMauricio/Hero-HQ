using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HeroHQ.Tests
{
    // P2b-11 and P2b-11b (03 Architecture 8.10, 14.3; 02 GDD 17.2): team select in the ink look,
    // drawn over the battle and driving TeamPicker, and the flow team select → fight → result → team select in the one scene.
    // Taps, drops and holds are called as methods (no mouse), as the battle's tap tests do; the placing rules themselves are
    // TeamPickerTests', the synergy rows' words SynergiesTests'.
    public class TeamSelectViewTests
    {
        GameObject root;
        BattleScreen screen;
        TeamSelectView View => screen.TeamSelect;
        TeamPicker Picker => screen.Picker;

        static GameData real;
        static string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));

        static GameData Real()
        {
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
            screen.portraitArt = BattleSceneBuilder.PortraitArt();
            screen.uiArt = BattleSceneBuilder.UiArt();   // D1d: team select drawn in UI kit v2
            screen.labelFont = BattleSceneBuilder.LabelFont();   // B3: words are measured in the font the phone draws
            screen.letteringFont = BattleSceneBuilder.LetteringFont();
            screen.figureArt = BattleSceneBuilder.FigureArt();
            screen.figureShader = BattleSceneBuilder.FigureShader();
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

        // The Greek strike as teams.json places it, by tap, tap; then its leader by tap on their card and tap on the spot.
        TeamDef PlaceGreekStrike()
        {
            var team = Real().Teams["greek_strike"];
            foreach (var pair in team.Placed)
            {
                View.TapRoster(pair.Value);
                View.TapSlot(pair.Key);
            }
            View.TapSlot(team.Placed.Single(p => p.Value == team.Leader).Key);
            View.TapLeaderSpot();
            return team;
        }

        TeamSelectView.Card CardOf(string hero) => View.Cards.Single(c => c.Hero == hero);
        TeamSelectView.Slot SlotOf(string hero) => View.Slots[Picker.SquareOf(hero)];
        int RowOf(string tag) => View.Rows.ToList().FindIndex(r => r.Data.Tag == tag);

        static Vector2 ScreenPoint(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

        // ---- the first open, the roster, START FIGHT --------------------------------------------------------------------

        [Test]
        public void TheFirstOpen_IsEmpty_TheRosterShowsTheEight_TheTenSquaresTheirName_AndStartIsGrey()
        {
            Assert.IsTrue(View.Visible);
            Assert.AreEqual(0, Picker.Count, "starts empty (Q13)");
            CollectionAssert.AreEqual(Real().Heroes.Keys.ToList(), View.Cards.Select(c => c.Hero).ToList(), "the eight of heroes.json, in its order");
            foreach (var card in View.Cards)
            {
                Assert.AreEqual(Real().Heroes[card.Hero].ShortName.ToUpperInvariant(), card.Name.text);
                Assert.AreEqual(Real().Classes[Real().Heroes[card.Hero].Class].Name, card.Class.text);
                Assert.AreEqual("LVL 1", card.Level.text);
                Assert.AreEqual("ink_class_" + Real().Heroes[card.Hero].Class, card.ClassIcon.transform.Find("Icon").GetComponent<Image>().sprite.name);
                Assert.IsFalse(card.Dimmed);
                Assert.IsFalse(card.Check.activeSelf, "no check mark until placed");
            }
            CollectionAssert.AreEqual(Board.Squares, View.Slots.Keys.ToList(), "ten squares, F1–F5 then B1–B5");
            foreach (var slot in View.Slots.Values)
            {
                Assert.IsNull(slot.Hero);
                Assert.AreEqual(slot.Square, slot.EmptyName.text);
            }
            Assert.AreEqual("0 / 5", View.RosterCount.text);
            Assert.AreEqual("Pick 5 more", View.StartText.text);
            View.StartButton.onClick.Invoke();
            Assert.IsFalse(screen.StartPressed, "grey: nothing starts");
            Assert.AreEqual("NO LEADER YET", View.LeaderName.text);
            Assert.AreEqual(TeamSelectView.EmptyLeaderWords, View.LeaderSkill.text);
            Assert.IsFalse(View.LeaderFigure.enabled);
            Assert.IsFalse(View.LeaderTag.gameObject.activeSelf);
            CollectionAssert.IsEmpty(View.Rows);
            Assert.IsTrue(View.NoSynergies.gameObject.activeSelf);
        }

        [Test]
        public void APlacedHero_IsDimmedInTheRoster_WithACheck_AndStandsOnTheirSquare()
        {
            View.TapRoster("kal");
            var kal = CardOf("kal");
            Assert.AreEqual(SettingsPanel.InkGold, kal.Ring.color, "held: the ring turns gold");
            Assert.AreEqual(SettingsPanel.InkGold, kal.Name.color);
            View.TapSlot("B5");
            Assert.AreEqual("B5", Picker.SquareOf("kal"));
            Assert.IsTrue(kal.Dimmed);
            foreach (var (part, colour) in kal.Parts) Assert.AreEqual(colour.r * TeamSelectView.PlacedDim, part.color.r, 0.01f, part.name + " dimmed");
            Assert.IsTrue(kal.Check.activeSelf);
            Assert.AreEqual("kal", View.Slots["B5"].Hero);
            Assert.AreEqual("Kal", View.Slots["B5"].Name.text);
            Assert.IsNull(View.Slots["B5"].EmptyName);
            Assert.AreEqual("Pick 4 more", View.StartText.text);
        }

        [Test]
        public void StartFight_TurnsGoldAtFive_AndStartsAFightOfTheTeamAsPlaced()
        {
            var stroke = View.StartButton.transform.Find("Stroke").GetComponent<Image>();
            Assert.AreEqual("ink_button_quit", stroke.sprite.name);
            Assert.IsFalse(View.StartButton.interactable);
            var team = PlaceGreekStrike();
            Assert.AreEqual("START FIGHT", View.StartTitle.text);
            Assert.IsFalse(View.StartText.gameObject.activeSelf);
            Assert.AreEqual("ink_button_play", stroke.sprite.name);
            Assert.IsTrue(View.StartButton.interactable);
            View.StartButton.onClick.Invoke();
            Assert.IsTrue(screen.StartPressed);
            var picked = Picker.ToTeam();
            Assert.AreEqual(team.Leader, picked.Leader);
            CollectionAssert.AreEqual(team.Squares, picked.Squares);
            CollectionAssert.AreEqual(team.Slots, picked.Slots);
        }

        // ---- the fit test: every word in its box, every box on the screen, every touch box big enough --------------------------

        static readonly string[] Teams =
        {
            "|", "|F2=halvard,B1=skipjack,B2=strix", "halvard|F1=halvard,F2=thordis,B1=skipjack,B2=strix,B3=doc_nefer",
            "skipjack|F2=halvard,F4=hori,B1=skipjack,B3=strix,B5=kal", "|F1=ibis,F2=hori,F3=doc_nefer,F4=thordis,B2=kal",
        };

        void Team(string saved)
        {
            foreach (var square in Picker.Squares) Picker.Remove(square);
            Picker.Restore(saved);
            View.Redraw();
        }

        Rect OnScreen(RectTransform rect, float width)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var canvas = View.Root.GetComponentInParent<Canvas>().transform;
            Vector2 min = canvas.InverseTransformPoint(corners[0]), max = canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x + width / 2, 540 - max.y, max.x + width / 2, 540 - min.y);   // from the top left corner
        }

        void ScreenWidth(float width)
        {
            ((RectTransform)View.Root.GetComponentInParent<Canvas>().transform).sizeDelta = new Vector2(width, 1080);
            Canvas.ForceUpdateCanvases();
        }

        void AssertEveryWordFits(float width, string what)
        {
            foreach (var text in View.Root.GetComponentsInChildren<Text>())
            {
                var box = text.rectTransform.rect;
                if (text.text != "") Assert.GreaterOrEqual(text.fontSize, TeamSelectView.SmallestWords, $"{what}: {text.text}");
                if (text.horizontalOverflow == HorizontalWrapMode.Overflow) Assert.LessOrEqual(text.preferredWidth, box.width + 0.5f, $"{what}: {text.name} \"{text.text}\" is wider than its place");
                else Assert.LessOrEqual(text.preferredHeight, box.height + 8, $"{what}: \"{text.text}\" needs another line");
                var at = OnScreen(text.rectTransform, width);
                Assert.IsTrue(at.xMin >= (width - 1920) / 2 && at.xMax <= (width + 1920) / 2 && at.yMin >= 0 && at.yMax <= 1080, $"{what}: \"{text.text}\" at {at} leaves the frame");
            }
        }

        [Test]
        public void EveryWord_FitsItsPlace_InEveryState([Values(1920f, 2340f)] float width, [ValueSource(nameof(Teams))] string team)
        {
            ScreenWidth(width);
            Team(team);
            AssertEveryWordFits(width, team);
            View.ShowRowsFrom(9);
            AssertEveryWordFits(width, team + ", last synergies");
        }

        [Test]
        public void EveryLeader_StandsWholeBesideTheSquares_AndTheirWordsFit([Values(1920f, 2340f)] float width)
        {
            ScreenWidth(width);
            foreach (var hero in Real().Heroes.Keys)
                foreach (var chosen in new[] { "", hero })
                {
                    Team($"{chosen}|F1={hero}");
                    AssertEveryWordFits(width, hero);
                    Assert.AreEqual(Real().Heroes[hero].ShortName.ToUpperInvariant(), View.LeaderName.text);
                    Assert.IsTrue(View.LeaderFigure.enabled, hero);
                    var body = LeaderBody();
                    Assert.GreaterOrEqual(body.xMin, 24, hero);
                    Assert.LessOrEqual(body.xMax, TeamSelectView.SlotX, hero + ": clear of the squares");
                    Assert.AreEqual(TeamSelectView.Spot.y, body.yMin, 1, hero + ": under the title");
                    Assert.Greater(body.yMax, TeamSelectView.WordsPlate.y, hero + ": down to the words");
                    var skill = View.LeaderSkill;
                    var lastLine = -skill.rectTransform.anchoredPosition.y + skill.preferredHeight;
                    Assert.LessOrEqual(lastLine, TeamSelectView.WordsPlate.height, hero + ": the sentence ends on its plate");
                    if (View.LeaderHint.gameObject.activeSelf) Assert.LessOrEqual(lastLine - 14, -View.LeaderHint.rectTransform.anchoredPosition.y, hero + ": the invite is under the sentence");
                }
        }

        // The drawn part of the leader's picture, in the frame.
        Rect LeaderBody()
        {
            var image = View.LeaderFigure;
            var picture = image.sprite;
            var scale = image.rectTransform.rect.width / picture.rect.width;
            var points = picture.vertices.Select(v => (v * picture.pixelsPerUnit + picture.pivot) * scale).ToList();
            var at = image.rectTransform.anchoredPosition;
            var height = image.rectTransform.rect.height;
            return Rect.MinMaxRect(at.x + points.Min(p => p.x), -at.y + height - points.Max(p => p.y), at.x + points.Max(p => p.x), -at.y + height - points.Min(p => p.y));
        }

        // Every team there is of one, two or three heroes, and of five: each synergy's words in two lines at most, its title whole or its tag.
        [Test]
        public void EverySynergyOfEveryTeam_FitsItsColumn()
        {
            var heroes = Real().Heroes.Keys.ToArray();
            for (var mask = 1; mask < 256; mask++)
            {
                var team = heroes.Where((_, i) => (mask >> i & 1) == 1).ToArray();
                if (team.Length > 5) continue;
                Team("|" + string.Join(",", team.Select((hero, i) => Board.Squares[i] + "=" + hero)));
                foreach (var row in View.Rows)
                {
                    Assert.LessOrEqual(row.Title.preferredWidth, row.Title.rectTransform.rect.width + 0.5f, row.Data.Title);
                    Assert.LessOrEqual(row.Words.preferredHeight, 90, row.Data.Title + ": " + row.Words.text);
                    Assert.AreEqual(36, row.Words.fontSize);
                    if (row.Data.Tag == null && row.Data.State != SynergyState.None) Assert.AreEqual(row.Data.Title, row.Title.text, "the Leader column names its hero");
                    else StringAssert.StartsWith(row.Title.text, row.Data.Title);
                }
            }
        }

        [Test]
        public void EveryTouchBox_IsBigEnough_AndTheSquaresAndHeroesDoNotOverlap()
        {
            PlaceGreekStrike();
            ScreenWidth(1920);
            var boxes = View.Slots.Values.Select(s => s.Rect).Concat(View.Cards.Select(c => c.Rect)).ToList();
            foreach (var box in boxes) Assert.GreaterOrEqual(Mathf.Min(box.rect.width, box.rect.height), 138, box.name);
            for (var i = 0; i < boxes.Count; i++)
                for (var j = 0; j < i; j++)
                {
                    Rect a = OnScreen(boxes[i], 1920), b = OnScreen(boxes[j], 1920);
                    var across = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    var down = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    Assert.IsTrue(across < 0.1f || down < 0.1f, $"{boxes[i].name} and {boxes[j].name}");
                }
            foreach (var card in View.Cards)
            {
                var at = OnScreen(card.Rect, 1920);
                Assert.IsTrue(TeamSelectView.RosterArea.Contains(at.min) && at.yMax <= TeamSelectView.RosterPanel.yMax, card.Hero + " inside the roster");
            }
            foreach (var slot in View.Slots.Values.Where(s => s.RemoveButton != null))
                Assert.AreEqual(new Vector2(120, 120), ((RectTransform)slot.RemoveButton.transform).rect.size, "17.1: the cross");
            Assert.GreaterOrEqual(((RectTransform)View.BackButton.transform).rect.height, 144);
        }

        [Test]
        public void EveryPicture_IsInTheScene_AndASquaresFaceFillsItsCard()
        {
            foreach (var team in Teams)
            {
                Team(team);
                foreach (var image in View.Root.GetComponentsInChildren<Image>())
                    if (image.enabled && image.color.a > 0 && image.sprite == null)
                        Assert.IsTrue(image.name == "Band foot", image.name + ": a plain box, so its picture is missing");
                foreach (var slot in View.Slots.Values.Where(s => s.Hero != null))
                {
                    var face = slot.Content.Find("Picture").GetComponent<Image>();
                    Assert.AreSame(screen.FaceOf(Real().Heroes[slot.Hero], HeroFace.Shape.Card), face.sprite);
                    Assert.AreEqual(new Vector2(TeamSelectView.SlotWidth, TeamSelectView.SlotHeight), face.rectTransform.rect.size);
                    Assert.AreEqual(TeamSelectView.SlotWidth / TeamSelectView.SlotHeight, face.sprite.rect.width / face.sprite.rect.height, 0.01f, "not stretched");
                }
            }
        }

        // ---- a placed hero's card ------------------------------------------------------------------------------------------

        [Test]
        public void APlacedCard_HasItsClass_TheCross_TheBonusStrip_TheShield_AndTheCrownOnTheLeaderOnly()
        {
            PlaceGreekStrike();
            var badges = Picker.Bonuses.ToDictionary(b => b.Hero.Id, b => b.Badge);
            foreach (var square in Picker.Squares)
            {
                var slot = View.Slots[square];
                Assert.AreEqual("ink_class_" + Real().Heroes[slot.Hero].Class, slot.ClassIcon.transform.Find("Icon").GetComponent<Image>().sprite.name);
                Assert.AreEqual(badges[slot.Hero] > 0 ? "BONUS " + badges[slot.Hero] : null, slot.Count?.text, square + ": no strip and no 0");
                Assert.AreEqual(Picker.IsShielded(square), slot.Shield != null, square + ": shield");
                var leads = slot.Hero == Picker.Leader;
                Assert.AreEqual(leads, slot.Crown != null, square + ": crown");
                Assert.AreEqual(leads ? "ink_team_frame_gold" : "ink_team_frame", slot.Frame.sprite.name, square);
            }
            CollectionAssert.IsNotEmpty(Picker.Shielded, "set-up: the Greek strike has covered back heroes");
            View.Slots["F4"].RemoveButton.onClick.Invoke();
            Assert.IsFalse(Picker.IsPlaced("hori"), "the cross returns the hero to the roster");
            Assert.AreEqual("F4", View.Slots["F4"].EmptyName.text);
        }

        [Test]
        public void TheBonusStrip_Is17Point2sWorkedExample_AndThordisOnHalvardsSquareMakesKalBonus2()
        {
            PlaceGreekStrike();
            void Expect(string hero, int count) => Assert.AreEqual(count > 0 ? "BONUS " + count : null, SlotOf(hero).Count?.text, hero);
            Expect("skipjack", 2);
            Expect("strix", 2);
            Expect("kal", 1);
            Expect("halvard", 0);
            Expect("hori", 1);
            Assert.AreEqual("INACTIVE", View.Rows[RowOf("tech")].State.text);
            View.Drop("thordis", "F2");   // Halvard goes back to the roster
            Expect("kal", 2);
            Assert.AreEqual("ACTIVE", View.Rows[RowOf("tech")].State.text, "pillar 1: it lights up");
            Assert.IsFalse(Picker.IsPlaced("halvard"));
        }

        // ---- the leader spot (Q7) ----------------------------------------------------------------------------------------

        [Test]
        public void APlacedHeroDroppedOnTheLeaderSpot_Leads_AndKeepsTheirSquare()
        {
            PlaceGreekStrike();
            View.DropOnLeader("kal");
            Assert.AreEqual("kal", Picker.Leader);
            Assert.AreEqual("B5", Picker.SquareOf("kal"));
            Assert.IsNotNull(View.Slots["B5"].Crown);
            Assert.IsNull(View.Slots["B1"].Crown, "the crown left Skipjack");
            Assert.AreEqual("KAL", View.LeaderName.text);
            Assert.AreEqual("kal", View.LeaderFigure.sprite.name);
            Assert.AreEqual(TeamSelectView.KeepUnits(TeamSelectView.LeaderPanelSentence(Real().Heroes["kal"])), View.LeaderSkill.text);
            Assert.AreEqual("Leader · Kal", View.Rows[0].Title.text);
            View.Drop("thordis", "B5");
            View.DropOnLeader("thordis");
            Assert.AreEqual("ink_thordis_sheet", View.LeaderFigure.sprite.name, "the inked drawing where there is one");
        }

        [Test]
        public void TapAHeroThenTheSpot_DoesTheSame_AndARosterHeroOnTheSpotIsIgnored()
        {
            PlaceGreekStrike();
            View.TapSlot("F4");
            Assert.AreEqual("hori", Picker.Held, "lifted");
            Assert.AreEqual("ink_team_frame_gold", View.Slots["F4"].Frame.sprite.name);
            Assert.AreEqual(-TeamSelectView.FrontTop + TeamSelectView.Lift, View.Slots["F4"].Rect.anchoredPosition.y, 1e-3, "it lifts");
            View.LeaderSpot.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.AreEqual("hori", Picker.Leader);
            Assert.AreEqual("F4", Picker.SquareOf("hori"));
            Assert.IsNull(Picker.Held);
            Assert.AreEqual(-TeamSelectView.FrontTop, View.Slots["F4"].Rect.anchoredPosition.y, 1e-3, "put down");

            View.DropOnLeader("thordis");
            Assert.AreEqual("hori", Picker.Leader, "a roster hero dropped there is ignored");
            Assert.IsFalse(Picker.IsPlaced("thordis"));
            Assert.IsNull(Picker.Held);
            View.TapRoster("ibis");
            View.TapLeaderSpot();
            Assert.AreEqual("hori", Picker.Leader, "nor by tap, tap");
        }

        [Test]
        public void TheDefaultLeader_StandsOnTheFirstFilledSquare_WithTheInvite_UntilOneIsChosen()
        {
            Assert.IsFalse(View.LeaderHint.gameObject.activeSelf, "nobody to drag yet");
            View.Drop("strix", "B2");
            View.Drop("hori", "F3");
            Assert.AreEqual("HORI", View.LeaderName.text, "as the empty state says: the first filled square, not the first hero placed");
            Assert.IsTrue(View.LeaderHint.gameObject.activeSelf);
            StringAssert.EndsWith("\n" + TeamSelectView.LeadWords, View.Hint.text);
            View.DropOnLeader("strix");
            Assert.IsFalse(View.LeaderHint.gameObject.activeSelf, "chosen now");
            StringAssert.EndsWith("\n" + TeamSelectView.ChangeLeaderWords, View.Hint.text, "B60");
            View.TapRemove("B2");
            Assert.IsTrue(View.LeaderHint.gameObject.activeSelf, "a leader who goes back to the roster loses the crown");
        }

        // ---- drags ---------------------------------------------------------------------------------------------------------

        [Test]
        public void ADropGoesToTheSquareOrSpotUnderTheFinger_AndAnywhereElseLetsGo()
        {
            ScreenWidth(1920);
            Assert.AreEqual(TeamSelectView.LeaderSpotName, View.TargetAt(ScreenPoint(View.LeaderSpot)));
            foreach (var slot in View.Slots.Values) Assert.AreEqual(slot.Square, View.TargetAt(ScreenPoint(slot.Rect)));
            Assert.IsNull(View.TargetAt(ScreenPoint(View.RosterBox)), "the roster is no drop target");
            Assert.IsNull(View.TargetAt(ScreenPoint(View.Hint.rectTransform)));
        }

        [Test]
        public void ADraggedHero_FollowsTheFinger_AndTheSquareUnderItLightsOnlyIfTheyMayLandThere()
        {
            ScreenWidth(1920);
            PlaceGreekStrike();
            var drag = CardOf("thordis").Drag;
            drag.Begin(Vector2.zero);
            Assert.AreEqual("Thordis", View.Ghost.GetComponentInChildren<Text>().text);
            Assert.AreEqual(TeamSelectView.DraggedAlpha, CardOf("thordis").Group.alpha);
            drag.Move(ScreenPoint(View.Slots["F2"].Rect));
            Assert.IsTrue(View.DropMark.gameObject.activeSelf);
            Assert.AreEqual("ink_team_frame_gold", View.Slots["F2"].Frame.sprite.name);
            drag.Move(ScreenPoint(View.Slots["F1"].Rect));
            Assert.IsFalse(View.DropMark.gameObject.activeSelf, "never a sixth hero");
            Assert.AreEqual("ink_team_frame", View.Slots["F2"].Frame.sprite.name);
            drag.Move(ScreenPoint(View.Slots["B1"].Rect));
            drag.End(ScreenPoint(View.Slots["B1"].Rect));
            Assert.AreEqual("B1", Picker.SquareOf("thordis"));
            Assert.AreEqual(1, CardOf("thordis").Group.alpha);
            Assert.IsFalse(View.DropMark.gameObject.activeSelf);
            Assert.IsFalse(View.Ghost.gameObject.activeSelf);
        }

        [Test]
        public void ADrop_EndsWhereTapTapWouldHaveEnded_ForEverySquare()
        {
            foreach (var square in Board.Squares)
            {
                var byTap = new TeamPicker(Real());
                byTap.Drop("halvard", "F3");
                byTap.TapRoster("ibis");
                byTap.TapSquare(square);

                foreach (var s in Picker.Squares.ToList()) View.TapRemove(s);
                View.Drop("halvard", "F3");
                View.Drop("ibis", square);
                CollectionAssert.AreEquivalent(byTap.Placed, Picker.Placed, square);
            }
        }

        [Test]
        public void ADragOffTheCards_LetsGo_AndAPlacedHerosRosterCardCantBeDragged()
        {
            View.TapRoster("kal");
            View.TapSlot("B5");
            CardOf("kal").Drag.Begin(Vector2.zero);
            Assert.IsFalse(CardOf("kal").Drag.Dragging, "Kal is placed: the card does nothing (R48 a)");
            Assert.IsNull(View.Dragging);

            CardOf("strix").Drag.Begin(Vector2.zero);
            Assert.AreEqual("strix", View.Dragging);
            Assert.IsTrue(View.Ghost.gameObject.activeSelf);
            View.Drop("strix", null);
            Assert.IsFalse(Picker.IsPlaced("strix"));
            Assert.IsNull(Picker.Held, "let go");
            Assert.IsFalse(View.Ghost.gameObject.activeSelf);
        }

        [Test]
        public void APlacedCardCanBeDragged_ToAnotherCard_AndAnEmptyCardCant()
        {
            View.TapRoster("kal");
            View.TapSlot("B5");
            View.Slots["F1"].Drag.Begin(Vector2.zero);
            Assert.IsFalse(View.Slots["F1"].Drag.Dragging, "nothing on F1");
            View.Slots["B5"].Drag.Begin(Vector2.zero);
            Assert.AreEqual("kal", View.Dragging);
            View.Drop("kal", "F1");
            Assert.AreEqual("F1", Picker.SquareOf("kal"));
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
            card.Drag.End(new Vector2(-9999, -9999));   // off every square
            card.Button.onClick.Invoke();   // the click Unity may send when the finger lifts
            Assert.IsNull(Picker.Held, "the drag's click did not also tap");
            card.Drag.Press();
            card.Button.onClick.Invoke();
            Assert.AreEqual("hori", Picker.Held, "the next real tap still works");
        }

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
        public void AHold_OnAPlacedCard_OpensThatHerosCard_AndPlacesNothing_AndOnAnEmptyCardOpensNothing()
        {
            var team = PlaceGreekStrike();
            var slot = View.Slots["B5"];
            slot.Hold.Press();
            slot.Hold.Tick(Hold.Seconds + 0.01f);
            Assert.IsTrue(screen.View.Card.Visible);
            Assert.AreEqual("Kal & Talos", screen.View.Card.Showing.Name);
            slot.Hold.Release();
            slot.Button.onClick.Invoke();
            Assert.IsFalse(screen.View.Card.Visible);
            Assert.IsNull(Picker.Held, "the hold did not pick Kal up");
            CollectionAssert.AreEquivalent(team.Placed, Picker.Placed);

            var empty = View.Slots["F1"];
            empty.Hold.Press();
            empty.Hold.Tick(Hold.Seconds + 0.01f);
            Assert.IsFalse(screen.View.Card.Visible, "nobody there");
            empty.Hold.Release();
        }

        [Test]
        public void AHold_OnAPlacedHero_ShowsThisTeamsFinalStats_AndTheLeaderSkill_LikeTheFight()
        {
            var team = PlaceGreekStrike();
            screen.HoldTeamHero("skipjack");
            var shown = screen.View.Card.Showing;
            Assert.IsTrue(shown.IsLeader);
            var fight = Fight.Create(Real(), team, BattleScreen.CrewFor(Real(), 1), 1);
            var inFight = HeroCard.Of(Real(), fight.Players.Single(p => p.Hero.Id == "skipjack"), true);
            CollectionAssert.AreEqual(inFight.Stats, shown.Stats, "the same final numbers the fight uses");
            screen.EndHold();
            CollectionAssert.AreEquivalent(team.Placed, Picker.Placed, "nothing moved");
        }

        // Android's back button (card 136): the card goes; pressed again with nothing open, team select stays as it is.
        [Test]
        public void TheBackButton_PutsAnOpenHeroCardAway()
        {
            screen.HoldTeamHero("ibis");
            Assert.IsTrue(screen.View.Card.Visible);
            screen.GoBack();
            Assert.IsFalse(screen.View.Card.Visible);
            Assert.IsNull(screen.CardOf);
            screen.GoBack();
            Assert.IsFalse(screen.SettingsOpen, "nothing to close");
        }

        // ---- the scrolling roster (card 137) ---------------------------------------------------------------------------------

        // Forty heroes: the eight and stand-ins. Test data only; the game has no such heroes.
        void Forty()
        {
            var data = GameData.Load(DebugStart.WithStandIns(Read("heroes.json"), 40), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
            View.Show(new TeamPicker(data), data);
            ScreenWidth(1920);
        }

        PointerEventData Finger(Vector2 from, Vector2 by) => new PointerEventData(null) { pressPosition = from, position = from + by, button = PointerEventData.InputButton.Left };

        // A whole swipe on a roster hero, as Unity sends it; "by" in px of the frame.
        void Swipe(TeamSelectView.Card card, params Vector2[] by)
        {
            var from = ScreenPoint(card.Rect);
            var scale = View.Root.transform.lossyScale.x;
            card.Hold.OnPointerDown(Finger(from, Vector2.zero));
            card.Drag.OnPointerDown(Finger(from, Vector2.zero));
            card.Drag.OnInitializePotentialDrag(Finger(from, Vector2.zero));
            card.Drag.OnBeginDrag(Finger(from, by[0] * scale));
            foreach (var step in by) card.Drag.OnDrag(Finger(from, step * scale));
        }

        void Lift(TeamSelectView.Card card, Vector2 by)
        {
            card.Hold.OnPointerUp(Finger(Vector2.zero, Vector2.zero));
            card.Button.onClick.Invoke();   // the click Unity may send
            card.Drag.OnEndDrag(Finger(ScreenPoint(card.Rect), by * View.Root.transform.lossyScale.x));
        }

        [Test]
        public void EightHeroes_DontScroll_AndAnyPullPicksUp()
        {
            ScreenWidth(1920);
            Assert.IsFalse(View.RosterScroll.vertical);
            Assert.IsFalse(View.ScrollMark.gameObject.activeSelf);
            foreach (var by in new[] { new Vector2(-40, 5), new Vector2(5, 40), new Vector2(5, -40), new Vector2(40, 0) })
            {
                Swipe(CardOf("kal"), by);
                Assert.AreEqual("kal", View.Dragging, by + "");
                Lift(CardOf("kal"), by);
                Assert.IsNull(View.Dragging);
            }
            Assert.AreEqual(0, View.RosterContent.anchoredPosition.y);
            Assert.AreEqual(0, Picker.Count);
        }

        [Test]
        public void FortyHeroes_AreAllThere_AndASwipeUpScrolls_WithoutPickingUpTappingOrOpening()
        {
            Forty();
            Assert.AreEqual(40, View.Cards.Count);
            Assert.AreEqual("HERO 40", View.Cards[39].Name.text);
            Assert.IsTrue(View.RosterScroll.vertical);
            Assert.IsTrue(View.ScrollMark.gameObject.activeSelf);
            AssertEveryWordFitsButTheRosters();
            var card = View.Cards[4];
            Swipe(card, new Vector2(3, 40), new Vector2(10, 200));
            Assert.IsTrue(card.Drag.Scrolling);
            Assert.IsNull(View.Dragging);
            Assert.Greater(View.RosterContent.anchoredPosition.y, 100, "the list went up with the finger");
            card.Hold.Tick(1);
            Assert.IsFalse(card.Hold.Fired, "no sheet");
            Lift(card, new Vector2(10, 200));
            Assert.IsNull(View.Picker.Held, "no tap");
            Assert.IsFalse(card.Drag.Scrolling);
            Assert.AreEqual(0, View.Picker.Count);
            card.Hold.OnPointerDown(Finger(Vector2.zero, Vector2.zero));
            View.RosterScroll.StopMovement();
            card.Drag.OnPointerDown(Finger(Vector2.zero, Vector2.zero));
            card.Button.onClick.Invoke();
            Assert.AreEqual(card.Hero, View.Picker.Held, "the next tap works");
        }

        void AssertEveryWordFitsButTheRosters()
        {
            foreach (var text in View.RosterContent.GetComponentsInChildren<Text>())
                Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, text.text);
        }

        [Test]
        public void FortyHeroes_APullToTheLeftPicksUp_AndSoDoesAScrollThatLeavesTheList()
        {
            Forty();
            var card = View.Cards[2];
            Swipe(card, new Vector2(-40, 20));
            Assert.AreEqual(card.Hero, View.Dragging);
            Assert.AreEqual(0, View.RosterContent.anchoredPosition.y, "nothing scrolled");
            Lift(card, new Vector2(-40, 20));

            var strix = View.Cards[1];
            var square = View.Slots["F3"].Rect;
            var toSquare = (ScreenPoint(square) - ScreenPoint(strix.Rect)) / View.Root.transform.lossyScale.x;
            Swipe(strix, new Vector2(0, 30), new Vector2(-60, 40));
            Assert.IsTrue(strix.Drag.Scrolling, "still inside the list");
            strix.Drag.OnDrag(Finger(ScreenPoint(square), Vector2.zero));
            Assert.AreEqual("strix", View.Dragging);
            strix.Drag.OnEndDrag(Finger(ScreenPoint(square), Vector2.zero));
            Assert.AreEqual("F3", View.Picker.SquareOf("strix"));
            Assert.Less(toSquare.x, 0);
        }

        [Test]
        public void FortyHeroes_AHeldSheetStaysOpenWhenTheThumbDrifts_AndAPlacedHeroCanStillBeSwiped()
        {
            Forty();
            var card = View.Cards[3];
            card.Hold.Press();
            card.Hold.Tick(Hold.Seconds + 0.01f);
            Assert.IsTrue(screen.View.Card.Visible);
            card.Drag.OnBeginDrag(Finger(ScreenPoint(card.Rect), new Vector2(0, 40)));
            Assert.IsFalse(card.Drag.Scrolling);
            card.Hold.Release();
            View.Drop(card.Hero, "F1");
            Swipe(card, new Vector2(0, 40), new Vector2(0, 90));
            Assert.IsTrue(card.Drag.Scrolling);
            Lift(card, new Vector2(0, 90));
            Assert.AreEqual("F1", View.Picker.SquareOf(card.Hero));
        }

        // ---- search and tags (card 137; the rule itself: RosterFilterTests) --------------------------------------------------

        string Shown => string.Join(" ", View.Cards.Where(c => c.Rect.gameObject.activeSelf).Select(c => c.Hero));

        void AssertTouchBoxes(params RectTransform[] boxes)
        {
            foreach (var box in boxes)
            {
                Assert.GreaterOrEqual(OnScreen(box, 1920).height, 119.9f, box.name + ": 17.1");
                foreach (var other in boxes.Where(b => b != box))
                {
                    Rect a = OnScreen(box, 1920), b = OnScreen(other, 1920);
                    Assert.IsTrue(Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) < 0.1f || Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) < 0.1f, $"{box.name} and {other.name}");
                }
            }
        }

        [Test]
        public void Typing_ShowsTheHeroesFound_AndOffersTheTag_WhichATapAdds()
        {
            ScreenWidth(1920);
            Assert.IsFalse(View.ChipRow.gameObject.activeSelf);
            Assert.IsFalse(View.ClearSearch.gameObject.activeSelf);
            View.Search.text = "nor";
            Assert.AreEqual("halvard thordis", Shown);
            Assert.AreEqual(new Vector2(TeamSelectView.CellX, -TeamSelectView.CellY), View.Cards.First(c => c.Hero == "halvard").Rect.anchoredPosition, "they close up");
            Assert.AreEqual("+ Norse", View.Chips.Single().Words.text);
            Assert.AreEqual(420, OnScreen(View.RosterBox, 1920).yMin, 0.1f, "the faces start under the chips");
            AssertEveryWordFits(1920, "nor");
            AssertTouchBoxes((RectTransform)View.Search.transform, (RectTransform)View.TagsButton.transform, View.Chips[0].Rect, View.RosterBox);
            View.Chips[0].Button.onClick.Invoke();
            Assert.AreEqual("", View.Search.text);
            Assert.AreEqual("halvard thordis", Shown);
            Assert.AreEqual("Norse", View.Chips.Single().Words.text);
            Assert.AreEqual("TAGS 1", View.TagsText.text);
            View.Chips[0].Button.onClick.Invoke();
            Assert.AreEqual(8, Shown.Split(' ').Length, "the chosen tag's chip takes it away");
            Assert.AreEqual("TAGS", View.TagsText.text);
            Assert.AreEqual(310, OnScreen(View.RosterBox, 1920).yMin, 0.1f);
        }

        [Test]
        public void NothingFound_SaysSo_AndTheSmallCrossClears()
        {
            View.Search.text = "zeus";
            Assert.AreEqual("", Shown);
            Assert.IsTrue(View.NoHero.gameObject.activeInHierarchy);
            AssertEveryWordFits(1920, "zeus");
            View.ClearSearch.onClick.Invoke();
            Assert.AreEqual(8, Shown.Split(' ').Length);
            Assert.IsFalse(View.NoHero.gameObject.activeSelf);
        }

        [Test]
        public void AFoundHero_CanBePlaced_AndTheSearchStays_UntilTheNextVisit()
        {
            View.Search.text = "thor";
            View.TapRoster("thordis");
            View.TapSlot("F1");
            Assert.AreEqual("F1", Picker.SquareOf("thordis"));
            Assert.AreEqual("thordis", Shown);
            screen.ShowTeamSelect();
            Assert.AreEqual("", View.Search.text);
            Assert.AreEqual(8, Shown.Split(' ').Length);
        }

        [Test]
        public void TagsPanel_HasEveryTag_ChangesTheRosterAtOnce_AndCloses([Values(1920f, 2340f)] float width)
        {
            ScreenWidth(width);
            View.TagsButton.onClick.Invoke();
            Assert.IsTrue(View.TagsOpen);
            Assert.AreEqual(Real().Classes.Count + Real().Traits.Count, View.Tags.Plates.Count);
            Assert.IsFalse(View.Tags.Scroll.vertical, "they all fit");
            var gear = screen.View.Settings.Gear.GetComponent<CanvasGroup>();
            Assert.IsFalse(gear.blocksRaycasts, "the gear is under the shade");
            AssertEveryWordFits(width, "tags");
            AssertTouchBoxes(View.Tags.Plates.Select(p => p.Rect).Concat(new[] { View.Tags.Cross, View.Tags.ClearButton, View.Tags.ShowButton }.Select(b => (RectTransform)b.transform)).ToArray());
            void Tap(string tag) => View.Tags.Plates.Single(p => p.Tag.Name == tag).Button.onClick.Invoke();
            Tap("Outlaw");
            Tap("Tech");
            Assert.AreEqual("ink_team_tag_on", View.Tags.Plates.Single(p => p.Tag.Name == "Tech").Back.sprite.name);
            Assert.AreEqual($"SHOW {Shown.Split(' ').Length} HEROES", View.Tags.ShowText.text);
            Assert.AreEqual("kal thordis", Shown, "as the approved still has it");
            Assert.AreEqual("TAGS 2", View.TagsText.text);
            Tap("Bruiser");
            Assert.AreEqual("SHOW 1 HERO", View.Tags.ShowText.text);
            View.Tags.ClearButton.onClick.Invoke();
            Assert.AreEqual("SHOW 8 HEROES", View.Tags.ShowText.text);
            Assert.IsTrue(View.TagsOpen);
            View.Tags.ShowButton.onClick.Invoke();
            Assert.IsFalse(View.TagsOpen);
            Assert.IsTrue(gear.blocksRaycasts);
            foreach (var close in new[] { View.Tags.Cross, View.Tags.Shade })
            {
                View.OpenTags(true);
                close.onClick.Invoke();
                Assert.IsFalse(View.TagsOpen);
            }
            View.OpenTags(true);
            screen.GoBack();
            Assert.IsFalse(View.TagsOpen, "Android's back button");
        }

        // The approved "grown" still: more tags than fit. (A new kind of tag also needs its name in GameData's check.)
        [Test]
        public void MoreTags_AddPlates_WrapAndScroll_AndManyChipsSwipeSideways()
        {
            var traits = Read("traits.json").TrimEnd().TrimEnd(']') + string.Concat(Enumerable.Range(1, 8).Select(i => $", {{ \"id\": \"new{i}\", \"name\": \"New {i}\", \"kind\": \"{(i < 4 ? "origin" : "side")}\" }}")) + "]";
            var data = GameData.Load(Read("heroes.json"), Read("classes.json"), traits, Read("tuning.json"), Read("teams.json"), Read("board.json"));
            View.Show(new TeamPicker(data), data);
            ScreenWidth(1920);
            View.OpenTags(true);
            Assert.AreEqual(4, View.Filter.Groups.Count);
            Assert.IsTrue(View.Tags.Scroll.vertical);
            foreach (var plate in View.Tags.Plates) Assert.LessOrEqual(plate.Name.preferredWidth, 220, plate.Tag.Name);
            foreach (var plate in View.Tags.Plates.Take(9)) plate.Button.onClick.Invoke();
            View.OpenTags(false);
            Assert.AreEqual(9, View.Chips.Count);
            var chips = View.ChipRow.GetComponent<ScrollRect>();
            Assert.Greater(chips.content.rect.width, chips.viewport.rect.width);
            Assert.AreEqual("TAGS 9", View.TagsText.text);
            Assert.LessOrEqual(View.TagsText.preferredWidth, View.TagsText.rectTransform.rect.width);
        }

        // ---- the synergies (Q4, Q6, Q12) ---------------------------------------------------------------------------------

        [Test]
        public void TheColumns_AreSynergiesOfThePicker_ThreeAtATime_ByArrowOrSwipe()
        {
            PlaceGreekStrike();
            var expected = Synergies.Of(Picker, Real());
            CollectionAssert.AreEqual(expected.Select(s => s.Title).ToList(), View.Rows.Select(r => r.Data.Title).ToList());
            Assert.AreEqual(5, View.Rows.Count, "set-up");
            foreach (var row in View.Rows)
            {
                Assert.AreEqual(row.Data.State == SynergyState.Active ? "ACTIVE" : "INACTIVE", row.State.text);
                Assert.AreEqual(row.Data.Tag == null ? "" : TeamSelectView.KeepUnits(row.Data.Words), row.Words.text, "B59: the Leader column is its title alone");
            }
            int[] Shown() => View.Rows.Select((r, i) => (r, i)).Where(x => x.r.Rect.gameObject.activeSelf).Select(x => x.i).ToArray();
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Shown());
            Assert.AreEqual("1 to 3 of 5", View.SynergyHint.text);
            Assert.IsFalse(View.EarlierRows.interactable);
            View.LaterRows.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, Shown());
            void Swipe(float by)
            {
                View.SynergySwipe.Begin(new Vector2(500, 0));
                View.SynergySwipe.End(new Vector2(500 + by * View.SynergySwipe.transform.lossyScale.x, 0));
            }
            Swipe(-200);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, Shown());
            Assert.IsFalse(View.LaterRows.interactable);
            Swipe(-200);
            Assert.AreEqual(2, View.FirstRow, "the end");
            Swipe(20);
            Assert.AreEqual(2, View.FirstRow, "too short for a swipe");
            Swipe(200);
            Assert.AreEqual(1, View.FirstRow);
            View.TapRow(3);
            Assert.AreEqual(1, View.FirstRow, "a tap does not move them");
            View.TapRemove("B5");
            View.TapRemove("F4");
            Assert.AreEqual(TeamSelectView.FootHintWords, View.SynergyHint.text);
            Assert.IsFalse(View.LaterRows.gameObject.activeSelf);
        }

        // B139: as Unity sends a finger: what lies under it, who gets the press and who the drag. The columns lay over the swipe's area.
        [Test]
        public void B139_AFingerSwipedOverAColumn_MovesThem_AndLightsNothing()
        {
            PlaceGreekStrike();
            var canvas = View.Root.GetComponentInParent<Canvas>();
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.targetTexture = new RenderTexture(1920, 1080, 24);
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.scaleFactor = 1;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            for (var column = 0; column < TeamSelectView.ColumnsShown; column++)
            {
                View.ShowRowsFrom(0);
                Vector2 from = camera.WorldToScreenPoint(View.Rows[column].Rect.TransformPoint(View.Rows[column].Rect.rect.center));
                var finger = new PointerEventData(null) { position = from, pressPosition = from };
                var hits = new List<RaycastResult>();
                canvas.GetComponent<GraphicRaycaster>().Raycast(finger, hits);
                var under = hits.OrderByDescending(h => h.depth).First().gameObject;
                var pressed = ExecuteEvents.ExecuteHierarchy(under, finger, ExecuteEvents.pointerDownHandler);
                var dragged = ExecuteEvents.GetEventHandler<IDragHandler>(under);
                Assert.AreSame(View.Rows[column].Rect.gameObject, pressed, "a tap is still the column's");
                Assert.IsNotNull(dragged, "nobody gets the swipe");
                Assert.AreNotSame(pressed, dragged, "so Unity drops the tap when the swipe starts");
                finger.position = from + new Vector2(-50, 0);
                ExecuteEvents.Execute(dragged, finger, ExecuteEvents.beginDragHandler);
                finger.position = from + new Vector2(-250, 0);
                ExecuteEvents.Execute(dragged, finger, ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(dragged, finger, ExecuteEvents.endDragHandler);
                Assert.AreEqual(1, View.FirstRow, $"column {column}");
                Assert.AreEqual(-1, View.LitRow);
            }
        }

        // B140: only an inked leader is cut off, behind the plate; the gold line stays off the plate's ragged edge.
        [Test]
        public void B140_AnInkedLeaderEndsBehindThePlate_AndTheGoldLineIsInsideIt()
        {
            foreach (var hero in Real().Heroes.Keys)
            {
                View.Show(new TeamPicker(Real()), Real());
                View.TapRoster(hero);
                View.TapSlot("F1");
                Assert.AreEqual(BattleSceneBuilder.UiArt().Any(s => s.name == $"ink_{hero}_sheet"), View.LeaderCut.enabled, hero);
                if (!View.LeaderHint.gameObject.activeSelf) continue;
                var line = View.LeaderHint.rectTransform;
                Assert.LessOrEqual(-line.anchoredPosition.y + View.LeaderHint.fontSize * 1.15f, TeamSelectView.WordsPlate.height - 16, hero + ": clear of the lower edge");
            }
        }

        [Test]
        public void B141_AListThatScrolls_HasRoomUnderItsLastRow_AndEightHeroesStillDontScroll()
        {
            Assert.IsFalse(View.RosterScroll.vertical);
            Forty();
            var last = View.Cards.Last().Rect;
            Assert.GreaterOrEqual(View.RosterContent.sizeDelta.y - (last.sizeDelta.y - last.anchoredPosition.y), 14);
        }

        [Test]
        public void ATapOnARow_LightsItsHeroes_UntilAnotherTap()
        {
            PlaceGreekStrike();
            var greek = RowOf("greek");
            View.TapRow(greek);
            CollectionAssert.AreEquivalent(new[] { "skipjack", "strix", "kal" }, View.Lit);
            Assert.AreEqual("ink_team_frame_bone", SlotOf("strix").Frame.sprite.name, "lit");
            Assert.IsTrue(View.Rows[greek].LitLine.activeSelf);
            Assert.AreEqual("ink_team_frame", SlotOf("hori").Frame.sprite.name, "not in the row");

            View.TapRow(greek);
            CollectionAssert.IsEmpty(View.Lit, "the same row again puts them out");
            View.TapRow(0);
            CollectionAssert.IsNotEmpty(View.Lit);
            View.TapElsewhere();
            CollectionAssert.IsEmpty(View.Lit, "a tap on bare ground");
            View.TapRow(0);
            View.TapRoster("ibis");
            CollectionAssert.IsEmpty(View.Lit, "any other tap");
            Assert.AreEqual(-1, View.LitRow);
        }

        [Test]
        public void NoTeamPower_NoLevels_NoSort()
        {
            PlaceGreekStrike();
            var words = View.Root.GetComponentsInChildren<Text>(true).Select(t => t.text.ToLowerInvariant()).ToList();
            foreach (var banned in new[] { "power", "level", "lv.", "sort" }) Assert.IsFalse(words.Any(w => w.Contains(banned)), banned + " (grill Q2, Q3)");
        }

        [Test]
        public void TheGear_OnTeamSelect_ShowsCutInsOnly_WithClose()
        {
            screen.OpenSettings();
            var settings = screen.View.Settings;
            Assert.IsTrue(settings.IsOpen);
            Assert.IsFalse(settings.QuitButton.gameObject.activeSelf, "no fight to quit");
            Assert.IsFalse(settings.PausedNote.gameObject.activeSelf, "no fight to pause");
            Assert.AreEqual("CLOSE", settings.WideCloseText.text);
            View.TapRoster("kal");
            screen.HoldTeamHero("kal");
            Assert.IsFalse(screen.View.Card.Visible, "nothing under the panel answers");
            settings.WideClose.onClick.Invoke();
            Assert.IsFalse(settings.IsOpen);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void QuitFight_ComesBackToTeamSelect_WithTheSameFiveOnTheSameSquares_AndTheSameLeader()
        {
            var team = PlaceGreekStrike();
            View.DropOnLeader("kal");   // Kal leads now
            screen.StartFight();
            View.Hide();
            screen.View.ShowFight(Fight.Create(Real(), Picker.ToTeam(), BattleScreen.CrewFor(Real(), 1), 1), Real().Board);
            Assert.IsFalse(View.Visible, "set-up: in the fight");

            screen.QuitFight();

            Assert.IsTrue(View.Visible, "back to team select");
            Assert.IsFalse(screen.StartPressed, "waiting for Start fight again");
            CollectionAssert.AreEquivalent(team.Placed, Picker.Placed);
            Assert.AreEqual("kal", Picker.Leader);
            Assert.IsNotNull(View.Slots["B5"].Crown);
            Assert.IsTrue(View.StartButton.interactable);
        }

        [Test]
        public void QuitFight_TakesTheFightAway_NoFiguresPlatesOrTurnBarBehindTeamSelect()
        {
            PlaceGreekStrike();
            screen.StartFight();
            View.Hide();
            var fight = Fight.Create(Real(), Picker.ToTeam(), BattleScreen.CrewFor(Real(), 1), 1);
            screen.View.ShowFight(fight, Real().Board);
            screen.View.ShowBar(fight.PredictTurns(8));
            Assert.Greater(screen.View.Field.childCount, 0, "set-up: the fight is drawn");
            Assert.Greater(screen.View.BarRow.childCount, 0, "set-up: the turn bar is drawn");

            screen.QuitFight();

            Assert.AreEqual(0, screen.View.Field.childCount, "B1: no figures or plates behind team select");
            Assert.AreEqual(0, screen.View.BarRow.childCount, "B1: no turn bar behind team select");
        }

        [Test]
        public void BackToTeamSelect_AfterTheResult_TheResultIsGone_AndTheTeamIsKept()
        {
            var team = PlaceGreekStrike();
            View.Hide();
            screen.View.ShowFight(Fight.Create(Real(), Picker.ToTeam(), BattleScreen.CrewFor(Real(), 1), 1), Real().Board);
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

        [Test]
        public void EveryLeaderPanelSentence_FitsTwoLines_AndTheShortOnesAreUsed()
        {
            // 02 GDD 8 (OWNER 2026-12-04): the leader panel holds two 32 px Barlow lines, about 66 characters.
            foreach (var hero in Real().Heroes.Values)
            {
                var sentence = TeamSelectView.LeaderPanelSentence(hero);
                Assert.LessOrEqual(sentence.Length, 66, $"{hero.Id}'s leader sentence is too long for two lines: {sentence}");
                if (!string.IsNullOrWhiteSpace(hero.LeaderShort)) Assert.AreEqual(hero.LeaderShort, sentence);
            }
            Assert.AreEqual(3, Real().Heroes.Values.Count(h => !string.IsNullOrWhiteSpace(h.LeaderShort)), "Skipjack, Ibis and Doc Nefer");
        }

        // B31: a number and its unit never split.
        [Test]
        public void ANumberAndItsUnit_NeverSplit()
        {
            Assert.AreEqual("fill 60\u00A0% of their", TeamSelectView.KeepUnits("fill 60 % of their"));
            Assert.AreEqual("+20\u00A0% Damage", TeamSelectView.KeepUnits("+20 % Damage"));
        }

        // B118: the label font is already extra bold; Unity's made-up bold on top smears it.
        [Test]
        public void NoWordOnTeamSelect_IsThickenedByCode()
        {
            void Check() { foreach (var text in View.Root.GetComponentsInChildren<Text>(true)) Assert.AreEqual(FontStyle.Normal, text.fontStyle, text.name + ": " + text.text); }
            Check();
            PlaceGreekStrike();
            Check();
        }
    }
}

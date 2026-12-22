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
    // P2b-11 and P2b-11b (03 Architecture 8.10; 02 GDD 17.2, OWNER Squad Assembly grill Q1–Q12): team select as a card grid,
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
        static GameData Real()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));
        }

        // D1d: kit pieces drawn their pad bigger than their layout rect (shadow and glow may sit in the margin, as the halo).
        static readonly HashSet<string> KitPads = new HashSet<string> { "Card", "Panel", "Back", "Button" };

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

        // ---- the first open, the roster, Start fight -----------------------------------------------------------------

        [Test]
        public void TheFirstOpen_IsEmpty_TheRosterShowsTheEight_TheTenCardsShowPlusAndTheirName_AndStartIsGrey()
        {
            Assert.IsTrue(View.Visible);
            Assert.AreEqual(0, Picker.Count, "starts empty (Q13)");
            CollectionAssert.AreEqual(Real().Heroes.Keys.ToList(), View.Cards.Select(c => c.Hero).ToList(), "the eight of heroes.json, in its order");
            foreach (var card in View.Cards)
            {
                Assert.AreEqual(Real().Heroes[card.Hero].ShortName.ToUpperInvariant(), card.Name.text);   // the still: Bangers caps
                Assert.AreEqual(1f, card.Group.alpha, "nobody placed: nobody dimmed");
                Assert.GreaterOrEqual(card.Rect.sizeDelta.y, 144f, "a roster card is a button: at least 144 px (17.1)");
                Assert.IsTrue(card.ClassIcon.activeSelf, "class icon (Q2)");
                Assert.IsFalse(card.Check.activeSelf, "no check mark until placed");
            }
            CollectionAssert.AreEqual(Board.Squares, View.Slots.Keys.ToList(), "ten cards, F1–F5 then B1–B5");
            foreach (var slot in View.Slots.Values)
            {
                Assert.IsNull(slot.Hero);
                Assert.AreEqual("+", slot.Plus.text);
                Assert.AreEqual(slot.Square, slot.EmptyName.text);
                Assert.IsFalse(slot.Glow.gameObject.activeSelf);
            }
            Assert.AreEqual("Pick 5 more", View.StartText.text);
            Assert.AreNotEqual(BattleView.Green, View.StartFrame.color, "grey, not green");
            View.StartButton.onClick.Invoke();
            Assert.IsFalse(screen.StartPressed, "grey: nothing starts");
            Assert.AreEqual("No leader yet", View.LeaderName.text);
            Assert.IsNotNull(View.LeaderSpot.Find("Face/Empty/Plus"), "an empty spot shows a dark slot with a gold +, not a solid gold square");
            CollectionAssert.IsEmpty(View.Rows);
        }

        [Test]
        public void APlacedHero_IsDimmedInTheRoster_WithTheirSquaresName_AndACheck_AndStandsOnTheirCard()
        {
            View.TapRoster("kal");
            Assert.AreEqual(BattleView.Gold, CardOf("kal").Frame.color, "held: the ring turns gold (L2 round look)");
            View.TapSlot("B5");

            var kal = CardOf("kal");
            Assert.AreEqual("B5", Picker.SquareOf("kal"));
            // B40: dimmed by colour as the passed still (face, ring, class badge, chip, star), not see-through; the class word stays.
            Assert.IsTrue(kal.Dimmed);
            Assert.AreEqual(1f, kal.Group.alpha, "not see-through");
            foreach (var (part, by, colour) in kal.Dims) Assert.AreEqual(colour.r * by, part.color.r, 0.01f, part.name + " dimmed");
            CollectionAssert.IsNotEmpty(kal.Dims.Where(d => d.Part.transform.parent.name == "Class icon" || d.Part.name == "Class icon"), "the class badge dims with the face");
            Assert.AreEqual(TeamSelectView.DimName, kal.Name.color);
            Assert.AreEqual(Real().Classes[Real().Heroes["kal"].Class].Name, kal.Note.text);
            Assert.IsTrue(kal.Check.activeSelf);
            Assert.AreEqual("kal", View.Slots["B5"].Hero);
            Assert.AreEqual(Real().Heroes["kal"].ShortName, View.Slots["B5"].Name.text);
            Assert.IsNull(View.Slots["B5"].Plus);
            Assert.AreEqual("Pick 4 more", View.StartText.text);
        }

        [Test]
        public void StartFight_TurnsGreenAtFive_AndStartsAFightOfTheTeamAsPlaced()
        {
            var team = PlaceGreekStrike();
            Assert.AreEqual("Start fight", View.StartText.text);
            Assert.IsTrue(View.StartButton.interactable, "on: btn_main (D1d sprite swap)");
            Assert.AreEqual("btn_main", View.StartFrame.sprite.name);
            Assert.AreEqual(Selectable.Transition.SpriteSwap, View.StartButton.transition);
            Assert.AreEqual("btn_main_off", View.StartButton.spriteState.disabledSprite.name);
            Assert.AreEqual(TeamSelectView.Navy, View.StartText.color, "navy word on gold");
            Assert.IsNotNull(View.StartButton.GetComponent<PressShrink>(), "Q2: shrinks to 0.9 when pressed");
            Assert.AreEqual(0.9f, PressShrink.Pressed);
            Assert.AreEqual(0.2f, PressShrink.Seconds);
            foreach (var card in View.Cards) Assert.IsNotNull(card.Rect.GetComponent<PressShrink>(), card.Hero);

            View.StartButton.onClick.Invoke();
            Assert.IsTrue(screen.StartPressed);
            var picked = Picker.ToTeam();
            Assert.AreEqual(team.Leader, picked.Leader);
            CollectionAssert.AreEqual(team.Squares, picked.Squares);
            CollectionAssert.AreEqual(team.Slots, picked.Slots);
        }

        // ---- the grid (17.2's table; sizes PROPOSAL) ----------------------------------------------------------------------

        [Test]
        public void TheGrid_IsTwoRowsOfFiveCards_FrontOnTop_WithRowLabels_AndEveryCardIsATouchTarget()
        {
            for (int i = 0; i < 10; i++)
            {
                var slot = View.Slots[Board.Squares[i]];
                Assert.AreEqual(new Vector2(TeamSelectView.SlotWidth, TeamSelectView.SlotHeight), slot.Rect.sizeDelta);
                Assert.AreEqual((i % 5) * (TeamSelectView.SlotWidth + TeamSelectView.SlotGap), slot.Rect.anchoredPosition.x, 1e-3);
                Assert.AreEqual(-(i < 5 ? TeamSelectView.FrontTop : TeamSelectView.BackTop), slot.Rect.anchoredPosition.y, 1e-3,
                                "F above B, as the battle's lines run");
            }
            Assert.GreaterOrEqual(TeamSelectView.SlotWidth, 144f, "17.1's 144 px");
            Assert.LessOrEqual(5 * TeamSelectView.SlotWidth + 4 * TeamSelectView.SlotGap, TeamSelectView.MiddleWidth, "five cards fit the middle column");
            StringAssert.Contains("FRONT ROW", View.FrontLabel.text);
            Assert.AreEqual("CLOSER TO THE ENEMY", View.CloserLabel.text, "L1 change 4: its own line between the rows");
            StringAssert.Contains("BACK ROW", View.BackLabel.text);
            StringAssert.StartsWith("Drag heroes to the squares, or tap a hero and then a square.", View.Hint.text);
        }

        // L1's QA list (02 GDD 17.2): at 1920, 2340 and 2400 no part crosses the 90 px margins of the centred 1920 frame or
        // y 1056, and no two columns (nor the bottom band) overlap. Every card is at least 144 px.
        [TestCase(1920f)]
        [TestCase(2340f)]
        [TestCase(2400f)]
        public void L1_NothingCrossesThe90PxMarginsOrY1056_AndNoColumnsOverlap(float width)
        {
            PlaceGreekStrike();
            View.TapSlot("F2");   // a lifted card rises: the worst case for the top
            var canvas = (RectTransform)View.Root.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(width, 1080);
            Rect InCanvas(RectTransform rect)
            {
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                var min = canvas.InverseTransformPoint(corners[0]);
                var max = canvas.InverseTransformPoint(corners[2]);
                // canvas space → screen pixels from the top-left corner (x right, y down)
                return Rect.MinMaxRect(min.x + width / 2, 540 - max.y, max.x + width / 2, 540 - min.y);
            }
            var left = (width - 1920) / 2 + TeamSelectView.Side;
            var right = (width + 1920) / 2 - TeamSelectView.Side;
            foreach (var rect in View.Root.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect == View.Root.transform || rect == View.Frame || rect.name == "Glow" || KitPads.Contains(rect.name) || rect.IsChildOf(View.RowsContent)
                    || rect.IsChildOf(View.Ghost) || rect.name == "Roster panel") continue;   // B40: the roster panel's frame sits 8 px out, as the OWNER-passed still   // the back fills the screen; the halo may glow into the margin; rows are masked
                var r = InCanvas(rect);
                Assert.GreaterOrEqual(r.xMin, left - 0.5f, $"{rect.name} at {width}");
                Assert.LessOrEqual(r.xMax, right + 0.5f, $"{rect.name} at {width}");
                Assert.LessOrEqual(r.yMax, 1056.5f, $"{rect.name} below y 1056 at {width}");
            }
            var parts = new[] { View.Left, View.Middle, View.Right, View.Hint.rectTransform, View.StartFrame.rectTransform };
            for (int i = 0; i < parts.Length; i++)
                for (int j = i + 1; j < parts.Length; j++)
                    Assert.IsFalse(InCanvas(parts[i]).Overlaps(InCanvas(parts[j])), $"{parts[i].name} and {parts[j].name} at {width}");
            foreach (var card in View.Cards)
            {
                Assert.GreaterOrEqual(card.Rect.rect.width, 144f, card.Hero);
                Assert.GreaterOrEqual(card.Rect.rect.height, 144f, card.Hero);
            }
            foreach (var slot in View.Slots.Values) Assert.GreaterOrEqual(slot.Rect.rect.width, 144f, slot.Square);
        }

        [Test]
        public void L1_TheRosterIsThreeAcross_TheSynergyRowsWrapWithoutCuttingText()
        {
            PlaceGreekStrike();
            for (int i = 0; i < View.Cards.Count; i++)
            {
                var at = View.Cards[i].Rect.anchoredPosition;
                Assert.AreEqual(TeamSelectView.CellX + (i % 3) * (TeamSelectView.CardWidth + TeamSelectView.CardGap), at.x, 1e-3);   // B24: pitch 152 x 200
                Assert.AreEqual(-TeamSelectView.CellY - (i / 3) * (TeamSelectView.CardHeight + TeamSelectView.CardRowGap), at.y, 1e-3);
            }
            Assert.AreEqual("5 / 5", View.RosterCount.text);
            Assert.IsNotEmpty(View.Rows);
            foreach (var row in View.Rows)
            {
                var words = row.Words;
                if (!words.gameObject.activeSelf) continue;   // B59: the Leader row has no words
                Assert.GreaterOrEqual(words.rectTransform.sizeDelta.y + 0.5f, words.preferredHeight, $"{row.Data.Title}: words cut");
                var title = row.Title.rectTransform;
                if (row.Title.horizontalOverflow == HorizontalWrapMode.Overflow)
                    Assert.GreaterOrEqual(row.Rect.sizeDelta.x + title.offsetMax.x - title.offsetMin.x + 0.5f, row.Title.preferredWidth, $"{row.Data.Title}: title cut");
                else
                    Assert.GreaterOrEqual(title.offsetMax.y - title.offsetMin.y + 0.5f, row.Title.preferredHeight, $"{row.Data.Title}: wrapped title cut");
                var chipBeside = Mathf.Approximately(row.State.rectTransform.offsetMax.y, title.offsetMax.y);
                if (chipBeside)
                    Assert.LessOrEqual(row.Rect.sizeDelta.x + title.offsetMax.x, row.State.rectTransform.offsetMin.x + 0.5f, $"{row.Data.Title}: title runs into the chip");
                Assert.LessOrEqual(-words.rectTransform.anchoredPosition.y + 0.5f, row.Rect.sizeDelta.y - words.rectTransform.sizeDelta.y, row.Data.Title);
                Assert.GreaterOrEqual(-words.rectTransform.anchoredPosition.y + 0.5f, -row.State.rectTransform.offsetMin.y, $"{row.Data.Title}: words under the chip");
            }
        }

        [Test]
        public void APlacedCard_HasItsClassIcon_TheXIn72Px_TheBonusStrip_TheShieldUnderTheIcon_AndTheCrownOnTheLeaderOnly()
        {
            PlaceGreekStrike();
            var badges = Picker.Bonuses.ToDictionary(b => b.Hero.Id, b => b.Badge);
            foreach (var square in Picker.Squares)
            {
                var slot = View.Slots[square];
                var hero = Real().Heroes[slot.Hero];
                Assert.AreEqual("class_" + hero.Class.ToLowerInvariant(), slot.Content.Find("Class icon/Icon").GetComponent<Image>().sprite.name, "D1d: badge + class icon");
                // B36: the round red close, 36 px drawn in a 120 px touch box centred on it (17.1).
                var touch = (RectTransform)slot.RemoveButton.transform;
                Assert.AreEqual(new Vector2(TeamSelectView.RemoveTouch, TeamSelectView.RemoveTouch), touch.sizeDelta);
                Assert.AreEqual(108 + TeamSelectView.RemoveSize / 2, touch.anchoredPosition.x + TeamSelectView.RemoveTouch / 2, 0.01f, "centred on the close");
                Assert.AreEqual("ts_remove", slot.RemoveMark.sprite.name);
                // T1 (OWNER 2026-11-28): a green "BONUS n" strip across the bottom of the face, nothing at 0
                if (badges[slot.Hero] > 0)
                {
                    Assert.AreEqual("BONUS " + badges[slot.Hero], slot.Count.text, square);
                    Assert.AreEqual("tag_bonus", slot.CountBack.sprite.name, square + ": B6 the green glass tag");
                    var tag = (RectTransform)slot.CountBack.transform.parent;   // B6: 120 x 32, seated on the plate's lip (y 154-186)
                    Assert.AreEqual(new Vector2(TeamSelectView.BonusWidth, TeamSelectView.BonusHeight), tag.sizeDelta, square + ": 120 x 32");
                    Assert.AreEqual(-TeamSelectView.BonusTop, tag.anchoredPosition.y, 0.01f, square + ": on the plate's lip");
                    Assert.AreEqual(TeamSelectView.TagTextSize, slot.Count.fontSize);
                }
                else Assert.IsTrue(slot.Count == null && slot.CountBack == null, square + ": no strip and no 0");
                Assert.AreEqual(Picker.IsShielded(square), slot.Shield != null, square + ": shield");
                if (slot.Shield != null)
                {
                    var shield = (RectTransform)slot.Shield.transform;
                    Assert.AreEqual(new Vector2(TeamSelectView.ShieldWidth, TeamSelectView.ShieldHeight), shield.sizeDelta, square + ": 32 x 38");
                    Assert.Less(-shield.anchoredPosition.y + TeamSelectView.ShieldHeight, TeamSelectView.FaceHeight - TeamSelectView.StripHeight,
                                square + ": under the class icon, clear of the strip");
                    Assert.GreaterOrEqual(-shield.anchoredPosition.y, TeamSelectView.FrameWidth + 4 + TeamSelectView.ClassIcon, square + ": below the icon");
                }
                Assert.AreEqual(slot.Hero == Picker.Leader, slot.Crown != null, square + ": crown");
                if (slot.Crown != null)
                {
                    Assert.IsNull(slot.Crown.GetComponent<UnityEngine.UI.Button>(), "a marker, not a button");
                    Assert.AreEqual("ts_leader", slot.Crown.GetComponentInChildren<Image>().sprite.name, "B31: the leader badge");
                    Assert.AreEqual("card_gold", slot.Frame.sprite.name, "B31: the leader's card wears the gold frame");
                }
            }
            CollectionAssert.IsNotEmpty(Picker.Shielded, "set-up: the Greek strike has covered back heroes");

            View.Slots["F4"].RemoveButton.onClick.Invoke();
            Assert.IsFalse(Picker.IsPlaced("hori"), "the x returns the hero to the roster");
            Assert.AreEqual("+", View.Slots["F4"].Plus.text);
        }

        [Test]
        public void TheBonusStrip_Is17Point2sWorkedExample_AndThordisOnHalvardsSquareMakesKalBonus2()
        {
            PlaceGreekStrike();
            void Expect(string hero, int count)
            {
                var slot = SlotOf(hero);
                Assert.AreEqual(count > 0 ? "BONUS " + count : null, slot.Count?.text, hero);
                Assert.IsFalse(slot.Glow.gameObject.activeSelf, hero + ": no glow at rest (T1)");
                Assert.AreEqual(hero == Picker.Leader ? "card_gold" : "card", slot.Frame.sprite.name, hero + ": the plain steel card at rest (T1, D1d); gold for the leader (B31)");
                if (slot.CountBack != null) Assert.AreEqual("tag_bonus", slot.CountBack.sprite.name, hero + ": B6 the BONUS tag is kit art");
                Assert.AreNotEqual(BattleView.Green, slot.Frame.color, hero + ": no green frame (T1)");
            }
            // Kits grill round 4 Q1 (OWNER 2026-11-27): Hori's Dodge per Hero ally and Strix's Crit per Outlaw ally are ON here; 02 GDD 17.2's example predates them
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
        public void APlacedCardDroppedOnTheLeaderSpot_Leads_AndKeepsItsSquare_TheCrownPanelAndFirstRowFollow()
        {
            PlaceGreekStrike();
            View.DropOnLeader("kal");
            Assert.AreEqual("kal", Picker.Leader);
            Assert.AreEqual("B5", Picker.SquareOf("kal"), "stays on their square");
            Assert.IsNotNull(View.Slots["B5"].Crown);
            Assert.IsNull(View.Slots["B1"].Crown, "the crown left Skipjack");
            Assert.AreEqual("Kal & Talos", View.LeaderName.text);
            Assert.IsTrue(View.LeaderTag.gameObject.activeSelf);
            Assert.AreEqual(TeamSelectView.KeepUnits(SkillText.LeaderSentence(Real().Heroes["kal"].Leader)), View.LeaderSkill.text);
            StringAssert.StartsWith("Leader", View.Rows[0].Title.text, "B62: the hero's name at 32 if it fits, else the tag word alone");
            Assert.LessOrEqual(View.Rows[0].Title.preferredWidth, View.Rows[0].Title.rectTransform.rect.width + 0.5f, "fits beside the chip");
            Assert.GreaterOrEqual(View.LeaderSkill.resizeTextMinSize, 32);
            Assert.GreaterOrEqual(TeamSelectView.SpotSize, 144f, "the spot is a touch target");
        }

        [Test]
        public void TapACardThenTheSpot_DoesTheSame_AndARosterCardOnTheSpotIsIgnored()
        {
            PlaceGreekStrike();
            View.TapSlot("F4");
            Assert.AreEqual("hori", Picker.Held, "lifted");
            Assert.AreEqual("card_gold", View.Slots["F4"].Frame.sprite.name);
            Assert.AreEqual(-TeamSelectView.FrontTop + TeamSelectView.Lift, View.Slots["F4"].Rect.anchoredPosition.y, 1e-3, "it lifts");
            View.TapLeaderSpot();
            Assert.AreEqual("hori", Picker.Leader);
            Assert.AreEqual("F4", Picker.SquareOf("hori"));
            Assert.IsNull(Picker.Held);
            Assert.AreEqual(-TeamSelectView.FrontTop, View.Slots["F4"].Rect.anchoredPosition.y, 1e-3, "put down");

            View.DropOnLeader("thordis");
            Assert.AreEqual("hori", Picker.Leader, "a roster card dropped there is ignored");
            Assert.IsFalse(Picker.IsPlaced("thordis"));
            Assert.IsNull(Picker.Held);
            View.TapRoster("ibis");
            View.TapLeaderSpot();
            Assert.AreEqual("hori", Picker.Leader, "nor by tap, tap");
        }

        [Test]
        public void WhileTheLeaderIsOnlyTheDefault_TheHintSaysDragAHeroHere_ThePanelHasNoInvite()
        {
            View.TapRoster("hori");
            View.TapSlot("F3");
            Assert.AreEqual("hori", Picker.Leader, "the first placed hero leads by default");
            Assert.IsFalse(View.LeaderHint.gameObject.activeSelf, "B56b: a leader is set (the default), so no invite");
            Assert.AreEqual(TeamSelectView.InviteWords, View.LeaderHint.text);
            Assert.AreEqual(TeamSelectView.Muted, View.LeaderHint.color, "B24: muted, not yellow");
            StringAssert.Contains("leader spot", View.Hint.text);
            StringAssert.EndsWith("\n" + TeamSelectView.LeadWords, View.Hint.text, "B56a: the leader sentence on its own line");

            View.DropOnLeader("hori");
            Assert.IsFalse(View.LeaderHint.gameObject.activeSelf, "chosen now");
            StringAssert.EndsWith("\n" + TeamSelectView.ChangeLeaderWords, View.Hint.text, "B60: once a dragged hero leads, the tip says how to change leader");

            View.TapRemove("F3");
            Assert.IsTrue(View.LeaderHint.gameObject.activeSelf, "a leader who goes back to the roster loses the crown");
        }

        // Fit test (QA 2026-12-09; B24): the invite fits under the LEADER tag in the phone's font and keeps clear
        // of the leader skill's well.
        [Test]
        public void TheLeaderHint_FitsItsBox_ClearOfTheWell()
        {
            View.TapRoster("hori");
            View.TapSlot("F3");
            var hint = View.LeaderHint;
            var box = hint.rectTransform;
            var top = -box.offsetMax.y;
            var bottom = -box.offsetMin.y;
            Assert.LessOrEqual(hint.preferredWidth, box.rect.width + 0.5f, "B24: one line");
            Assert.LessOrEqual(hint.preferredHeight, bottom - top + 0.5f, "inside its band");
            Assert.LessOrEqual(bottom, TeamSelectView.SpotTop + TeamSelectView.SpotSize - 2 - 8, "8 px above the well");
            Assert.GreaterOrEqual(top, -((RectTransform)View.LeaderTag).offsetMin.y, "under the LEADER tag");
        }

        [Test]
        public void ADropGoesToTheCardOrSpotUnderTheFinger_AndAnywhereElseLetsGo()
        {
            // With no window the canvas is not 1920 wide: give it the reference size.
            var canvas = (RectTransform)View.Root.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(1920, 1080);
            Assert.AreEqual(TeamSelectView.LeaderSpotName, View.TargetAt(ScreenPoint(View.LeaderSpot)));
            foreach (var slot in View.Slots.Values)
                Assert.AreEqual(slot.Square, View.TargetAt(ScreenPoint(slot.Rect)));
            Assert.IsNull(View.TargetAt(ScreenPoint(View.RosterBox)), "the roster is no drop target");
            Assert.IsNull(View.TargetAt(ScreenPoint(View.Hint.rectTransform)));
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

        // ---- the synergy rows (Q4, Q6, Q12) ---------------------------------------------------------------------------------

        [Test]
        public void TheRows_AreSynergiesOfThePicker_At32PxOrMore_ActiveGreenInactiveGrey()
        {
            PlaceGreekStrike();
            var expected = Synergies.Of(Picker, Real());
            Assert.AreEqual(expected.Count, View.Rows.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                var row = View.Rows[i];
                Assert.IsTrue(row.Title.text == expected[i].Title || expected[i].Title.StartsWith(row.Title.text + " · "), row.Title.text + ": the title, or its tag word alone");
                var leaderRow = expected[i].Tag == null && expected[i].State != SynergyState.None;   // B59: title and ACTIVE only
                Assert.AreEqual(leaderRow ? "" : TeamSelectView.KeepUnits(expected[i].Words), row.Words.text);
                Assert.GreaterOrEqual(row.Title.fontSize, 32, "the kit's 32 px floor (team select fixes: titles 36, words 32)");
                Assert.GreaterOrEqual(row.Words.fontSize, 32, "the kit's 32 px floor");

                // 17.12 (OWNER 2026-11-20, "Letter disc"): a 40 px disc with a 32 px letter, clear of the title and the words.
                var symbol = (RectTransform)row.Rect.Find("Symbol");
                Assert.AreEqual(new Vector2(40, 40), symbol.sizeDelta, "the tag's disc is 40 px");
                if (expected[i].Tag != null)
                {
                    var letter = symbol.GetComponentInChildren<UnityEngine.UI.Text>();
                    Assert.AreEqual(32, letter.fontSize, "its letter is 32 px");
                    Assert.AreEqual(expected[i].Tag.Substring(0, 1).ToUpperInvariant(), letter.text);
                }
                Assert.GreaterOrEqual(row.Title.rectTransform.offsetMin.x, symbol.anchoredPosition.x + 40, "the title starts after the disc");
                Assert.LessOrEqual(-symbol.anchoredPosition.y + 40, 10 + 52, "the disc ends above the words (row padding 10, words from 52 below it)");
                switch (expected[i].State)
                {
                    case SynergyState.Active:
                        Assert.AreEqual("ACTIVE", row.State.text);
                        Assert.AreEqual("chip_green", row.Rect.Find("Chip").GetComponent<Image>().sprite.name, "D1d: ACTIVE on its green chip");
                        break;
                    case SynergyState.Inactive:
                        Assert.AreEqual("INACTIVE", row.State.text);
                        Assert.AreEqual(BattleView.MissGrey, row.State.color);
                        break;
                    default:
                        Assert.AreEqual("", row.State.text);
                        break;
                }
            }
        }

        [Test]
        public void TheRows_ScrollWhenTallerThanTheirPanel_AndDoNotOverlap()
        {
            PlaceGreekStrike();
            Assert.Greater(View.RowsHeightNow, TeamSelectView.ViewportHeight, "three rows at 40 px are taller than the panel");
            Assert.IsTrue(View.RowsScroll);
            Assert.AreSame(View.RowsContent, View.Scroll.content);
            Assert.IsTrue(View.Scroll.vertical);
            Assert.IsFalse(View.Scroll.horizontal);
            for (int i = 1; i < View.Rows.Count; i++)
                Assert.GreaterOrEqual(View.Rows[i].Top, View.Rows[i - 1].Top + View.Rows[i - 1].Rect.sizeDelta.y, $"row {i} below row {i - 1}");
            foreach (var row in View.Rows.Where(r => r.Words.gameObject.activeSelf))
                Assert.LessOrEqual(row.Words.preferredHeight, row.Words.rectTransform.sizeDelta.y + 0.5f, row.Words.text + ": its wrapped lines fit");
        }

        [Test]
        public void ATapOnARow_LightsItsHeroes_UntilAnotherTap()
        {
            PlaceGreekStrike();
            var greek = RowOf("greek");
            View.TapRow(greek);
            CollectionAssert.AreEquivalent(new[] { "skipjack", "strix", "kal" }, View.Lit);
            Assert.IsTrue(SlotOf("strix").Glow.gameObject.activeSelf, "lit");
            Assert.IsFalse(SlotOf("hori").Glow.gameObject.activeSelf, "not in the row");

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
        public void NoTeamPower_NoLevels_NoSearchOrSort()
        {
            PlaceGreekStrike();
            var words = View.Root.GetComponentsInChildren<Text>(true).Select(t => t.text.ToLowerInvariant()).ToList();
            foreach (var banned in new[] { "power", "level", "lv.", "search", "sort", "filter" })
                Assert.IsFalse(words.Any(w => w.Contains(banned)), banned + " (grill Q2, Q3)");
        }

        [Test]
        public void TheFaceIsDrawnInOnePlace_ForTheCardsAndTheSpot()
        {
            PlaceGreekStrike();
            Assert.IsNotNull(SlotOf("skipjack").Content.Find("Face box/Face"), "a slot card's face");
            Assert.IsNotNull(View.LeaderSpot.Find("Face/Face"), "the leader spot's face");
        }

        // D1c (03 Architecture 11.1): every hero's slot card shows their portrait crop, never letters.
        [Test]
        public void EverySlotCard_ShowsItsHerosPortraitCrop_AndNoLetters()
        {
            PlaceGreekStrike();
            foreach (var slot in View.Slots.Values.Where(s => s.Content.Find("Face box/Face") != null))
            {
                var face = slot.Content.Find("Face box/Face");
                Assert.IsNotNull(face.Find("Picture"), slot.Square);
                Assert.IsNull(face.Find("Initials"), slot.Square);
            }
            var kalFace = SlotOf("kal").Content.Find("Face box/Face");
            var kalPicture = kalFace.Find("Picture").GetComponent<Image>().sprite;
            var kalCrop = screen.FaceOf(Real().Heroes["kal"], HeroFace.Shape.Roster);
            Assert.AreSame(kalCrop.texture, kalPicture.texture);
            // B4: cut to the 139 x 174 window's shape, top kept, never stretched
            var window = ((RectTransform)kalFace).rect;
            Assert.AreEqual(window.width / window.height, kalPicture.rect.width / kalPicture.rect.height, 0.02f, "aspect kept (to a texture pixel)");
            Assert.AreEqual(kalCrop.rect.yMax, kalPicture.rect.yMax, 0.5f, "top kept");
            Assert.AreEqual(new Vector2(139, 174), window.size, "B4 window");
            Assert.IsNotNull(View.LeaderSpot.Find("Face/Face/Picture"), "and the leader spot while Skipjack leads");
            foreach (var card in View.Cards)
                Assert.AreSame(screen.FaceOf(Real().Heroes[card.Hero], HeroFace.Shape.Square), card.Rect.Find("Face/Circle/Picture").GetComponent<Image>().sprite, card.Hero);
        }

        // The inset rule (D1c, owner's leader note): every face picture sits under a RectMask2D and inside it, at 1920 and 2340.
        [TestCase(1920f)]
        [TestCase(2340f)]
        public void EveryFacePicture_StaysInsideItsMask(float width)
        {
            PlaceGreekStrike();
            var canvas = (RectTransform)View.Root.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(width, 1080);
            Canvas.ForceUpdateCanvases();
            var pictures = View.Root.GetComponentsInChildren<RectTransform>(true).Where(r => r.name == "Picture").ToArray();
            Assert.Greater(pictures.Length, 0);
            foreach (var picture in pictures) PortraitArtTests.AssertInsideItsMask(picture, $"{picture.parent.name} at {width}");
        }

        // B3 and 02 GDD 17.2 L2: with no leader, the leader sentence fits its well; the synergy text is one line.
        [TestCase(1920f)]
        [TestCase(2340f)]
        public void EmptyPanels_TheLeaderWordsFitTheirWell_AndTheSynergyWellHoldsItsTwoLines(float width)
        {
            var canvas = (RectTransform)View.Root.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(width, 1080);
            Canvas.ForceUpdateCanvases();
            Assert.IsNull(Picker.Leader);
            Assert.AreEqual(TeamSelectView.EmptyLeaderWords, View.LeaderSkill.text);
            var skill = View.LeaderSkill;
            var settings = skill.GetGenerationSettings(skill.rectTransform.rect.size);
            Assert.LessOrEqual(skill.cachedTextGeneratorForLayout.GetPreferredHeight(skill.text, settings) / skill.pixelsPerUnit,
                               skill.rectTransform.rect.height + 0.5f, "the whole sentence inside the well at " + width);
            var well = View.LeaderPanel.Find("Well");
            Assert.IsNotNull(well);
            var wc = new Vector3[4]; ((RectTransform)well).GetWorldCorners(wc);
            var tc = new Vector3[4]; skill.rectTransform.GetWorldCorners(tc);
            Assert.GreaterOrEqual(tc[0].y, wc[0].y - 0.01f, "text box bottom inside the well");
            Assert.LessOrEqual(tc[1].y, wc[1].y + 0.01f, "text box top inside the well");
            // B24: the empty list is one sunk well with the dim crest over two muted lines, inside the well.
            var none = View.RowsContent.Find("Empty well/Nothing yet").GetComponent<Text>();
            Assert.AreEqual(TeamSelectView.EmptySynergyWords, none.text);
            Assert.LessOrEqual(none.preferredHeight, none.rectTransform.rect.height + 0.5f, "both lines inside the well");
            Assert.IsNotNull(View.RowsContent.Find("Empty well/Crest"));
            AssertEmptyWellShows();
        }

        // B122: the arrow goes once the last row is whole on screen, comes back above it, and the whole list area takes the drag.
        [Test]
        public void TheMoreBelowArrow_GoesAtTheEndOfTheList_AndTheGapUnderTheRowsScrollsToo()
        {
            PlaceGreekStrike();
            Canvas.ForceUpdateCanvases();
            Assert.IsTrue(View.Cue.activeSelf, "rows below");
            void ScrollTo(float at) { View.Scroll.verticalNormalizedPosition = at; View.Scroll.onValueChanged.Invoke(default); }   // no frames here to say it
            ScrollTo(0);
            Assert.IsFalse(View.Cue.activeSelf, "the end: nothing below");
            Assert.IsFalse(View.FootHint.gameObject.activeSelf, "B63: the hint only when every row fits");
            ScrollTo(1);
            Assert.IsTrue(View.Cue.activeSelf, "back at the top");
            var area = (RectTransform)View.Scroll.transform;
            Assert.IsTrue(area.GetComponent<Image>().raycastTarget);
            Assert.AreEqual(TeamSelectView.ViewportHeight + TeamSelectView.CueStrip, area.rect.height, 0.5f, "the gap and the foot strip take the finger too");
            Assert.Less(View.ShownHeight, area.rect.height);
        }

        // B114: the whole well is inside the visible part of the list, with no "more below" arrow, hint or divider.
        void AssertEmptyWellShows()
        {
            var well = (RectTransform)View.RowsContent.Find("Empty well");
            Assert.IsNotNull(well);
            Assert.LessOrEqual(-well.anchoredPosition.y + well.sizeDelta.y, View.ShownHeight + 0.5f, "the well is not cut off");
            Assert.IsFalse(View.RowsScroll);
            Assert.IsFalse(View.Cue.activeSelf);
            Assert.IsFalse(View.FootHint.gameObject.activeSelf);
            Assert.IsFalse(View.FootDivider.activeSelf);
        }

        [Test]
        public void TheEmptySynergyWell_ComesBackWhole_WhenTheTeamIsTakenOffAgain()
        {
            PlaceGreekStrike();
            Assert.IsTrue(View.RowsScroll);
            foreach (var square in Picker.Squares) Picker.Remove(square);
            View.Redraw();
            AssertEmptyWellShows();
        }

        // L2 option B (OWNER 2026-12-04): every roster card shows LVL 1 and one star; empty squares carry their name on a tab.
        [Test]
        public void RosterCards_ShowLvl1AndOneStar_AndEmptySquares_TheirNameOnATab()
        {
            foreach (var card in View.Cards)
            {
                var level = card.Rect.Find("Level");
                Assert.IsNotNull(level, card.Hero);
                Assert.AreEqual("LVL 1", level.Find("Text").GetComponent<Text>().text);
                Assert.AreEqual(TeamSelectView.Stars, level.GetComponentsInChildren<Transform>().Count(x => x.name == "Star"));
            }
            foreach (var slot in View.Slots.Values)
                {
                Assert.AreEqual("square_empty", slot.Content.Find("Empty").GetComponent<Image>().sprite.name, slot.Square + ": B5 one composed piece");
                var r = slot.EmptyName.rectTransform; Assert.AreEqual(TeamSelectView.PlateBottom - TeamSelectView.PlateTop, r.rect.height, 0.01f, slot.Square + ": name on the plate");
            }
        }

        [Test]
        public void TheLeaderSpot_ShowsKalsFace_WhenKalLeads()
        {
            PlaceGreekStrike();
            View.TapSlot(Picker.SquareOf("kal"));
            View.TapLeaderSpot();
            Assert.AreEqual("kal", Picker.Leader, "set-up");
            Assert.IsNotNull(View.LeaderSpot.Find("Face/Face/Picture"), "Kal's face in the spot");
            Assert.IsNull(View.LeaderSpot.Find("Face/Face/Initials"));
        }

        [Test]
        public void TheFaceMethod_WithAPicture_HasNoLetters_AndWithout_HasThem()
        {
            var parent = new GameObject("p", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                var kal = Real().Heroes["kal"];
                var plain = TeamSelectView.Face(parent, kal, 64);
                Assert.IsNotNull(plain.transform.Find("Initials"), "no picture given: the letters");
                var picture = screen.FaceOf(kal, HeroFace.Shape.Square);
                var drawn = TeamSelectView.Face(parent, kal, 64, picture);
                Assert.IsNull(drawn.transform.Find("Initials"));
                Assert.AreSame(picture, drawn.transform.Find("Picture").GetComponent<Image>().sprite);
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        [Test]
        public void ThePlacedSquare_ShowsHeadAndShoulders_TheWholeWidth_TopKept_ForEveryHero()
        {
            // B66 (OWNER 2026-12-17 "too close") / UI Kit B4: the square covers its window with the portrait's full width, top kept.
            foreach (var hero in Real().Heroes.Values)
            {
                var whole = screen.FaceOf(hero, HeroFace.Shape.Roster);
                if (whole == null) continue;   // no portrait: letters
                var shown = TeamSelectView.CoverCrop(whole, 139f / 174f).rect;
                Assert.GreaterOrEqual(shown.width, HeroFace.PictureWidth * 0.95f, hero.Id + ": nearly the whole width");
                Assert.AreEqual(whole.rect.yMax, shown.yMax, 0.5f, hero.Id + ": top kept");
            }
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
            Assert.AreEqual("CLOSE", settings.WideCloseText.text);
            View.TapRoster("kal");
            screen.HoldTeamHero("kal");
            Assert.IsFalse(screen.View.Card.Visible, "nothing under the panel answers");
            settings.WideClose.onClick.Invoke();
            Assert.IsFalse(settings.IsOpen);
            Assert.AreEqual(1f, Time.timeScale);
        }

        // ---- the flow (C4) -------------------------------------------------------------------------------------------------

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
            Assert.AreEqual("Start fight", View.StartText.text);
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

        // Team select fixes fit test (OWNER 2026-12-10; B24, B46): in every roster cell, at both phone widths, the name and the
        // class word (32 px, the floor) fit the cell, "LVL 1" and its star fit the chip, and the chip sits inside the cell,
        // 8 px clear of the class badge and 2 px above the name.
        [TestCase(1920f)]
        [TestCase(2340f)]
        public void EveryRosterCell_FitsItsWords_AndTheLvlChipClearsBadgeAndName(float width)
        {
            PlaceGreekStrike();
            var canvas = (RectTransform)View.Root.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(width, 1080);
            Canvas.ForceUpdateCanvases();
            foreach (var card in View.Cards)
            {
                Assert.GreaterOrEqual(card.Note.fontSize, 32, card.Hero + ": B46 class word at the floor");
                Assert.LessOrEqual(card.Name.preferredWidth, card.Name.rectTransform.rect.width + 0.5f, card.Hero + " name");
                Assert.LessOrEqual(card.Note.preferredWidth, card.Note.rectTransform.rect.width + 0.5f, card.Hero + " class word");
                Assert.LessOrEqual(card.Level.preferredWidth, TeamSelectView.LvlWidth - 10 - 8 - TeamSelectView.LvlStar, card.Hero + ": LVL 1 clear of the star");
                var chip = (RectTransform)card.Level.transform.parent;
                var top = -chip.anchoredPosition.y;
                Assert.GreaterOrEqual(chip.anchoredPosition.x, 0, card.Hero);
                Assert.LessOrEqual(chip.anchoredPosition.x + TeamSelectView.LvlWidth, TeamSelectView.CardWidth, card.Hero + ": chip inside the cell");
                Assert.GreaterOrEqual(top, 2 + TeamSelectView.RosterBadge + 8, card.Hero + ": 8 px under the class badge");
                Assert.LessOrEqual(top + TeamSelectView.LvlHeight + 2, -card.Name.rectTransform.offsetMax.y, card.Hero + ": 2 px above the name");
                Assert.LessOrEqual(-card.Note.rectTransform.offsetMin.y, TeamSelectView.CardHeight + 0.01f, card.Hero + ": class word inside the cell");
            }
        }

        // B58 / B59 (OWNER 2026-12-16): only whole rows show, the cue sits 12 px under the last one, with few rows no cue;
        // the Leader row is its title and ACTIVE only, so the leader rule is on screen once (in the Squad Leader panel).
        [TestCase(true)]
        [TestCase(false)]
        public void TheSynergyList_ShowsOnlyWholeRows_FootStripCueOrHint_LeaderRowNamesHero(bool full5)
        {
            if (full5) PlaceGreekStrike();
            else foreach (var (hero, square) in new[] { ("skipjack", "F2"), ("halvard", "F3"), ("strix", "B3") })   // the Partly Filled still
                { View.TapRoster(hero); View.TapSlot(square); }
            Canvas.ForceUpdateCanvases();
            var full = TeamSelectView.ViewportHeight;
            Assert.AreEqual(!View.RowsScroll, View.FootHint.gameObject.activeSelf, "B63: the hint only when every row fits");
            Assert.AreEqual(View.RowsScroll, View.Cue.activeSelf);
            foreach (var row in View.Rows.Where(r => r.Data.Tag == null && r.Data.State != SynergyState.None))
            {
                Assert.IsFalse(row.Words.gameObject.activeSelf, "B59: no rule sentence on the Leader row");
                Assert.AreEqual(TeamSelectView.LeaderRowHeight, row.Rect.sizeDelta.y, 0.5f, "B59: title row height");
                Assert.AreEqual(row.Data.Title, row.Title.text, "B62: the Leader row names its hero");
                Assert.LessOrEqual(row.Title.preferredWidth, row.Title.rectTransform.rect.width + 0.5f, "B62: the title fits beside the chip");
            }
            if (!View.RowsScroll) { Assert.AreEqual(full, View.ShownHeight, 0.5f); return; }
            var lastBottom = View.Rows.Select(r => r.Top + r.Rect.sizeDelta.y).Where(b => b <= View.ShownHeight + 0.5f).Max();
            Assert.AreEqual(lastBottom, View.ShownHeight, 0.5f, "B58: the list ends at a row's end, no part row");
            var cue = (RectTransform)View.Cue.transform;
            var stripTop = TeamSelectView.SynergyHeight - 8 - TeamSelectView.CueStrip;
            Assert.AreEqual(stripTop + (TeamSelectView.CueStrip - TeamSelectView.CueSize) / 2, -cue.anchoredPosition.y, 0.5f, "B63: cue centred in the foot strip");
            Assert.LessOrEqual(TeamSelectView.PanelHeader + 8 + View.ShownHeight, stripTop + 0.5f, "B63: rows end above the divider");
        }

        // B61 (OWNER 2026-12-16): an inactive row reads "… per <Type> ally · none yet", two lines at most.
        [Test]
        public void InactiveRows_SayNoneYet_InTwoLinesAtMost()
        {
            foreach (var (hero, square) in new[] { ("skipjack", "F2"), ("kal", "F3") }) { View.TapRoster(hero); View.TapSlot(square); }
            Canvas.ForceUpdateCanvases();
            var off = View.Rows.Where(r => r.Data.State == SynergyState.Inactive).ToList();
            Assert.IsNotEmpty(off);
            foreach (var row in off)
            {
                StringAssert.DoesNotContain(":", row.Words.text, "no \"0 other … allies\" count");
                Assert.LessOrEqual(row.Words.preferredHeight, 2 * row.Words.fontSize * 1.3f, "B61: two lines at most: " + row.Words.text);
            }
        }

        // Card 76 (B70, B72, B74; OWNER 2026-12-17): placed squares and the leader spot sit on the graded backing, and the
        // roster rings are the graded ring (untinted at rest, darker when placed, the gold ring while held).
        [Test]
        public void PlacedSquares_AndTheLeaderSpot_HaveTheGradedBacking_AndTheRosterRingsAreGraded()
        {
            PlaceGreekStrike();
            Canvas.ForceUpdateCanvases();
            foreach (var slot in View.Slots.Values.Where(x => x.Hero != null))
            {
                var face = slot.Content.GetComponentsInChildren<Image>(true).First(i => i.name == "Face");
                Assert.AreEqual(TeamSelectView.GradedBacking, face.sprite != null ? face.sprite.name : null, slot.Square + ": graded backing (B70)");
                Assert.AreEqual(Color.white, face.color);
            }
            var leaderFace = View.LeaderSpot.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Face" && i.sprite != null);
            Assert.IsNotNull(leaderFace, "the leader spot has a picture");
            Assert.AreEqual(TeamSelectView.GradedBacking, leaderFace.sprite.name, "B72: the leader spot uses the same backing");

            foreach (var card in View.Cards)
            {
                Assert.AreEqual(TeamSelectView.GradedRing, card.Frame.sprite.name, card.Hero + ": graded ring (B74)");
                Assert.AreEqual(card.Dimmed ? new Color(0.6f, 0.6f, 0.6f, 1) : Color.white, card.Frame.color, card.Hero);
            }
            var free = View.Cards.First(c => !c.Dimmed).Hero;
            View.TapRoster(free);
            Assert.AreEqual("frame_round", CardOf(free).Frame.sprite.name, "held: the gold ring");
            Assert.AreEqual(BattleView.Gold, CardOf(free).Frame.color);
        }

        // Team select fixes (B31): a number and its unit never split; a narrow wrap never starts a line with "%".
        [Test]
        public void ANumberAndItsUnit_NeverSplit_ANarrowWrapNeverStartsWithPercent()
        {
            Assert.AreEqual("fill 60\u00A0% of their", TeamSelectView.KeepUnits("fill 60 % of their"));
            Assert.AreEqual("+20\u00A0% Damage", TeamSelectView.KeepUnits("+20 % Damage"));
            var label = View.LeaderSkill;
            foreach (var narrow in new[] { 90f, 110f, 130f, 150f, 170f })
            {
                label.text = TeamSelectView.KeepUnits("At fight start, Greek allies fill 60 % of their turn meter");
                var settings = label.GetGenerationSettings(new Vector2(narrow, 1000));
                var generator = new TextGenerator();
                generator.Populate(label.text, settings);
                foreach (var line in generator.lines)
                    if (line.startCharIdx < label.text.Length) Assert.AreNotEqual('%', label.text[line.startCharIdx], $"a line starts with % at {narrow} px");
            }
        }

        // B40: the hint's words sit inside the band, clear of its edges, at both widths, with the leader part shown.
        [TestCase(1920f)]
        [TestCase(2340f)]
        public void TheHint_FitsItsBand(float width)
        {
            var canvas = (RectTransform)View.Root.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(width, 1080);
            Canvas.ForceUpdateCanvases();
            StringAssert.Contains("leader", View.Hint.text);
            Assert.LessOrEqual(View.Hint.preferredHeight, View.Hint.rectTransform.rect.height + 0.5f, "both lines inside the band");
            Assert.AreEqual(TeamSelectView.HintLeft, View.Hint.rectTransform.offsetMin.x, 0.01f);
            Assert.IsNotNull(View.Frame.Find("Hint bar/Band"));
            Assert.IsNotNull(View.BackButton, "B40: the still's back button");
        }

        // The drawn letters' lowest and highest y, measured in a box's own space (0 = its middle).
        static (float low, float high) Ink(Text text, RectTransform box)
        {
            text.cachedTextGenerator.Populate(text.text, text.GetGenerationSettings(text.rectTransform.rect.size));
            var ys = text.cachedTextGenerator.verts.Select(v => box.InverseTransformPoint(text.transform.TransformPoint(v.position / text.pixelsPerUnit)).y - box.rect.center.y).ToArray();
            return (ys.Min(), ys.Max());
        }

        static void AssertCentred(Text text, RectTransform box, float within)
        {
            var (low, high) = Ink(text, box);
            Assert.AreEqual(0, (low + high) / 2, within, $"{text.text.Split('\n')[0]}: {low} to {high} in {box.rect.height}");
            Assert.Less(high - low, box.rect.height, text.text);
        }

        // B116, B117: words sit in the middle of their pill, tag and band; "Pick n more" keeps clear of the button's drawn rim.
        [TestCase(1920f)]
        [TestCase(2340f)]
        public void WordsInSnugBoxes_AreCentred_AndClearOfTheRim(float width)
        {
            ((RectTransform)View.Root.GetComponentInParent<Canvas>().transform).sizeDelta = new Vector2(width, 1080);
            Canvas.ForceUpdateCanvases();
            var button = (RectTransform)View.StartButton.transform;
            var title = Ink(View.StartTitle, button);
            var pick = Ink(View.StartText, button);
            const float rim = TeamSelectView.StartHeight / 2 - 22;   // 14 px of empty edge and the 8 px rim
            Assert.Greater(pick.low, -rim + 5, "below Pick 5 more");
            Assert.Less(title.high, rim - 6, "above START FIGHT");
            Assert.Greater(title.low, pick.high + 6, "between the two lines");
            AssertCentred(View.Hint, (RectTransform)View.Hint.transform.parent, 2);

            PlaceGreekStrike();
            Canvas.ForceUpdateCanvases();
            foreach (var row in View.Rows.Where(r => r.State.text != ""))
            {
                var chip = (RectTransform)row.Rect.Find("Chip");
                AssertCentred(row.State, chip, 1.5f);
                Assert.AreEqual(chip.position.x, row.State.rectTransform.position.x, 0.01f, "the same middle sideways");
            }
            foreach (var slot in View.Slots.Values.Where(x => x.Count != null))
                AssertCentred(slot.Count, (RectTransform)slot.Count.transform.parent, 1.5f);
        }

        [Test]
        public void StartFight_HasItsShadeAndInk_OnlyWhileTheButtonIsOff()
        {
            Assert.IsTrue(View.StartTitle.gameObject.activeSelf);
            Assert.IsTrue(View.StartTitle.GetComponent<TitleFill>().enabled);
            Assert.AreEqual(2, View.StartTitle.GetComponents<Outline>().Length);
            Assert.IsTrue(View.StartText.GetComponents<Outline>().All(o => o.enabled), "Pick 5 more");
            PlaceGreekStrike();
            Assert.IsFalse(View.StartTitle.gameObject.activeSelf);
            Assert.IsFalse(View.StartText.GetComponents<Outline>().Any(o => o.enabled), "navy on gold: no edge");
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

        // B116: no square tint behind a row's cut-corner frame; a lit row gets a cut-corner rim.
        [Test]
        public void ASynergyRow_ShowsOnlyItsFrame_AndALitOneItsRim()
        {
            PlaceGreekStrike();
            foreach (var row in View.Rows) Assert.AreEqual(0, row.Back.color.a, row.Title.text);
            View.TapRow(0);
            Assert.AreEqual(0, View.Rows[0].Back.color.a, "lit");
            Assert.IsNotNull(View.Rows[0].Rect.Find("Lit"));
            Assert.IsNull(View.Rows[1].Rect.Find("Lit"));
        }

        // B119: the gold frame is drawn over the leader's face, which reaches under it on every side.
        [Test]
        public void TheLeadersFace_ReachesUnderItsGoldFrame_ForEveryHero()
        {
            foreach (var hero in Real().Heroes.Keys)
            {
                View.TapRoster(hero);
                View.TapSlot("F1");
                var face = (RectTransform)View.LeaderSpot.Find("Face");
                var card = View.LeaderSpot.Find("Card");
                Assert.Greater(card.GetSiblingIndex(), face.GetSiblingIndex(), "the frame on top");
                Assert.IsNotNull(face.Find("Face/Picture"), hero + ": a picture");
                Assert.AreEqual(TeamSelectView.SpotSize - 2 * TeamSelectView.SpotRim, face.rect.height, 0.01f);
                Assert.AreEqual(Picker.Leader, hero);
                View.TapRemove("F1");
            }
        }
    }
}

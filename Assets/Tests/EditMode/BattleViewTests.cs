using System;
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
    // P2a-07 (03 Architecture 7.7): the field and the turn bar BattleView draws while the fight plays itself
    // (02 GDD 17.3, 17.4, 17.6). Everything is built in EditMode under a throwaway object; nothing is played.
    public class BattleViewTests
    {
        GameObject root;
        BattleView view;

        [SetUp]
        public void BuildView()
        {
            root = new GameObject("BattleViewTests");
            view = new BattleView();
            view.Build(root.transform);
        }

        [TearDown]
        public void DestroyView() => UnityEngine.Object.DestroyImmediate(root);

        static GameData real;
        static GameData Real()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));
        }

        /// <summary>Test heroes on the given squares (in square order; both sides 3–2, F1 F3 F5 B2 B4, if none are given).</summary>
        static Fight TestFight(string[] mine = null, string[] theirs = null) => NewFight(
            new[] { ("p0", 100), ("p1", 120), ("p2", 90), ("p3", 80), ("p4", 70) },
            new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) },
            playerSquares: mine, enemySquares: theirs);

        void Show(Fight fight) => view.ShowFight(fight, fight.Data.Board);

        // ---- the field (17.3, 17.6) ----------------------------------------------------------------------------

        // ---- the board on screen (P2b-09; 02 GDD 17.3.1 option 5, S11; replaces readings R36 and R37) ---------------------

        // The board's numbers, written out here on their own (not read through the code under test): your feet x from the middle
        // to the left, y from the screen's top; the rival's on the right; the field's top is y 170 (reading R45).
        const float FieldTop = 170;

        static (Vector2 feet, float height) Expected(BoardSquareDef square, Side side, float spread = 1)
        {
            var mine = side == Side.Player;
            var at = mine ? square.At : square.RivalAt;
            var scale = mine ? square.Scale : square.RivalScale;
            return (new Vector2((float)at[0] * (mine ? -1 : 1) * spread, -((float)at[1] - FieldTop)), 330 * (float)scale);
        }

        // 17.17's plate over a head: 96 x 31, 20 px above it, centred on the feet.
        static Rect PlateOver(Vector2 feet, float height) => new Rect(feet.x - 48, feet.y + height + 20, 96, 31);

        // A box's corners in the field's own space (x from the middle, y up from the field's top), whatever the canvas scale.
        Rect InField(RectTransform box)
        {
            var corners = new Vector3[4];
            box.GetWorldCorners(corners);
            var low = (Vector2)view.Field.InverseTransformPoint(corners[0]);
            var high = (Vector2)view.Field.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        static void Close(Vector2 expected, Vector2 actual, string what) =>
            Assert.Less((expected - actual).magnitude, 0.01f, $"{what}: expected {expected}, was {actual}");

        static void Near(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.xMin, actual.xMin, 0.01f, what + " left");
            Assert.AreEqual(expected.xMax, actual.xMax, 0.01f, what + " right");
            Assert.AreEqual(expected.yMin, actual.yMin, 0.01f, what + " bottom");
            Assert.AreEqual(expected.yMax, actual.yMax, 0.01f, what + " top");
        }

        [TestCase("F1 F2 F3 F4 F5", "B1 B2 B3 B4 B5")]   // five in one line against five in the other (Q5: any five squares)
        [TestCase("F1 F3 F5 B2 B4", "F2 F4 B1 B3 B5")]   // the real 3-2 against the real 2-3 (Q12)
        [TestCase("F2 F4 B1 B3 B5", "F1 F3 F5 B2 B4")]
        [TestCase("B1 B2 B3 B4 B5", "F1 F2 F3 F4 F5")]
        public void EachHero_IsFigureRingAndPlate_At17_3_1sNumbers_YoursOnTheLeft_TheRivalsMirrored(string mine, string theirs)
        {
            var fight = TestFight(mine.Split(' '), theirs.Split(' '));
            Show(fight);

            Assert.AreEqual(10, view.Figures.Count);
            foreach (var hero in fight.Players.Concat(fight.Enemies))
            {
                var figure = view.Figures[hero];
                var (feet, h) = Expected(fight.Data.Board[hero.Square], hero.Side, view.SpreadNow);
                var name = $"{hero} on {hero.Square}";
                Assert.AreSame(view.Layers.Bodies, figure.Root.parent, name + ": the figure in the figures layer");
                Assert.AreSame(view.Layers.Rings, figure.Ground.parent, name + ": the ring in the rings layer");
                Assert.AreSame(view.Layers.Plates, figure.Marks.parent, name + ": the chip in the plates layer (17.14.1)");
                Assert.AreSame(view.Layers.Plates, figure.PlateRoot.parent, name + ": the plate in the plates layer");
                Assert.AreEqual(feet, figure.Rest, name + ": feet on the square (17.3.1's table)");
                Assert.AreEqual(h, figure.Height, 1e-3, name + ": 330 x scale tall");

                // The figure's box: 0.38 H wide, feet to head.
                Near(Rect.MinMaxRect(feet.x - 0.19f * h, feet.y, feet.x + 0.19f * h, feet.y + h), InField(figure.Root), name + " body");
                Near(PlateOver(feet, h), InField((RectTransform)figure.Plate.transform), name + " plate");
                // The floor: yours a disc 0.6 H wide, the rival's a diamond 0.67 H, centred on the feet (17.17).
                var floor = hero.Side == Side.Player ? new Vector2(0.6f * h, 0.6f * h * 0.32f) : new Vector2(0.67f * h, 0.67f * h * 0.34f);
                Near(new Rect(feet - floor / 2, floor), InField((RectTransform)figure.Shadow.transform), name + " floor");
                // Hit chip on the belt (40 %), centred on the body; the cover shield is no longer on the body (B14).
                Assert.AreNotEqual(figure.Marks, figure.Shield.transform.parent, name + ": the shield is not on the body");
                Close(new Vector2(feet.x, feet.y + 0.4f * h), InField((RectTransform)figure.HitChip.transform).center, name + " chip");
                Assert.IsTrue(figure.Shadow.activeSelf, name + ": a standing hero has a floor");
            }
        }

        [Test]
        public void ThePlaceholderFigure_IsLegsTorsoHeadAndAnArmTowardTheEnemy_WithTheInitialOnTheChest()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var hero in new[] { fight.Players[2], fight.Enemies[0] })   // the nearest of yours (F5), the farthest rival (F1)
            {
                var figure = view.Figures[hero];
                var h = figure.Height;
                var box = (RectTransform)figure.Box.transform;
                string[] parts = { "Back leg", "Front leg", "Torso", "Head", "Arm" };
                foreach (var part in parts) Assert.IsNotNull(box.Find(part), $"{hero}: {part}");
                Assert.AreEqual(0.45f * h, ((RectTransform)box.Find("Back leg")).sizeDelta.y, 1e-3, "legs: the lower 45 %");
                Assert.AreEqual(0.22f * h, ((RectTransform)box.Find("Head")).sizeDelta.x, 1e-3, "head: 22 % of the height across");
                var toward = hero.Side == Side.Player ? 1 : -1;
                Assert.AreEqual(toward * 35, Mathf.DeltaAngle(0, box.Find("Arm").localEulerAngles.z), 1e-3, "the arm swings toward the enemy");
                Assert.AreEqual(hero.Hero.Name.Substring(0, 1), figure.Initial.text, "the initial");
                Assert.AreEqual(Mathf.Max(28, Mathf.RoundToInt(0.12f * h)), figure.Initial.fontSize, "12 % of the height, at least 28 px");
                Assert.AreEqual(0.67f * h, figure.Initial.rectTransform.anchoredPosition.y, 1e-3, "about two thirds up");
                var colour = box.Find("Torso").GetComponent<UnityEngine.UI.Image>().color;
                Assert.AreEqual(hero.Side == Side.Player ? colour.b > colour.r : colour.r > colour.b, true, "the side's colour");
            }
            var shades = fight.Players.Select(p => view.Figures[p].Box.transform.Find("Torso").GetComponent<UnityEngine.UI.Image>().color).Distinct();
            Assert.AreEqual(5, shades.Count(), "a slightly different shade per hero");
        }

        [Test]
        public void EmptySquares_AreNotDrawnInAFight_NotEvenTheGapAKnockoutLeaves()
        {
            // OWNER 2026-12-03 ("A yes", 02 GDD 17.3.1 *Empty squares*): heroes never move, so no dashed ring or square name.
            var fight = TestFight("F1 F3 F5 B2 B4".Split(' '), "F2 F4 B1 B3 B5".Split(' '));
            Show(fight);
            AssertNoEmptySquares("a fight begins");
            Assert.AreEqual(fight.Players.Count + fight.Enemies.Count, view.Layers.Rings.childCount, "the ground holds one ring per hero, nothing else");

            var falls = view.Figures[fight.Players[0]];
            falls.ShowKnockedOut();
            Assert.IsFalse(falls.Shadow.activeSelf || falls.Plate.activeSelf || falls.Box.activeSelf, "a knockout leaves nothing");
            AssertNoEmptySquares("after a knockout");
        }

        void AssertNoEmptySquares(string when)
        {
            var names = new HashSet<string>(Board.Squares);
            var shown = view.Field.GetComponentsInChildren<UnityEngine.UI.Text>().Where(t => names.Contains(t.text)).Select(t => t.text);
            CollectionAssert.IsEmpty(shown, when + ": no square name on the field");
        }

        // S11's automated part, 17.17's "Checked": every hero on every square, whoever stands beside it, on the four widths, from
        // the data's numbers alone (the figure's height formula written out on its own).
        static readonly float[] Widths = { 1920, 2340, 2400, 2520 };
        static float TallOf(HeroDef hero, BoardSquareDef square, Side side) =>
            330 * (float)(side == Side.Player ? square.Scale : square.RivalScale) * 1.15f * (float)hero.HeightCm / 180;

        [Test]
        public void Layout_AllEightHeights_AreThoseOf17_17_OnB5()
        {
            var expected = new Dictionary<string, int>
            {
                ["halvard"] = 432, ["thordis"] = 407, ["ibis"] = 390, ["hori"] = 380, ["kal"] = 375, ["strix"] = 363, ["doc_nefer"] = 354, ["skipjack"] = 342,
            };
            var data = Real();
            CollectionAssert.AreEquivalent(expected.Keys, data.Heroes.Keys);
            foreach (var id in expected.Keys)
            {
                var others = expected.Keys.Where(k => k != id).ToArray();
                TeamDef Team(string name) => new TeamDef(name, "test", id, new Dictionary<string, string>
                    { ["B5"] = id, ["F1"] = others[0], ["F2"] = others[1], ["F3"] = others[2], ["F4"] = others[3] });
                var fight = Fight.Create(data, Team("a"), Team("b"), 1);
                Show(fight);
                var figure = view.Figures[fight.Players.Single(p => p.Hero.Id == id)];
                Assert.AreEqual(expected[id], figure.Height, 0.6f, id + " on B5");
            }
        }

        [TestCase(Side.Player)]
        [TestCase(Side.Enemy)]
        public void Layout_AnyHeroOnAnySquare_StaysOnScreen_AndBarsOfOneLineNeverTouch(Side side)
        {
            var data = Real();
            foreach (var width in Widths)
                foreach (var line in new[] { "F", "B" })
                    for (var i = 1; i <= 5; i++)
                        foreach (var hero in data.Heroes.Values)
                        {
                            var (feet, _) = Expected(data.Board[line + i], side, BattleView.Spread(width));
                            var h = TallOf(hero, data.Board[line + i], side);
                            var plate = PlateOver(feet, h);
                            var at = $"{side} {hero.Id} on {line}{i} at {width}";
                            Assert.LessOrEqual(Mathf.Max(Mathf.Abs(plate.xMin), Mathf.Abs(plate.xMax)), width / 2 - 90, at + ": in the side margins");
                            // The icons (38 tall, 9 over the bar) and your acting hero's pointer (33 tall, 14 + 3 over it, 24 lower).
                            Assert.LessOrEqual(plate.yMax + 9 + 38, FieldTop - 146, at + ": the icons under the turn bar's faces");
                            if (side == Side.Enemy) Assert.LessOrEqual(plate.yMax + HeroFigure.IconRiseRivalActing + 38, FieldTop - 146, at + ": and over an acting rival's gold frame");
                            if (side == Side.Player) Assert.LessOrEqual(plate.yMax - 24 + 14 + 3 + 33, FieldTop - 178, at + ": the pointer under the NOW tag");
                            var floor = HeroFigure.FloorSize(h, side == Side.Player) * HeroFigure.ActingFloorGrow;
                            Assert.LessOrEqual(FieldTop - (feet.y - floor.y / 2), 964, at + ": the floor clear of the rail");
                            if (i == 5) continue;
                            var (nextFeet, _) = Expected(data.Board[line + (i + 1)], side, BattleView.Spread(width));
                            foreach (var other in data.Heroes.Values)
                            {
                                var next = PlateOver(nextFeet, TallOf(other, data.Board[line + (i + 1)], side));
                                Rect Whole(Rect r) => Rect.MinMaxRect(r.xMin - HeroFigure.EdgeReach, r.yMin - HeroFigure.EdgeReach, r.xMax + HeroFigure.EdgeReach, r.yMax + HeroFigure.EdgeReach);
                                Assert.IsFalse(Whole(plate).Overlaps(Whole(next)), $"{at}: its bar touches {other.Id}'s on {line}{i + 1}");
                            }
                        }
        }

        [TestCase(1920f, 1f), TestCase(1440f, 1f), TestCase(2340f, 1.21875f), TestCase(2400f, 1.25f), TestCase(2800f, 1.25f)]
        public void Spread_IsHalfTheWidthOver960_KeptBetween1And125(float width, float spread)
        {
            // 02 GDD 17.13 (OWNER 2026-12-03, "Spread the lines").
            Assert.AreEqual(spread, BattleView.Spread(width), 1e-5f);
        }

        [Test]
        public void Spread_MultipliesOnlyX_HeightsAndScalesStay()
        {
            var square = Real().Board["B1"];
            foreach (var side in new[] { Side.Player, Side.Enemy })
            {
                var (flat, s1) = BattleView.Place(square, side);
                var (wide, s2) = BattleView.Place(square, side, 1.25f);
                Assert.AreEqual(flat.x * 1.25f, wide.x, 1e-3f);
                Assert.AreEqual(flat.y, wide.y);
                Assert.AreEqual(s1, s2);
            }
        }

        [TestCase("F1 F2 F3 F4 F5", "F1 F2 F3 F4 F5")]
        [TestCase("F1 F3 F5 B2 B4", "F2 F4 B1 B3 B5")]
        public void PlatesAreDrawnOverEveryFigure_TheNearerOverTheFarther_AndFiguresFarToNear(string mine, string theirs)
        {
            var fight = TestFight(mine.Split(' '), theirs.Split(' '));
            Show(fight);
            var layers = view.Layers;
            CollectionAssert.AreEqual(new[] { layers.Rings, layers.Bodies, view.Banner, layers.Icons, layers.Plates },
                                      view.Field.Cast<Transform>().ToArray(), "floors, figures, the skill strip, icon rows, chips and plates (17.17)");
            var all = view.Figures.Values.ToList();
            foreach (var a in all)
                foreach (var b in all.Where(b => b.Rest.y > a.Rest.y))   // b stands farther (higher on the screen) than a
                {
                    Assert.Greater(a.Root.GetSiblingIndex(), b.Root.GetSiblingIndex(), $"{a.Who}'s figure over the farther {b.Who}'s");
                    Assert.Greater(a.PlateRoot.GetSiblingIndex(), b.PlateRoot.GetSiblingIndex(), $"{a.Who}'s plate over the farther {b.Who}'s");
                    Assert.Greater(a.IconRoot.GetSiblingIndex(), b.IconRoot.GetSiblingIndex(), $"{a.Who}'s icons over the farther {b.Who}'s");
                }
        }

        [Test]
        public void ThePlatesStayFarToNear_WhileAHeroIsActingAndAnotherIsAimedAt()
        {
            var fight = TestFight();
            Show(fight);
            var far = view.Figures[fight.Enemies[0]];     // F1: the farthest rival, drawn first
            var acting = view.Figures[fight.Players[0]];  // F1 too
            Fighter[] Order() => view.Figures.OrderBy(p => p.Value.PlateRoot.GetSiblingIndex()).Select(p => p.Key).ToArray();
            var resting = Order();                        // far to near (the test above)

            view.ShowActing(fight.Players[0]);
            CollectionAssert.AreEqual(resting, Order(), "the acting hero's plate doesn't come to the front");
            Assert.IsTrue(acting.Ring.activeSelf, "the gold outline tells who acts");

            far.ShowChoosing(true, false, true, null);
            view.OrderPlates();
            Assert.IsTrue(far.AimOutline.activeSelf, "set-up: aimed at");
            CollectionAssert.AreEqual(resting, Order(), "nor does an aimed hero's");
            Assert.AreEqual(0, far.Marks.GetSiblingIndex(), "the farthest (its chip, then its plate) is still drawn first");

            view.ShowActing(null);
            view.ClearChoosing();
            CollectionAssert.AreEqual(resting, Order());
        }

        [Test]
        public void ThePlate_IsHealthOverCharge_InFourParts_WithNoWords()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var hero in new[] { fight.Players[0], fight.Enemies[0] })
            {
                var figure = view.Figures[hero];
                figure.ShowCharge(100);   // the line at its full width
                var plate = InField((RectTransform)figure.Plate.transform);
                Assert.AreEqual(new Vector2(96, 31), plate.size, "17.17: one size near and far");
                Near(new Rect(plate.x, plate.yMax - 20, 96, 20), InField(figure.HealthRow), "Health: the top 20 px");
                Near(new Rect(plate.x, plate.yMax - 30, 96, 7), InField((RectTransform)figure.Plate.transform.Find("Charge")), "the charge line under it");
                Assert.AreEqual(3, figure.Plate.transform.Cast<Transform>().Count(t => t.name == "Part line"), "four parts");
                Assert.AreEqual(0, figure.Plate.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length, "no words on the plate");
                StringAssert.Contains(hero.Side == Side.Player ? "round" : "pointed", figure.HealthRow.GetComponent<UnityEngine.UI.Image>().sprite.texture.name, "the side in the shape too");
                Assert.IsFalse(figure.Crown.activeSelf, "no crown unless told");
            }
            view.ShowLeaders("p0", "e2");
            Assert.IsTrue(view.Figures[fight.Players[0]].Crown.activeSelf && view.Figures[fight.Enemies[2]].Crown.activeSelf);
            Assert.AreEqual(2, view.Figures.Values.Count(f => f.Crown.activeSelf), "one crown a side");
        }

        [Test]
        public void TheGoldFrame_IsRoundTheActingHerosPlateOnly_AllTurnLong_InTheirSidesShape()
        {
            var fight = TestFight();
            Show(fight);
            var mine = view.Figures[fight.Players[0]];
            view.ShowActing(fight.Players[0]);
            Assert.IsTrue(mine.ActingFrame.activeSelf);
            Assert.AreEqual(new Vector2(112, 47), InField((RectTransform)mine.ActingFrame.transform).size);
            mine.ShowPointer(true);
            mine.ShowPointer(false);   // the skill plays
            Assert.IsTrue(mine.ActingFrame.activeSelf, "steady while the skill plays");
            view.ShowActing(fight.Enemies[0]);
            var rival = view.Figures[fight.Enemies[0]];
            Assert.AreSame(rival, view.Figures.Values.Single(f => f.ActingFrame.activeSelf));
            Assert.AreEqual(new Vector2(112, 47), InField((RectTransform)rival.ActingFrame.transform).size);
            StringAssert.Contains("pointed", rival.ActingFrame.GetComponent<UnityEngine.UI.Image>().sprite.texture.name);
            view.ShowActing(null);
            Assert.IsFalse(view.Figures.Values.Any(f => f.ActingFrame.activeSelf || f.ActingFloor.activeSelf));
        }

        [Test]
        public void UltReady_TurnsTheChargeLineGold_WithAPulsingLight()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var hero in new[] { fight.Players[0], fight.Enemies[0] })
            {
                var figure = view.Figures[hero];
                Assert.AreEqual(HeroFigure.ChargePale, figure.ChargeColour, "light blue while charging");
                Assert.IsFalse(figure.ReadyGlow.activeSelf);
                figure.ShowCharge(100);
                Assert.AreEqual(HeroFigure.ChargeGold, figure.ChargeColour, "gold at charge 100");
                Assert.IsTrue(figure.ReadyGlow.activeSelf);
                Assert.IsNotNull(figure.ReadyGlow.GetComponent<Pulse>(), "that pulses (motion: the non-colour cue)");
                var line = InField((RectTransform)figure.Plate.transform.Find("Charge"));
                Near(line, InField((RectTransform)figure.ReadyGlow.transform), "B108: the light stays inside the line");
                figure.ShowCharge(99);
                Assert.AreEqual(HeroFigure.ChargePale, figure.ChargeColour);
                Assert.IsFalse(figure.ReadyGlow.activeSelf);
            }
        }

        [Test]
        public void ADimmedFigure_IsHalfwayToGrey_AndBackWhenNotDimmed()
        {
            var fight = TestFight();
            Show(fight);
            var figure = view.Figures[fight.Enemies[3]];
            var torso = figure.Box.transform.Find("Torso").GetComponent<UnityEngine.UI.Image>();
            var before = torso.color;
            figure.ShowChoosing(false, true, false, null);
            Assert.IsTrue(figure.Dimmed);
            var expected = Color.Lerp(before, new Color32(0x5A, 0x61, 0x70, 0xFF), 0.5f);
            Assert.AreEqual(expected.r, torso.color.r, 1e-3);
            Assert.AreEqual(expected.g, torso.color.g, 1e-3);
            Assert.AreEqual(expected.b, torso.color.b, 1e-3);
            figure.ShowChoosing(false, false, false, null);
            Assert.AreEqual(before, torso.color);
        }

        [Test]
        public void NoPartOfTheBoard_CatchesATap_SoEveryFingerReachesTheFieldsOneCatcher()
        {
            var fight = TestFight();
            Show(fight);
            var catchers = view.Field.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Where(g => g.raycastTarget).ToList();
            CollectionAssert.AreEqual(new[] { view.Field.gameObject }, catchers.Select(g => g.gameObject), "only the field itself (P2b-09)");
            Assert.IsNotNull(view.FieldButton);
            Assert.IsNotNull(view.FieldHold);
        }

        [Test]
        public void AFigure_ShowsHealthFromPlayback_AndAKnockedOutOne_GreysAndItsSlotStaysEmpty_OverARealFight()
        {
            // The Greek strike against the crew, as the screen will play it: Health and charge drawn from Playback, the
            // effects from the fighters, after every batch (7.2, finding 3).
            var data = Real();
            var players = data.Teams["greek_strike"];
            var enemies = data.Teams["enemy_crew"];
            Playback playback = null;
            var at = new Dictionary<Fighter, Vector2>();
            var knockedOut = new HashSet<Fighter>();

            Play(data, players, enemies, seed: 1, after: (fight, batch) =>
            {
                if (playback == null)
                {
                    playback = new Playback(fight);
                    view.ShowFight(fight, fight.Data.Board);
                    foreach (var f in view.Figures) at[f.Key] = f.Value.Root.anchoredPosition;
                }
                playback.Apply(batch);
                view.SyncAfterAction(fight, playback);

                foreach (var (hero, figure) in view.Figures.Select(p => (p.Key, p.Value)))
                {
                    Assert.AreEqual(at[hero], figure.Root.anchoredPosition, $"{hero}: nobody moves (a fallen hero leaves a gap)");
                    var down = playback.Health(hero) == 0;
                    Assert.AreEqual(down, figure.KnockedOut, $"{hero}: knocked out exactly when the shown Health is 0 (R22)");
                    Assert.AreEqual(!down, figure.Box.activeSelf, $"{hero}: the box goes when the hero falls");
                    if (down) { knockedOut.Add(hero); continue; }
                    Assert.AreEqual(playback.Health(hero).ToString(), figure.ShownHealth.ToString(), $"{hero}: Health from Playback");
                    Assert.AreEqual(playback.Charge(hero) / 100, figure.ChargeShown, 1e-4, $"{hero}: charge from Playback");
                }
            });

            Assert.GreaterOrEqual(knockedOut.Count, 5, "one whole side fell");
        }

        [Test]
        public void TheHealthBar_ShowsTheNumber_AndABarrierAsAStretchAtItsEnd()
        {
            var fight = TestFight();
            Show(fight);
            var figure = view.Figures[fight.Players[0]];

            figure.ShowHealth(600, 1000, 0);
            Assert.AreEqual("600", figure.ShownHealth.ToString());
            Assert.AreEqual(0.6f, figure.HealthShown, 1e-4);
            Assert.AreEqual(0.6f, Fill(figure, "Health"), 1e-4);
            var mark = InField(Part(figure, "Hurt mark"));
            Assert.AreEqual(3, mark.width, 1e-2, "a 3 px bone mark");
            Assert.AreEqual(InField(figure.HealthRow).x + 0.6f * 96, mark.center.x, 1e-2, "where Health ends");
            Assert.IsFalse(figure.Plate.transform.Find("Barrier").gameObject.activeSelf, "no Barrier, no stretch");

            figure.ShowHealth(1000, 1000, 250);   // full Health plus a Barrier: Health stays full, the Barrier lies over its end
            Assert.AreEqual(1f, Fill(figure, "Health"), 1e-4);
            Assert.IsTrue(figure.Plate.transform.Find("Barrier").gameObject.activeSelf);
            Assert.AreEqual(InField(figure.HealthRow).x + 0.75f * 96, InField(Part(figure, "Hurt mark")).center.x, 1e-2, "the mark on the Barrier's left edge (B138)");
            Assert.AreEqual(0.75f, Part(figure, "Barrier").anchorMin.x, 1e-4, "its full width: 25 % of the bar");
            Assert.AreEqual(1f, Part(figure, "Barrier").anchorMax.x, 1e-4);

            // The rival's bar counts between its two points: 5 px in from each end.
            var rival = view.Figures[fight.Enemies[0]];
            rival.ShowHealth(500, 1000, 0);
            Assert.AreEqual(0.5f, Fill(rival, "Health"), 1e-4);
            rival.ShowHealth(100, 1000, 0);
            Assert.AreEqual((5 + 8.6f) / 96, Fill(rival, "Health"), 1e-4);
            rival.ShowHealth(0, 1000, 0);
            Assert.AreEqual(0, Fill(rival, "Health"), "empty is empty");
            Assert.IsFalse(Part(rival, "Hurt mark").gameObject.activeSelf);
        }

        [Test]
        public void B132_ALivingHero_AlwaysShowsFivePixelsOfHealth_BeforeTheMark_AndAKnockedOutOneNone(
            [Values(1, 30, 90, 120, 240)] int health, [Values(0, 1, 30, 900)] int barrier)
        {
            var fight = TestFight();
            Show(fight);
            foreach (var (hero, point) in new[] { (fight.Players[0], 0f), (fight.Enemies[0], 5f) })
            {
                var figure = view.Figures[hero];
                figure.ShowHealth(health, 3000, barrier);
                float bar = InField(figure.HealthRow).x + point, ends = InField(figure.HealthRow).x + Fill(figure, "Health") * 96;
                var ink = InField(Part(figure, "Hurt mark ink"));
                Assert.GreaterOrEqual(Mathf.Min(ends, ink.xMin) - bar, 5 - 1e-2f, $"{hero.Side}: Health colour left of the mark's ink");
                Assert.AreEqual(ends, ink.center.x, 1e-2, $"{hero.Side}: the mark is where Health ends, a Barrier or not (B138)");
                figure.ShowHealth(0, 3000, 0);
                Assert.AreEqual(0, Fill(figure, "Health"), $"{hero.Side}: empty only when knocked out");
            }
        }

        [Test]
        public void B138_ABarrier_ShowsAtLeastTenPixels_RightOfTheMark_InsideTheBar(
            [Values(1, 900, 2900, 3000)] int health, [Values(1, 40, 750, 3000)] int barrier)
        {
            var fight = TestFight();
            Show(fight);
            foreach (var (hero, point) in new[] { (fight.Players[0], 0f), (fight.Enemies[0], 5f) })
            {
                var figure = view.Figures[hero];
                figure.ShowHealth(health, 3000, barrier);
                Rect bar = InField(figure.HealthRow), blue = InField(Part(figure, "Barrier")), ink = InField(Part(figure, "Hurt mark ink"));
                Assert.GreaterOrEqual(Mathf.Min(blue.xMax, bar.xMax - point) - ink.xMax, 10 - 1e-2f, $"{hero.Side}: light blue you can see");
                Assert.LessOrEqual(blue.xMax, bar.xMax + 1e-2f, $"{hero.Side}: inside the bar");
                if (barrier < 3000) Assert.GreaterOrEqual(ink.xMin - bar.x - point, 5 - 1e-2f, $"{hero.Side}: Health too");   // one as big as max Health fills the bar
            }
        }

        [Test]
        public void B138_ABarrier_KeepsItsWidth_AndNeverShrinksHealth_HoweverFullTheBar(
            [Values(1350, 1950, 2100, 2250, 3000)] int health, [Values(600, 900, 1080)] int barrier)   // 1350 with 900 is Halvard before Doc Nefer's Ultimate, 2250 after it
        {
            var fight = TestFight();
            Show(fight);
            foreach (var (hero, point) in new[] { (fight.Players[0], 0f), (fight.Enemies[0], 5f) })
            {
                var figure = view.Figures[hero];
                figure.ShowHealth(health, 3000, 0);
                var alone = Fill(figure, "Health");
                figure.ShowHealth(health, 3000, barrier);
                Assert.AreEqual(alone, Fill(figure, "Health"), 1e-4, $"{hero.Side}: Health as without a Barrier");
                Rect bar = InField(figure.HealthRow), part = InField(Part(figure, "Barrier"));
                Assert.AreEqual((96 - 2 * point) * barrier / 3000, Mathf.Min(part.xMax, bar.xMax - point) - part.xMin, 1e-2, $"{hero.Side}: its share of max Health");
                Assert.IsTrue(Part(figure, "Hurt mark").gameObject.activeSelf, $"{hero.Side}: with its mark");
                Assert.AreEqual(part.xMin, InField(Part(figure, "Hurt mark")).center.x, 1e-2, $"{hero.Side}: on its left edge");
                Assert.Greater(Part(figure, "Barrier").GetSiblingIndex(), figure.Plate.transform.Cast<Transform>().Last(t => t.name == "Part line").GetSiblingIndex(), "over the dividers");
            }
        }

        [Test]
        public void B138_TheBarriersBadge_StillSaysItsTurnsOnly()
        {
            var fight = TestFight();
            Show(fight);
            var hero = fight.Players[0];
            Effects.Apply(hero, "barrier", 2, 860);
            view.Figures[hero].ShowEffects(hero.Effects, 0);
            Assert.AreEqual("2", view.Figures[hero].Icons.Single().Turns.text);
        }

        static RectTransform Part(HeroFigure figure, string part) => (RectTransform)figure.Plate.transform.Find(part);

        [Test]
        public void B129_ThePointedBars_KeepTheirPartsInsideTheFrame_WithThreeDividers_AndAMarkOnlyWhereHealthEnds()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var hero in new[] { fight.Players[0], fight.Enemies[0] })
            {
                var figure = view.Figures[hero];
                figure.ShowHealth(1000, 1000, 0);
                Assert.IsFalse(Part(figure, "Hurt mark").gameObject.activeSelf || Part(figure, "Hurt mark ink").gameObject.activeSelf, "no line on a full bar");
                var plate = InField((RectTransform)figure.Plate.transform);
                CollectionAssert.AreEqual(new[] { 24f, 48f, 72f }, figure.Plate.transform.Cast<RectTransform>().Where(t => t.name == "Part line")
                    .Select(t => Mathf.Round((InField(t).center.x - plate.x) * 100) / 100), "on the ink pictures' own dividers");
                figure.ShowCharge(100);
                foreach (var name in new[] { "Charge", "Ready glow" })
                {
                    var image = Part(figure, name).GetComponent<UnityEngine.UI.RawImage>();
                    var shape = (Texture2D)image.texture;
                    // The first px of the line that shows, along its top and its bottom: the pointed frame slopes in as it goes down.
                    float First(float v) => Enumerable.Range(0, shape.width).First(x => shape.GetPixel(x, Mathf.RoundToInt(v * shape.height)).a > 0.5f) * 96f / shape.width;
                    float top = First(image.uvRect.yMax - 0.02f), bottom = First(image.uvRect.yMin + 0.02f);
                    if (hero.Side == Side.Enemy)
                    {
                        Assert.Greater(top, 8, name + ": clear of the point");
                        Assert.Greater(bottom, top + 4, name + ": along the frame's slope");
                    }
                    else Assert.Less(top, 3, name + ": your bar's line runs its whole width");
                }
            }
        }

        // Two full teams on the real board at a phone width; the tallest and the shortest stand among them.
        Fight Crowd(int width, string front, string back)
        {
            var data = Real();
            var ids = new[] { "halvard", "skipjack", "thordis", "doc_nefer", "ibis" };
            Dictionary<string, string> On(string squares) => squares.Split(' ').Select((square, i) => (square, i)).ToDictionary(p => p.square, p => ids[p.i]);
            ((RectTransform)view.Canvas.transform).sizeDelta = new Vector2(width, 1080);
            var fight = Fight.Create(data, new TeamDef("a", "test", "halvard", On(front)), new TeamDef("b", "test", "halvard", On(back)), 1);
            Show(fight);
            return fight;
        }

        const string Front = "F1 F2 F3 F4 F5", FrontTurned = "F5 F4 F3 F2 F1", Back = "B5 B4 B3 B2 B1", Mixed = "F2 B2 F4 B4 F5";

        // B137 (OWNER 2026-12-22): standing still, everyone is drawn far to near, whoever acts, with their floor; who acts still shows:
        // the gold pointer, the Health bar and the icons lie over every body.
        [Test]
        public void B137_AnActingHero_KeepsTheirPlace_FarToNear_AndTheirPointerIsOverEveryBody([Values(1920, 2340)] int width,
            [Values(Front, FrontTurned, Back, Mixed)] string yours, [Values(Front, FrontTurned, Back, Mixed)] string theirs)
        {
            Crowd(width, yours, theirs);
            foreach (var acting in view.Figures.Keys)
            {
                view.ShowActing(acting);
                var bodies = view.Figures.Values.OrderBy(f => f.Root.GetSiblingIndex()).ToList();
                CollectionAssert.AreEqual(bodies.OrderByDescending(f => f.Rest.y), bodies, $"{acting.Side} {acting.Square} acting");
                var actor = view.Figures[acting];
                Assert.IsTrue(actor.ActingFloor.activeSelf, "a gold floor");
                Assert.IsTrue(actor.ActingFloor.transform.IsChildOf(actor.Ground), "on the floors' layer");
                CollectionAssert.AreEqual(bodies, view.Figures.Values.OrderBy(f => f.Ground.GetSiblingIndex()), "the floors in the same order");
                Assert.Less(actor.Ground.parent.GetSiblingIndex(), actor.Root.parent.GetSiblingIndex(), "every floor under every body");
                var layer = actor.Root.parent.GetSiblingIndex();
                foreach (var over in new[] { actor.PlateRoot, actor.IconRoot }) Assert.Greater(over.parent.GetSiblingIndex(), layer, over.name);
            }
        }

        // B133. At 1920 one of these hundred places has no room: Skipjack on F2 behind Halvard on F5, Halvard's bar beside Skipjack's.
        [Test]
        public void B133_NoHitChip_IsOnTheHeadOfAnotherHero_InAFullFrontRow([Values(1920, 2340)] int width, [Values(Front, FrontTurned)] string yours, [Values(Front, Back)] string theirs)
        {
            var fight = Crowd(width, yours, theirs);
            var onHeads = new List<string>();
            foreach (var acting in fight.Players)
            {
                view.ShowActing(acting);
                view.Figures[acting].ShowPointer(true);
                foreach (var enemy in fight.Enemies) view.Figures[enemy].ShowChoosing(true, false, false, 95);
                view.PlaceHitChips();
                foreach (var enemy in fight.Enemies)
                {
                    var chip = (RectTransform)view.Figures[enemy].HitChip.transform;
                    var box = new Rect(view.Figures[enemy].Stands + chip.anchoredPosition - chip.sizeDelta / 2, chip.sizeDelta);
                    onHeads.AddRange(view.Figures.Values.Where(f => f.Who != enemy && box.Overlaps(f.HeadBox))
                        .Select(f => $"{acting.Square} acting: chip of {enemy.Square} on the head of {f.Who.Side} {f.Who.Square}"));
                }
            }
            Assert.LessOrEqual(onHeads.Count, width == 1920 ? 1 : 0, string.Join("; ", onHeads));
        }

        [Test]
        public void B128_B133_EveryHitChip_IsClearOfEveryBarIconAndOtherChip_BetweenTheBandAndTheTurnBar_NoHigherThanJustOverItsHero([Values(1920, 2340)] int width,
            [Values(Front, FrontTurned, Back, Mixed)] string yours, [Values(Front, FrontTurned, Back, Mixed)] string theirs)
        {
            var fight = Crowd(width, yours, theirs);
            foreach (var hero in view.Figures.Keys)
            {
                foreach (var kind in new[] { "offense_up", "defense_down", "ward" }) Effects.Apply(hero, kind, 2);
                view.Figures[hero].ShowEffects(hero.Effects, 0);
                view.Figures[hero].ShowCrown(true);
            }
            foreach (var acting in fight.Players)
            {
                view.ShowActing(acting);
                view.Figures[acting].ShowPointer(true);
                foreach (var enemy in fight.Enemies) view.Figures[enemy].ShowChoosing(true, false, false, 95);
                view.PlaceHitChips();
                Rect Chip(Fighter who)
                {
                    var chip = (RectTransform)view.Figures[who].HitChip.transform;
                    return new Rect(view.Figures[who].Stands + chip.anchoredPosition - chip.sizeDelta / 2, chip.sizeDelta);
                }
                foreach (var enemy in fight.Enemies)
                {
                    var figure = view.Figures[enemy];
                    var chip = Chip(enemy);
                    var what = $"{acting.Square} acting, chip of {enemy.Square}";
                    Assert.AreEqual(figure.Stands.x, chip.center.x, 0.01f, what + ": never sideways");
                    Assert.Greater(chip.yMin, FieldTop - 960, what + ": over the bottom band");
                    Assert.LessOrEqual(chip.yMax, 0, what + ": under the turn bar");
                    Assert.Less(chip.yMin, figure.PlateBoxes().Max(b => b.yMax) + 10, what + ": on its hero, or just over the hero's bar and icons");
                    foreach (var other in view.Figures.Values)
                        foreach (var box in other.PlateBoxes()) Assert.IsFalse(chip.Overlaps(box), $"{what}: under {other.Who.Side} {other.Who.Square}'s bar or icon");
                    foreach (var other in fight.Enemies.Where(e => e != enemy)) Assert.IsFalse(chip.Overlaps(Chip(other)), $"{what}: on {other.Square}'s chip");
                }
            }
        }

        static float Fill(HeroFigure figure, string part) => figure.Plate.transform.Find(part).GetComponent<UnityEngine.UI.Image>().fillAmount;

        [Test]
        public void TheChargeBar_IsGold_AndCarriesUltAt100()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var figure in new[] { view.Figures[fight.Players[0]], view.Figures[fight.Enemies[0]] })   // both sides
            {
                figure.ShowCharge(62.5);
                Assert.AreEqual(0.625f, figure.ChargeShown, 1e-4);
                Assert.IsFalse(figure.ReadyGlow.activeSelf);
                figure.ShowCharge(100);
                Assert.AreEqual(1f, figure.ChargeShown, 1e-4);
                Assert.IsTrue(figure.ReadyGlow.activeSelf, "a rival ultimate you can see coming (17.6)");
            }
        }

        // ---- the effect icons and the hit chip (P2b-02; 02 GDD 17.3.1, 17.6; D2: placeholders drawn by code) -------

        // A hero with these effects put on, drawn after an action as the screen draws it.
        HeroFigure WithEffects(Fight fight, params (string kind, int turns)[] effects)
        {
            var hero = fight.Players[0];
            foreach (var (kind, turns) in effects) Effects.Apply(hero, kind, turns, kind == "momentum" ? 3 : 0);
            view.SyncAfterAction(fight, new Playback(fight));
            return view.Figures[hero];
        }

        static string Shape(HeroFigure.Icon icon) => icon.Frame.sprite.texture.name;

        [Test]
        public void EffectIcons_ShowTheMark_AndTurnsLeft_BuffsRoundGreen_BadOnesSpikedRed()
        {
            var fight = TestFight();
            Show(fight);
            var figure = WithEffects(fight, ("offense_up", 2), ("defense_down", 1), ("stun", 1));   // stun has no turn count

            CollectionAssert.AreEqual(new[] { "offense_up", "defense_down", "stun" }, figure.Icons.Select(i => i.Kind));
            CollectionAssert.AreEqual(new[] { false, true, true }, figure.Icons.Select(i => i.Bad));
            CollectionAssert.AreEqual(new[] { "A+", "D-", "S" }, figure.Icons.Select(i => i.Mark.text), "the short marks of EffectLook");
            // UI Kit B22 (OWNER 2026-12-10, replaces "digits only in the hero card"): the turns left on the plate, as the card counts them.
            var turnsStarted = fight.Players[0].TurnsStarted;
            CollectionAssert.AreEqual(fight.Players[0].Effects.Select(e => HeroCard.EffectChip(e, turnsStarted).Count).Select(c => c.Length > 0 ? c : null),
                                      figure.Icons.Select(i => i.Turns?.text));
            foreach (var turns in figure.Icons.Where(i => i.Turns != null).Select(i => i.Turns))
            {
                Assert.AreEqual(35, turns.fontSize, "17.17");
                Assert.AreEqual(2, turns.GetComponents<UnityEngine.UI.Outline>().Length, "a 3 px ink edge all round");
            }
            Assert.AreEqual(HeroFigure.BadgeGood, figure.Icons[0].Frame.color, "buff: green");
            StringAssert.Contains("Rounded", Shape(figure.Icons[0]), "buff: a rounded frame");
            Assert.AreEqual(HeroFigure.BadgeBad, figure.Icons[1].Frame.color, "bad effect: red");
            StringAssert.Contains("Spiked", Shape(figure.Icons[1]), "bad effect: a spiked frame, a different shape");
            Assert.AreEqual(HeroFigure.BadgeBad, figure.Icons[2].Frame.color);
            StringAssert.Contains("Spiked", Shape(figure.Icons[2]));
            Assert.IsFalse(figure.Icons.Any(i => i.IsMore));
        }

        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(3, 3)]     // three fit: three icons, no "+N"
        [TestCase(4, 3)]     // four: two icons and "+2" in the third slot
        [TestCase(8, 3)]
        public void EffectIcons_ThreeSlots_TheThirdReadsPlusN_At24px_WhenThereAreMore(int requested, int slots)
        {
            var effects = requested;
            var fight = TestFight();
            Show(fight);
            var all = new[] { "offense_up", "defense_up", "taunt", "ward", "counter", "barrier", "momentum", "stun" };
            var figure = WithEffects(fight, all.Take(effects).Select(k => (k, 2)).ToArray());
            effects = fight.Players[0].Effects.Count;                    // what the rules really put on (a Barrier of 0 isn't one)

            Assert.AreEqual(slots, figure.Icons.Count);
            if (effects <= HeroFigure.MaxIcons)
            {
                Assert.IsFalse(figure.Icons.Any(i => i.IsMore));
                return;
            }
            var more = figure.Icons[HeroFigure.MaxIcons - 1];
            Assert.IsTrue(more.IsMore, "the third slot is the +N slot");
            Assert.AreEqual(24, more.Mark.fontSize, "+N at 24 px (OWNER 2026-12-04 Q1)");
            Assert.AreEqual(FontStyle.Normal, more.Mark.fontStyle, "Barlow ExtraBold itself: no made-up bold on top");
            Assert.AreEqual("+" + (effects - (HeroFigure.MaxIcons - 1)), more.Mark.text, "N = the effects not shown");
            Assert.AreEqual(effects, figure.Icons.Count(i => !i.IsMore) + int.Parse(more.Mark.text.Substring(1)), "icons + N = all of them");
        }

        [Test]
        public void TheIconRow_IsPointerCrownShieldEffects_FromTheBarsLeftEdge_BothSides()
        {
            // 17.17: places 56, 44, 57 (44 without a number), 9 px over the bar, over the acting hero's gold frame 14 (yours), 12 (a rival).
            var fight = TestFight();
            Show(fight);
            foreach (var hero in new[] { fight.Players[0], fight.Enemies[0] })
            {
                var figure = view.Figures[hero];
                foreach (var kind in new[] { "offense_up", "ward" }) Effects.Apply(hero, kind, 2);
                figure.ShowEffects(hero.Effects, hero.TurnsStarted);
                figure.ShowCrown(true);
                figure.ShowShield(true);
                var plate = InField((RectTransform)figure.Plate.transform);
                Vector2 At(RectTransform r) => InField(r).min - new Vector2(plate.xMin, plate.yMax);
                Close(new Vector2(1, 12), At((RectTransform)figure.Crown.transform), "the crown first");
                Close(new Vector2(44, 9), At((RectTransform)figure.Shield.transform), "then the cover shield");
                Close(new Vector2(88, 9), At(figure.Icons[0].Rect), "then the effects");
                Close(new Vector2(145, 9), At(figure.Icons[1].Rect), "57 apart");
                Assert.AreEqual(new Vector2(46, 38), InField(figure.Icons[0].Rect).size, "with a number");
                Assert.AreEqual(new Vector2(38, 38), InField((RectTransform)figure.Shield.transform).size, "without");

                view.ShowActing(hero);
                Finish(view.Field);
                plate = InField((RectTransform)figure.Plate.transform);
                var mine = hero.Side == Side.Player;
                foreach (var on in new[] { true, false })   // B121: hidden while a skill plays, but it keeps its place
                {
                    figure.ShowPointer(on && mine);
                    Close(mine ? new Vector2(57, 17) : new Vector2(1, 15), At((RectTransform)figure.Crown.transform), $"{hero.Side} acting, pointer {on}");
                }
                if (mine) Close(new Vector2(2, 17), At((RectTransform)figure.Pointer.transform), "the pointer's place");
            }
        }

        [Test]
        public void TheCoverShield_TakesOneOfTheThreePlaces()
        {
            var fight = TestFight();
            Show(fight);
            var figure = WithEffects(fight, ("offense_up", 2), ("defense_up", 2), ("taunt", 2), ("ward", 2));
            figure.ShowShield(true);
            Assert.AreEqual(2, figure.Icons.Count, "shield + two places");
            Assert.IsTrue(figure.Icons[1].IsMore);
            Assert.AreEqual("+3", figure.Icons[1].Mark.text, "one effect shown, three more");
            figure.ShowShield(false);
            Assert.AreEqual(3, figure.Icons.Count, "uncovered: the three places are the effects' again");
        }

        [Test]
        public void TheHitChip_IsOnTheBelt_156By38_WithThirtyTwoPixelText()
        {
            var fight = TestFight();
            Show(fight);
            var figure = view.Figures[fight.Enemies[0]];
            figure.ShowChoosing(true, false, false, 85);
            var chip = figure.HitChip.GetComponent<RectTransform>();

            Assert.AreEqual(new Vector2(156, 38), chip.sizeDelta);
            Assert.AreEqual(new Vector2(0, HeroFigure.BeltShare * figure.Height), chip.anchoredPosition, "40 % of the height above the feet (17.17)");
            Assert.AreEqual(32, figure.HitText.fontSize, "17.3.1: text 32 px");
            Assert.AreEqual("Hit 85 %", figure.HitText.text);
        }

        // S12's automated part for the field (17.1's floor for plates, tags and chips; 17.12, OWNER 2026-11-20): every text a hero
        // carries on the board is at least 32 px, whatever it shows. The one exception is the placeholder figure's chest initial
        // (a stand-in for art, 17.12 "left alone on purpose").
        [Test]
        public void S12_EveryFieldText_IsAtLeast32Px_ButThePlusN_At24()
        {
            // D1e: the compact plate has no words; what text is left on the field is the hit chip (32 px), the turns numbers
            // (32 px, B22) and the "+N" on the third icon (24 px, OWNER 2026-12-04 Q1).
            var fight = TestFight("F1 F3 F5 B2 B4".Split(' '), "F2 F4 B1 B3 B5".Split(' '));
            Show(fight);
            foreach (var hero in fight.Players.Concat(fight.Enemies))
            {
                var figure = view.Figures[hero];
                figure.ShowCharge(100);
                figure.ShowChoosing(true, false, false, 85);  // the hit chip
                foreach (var kind in new[] { "offense_up", "defense_up", "taunt", "ward", "counter" }) Effects.Apply(hero, kind, 2);
                figure.ShowEffects(hero.Effects, 0);          // two icons and "+3"
            }

            var texts = view.Field.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                .Where(t => t.name != "Initial" && !string.IsNullOrEmpty(t.text) && !IsIconMark(t)).ToList();
            Assert.AreEqual(35, texts.Count, "set-up: ten hit chips, ten +N and the turns numbers beside the shown effects (B22)");
            foreach (var text in texts)
            {
                var smallest = text.resizeTextForBestFit ? text.resizeTextMinSize : text.fontSize;
                var floor = text.text.StartsWith("+") ? HeroFigure.MoreSize : 32;
                Assert.GreaterOrEqual(smallest, floor, $"{text.transform.parent.parent?.name}/{text.transform.parent.name}/{text.name} \"{text.text}\"");
            }
        }

        // Without the kit (tests), an effect icon's picture is its short mark in letters, 18 px: a symbol, not text to read.
        static bool IsIconMark(UnityEngine.UI.Text text) => text.fontSize == 18 && text.name == "Mark";

        [Test]
        public void AKnockedOutHero_TakesTheIconRowWithTheBox()
        {
            var fight = TestFight();
            Show(fight);
            var figure = WithEffects(fight, ("offense_up", 2));
            figure.ShowKnockedOut();
            Assert.IsFalse(figure.Plate.activeSelf || figure.IconRow.gameObject.activeSelf);
        }

        // ---- short names (P2b-02, 02 GDD 17.6, 17.3.1) ------------------------------------------------------------

        [Test]
        public void KalAndTalos_WearTheShortNameKal_OnTheTurnLine()
        {
            var data = Real();
            var greek = data.Teams["greek_strike"];
            var crew = data.Teams["enemy_crew"];
            var fight = Fight.Create(data, greek, crew, seed: 1);
            view.ShowFight(fight, fight.Data.Board);

            var kal = fight.Players.Concat(fight.Enemies).First(f => f.Hero.Id == "kal");
            Assert.AreEqual("Kal & Talos", kal.Hero.Name, "the full name stays in the data (hero card, cut-in)");
            Assert.AreEqual("Kal", kal.Hero.ShortName, "the rail's turn line uses the short name");
        }

        [Test]
        public void TheActingRing_IsOnTheActingHeroOnly()
        {
            var fight = TestFight();
            Show(fight);
            fight.AdvanceToChoice();
            view.ShowActing(fight.Acting);
            foreach (var f in view.Figures)
                Assert.AreEqual(f.Key == fight.Acting, f.Value.Ring.activeSelf, f.Key.ToString());
            view.ShowActing(null);
            Assert.IsTrue(view.Figures.Values.All(f => !f.Ring.activeSelf));
        }

        // ---- the turn bar (17.4) -------------------------------------------------------------------------------

        // ---- battle fixes B8–B10 (04, D1e build check): with the kit loaded ----------------------------------------------

        static float Luminance(Color c)
        {
            float L(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * L(c.r) + 0.7152f * L(c.g) + 0.0722f * L(c.b);
        }

        void WithKit(System.Action body)
        {
            BattleView.SetUiArt(HeroHQ.Screens.Editor.BattleSceneBuilder.UiArt());
            try
            {
                UnityEngine.Object.DestroyImmediate(root);
                root = new GameObject("BattleViewTests kit");
                view = new BattleView();
                view.Build(root.transform);
                body();
            }
            finally { BattleView.SetUiArt(null); }
        }

        [Test]
        public void B8_TheKitHitChip_HasWhiteWords_AtLeast4Point5To1OnItsNavyFace() => WithKit(() =>
        {
            var fight = TestFight();
            Show(fight);
            var figure = view.Figures[fight.Enemies[0]];
            figure.ShowChoosing(true, false, false, 85);
            Assert.AreEqual("chip_gold_graphite", figure.HitChip.GetComponent<UnityEngine.UI.Image>().sprite.name);
            Assert.AreEqual(Color.white, figure.HitText.color, "white words, as in the v2 still");
            var contrast = (Luminance(figure.HitText.color) + 0.05f) / (Luminance(BattleView.Body) + 0.05f);
            Assert.GreaterOrEqual(contrast, 4.5f, "against the chip's navy face (the Body navy)");
        });

        [Test]
        public void B23_TheTurnTrack_ShowsOnlyWhileTheBarHasEntries()
        {
            Assert.IsFalse(view.BarTrack.gameObject.activeSelf, "no track before the first turn (team select)");
            view.ShowBar(new PredictedTurn[0]);
            Assert.IsFalse(view.BarTrack.gameObject.activeSelf, "no entries: no track");
            var fight = TestFight();
            Show(fight);
            fight.AdvanceToChoice();
            view.ShowBar(fight.PredictTurns((int)fight.Data.Tuning["turn_bar_length"]));
            Assert.IsTrue(view.BarTrack.gameObject.activeSelf, "entries: the track sits under them");
            Assert.AreEqual(BattleView.TrackWidth(view.Bar.Count), view.BarTrack.sizeDelta.x, 0.01f);
        }

        // B23 (QA 2026-12-14): Quit fight goes back to team select through ClearFight, which lays no bar out again.
        [Test]
        public void B23_TeamSelectAfterQuitFight_HasNoTurnTrack()
        {
            var fight = TestFight();
            Show(fight);
            fight.AdvanceToChoice();
            view.ShowBar(fight.PredictTurns((int)fight.Data.Tuning["turn_bar_length"]));
            Assert.IsTrue(view.BarTrack.gameObject.activeSelf);
            view.ClearFight();
            Assert.IsFalse(view.BarTrack.gameObject.activeSelf, "no track behind team select's title");
        }

        [Test]
        public void B33_TheResultScreen_HasNoTurnTrack()
        {
            var fight = TestFight();
            Show(fight);
            fight.AdvanceToChoice();
            view.ShowBar(fight.PredictTurns((int)fight.Data.Tuning["turn_bar_length"]));
            Assert.IsTrue(view.BarTrack.gameObject.activeSelf, "set-up: the track shows during the fight");
            view.ShowEnd(Outcome.Won, 12, 5, 5, () => { });
            Assert.IsFalse(view.BarTrack.gameObject.activeSelf, "owner S24 2026-12-10: no empty track over the result");
            Assert.IsFalse(view.Layers.Plates.gameObject.activeInHierarchy, "B39: no plate or effect icon over the result");
            Show(TestFight());
            Assert.IsTrue(view.Layers.Plates.gameObject.activeInHierarchy, "a new fight's plates show");
        }

        [Test]
        public void B9_B10_B19_TheBar_NowTagShowsUnclipped_FacesCutToTheirFrame_OnATrack() => WithKit(() =>
        {
            var fight = TestFight();
            Show(fight);
            fight.AdvanceToChoice();
            view.ShowBar(fight.PredictTurns((int)fight.Data.Tuning["turn_bar_length"]));
            var tag = view.NowTag;
            Assert.IsNotNull(tag, "NOW is drawn");
            Assert.IsTrue(tag.gameObject.activeInHierarchy);
            Assert.AreSame(view.Bar[0].Rect, tag.transform.parent.parent, "on the first entry itself, outside the face's mask");
            Assert.IsNull(tag.GetComponentInParent<UnityEngine.UI.RectMask2D>(), "nothing clips it");
            foreach (var entry in view.Bar)
            {
                var inside = entry.Rect.Find("Portrait/Inside");
                var mask = inside.GetComponent<UnityEngine.UI.Mask>();
                var ring = (RectTransform)entry.Rect.Find("Portrait/Ring");
                StringAssert.StartsWith("ink_ring", ring.GetComponent<UnityEngine.UI.Image>().sprite.name);
                var (face, line) = (((RectTransform)inside).rect.width / 2, ring.rect.width / 130 * (entry.Diamond ? 55 : 51));   // the ring's line: its middle in the drawing
                Assert.That(face, Is.InRange(line * 0.92f, line * 1.02f), $"{entry.Who}: B27, the face ends under the ring's line, no gap");
                Assert.Less(face, ((RectTransform)entry.Rect.Find("Portrait/Edge")).rect.width / 2, "B101: and inside the ink behind it");
                if (entry.Diamond)
                {
                    Assert.IsNotNull(mask, $"{entry.Who}: a diamond mask");
                    StringAssert.Contains("Diamond", inside.GetComponent<UnityEngine.UI.Image>().sprite.texture.name);
                    Assert.IsNull(inside.GetComponent<UnityEngine.UI.RectMask2D>(), "not the square clip");
                }
                else
                {
                    Assert.IsNotNull(mask, $"{entry.Who}: B19, a round mask: no square corners outside the ring");
                    Assert.AreSame(BattleView.FaceDisc, inside.GetComponent<UnityEngine.UI.Image>().sprite);
                    Assert.IsNull(inside.GetComponent<UnityEngine.UI.RectMask2D>(), "not the square clip");
                }
                Assert.IsNull(inside.Find("Badge"), $"{entry.Who}: B19, no team dot on the face");
                var colour = entry.Rect.Find("Portrait/Ring").GetComponent<UnityEngine.UI.Image>().color;
                Assert.IsTrue(entry.Diamond ? colour.r > 2 * colour.b : colour.b > 2 * colour.r, "B19: the ring says the side");
            }
            Assert.AreEqual(BattleView.TrackWidth(view.Bar.Count), view.BarTrack.sizeDelta.x, 0.01f, "B19: one track behind the row");
            Assert.Less(view.BarTrack.GetSiblingIndex(), view.BarRow.GetSiblingIndex(), "the track behind the faces");
            Assert.IsTrue(view.Bar.Any(e => e.Diamond) && view.Bar.Any(e => !e.Diamond), "set-up: both sides in the bar");
        });

        [Test]
        public void TheBar_ShowsPredictTurnsInOrder_NowFirstAndLarger_AStunnedTurnDimmedAndStruckThrough()
        {
            var fight = TestFight();
            Show(fight);
            fight.AdvanceToChoice();
            Effects.Apply(fight.Enemies[0], "stun", 1);           // B81: a stun (not a taunt) skips e0's next turn
            var length = (int)fight.Data.Tuning["turn_bar_length"];
            var predicted = fight.PredictTurns(length);
            Assert.That(predicted.Any(t => t.Skipped), "the test needs a skipped turn in the bar");

            view.ShowBar(predicted);
            view.ShowBar(predicted);                              // redrawn after every action: the old entries go

            Assert.AreEqual(length, view.Bar.Count);
            Assert.AreEqual(length, view.BarRow.childCount, "no entries left over");
            for (int i = 0; i < length; i++)
            {
                var entry = view.Bar[i];
                Assert.AreSame(predicted[i].Who, entry.Who, $"entry {i + 1}");
                Assert.AreEqual(predicted[i].Skipped, entry.Skipped, $"entry {i + 1}");
                Assert.AreEqual(predicted[i].Skipped, entry.Strike.activeSelf, $"entry {i + 1}: struck through when skipped");
                Assert.AreEqual(predicted[i].Skipped, entry.Dimmed, $"entry {i + 1}: dimmed when skipped");
                Assert.AreEqual(i == 0, entry.Now, $"entry {i + 1}: NOW is the first");
                Assert.AreEqual(i == 0 ? 140f : 120f, entry.Rect.sizeDelta.x, $"entry {i + 1}: NOW larger");
                Assert.AreEqual(entry.Who.Side == Side.Enemy, entry.Diamond, $"entry {i + 1}: blue round or red diamond badge");
                Assert.AreEqual(entry.Who.Hero.Name.Substring(0, 2), entry.Initials.text);
            }
            for (int i = 1; i < length; i++)
                Assert.Greater(view.Bar[i].Rect.anchoredPosition.x, view.Bar[i - 1].Rect.anchoredPosition.x, "next to act on the left");
        }

        // ---- the seed and the end ------------------------------------------------------------------------------

        [Test]
        public void TheSeed_IsPrintedSmallInACorner()
        {
            view.ShowSeed(123456);
            Assert.AreEqual("Seed 123456", view.Seed.text);
        }

        // P2b-06 changes this test on purpose (03 8.10 names P2a-07's end-text tests): ShowEnd now also takes how many of
        // your heroes stand, the line says so, and the whole-screen "tap anywhere" box is gone: only the Play again button
        // starts a new fight (ResultTests holds the rest of the result's checks).
        [TestCase(Outcome.Won)]
        [TestCase(Outcome.Lost)]
        public void TheEnd_SaysWhoWon_TheTurnsAndWhoStands_AndPlayAgainStartsANewFightInPlace(Outcome outcome)
        {
            var fight = TestFight();
            Show(fight);
            Assert.IsFalse(view.End.activeSelf, "no end text while the fight goes on");

            var tapped = false;
            view.ShowEnd(outcome, 57, 3, 5, () => tapped = true);
            Assert.IsTrue(view.End.activeSelf);
            Assert.AreEqual(outcome == Outcome.Won, view.Result.Won);
            Assert.AreEqual("57", view.Result.Numbers[0].text, "fight length");
            Assert.AreEqual("3", view.Result.Numbers[1].text, "heroes standing");
            Assert.AreEqual("OF 5", view.Result.Units[1].text);
            view.Result.PlayAgain.onClick.Invoke();
            Assert.IsTrue(tapped);

            var again = TestFight();
            Show(again);
            Assert.IsFalse(view.End.activeSelf, "a new fight hides the end text");
            Assert.AreEqual(10, view.Layers.Bodies.childCount, "the old figures are gone");
            Assert.AreEqual(5, view.Field.childCount, "the old layers too: only the new five");
            Assert.IsTrue(view.Figures.Keys.All(f => again.Players.Contains(f) || again.Enemies.Contains(f)));
        }

        // ---- the show (P2a-08; 02 GDD 17.6, 17.7) --------------------------------------------------------------

        // FightEvent's detail fields have internal setters (only the rules write them), so a hand-made event sets them by reflection.
        static FightEvent Event(FightEventKind kind, Fighter who, string effect = null, int amount = 0, int soaked = 0,
                                bool crit = false, HeroHQ.Rules.Button? button = null)
        {
            var e = new FightEvent(kind, who, effect);
            void Set(string name, object value) => typeof(FightEvent).GetProperty(name).SetValue(e, value);
            Set("Amount", amount);
            Set("Soaked", soaked);
            Set("Crit", crit);
            if (button != null) Set("Button", button);
            return e;
        }

        const float Beat = 0.4f;

        static void AssertNumber(FightEvent e, string text, Color color, int size, string why)
        {
            var number = BattleView.NumberFor(e);
            Assert.IsTrue(number.HasValue, why);
            Assert.AreEqual(text, number.Value.Text, why);
            Assert.AreEqual(color, number.Value.Color, why);
            Assert.AreEqual(size, number.Value.Size, why);
        }

        [Test]
        public void TheFloatingNumbers_EachKindSaysItsWordsInItsColour()
        {
            var who = TestFight().Players[0];
            // 17.6: white 64 damage; CRIT! yellow and bigger; MISS grey; + green; Barrier soak blue; WARDED; COUNTER!.
            AssertNumber(Event(FightEventKind.Damaged, who, amount: 182), "182", Color.white, 84, "a hit");
            AssertNumber(Event(FightEventKind.Damaged, who, amount: 182, crit: true), "<size=50>CRIT!</size>\n182", BattleView.SkillGold, 84, "a critical hit");
            AssertNumber(Event(FightEventKind.Damaged, who, amount: 100, soaked: 100), "100", BattleView.LightBlue, 84, "all of it soaked by a Barrier");
            AssertNumber(Event(FightEventKind.Damaged, who, amount: 150, soaked: 100), "150", Color.white, 84, "partly soaked: the Health bar shows the rest");
            AssertNumber(Event(FightEventKind.Missed, who), "MISS", BattleView.MissGrey, 64, "a miss");
            AssertNumber(Event(FightEventKind.Healed, who, amount: 120), "+120", BattleView.FloatGreen, 84, "a heal");
            AssertNumber(Event(FightEventKind.EffectBlocked, who, "stun"), "WARDED", Color.white, 56, "a Ward stopping an effect");
            AssertNumber(Event(FightEventKind.CounterAttack, who), "COUNTER!", Color.white, 56, "a counter-attack");
            AssertNumber(Event(FightEventKind.EffectApplied, who, "offense_up"), "Offense Up", BattleView.FloatGreen, 52, "a buff put on (reading R26)");
            AssertNumber(Event(FightEventKind.EffectApplied, who, "defense_down"), "Defense Down", BattleView.FloatRed, 52, "a bad effect put on (reading R26)");
        }

        [Test]
        public void EveryOtherKind_HasNoFloatingNumber()
        {
            var who = TestFight().Players[0];
            var shown = new[] { FightEventKind.Damaged, FightEventKind.Missed, FightEventKind.Healed, FightEventKind.EffectBlocked,
                                FightEventKind.CounterAttack, FightEventKind.EffectApplied };
            foreach (FightEventKind kind in Enum.GetValues(typeof(FightEventKind)))
                if (!shown.Contains(kind))
                    Assert.IsFalse(BattleView.NumberFor(Event(kind, who, "stun")).HasValue, $"{kind} shows no number over the hero");
        }

        [Test]
        public void AHit_PutsItsNumberOverTheHero_MovesTheHealthBarFromPlayback_AndHoldsOneBeat()
        {
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);
            var hero = fight.Players[1];
            var figure = view.Figures[hero];

            var hold = view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: 40), playback, Beat);

            Assert.AreEqual(Beat, hold, "a hit is one beat");
            Assert.AreEqual("40", view.LastNumber.text);
            Assert.AreSame(view.Field, view.LastNumber.rectTransform.parent, "the number lives in the field, so a new fight clears it");
            Assert.AreEqual(figure.Root.anchoredPosition.x, view.LastNumber.rectTransform.anchoredPosition.x, 0.01f, "over the hero");
            Assert.AreEqual((hero.MaxHealth - 40).ToString(), figure.ShownHealth.ToString(), "Health from Playback, not from the fighter");
        }

        // 17.17: the number's middle at 0.2 of the height above the feet once risen; clear of every other hero's bar and icons,
        // sliding only straight down. Every hero of both sides at once, tallest next to shortest, with full icon rows.
        [Test]
        public void AFloat_OnTheLegs_IsClearOfEveryOtherHerosBarAndIcons([Values(1920, 2340)] int width,
            [Values("F1 F2 F3 F4 F5", "B1 B2 B3 B4 B5", "F1 B1 F3 B3 F5", "F2 F3 F4 B2 B4")] string squares)
        {
            var data = Real();
            var ids = new[] { "halvard", "skipjack", "thordis", "doc_nefer", "ibis" };
            var placed = squares.Split(' ').Select((square, i) => (square, i)).ToDictionary(p => p.square, p => ids[p.i]);
            ((RectTransform)view.Canvas.transform).sizeDelta = new Vector2(width, 1080);
            var fight = Fight.Create(data, new TeamDef("a", "test", "halvard", placed), new TeamDef("b", "test", "halvard", placed), 1);
            Show(fight);
            var playback = new Playback(fight);
            foreach (var hero in view.Figures.Keys.ToList())
            {
                foreach (var kind in new[] { "offense_up", "defense_down", "ward" }) Effects.Apply(hero, kind, 2);
                view.Figures[hero].ShowEffects(hero.Effects, 0);
                view.Figures[hero].ShowCrown(true);
            }
            foreach (var (hero, acting) in view.Figures.Keys.ToList().SelectMany(h => new[] { (h, false), (h, true) }))
                foreach (var crit in new[] { false, true })
                {
                    view.ShowActing(acting ? hero : null);
                    Finish(view.Field);
                    view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: 1240, crit: crit), playback, Beat);
                    var label = view.LastNumber;
                    var figure = view.Figures[hero];
                    var at = label.rectTransform.anchoredPosition + new Vector2(0, label.GetComponent<Floater>().rise);
                    var text = BattleView.LettersOf(label, at);
                    var what = $"{hero.Side} {hero.Hero.Id} on {hero.Square}, acting {acting}, crit {crit}";
                    Assert.AreEqual(figure.Stands.x, at.x, 0.01f, what + ": never sideways");
                    Assert.LessOrEqual(at.y + BattleView.LineMiddle * 84, figure.Stands.y + 0.2f * figure.Height + 0.01f, what + ": never up");
                    foreach (var other in view.Figures.Values.Where(f => f != figure))
                        foreach (var box in other.PlateBoxes()) Assert.IsFalse(text.Overlaps(box), $"{what}: over {other.Who.Side} {other.Who.Hero.Id}'s bar or icon");
                    UnityEngine.Object.DestroyImmediate(label.gameObject);
                }
        }

        // B138: hits that use a Barrier up say so, over the number; a Barrier whose turns run out says nothing.
        [Test]
        public void B138_BarrierBroken_IsClearOfEveryNumberBarAndIcon_AndOfTheNextFloat([Values(1920, 2340)] int width,
            [Values(Front, Back, Mixed)] string yours, [Values(Front, Back, Mixed)] string theirs)
        {
            var fight = Crowd(width, yours, theirs);
            var playback = new Playback(fight);
            foreach (var hero in view.Figures.Keys.ToList())
                foreach (var crit in new[] { false, true })
                {
                    var figure = view.Figures[hero];
                    view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: 1240, soaked: 300, crit: crit), playback, Beat);
                    var hit = view.LastNumber;
                    view.ShowEvent(Event(FightEventKind.EffectUsedUp, hero, "barrier"), playback, Beat);
                    Assert.AreSame(hit, view.LastNumber, "the hit's number stays");
                    Rect Letters(UnityEngine.UI.Text label) => BattleView.LettersOf(label, label.rectTransform.anchoredPosition + new Vector2(0, BattleView.NumberRise));
                    var word = Letters(view.LastBroken);
                    var what = $"{hero.Side} {hero.Hero.Id} on {hero.Square}, crit {crit}";
                    Assert.AreEqual(BattleView.BrokenWords, view.LastBroken.text);
                    Assert.IsFalse(word.Overlaps(Letters(hit)), what + ": over the number");
                    Assert.LessOrEqual(word.yMax, figure.HeadBox.yMin + 0.01f, what + ": over the hero's own face");
                    foreach (var other in view.Figures.Values)
                        foreach (var box in other.PlateBoxes()) Assert.IsFalse(word.Overlaps(box), $"{what}: over {other.Who.Side} {other.Who.Hero.Id}'s bar or icon");
                    view.ShowEvent(Event(FightEventKind.EffectApplied, hero, "momentum"), playback, Beat);
                    Assert.IsFalse(word.Overlaps(Letters(view.LastNumber)), what + ": over MOMENTUM");
                    foreach (var float_ in view.Field.GetComponentsInChildren<Floater>()) UnityEngine.Object.DestroyImmediate(float_.gameObject);
                }
        }

        [Test]
        public void B138_NothingFloats_WhenABarriersTurnsRunOut_OrAnotherEffectIsUsedUp()
        {
            var fight = TestFight();
            Show(fight);
            view.ShowEvent(Event(FightEventKind.EffectExpired, fight.Players[0], "barrier"), new Playback(fight), Beat);
            view.ShowEvent(Event(FightEventKind.EffectUsedUp, fight.Players[0], "ward"), new Playback(fight), Beat);
            Assert.IsNull(view.LastBroken);
        }

        // An area skill hits a whole line: every number stays readable, none over another.
        [Test]
        public void NumbersOfOneLine_NeverCoverEachOther([Values(Side.Player, Side.Enemy)] Side side)
        {
            var line = "F1 F2 F3 F4 F5".Split(' ');
            var fight = TestFight(line, line);
            Show(fight);
            var playback = new Playback(fight);
            var shown = new List<Rect>();
            foreach (var hero in side == Side.Player ? fight.Players : fight.Enemies)
            {
                view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: 1240, crit: hero.Square == "F3"), playback, Beat);
                var box = BattleView.LettersOf(view.LastNumber, view.LastNumber.rectTransform.anchoredPosition);
                Assert.IsFalse(shown.Any(s => s.Overlaps(box)), hero.Square);
                Assert.Greater(box.yMin, FieldTop - 960, hero.Square + ": over the bottom band");
                shown.Add(box);
            }
        }

        [Test]
        public void ANumbersSize_SaysTheTarget_ItsNeighbour_OrAnUltimate()
        {
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);
            int SizeOn(Fighter who)
            {
                view.ShowEvent(Event(FightEventKind.Damaged, who, amount: 5), playback, Beat);
                return view.LastNumber.fontSize;
            }
            var (hero, target, neighbour) = (fight.Players[0], fight.Enemies[0], fight.Enemies[1]);
            view.AimedAt = target;
            view.ShowEvent(Event(FightEventKind.SkillUsed, hero, "x", button: HeroHQ.Rules.Button.Special), playback, Beat);
            Assert.AreEqual(84, SizeOn(target));
            Assert.AreEqual(76, SizeOn(neighbour));
            Assert.AreEqual(84, SizeOn(hero), "a counter-attack on the one who acts");
            view.ShowEvent(Event(FightEventKind.SkillUsed, hero, "x", button: HeroHQ.Rules.Button.Ultimate), playback, Beat);
            Assert.AreEqual(112, SizeOn(neighbour));
            view.ShowEvent(new FightEvent(FightEventKind.TurnStarted, target), playback, Beat);
            Assert.AreEqual(84, SizeOn(neighbour), "the next turn starts afresh");
        }

        // B124: the "X uses Y" strip is as wide as its words, on the screen, and in the way of as few icons as it can be.
        [TestCase("F1 F2 F3 F4 F5")]
        [TestCase("B1 B2 B3 B4 B5")]
        public void TheSkillStrip_IsAsWideAsItsWords_AndSlidesOffTheBars(string squares)
        {
            var five = squares.Split(' ');
            Show(TestFight(five, five));
            view.ShowBanner("Doc Nefer uses Second Heartbeat");
            var box = InField((RectTransform)view.BannerText.transform.parent);
            Assert.AreEqual(view.BannerText.preferredWidth + 2 * BattleView.BannerPad, box.width, 0.01f);
            Assert.AreEqual(FieldTop - 176, box.yMax, 0.01f);
            Assert.AreEqual(60, box.height, 0.01f);
            Assert.LessOrEqual(Mathf.Abs(box.center.x), BattleView.BannerSlide + 0.01f);
            CollectionAssert.Contains(new[] { 44, 40, 36 }, view.BannerText.fontSize);
        }

        // B102: the floor discs fade out inside their picture, so no side is cut flat.
        [Test]
        public void TheFloorDisc_HasNoSolidPixelOnItsPicturesEdge()
        {
            var t = BattleView.FloorDisc.texture;
            for (var x = 0; x < t.width; x++) Assert.Less(Mathf.Max(t.GetPixel(x, 0).a, t.GetPixel(x, t.height - 1).a), 0.3f, $"column {x}");
            for (var y = 0; y < t.height; y++) Assert.Less(Mathf.Max(t.GetPixel(0, y).a, t.GetPixel(t.width - 1, y).a), 0.3f, $"row {y}");
            Assert.AreEqual(1, t.GetPixel(t.width / 2, t.height / 2).a);
        }

        // B100: a float goes where its hero goes.
        [Test]
        public void AFloat_MovesWithItsHerosLunge()
        {
            var fight = TestFight();
            Show(fight);
            var figure = view.Figures[fight.Players[1]];
            view.ShowEvent(Event(FightEventKind.Damaged, fight.Players[1], amount: 40), new Playback(fight), Beat);
            figure.Lunge(new Vector2(80, 0));
            foreach (var mover in view.Field.GetComponentsInChildren<Mover>()) mover.Advance(0.15f);
            var floater = view.LastNumber.GetComponent<Floater>();
            floater.Advance(0.15f);
            Assert.Greater(figure.Root.anchoredPosition.x, figure.Rest.x + 20, "set-up: the hero is out on the lunge");
            Assert.AreEqual(figure.Root.anchoredPosition.x, view.LastNumber.rectTransform.anchoredPosition.x, 0.01f);
        }

        // B109: the killing number slides off with its hero and is gone when the slide ends.
        [Test]
        public void TheKillingNumber_LeavesWithTheHero()
        {
            var fight = TestFight();
            Show(fight);
            var hero = fight.Enemies[0];
            var figure = view.Figures[hero];
            var playback = new Playback(fight);
            view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: 40), playback, Beat);
            var floater = view.LastNumber.GetComponent<Floater>();
            foreach (var mover in view.Field.GetComponentsInChildren<Mover>()) mover.Advance(0.4f);
            floater.Advance(0.4f);   // the hit's beat
            view.ShowEvent(Event(FightEventKind.KnockedOut, hero), playback, Beat);
            foreach (var mover in view.Field.GetComponentsInChildren<Mover>()) mover.Advance(HeroFigure.FallSeconds / 2);
            floater.Advance(HeroFigure.FallSeconds / 2);
            Assert.AreEqual(figure.Rest.x + HeroFigure.FallPixels / 2, view.LastNumber.rectTransform.anchoredPosition.x, 1f, "half-way out, with the hero");
            Assert.LessOrEqual(floater.seconds, 0.4f + HeroFigure.FallSeconds + 0.001f, "it ends with the slide");
        }

        // B42: two floats on one hero never stack into one smudge: the new one ends the last.
        [Test]
        public void ASecondFloatOnTheSameHero_EndsTheFirst()
        {
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);
            var hero = fight.Enemies[0];
            view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: 197), playback, Beat);
            var first = view.LastNumber;
            view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: 197), playback, Beat);
            Assert.IsTrue(first == null, "the first 197 is gone");
            Assert.AreEqual(1, view.Field.GetComponentsInChildren<Floater>().Length, "one float on the field");
            Assert.IsTrue(view.Field.GetComponentInChildren<Floater>().shrink, "B93: a float shrinks away, never half see-through");
        }

        [Test]
        public void ABookkeepingEvent_ChangesTheBarAtOnce_HoldsNothing_AndShowsNoNumber()
        {
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);
            var hero = fight.Enemies[2];

            var charged = new FightEvent(FightEventKind.ChargeChanged, hero);
            typeof(FightEvent).GetProperty("Charge").SetValue(charged, 55.0);
            Assert.AreEqual(0f, view.ShowEvent(charged, playback, Beat), "nothing to wait for");
            Assert.AreEqual(0.55f, view.Figures[hero].ChargeShown, 1e-4, "the charge bar moved now");
            Assert.IsNull(view.LastNumber, "no number for bookkeeping");
        }

        [Test]
        public void ALethalHit_EmptiesTheBarFirst_AndTheBoxGoesOnTheKnockoutBeat()
        {
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);
            var hero = fight.Enemies[0];
            var figure = view.Figures[hero];

            view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: hero.MaxHealth), playback, Beat);
            Assert.AreEqual("0", figure.ShownHealth.ToString());
            Assert.IsTrue(figure.Box.activeSelf, "still standing on the hit's own beat");

            var hold = view.ShowEvent(Event(FightEventKind.KnockedOut, hero), playback, Beat);
            Assert.AreEqual(Beat, hold);
            Assert.IsFalse(figure.Box.activeSelf, "the box goes on the knockout beat");
        }

        [Test]
        public void TheBanner_ATwoNameHero_TakesThePluralVerb()
        {
            // 02 GDD 17.15 (B71, OWNER 2026-12-18).
            Assert.AreEqual("Kal & Talos use Overheat", BattleView.UsesText("Kal & Talos", "Overheat"));
            Assert.AreEqual("Kal & Talos are stunned: turn skipped", BattleView.StunnedText("Kal & Talos"));
            Assert.AreEqual("Strix uses Mark", BattleView.UsesText("Strix", "Mark"));
            Assert.AreEqual("Strix is stunned: turn skipped", BattleView.StunnedText("Strix"));
        }

        [Test]
        public void TheBanner_SaysWhatAnEnemyDoes_AndAStunnedTurnIsSkippedForEitherSide()
        {
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);

            view.ShowBanner("Strix uses Mark");
            Assert.AreEqual("Strix uses Mark", view.BannerText.text);
            Assert.IsTrue(view.BannerText.transform.IsChildOf(view.Banner), "in the banner zone (R20)");

            foreach (var hero in new[] { fight.Players[0], fight.Enemies[0] })
            {
                var hold = view.ShowEvent(Event(FightEventKind.TurnSkipped, hero), playback, Beat);
                Assert.AreEqual(BattleView.BannerSeconds, hold, "0.8 s");
                Assert.AreEqual(BattleView.StunnedText(hero.Hero.Name), view.BannerText.text);
            }
        }

        [Test]
        public void AnUltimate_ShowsTheOffLook_WithTheHeroesShout_ForThreeTenthsOfASecond_AndOtherSkillsDoNot()
        {
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);
            var hero = fight.Players[0];

            Assert.AreEqual(0f, view.ShowEvent(Event(FightEventKind.SkillUsed, hero, button: HeroHQ.Rules.Button.Basic), playback, Beat));
            Assert.AreEqual(0f, view.ShowEvent(Event(FightEventKind.SkillUsed, hero, button: HeroHQ.Rules.Button.Special), playback, Beat));
            Assert.AreEqual(0, view.OffLooks, "only an ultimate gets the look");

            var hold = view.ShowEvent(Event(FightEventKind.SkillUsed, hero, button: HeroHQ.Rules.Button.Ultimate), playback, Beat);
            Assert.AreEqual(BattleView.OffLookSeconds, hold, "0.1 s flash then the band, 0.3 s in all");
            Assert.AreEqual(1, view.OffLooks);
            Assert.AreEqual(hero.Hero.Cutin.Shout, view.LastShout);
            Assert.AreEqual(0.1f, BattleView.FlashSeconds);
        }

        [Test]
        public void OverRealFights_TheOffLookComesBeforeTheUltimatesFirstHit_AndEveryEventHoldsTheRightTime()
        {
            var data = Real();
            var players = data.Teams["greek_strike"];
            var enemies = data.Teams["enemy_crew"];
            var ultimates = 0;
            var expectedLooks = 0;

            foreach (var seed in new[] { 1, 2, 3, 4, 5 })
            {
                Playback playback = null;
                Play(data, players, enemies, seed, after: (fight, batch) =>
                {
                    if (playback == null)
                    {
                        playback = new Playback(fight);
                        view.ShowFight(fight, fight.Data.Board);
                    }
                    var ultimateAction = batch.Count > 0 && batch[0].Kind == FightEventKind.SkillUsed && batch[0].Button == HeroHQ.Rules.Button.Ultimate;
                    foreach (var e in batch)
                    {
                        var hold = view.ShowEvent(e, playback, Beat);
                        if (e.Kind == FightEventKind.SkillUsed && e.Button == HeroHQ.Rules.Button.Ultimate)
                        {
                            expectedLooks++;
                            ultimates++;
                            Assert.AreEqual(BattleView.OffLookSeconds, hold, e.ToString());
                        }
                        else if (e.Kind == FightEventKind.TurnSkipped) Assert.AreEqual(BattleView.BannerSeconds, hold, e.ToString());
                        else Assert.AreEqual(Playback.GetsBeat(e.Kind) ? Beat : 0f, hold, e.ToString());

                        if (ultimateAction && (e.Kind == FightEventKind.Damaged || e.Kind == FightEventKind.Missed))
                            Assert.AreEqual(expectedLooks, view.OffLooks, $"the off look is already on screen at this hit: {e}");
                    }
                });
                // Every event shown: the Health on screen equals the fighters' own for everyone still standing (finding 3, end of fight).
                foreach (var pair in view.Figures.Where(p => !p.Key.KnockedOut))
                    Assert.AreEqual(pair.Key.Health.ToString(), pair.Value.ShownHealth.ToString(), $"seed {seed}: {pair.Key}");
            }
            Assert.Greater(ultimates, 0, "the five fights fire at least one ultimate");
            Assert.AreEqual(expectedLooks, view.OffLooks);
        }

        [Test]
        public void AnEnemyAction_ShowsTheBannerAndOutlinesItsTarget_AndASkillWithNoTapOutlinesNobody()
        {
            var fight = TestFight();
            Show(fight);
            var enemy = fight.Enemies[0];
            var target = fight.Players[2];

            view.ShowEnemyAction(enemy, new Choice(HeroHQ.Rules.Button.Special, target));
            Assert.AreEqual(BattleView.UsesText(enemy.Hero.Name, enemy.Hero.Special.Name), view.BannerText.text);
            foreach (var pair in view.Figures)
                Assert.AreEqual(pair.Key == target, pair.Value.TargetRing.activeSelf, pair.Key.ToString());

            view.ClearAim();
            Assert.IsTrue(view.Figures.Values.All(f => !f.TargetRing.activeSelf));

            view.ShowEnemyAction(enemy, new Choice(HeroHQ.Rules.Button.Ultimate, null));
            Assert.AreEqual(BattleView.UsesText(enemy.Hero.Name, enemy.Hero.Ultimate.Name), view.BannerText.text);
            Assert.IsTrue(view.Figures.Values.All(f => !f.TargetRing.activeSelf), "nothing to aim at");
        }

        [Test]
        public void TheEnemysTarget_GetsARedOutline_ThatGoesAgain()
        {
            var fight = TestFight();
            Show(fight);
            var figure = view.Figures[fight.Players[0]];
            Assert.IsFalse(figure.TargetRing.activeSelf, "off to start with");
            figure.ShowTargeted(true);
            Assert.IsTrue(figure.TargetRing.activeSelf);
            // P2b-09: an outline round the figure, four red bars (a hollow frame), not a box behind it.
            var bars = figure.TargetRing.GetComponentsInChildren<UnityEngine.UI.Image>();
            Assert.AreEqual(4, bars.Length);
            Assert.IsTrue(bars.All(b => b.color == BattleView.Red));
            figure.ShowTargeted(false);
            Assert.IsFalse(figure.TargetRing.activeSelf);
        }

        // ---- the movements (P2b-04; 02 GDD 17.4, 17.6; 03 Architecture 8.1 A4) ----------------------------------------------
        //
        // Nothing here waits for a frame: a Mover is told how much time has passed (Advance), as Hold is told with Tick.

        static void Finish(Transform under)
        {
            foreach (var m in under.GetComponentsInChildren<Mover>(true).ToArray())
                if (m != null) m.Advance(5);
        }

        static Mover MoverOn(string name, out RectTransform rect)
        {
            var go = new GameObject(name, typeof(RectTransform));
            rect = (RectTransform)go.transform;
            return go.AddComponent<Mover>();
        }

        [Test]
        public void AMover_SlidesToItsPlace_EasedAtBothEnds_AndStopsThere()
        {
            var mover = MoverOn("slide", out var rect);
            try
            {
                mover.MoveTo(new Vector2(100, 0), 0.3f);
                Assert.IsTrue(mover.Moving);
                Assert.AreEqual(Vector2.zero, rect.anchoredPosition, "nothing moves until time passes");
                mover.Advance(0.15f);
                Assert.AreEqual(50, rect.anchoredPosition.x, 0.01f, "half way at half the time");
                mover.Advance(0.05f);
                Assert.Less(rect.anchoredPosition.x, 100);
                mover.Advance(0.1f);
                Assert.AreEqual(new Vector2(100, 0), rect.anchoredPosition);
                Assert.IsFalse(mover.Moving, "then it stops");
            }
            finally { UnityEngine.Object.DestroyImmediate(rect.gameObject); }
        }

        [Test]
        public void AMover_ANewMoveOnABoxStillMoving_StartsWhereItIs_AndEndsAtTheNewestPlace()
        {
            var mover = MoverOn("restart", out var rect);
            try
            {
                mover.MoveTo(new Vector2(100, 0), 0.3f);
                mover.Advance(0.15f);
                var mid = rect.anchoredPosition;
                mover.MoveTo(new Vector2(-40, 10), 0.3f);
                mover.Advance(0);
                Assert.AreEqual(mid, rect.anchoredPosition, "no jump: the new slide starts from where the box is");
                mover.Advance(1);
                Assert.AreEqual(new Vector2(-40, 10), rect.anchoredPosition);
                Assert.AreEqual(new Vector2(-40, 10), mover.Home);
            }
            finally { UnityEngine.Object.DestroyImmediate(rect.gameObject); }
        }

        [Test]
        public void AMover_AShakeWobblesAroundThePlace_ThenIsOver_AndAShakeDuringASlideStillEndsAtTheSlidesPlace()
        {
            var mover = MoverOn("shake", out var rect);
            try
            {
                mover.Shake(0.3f, 14);
                mover.Advance(0.025f);
                Assert.AreNotEqual(0, rect.anchoredPosition.x, "off its place mid-shake");
                Assert.AreEqual(0, rect.anchoredPosition.y, "left and right only");
                mover.Advance(1);
                Assert.AreEqual(Vector2.zero, rect.anchoredPosition, "back on its place");
                Assert.IsFalse(mover.Moving);

                mover.MoveTo(new Vector2(60, 0), 0.3f);
                mover.Shake(0.3f, 14);
                mover.Advance(1);
                Assert.AreEqual(new Vector2(60, 0), rect.anchoredPosition, "both over: the slide's place");
            }
            finally { UnityEngine.Object.DestroyImmediate(rect.gameObject); }
        }

        [Test]
        public void AMover_ThatVanishes_FadesAndRemovesItsBox_WhenTheSlideEnds()
        {
            var parent = new GameObject("parent", typeof(RectTransform));
            var mover = MoverOn("leaving", out var rect);
            rect.SetParent(parent.transform, false);
            try
            {
                mover.MoveTo(new Vector2(-50, 0), 0.4f, vanish: true);
                mover.Advance(0.2f);
                Assert.AreEqual(0.5f, rect.GetComponent<CanvasGroup>().alpha, 0.01f, "half faded at half the time");
                mover.Advance(0.3f);
                Assert.AreEqual(0, parent.transform.childCount, "gone");
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }

        // ---- the bar slides (17.4) ----

        static PredictedTurn Turn(Fighter who, bool skipped = false) => new PredictedTurn(who, skipped);

        [Test]
        public void TheBar_WhenTheOrderChanges_SlidesEntriesFromWhereTheyWere_TheFirstLeaves_ANewOneArrivesOnTheRight()
        {
            var fight = TestFight();
            Show(fight);
            var p = fight.Players;
            var e = fight.Enemies;
            view.ShowBar(new[] { Turn(p[0]), Turn(p[1]), Turn(e[0]), Turn(p[2]), Turn(e[1]) });
            Finish(view.BarRow);
            var oldX = view.Bar.ToDictionary(b => b.Who, b => b.Rect.anchoredPosition.x);
            var first = view.Bar[0].Rect.gameObject;

            // p0 acted: it leaves; the others move up one place; p3 arrives on the right.
            var after = new[] { Turn(p[1]), Turn(e[0]), Turn(p[2]), Turn(e[1]), Turn(p[3]) };
            view.ShowBar(after);

            Assert.AreEqual(5, view.Bar.Count);
            Assert.IsTrue(first != null, "the entry that acted is still on screen, on its way out");
            Assert.AreEqual(oldX[p[1]], view.Bar[0].Rect.anchoredPosition.x, "p1's entry starts where it stood");
            Assert.AreEqual(oldX[e[0]], view.Bar[1].Rect.anchoredPosition.x, "e0's entry starts where it stood");
            Assert.Greater(view.Bar[4].Rect.anchoredPosition.x, BattleView.BarX(5, 4), "p3 starts to the right of its place");
            Assert.AreEqual(6, view.BarRow.childCount, "five new entries and the one that is leaving");

            foreach (var m in view.BarRow.GetComponentsInChildren<Mover>()) Assert.IsTrue(m.Moving);
            Finish(view.BarRow);

            for (int i = 0; i < after.Length; i++)
                Assert.AreEqual(BattleView.BarX(after.Length, i), view.Bar[i].Rect.anchoredPosition.x, 0.01f, $"entry {i + 1} ends where a plain redraw puts it");
            Assert.AreEqual(5, view.BarRow.childCount, "the first one is gone and nothing else is left over");
            Assert.IsTrue(first == null);
        }

        [Test]
        public void B88_SettleBar_EndsTheSlides_SoOnlyOneNowEntryIsLeft()
        {
            var fight = TestFight();
            Show(fight);
            var p = fight.Players;
            var e = fight.Enemies;
            view.ShowBar(new[] { Turn(p[0]), Turn(p[1]), Turn(e[0]), Turn(p[2]), Turn(e[1]) });
            Finish(view.BarRow);
            view.ShowBar(new[] { Turn(p[1]), Turn(e[0]), Turn(p[2]), Turn(e[1]), Turn(p[3]) });
            Assert.AreEqual(6, view.BarRow.childCount, "mid-slide: the old NOW entry still leaving");
            view.SettleBar();   // what opening settings does before the pause freezes the slide
            Assert.AreEqual(5, view.BarRow.childCount, "the old NOW entry is gone");
            foreach (var m in view.BarRow.GetComponentsInChildren<Mover>()) Assert.IsFalse(m.Moving);
        }

        [Test]
        public void B91_WhenTheBarSlides_OnlyTheNewFirstEntrySaysNow_FromTheFirstFrame()
        {
            var fight = TestFight();
            Show(fight);
            var p = fight.Players;
            var e = fight.Enemies;
            view.ShowBar(new[] { Turn(p[0]), Turn(p[1]), Turn(e[0]), Turn(p[2]), Turn(e[1]) });
            Finish(view.BarRow);
            view.ShowBar(new[] { Turn(p[1]), Turn(e[0]), Turn(p[2]), Turn(e[1]), Turn(p[3]) });
            var nows = view.BarRow.GetComponentsInChildren<UnityEngine.UI.Text>().Where(t => t.name == "NOW").ToList();
            Assert.AreEqual(1, nows.Count, "mid-slide, one NOW on screen (the leaving entry's is hidden)");
            Assert.IsTrue(nows[0].transform.IsChildOf(view.Bar[0].Rect));
        }

        [Test]
        public void B92_ALunge_CoversNoMoreOfATeammate_ThanAStraightOne_AndClearsThemWhereItCan()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var f in view.Figures.Values)
            {
                var by = view.LungeBy(f);
                var toward = f.Who.Side == Side.Player ? 1 : -1;
                Assert.Greater(by.x * toward, 0, $"{f.Who.Hero.Name} still lunges toward the middle");
                Assert.AreEqual(0, by.y, $"{f.Who.Hero.Name} lunges along the floor (card 88: no hop)");
                Assert.GreaterOrEqual(Mathf.Abs(by.x), FigureMotion.Tune.LungePixels / 2 - 0.01f, "never below half a lunge");
                var straight = new Vector2(toward * FigureMotion.Tune.LungePixels, 0);
                foreach (var m in view.Figures.Values.Where(m => m != f && m.Who.Side == f.Who.Side))
                {
                    Rect Body(HeroFigure h, Vector2 feet) => new Rect(feet.x - HeroFigure.BodyShare * h.Height / 2, feet.y, HeroFigure.BodyShare * h.Height, h.Height);
                    float Over(Rect a, Rect b) => Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
                    var added = Over(Body(f, f.Rest + by), Body(m, m.Rest)) - Over(Body(f, f.Rest), Body(m, m.Rest));
                    var straightAdded = Over(Body(f, f.Rest + straight), Body(m, m.Rest)) - Over(Body(f, f.Rest), Body(m, m.Rest));
                    Assert.LessOrEqual(added, Mathf.Max(straightAdded, BattleView.LungeOverlapAllowed) + 1, $"{f.Who.Hero.Name}'s lunge over {m.Who.Hero.Name}");
                }
            }
        }

        [Test]
        public void TheBar_AKnockedOutHerosEntries_VanishWhereTheyStood_AndTheOthersCloseUp()
        {
            var fight = TestFight();
            Show(fight);
            var p = fight.Players;
            var e = fight.Enemies;
            view.ShowBar(new[] { Turn(p[0]), Turn(e[0]), Turn(p[1]), Turn(e[0]), Turn(p[2]) });
            Finish(view.BarRow);
            var standing = view.Bar[1].Rect.gameObject;

            view.ShowBar(new[] { Turn(p[1]), Turn(p[2]), Turn(p[0]) });   // e0 fell: both its entries are gone
            Assert.IsTrue(standing != null, "its entries are still fading");
            Finish(view.BarRow);
            Assert.IsTrue(standing == null);
            Assert.AreEqual(3, view.BarRow.childCount);
            Assert.IsFalse(view.Bar.Any(b => b.Who == e[0]));
            for (int i = 0; i < 3; i++) Assert.AreEqual(BattleView.BarX(3, i), view.Bar[i].Rect.anchoredPosition.x, 0.01f);
        }

        [Test]
        public void TheBar_RedrawnWithTheSameOrder_MovesNothing()
        {
            var fight = TestFight();
            Show(fight);
            var order = new[] { Turn(fight.Players[0]), Turn(fight.Enemies[0]), Turn(fight.Players[1]) };
            view.ShowBar(order);
            view.ShowBar(order);
            Assert.AreEqual(3, view.BarRow.childCount);
            Assert.AreEqual(0, view.BarRow.GetComponentsInChildren<Mover>().Length, "nothing to slide");
            for (int i = 0; i < 3; i++) Assert.AreEqual(BattleView.BarX(3, i), view.Bar[i].Rect.anchoredPosition.x, 0.01f);
        }

        [Test]
        public void TheBar_OverARealFight_EveryActionSlidesAndEndsExactlyWhereAPlainRedrawPutsIt()
        {
            var data = Real();
            var players = data.Teams["greek_strike"];
            var enemies = data.Teams["enemy_crew"];
            var length = (int)data.Tuning["turn_bar_length"];
            var shown = 0;
            var started = false;
            Play(data, players, enemies, seed: 1, after: (fight, batch) =>
            {
                if (!started)
                {
                    started = true;
                    view.ShowFight(fight, fight.Data.Board);
                }
                if (fight.Outcome != Outcome.Going) return;
                var turns = fight.PredictTurns(length);
                view.ShowBar(turns);
                Finish(view.BarRow);
                shown++;
                Assert.AreEqual(turns.Count, view.BarRow.childCount, $"after action {shown}: nothing left over");
                for (int i = 0; i < turns.Count; i++)
                {
                    Assert.AreSame(turns[i].Who, view.Bar[i].Who);
                    Assert.AreEqual(BattleView.BarX(turns.Count, i), view.Bar[i].Rect.anchoredPosition.x, 0.01f, $"after action {shown}, entry {i + 1}");
                }
            });
            Assert.Greater(shown, 20, "a real fight's worth of redraws");
        }

        // ---- the acting hero steps forward (17.6) ----

        [Test]
        public void TheActingHero_Steps_Yours24Down_TheRival30TowardTheMiddle_PlateAndIconsToo_AndBackAfter()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var (hero, step) in new[] { (fight.Players[0], new Vector2(0, -24)), (fight.Enemies[0], new Vector2(-30, 0)) })
            {
                var figure = view.Figures[hero];
                var rest = figure.Root.anchoredPosition;
                var plates = view.Figures.Values.Select(f => f.PlateRoot.GetSiblingIndex()).ToArray();
                view.ShowActing(hero);
                Assert.IsTrue(figure.Ring.activeSelf);
                Assert.AreEqual(rest, figure.Root.anchoredPosition, "the step takes time; the ring is on at once");
                Finish(view.Field);
                foreach (var part in new[] { figure.Root, figure.Ground, figure.Marks, figure.PlateRoot, figure.IconRoot }) Assert.AreEqual(rest + step, part.anchoredPosition, $"{hero}: {part.parent.name}");
                CollectionAssert.AreEqual(plates, view.Figures.Values.Select(f => f.PlateRoot.GetSiblingIndex()), "no plate jumps to the front");

                // From the step, the lunge still takes every part, and brings each back to where it was.
                var out0 = new[] { figure.Root, figure.Ground, figure.Marks, figure.PlateRoot, figure.IconRoot }.Select(p => (p, at: p.anchoredPosition)).ToArray();
                figure.Lunge();
                foreach (var (p, _) in out0) p.GetComponent<Mover>().Advance(FigureMotion.Tune.LungeSeconds * FigureMotion.Tune.LungeOutShare);
                var lunged = figure.Root.anchoredPosition - out0[0].at;
                Assert.Greater(Mathf.Abs(lunged.x), 20);
                foreach (var (p, at) in out0) Assert.AreEqual(0, Vector2.Distance(at + lunged, p.anchoredPosition), 0.01f, "moves together");
                Finish(view.Field);
                foreach (var (p, at) in out0) Assert.AreEqual(at, p.anchoredPosition);

                view.ShowActing(null);
                Finish(view.Field);
                Assert.AreEqual(rest, figure.Root.anchoredPosition, $"{hero}: back on its square");
                Assert.AreEqual(figure.Rest, figure.Root.anchoredPosition);
            }
        }

        [Test]
        public void TheActingHero_WhoFallsOnItsOwnTurn_GoesBackToItsSquareToo()
        {
            var fight = TestFight();
            Show(fight);
            var hero = fight.Players[0];
            var figure = view.Figures[hero];
            view.ShowActing(hero);
            Finish(view.Field);
            figure.ShowKnockedOut();
            Finish(view.Field);
            Assert.AreEqual(figure.Rest, figure.Root.anchoredPosition);
        }

        // ---- a knockout greys and slides off (17.6) ----

        [Test]
        public void AKnockout_SlidesAGreyCopyOfTheBoxOffTowardItsOwnEdge_InItsOwnBeat_AndLeavesAGap()
        {
            var fight = TestFight();
            Show(fight);
            foreach (var (hero, outward) in new[] { (fight.Players[2], -1f), (fight.Enemies[2], +1f) })
            {
                var figure = view.Figures[hero];
                figure.ShowKnockedOut();
                Assert.IsFalse(figure.Box.activeSelf, "the real box is off at once");
                var copy = figure.Root.Find("Falling box");
                Assert.IsTrue(copy != null, $"{hero}: a copy takes over the leaving");
                Assert.AreEqual(1, figure.Root.Cast<Transform>().Count(c => c.name == "Falling box"));

                figure.ShowKnockedOut();                                  // the screen calls it again after every action
                Assert.AreEqual(1, figure.Root.Cast<Transform>().Count(c => c.name == "Falling box"), "once only");

                var mover = copy.GetComponent<Mover>();
                mover.Advance(HeroFigure.FallSeconds / 2);
                var x = ((RectTransform)copy).anchoredPosition.x;
                Assert.AreEqual(outward, Mathf.Sign(x), "toward its own side's edge");
                Assert.Less(copy.GetComponent<CanvasGroup>().alpha, 1, "fading");
                mover.Advance(HeroFigure.FallSeconds);
                Assert.IsTrue(figure.Root.Find("Falling box") == null, "gone after its beat");
                Assert.IsFalse(figure.Box.activeSelf);
                Assert.AreEqual(figure.Rest, figure.Root.anchoredPosition, "nobody moves into it");
            }
        }

        [Test]
        public void TheKnockoutsSlide_FitsInItsBeat_AndNothingTheScreenWaitsForGrew()
        {
            Assert.LessOrEqual(HeroFigure.FallSeconds, Beat, "the slide rides the knockout's own beat (R32)");
            Assert.LessOrEqual(BattleView.BarSlideSeconds, 2 * Beat, "the bar's slide ends within the next action's beats");
            var fight = TestFight();
            Show(fight);
            var playback = new Playback(fight);
            var hero = fight.Enemies[0];
            view.ShowEvent(Event(FightEventKind.Damaged, hero, amount: hero.MaxHealth), playback, Beat);
            Assert.AreEqual(Beat, view.ShowEvent(Event(FightEventKind.KnockedOut, hero), playback, Beat), "the knockout still holds one beat, no more");
            Assert.IsTrue(view.Figures[hero].Root.Find("Falling box") != null);
        }
    }
}

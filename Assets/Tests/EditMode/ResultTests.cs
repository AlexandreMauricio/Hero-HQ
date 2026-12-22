using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using static HeroHQ.Tests.TestFights;
using Button = HeroHQ.Rules.Button;

namespace HeroHQ.Tests
{
    // P2b-06 (03 Architecture 8.10; 02 GDD 17.8; R34): the result screen and Play again. The screen is built in EditMode
    // under a throwaway object; time moves by ResultPanel.Advance, the taps are the buttons' own onClick. P2a-07's one
    // end-text test (BattleViewTests.TheEnd_...) was changed on purpose for the new ShowEnd and line; the two
    // SettingsTests lines that read View.End still pass as written.
    public class ResultTests
    {
        GameObject root;
        BattleScreen screen;
        BattleView View => screen.View;

        static GameData real;
        static GameData Real()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));
        }

        [SetUp]
        public void BuildScreen()
        {
            root = new GameObject("ResultTests");
            screen = root.AddComponent<BattleScreen>();
            screen.cutInArt = BattleSceneBuilder.CutInArt();
            screen.labelFont = BattleSceneBuilder.LabelFont();   // card 76: the fit test measures in the phone's fonts
            screen.letteringFont = BattleSceneBuilder.LetteringFont();
            screen.BuildView();
        }

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(root);

        // Your heroes p0..p4 against e0..e4; p0 is choosing, so the screen holds the fight.
        Fight AtP0()
        {
            var fight = NewFight(
                new[] { ("p0", 130), ("p1", 100), ("p2", 90), ("p3", 80), ("p4", 70) },
                new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) });
            View.ShowFight(fight, fight.Data.Board);
            fight.AdvanceToChoice();
            screen.BeginYourTurn(fight);
            return fight;
        }

        static void Decide(Fight fight, Outcome outcome) =>
            typeof(Fight).GetProperty("Outcome").SetValue(fight, outcome);

        // ---- the slam, in the cut-in's lettering ------------------------------------------------------------------------

        [TestCase(Outcome.Won, "VICTORY")]
        [TestCase(Outcome.Lost, "DEFEAT")]
        public void TheWord_SlamsInFromBigAndFaint_LandsInAQuarterSecond_AndStays_InTheCutInsLettering(Outcome outcome, string word)
        {
            var result = View.Result;
            result.Hide();
            View.ShowEnd(outcome, 40, 2, 5, () => { });

            Assert.AreEqual(word, result.Title.text);
            var want = outcome == Outcome.Won ? BattleView.Gold : ResultPanel.DefeatWord;
            Assert.AreEqual(want.r, result.Title.color.r, 0.01f, "gold for a victory, white-blue for a defeat (B34)");
            Assert.AreEqual(want.g, result.Title.color.g, 0.01f);
            Assert.AreEqual(want.b, result.Title.color.b, 0.01f);
            Assert.Greater(result.TitleRect.localScale.x, 2.5f, "starts big");
            Assert.Less(result.Title.color.a, 0.1f, "and faint");

            result.Advance(ResultPanel.SlamSeconds / 2);
            Assert.Less(result.TitleRect.localScale.x, ResultPanel.SlamStartScale);
            Assert.Greater(result.TitleRect.localScale.x, 1f);

            result.Advance(ResultPanel.SlamSeconds);
            Assert.AreEqual(1f, result.TitleRect.localScale.x, 1e-4f, "landed");
            Assert.AreEqual(1f, result.Title.color.a, 1e-4f);

            result.Advance(ResultPanel.LetteringSeconds);
            Assert.AreEqual(1f, result.TitleRect.localScale.x, 1e-4f, "stays at its size");
            Assert.AreEqual(word, result.Title.text);

            // The same helper the cut-in's shout uses: Bangers, slanted, with an outline (card 76 loads the real fonts).
            Assert.AreEqual("Bangers", result.Title.font.name.Split('-')[0]);
            Assert.AreEqual(FontStyle.Italic, result.Title.fontStyle);
            Assert.IsNotNull(result.Title.GetComponent<Outline>());
        }

        [Test]
        public void ThePanel_ComesAfterAboutOneAndAHalfSeconds_NotBefore()
        {
            View.ShowEnd(Outcome.Won, 40, 2, 5, () => { });
            var result = View.Result;
            Assert.IsFalse(result.PanelShown, "only the word at first");
            Assert.AreEqual(1.5f, ResultPanel.LetteringSeconds, "17.8: about 1.5 s");
            result.Advance(ResultPanel.LetteringSeconds - 0.01f);
            Assert.IsFalse(result.PanelShown);
            result.Advance(0.02f);
            Assert.IsTrue(result.PanelShown);
            Assert.IsTrue(result.PlayAgain.gameObject.activeInHierarchy);
        }

        // ---- the line: N turns as the report counts them, M of 5 standing (R34) -------------------------------------------

        [Test]
        public void TheLine_CountsYourStandingHeroes_AndAllFiveFallenIsZeroOfFive_OnADefeat()
        {
            var fight = AtP0();
            fight.Players[1].KnockedOut = true;
            fight.Players[3].KnockedOut = true;
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            Assert.AreEqual("0", View.Result.Numbers[0].text);
            Assert.AreEqual("TURNS", View.Result.Units[0].text);
            Assert.AreEqual("3", View.Result.Numbers[1].text, "the enemy's fallen do not count");
            Assert.AreEqual("OF 5", View.Result.Units[1].text);

            foreach (var hero in fight.Players) hero.KnockedOut = true;
            Decide(fight, Outcome.Lost);
            screen.ShowResult();
            Assert.AreEqual("DEFEAT", View.Result.Title.text);
            Assert.AreEqual("0", View.Result.Numbers[1].text);
        }

        // ---- card 76: the passed B34 / card-70 look -------------------------------------------------------------------------

        [Test]
        public void Victory_ShowsTheThreePlaceholderRewardsFromTuning_Defeat_ShowsNone_AndSitsLower()
        {
            var fight = AtP0();
            screen.Data = Real();
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            var result = View.Result;
            Assert.IsTrue(result.RewardsRow.gameObject.activeSelf);
            CollectionAssert.AreEqual(new[] { "x250", "x10", "x5" }, result.Rewards.Select(r => r.amount.text).ToArray(), "tuning.json's reward_*");
            Assert.AreEqual(ResultPanel.VictoryHeight, result.BoxRect.sizeDelta.y);
            var top = result.BoxRect.anchoredPosition.y;

            Decide(fight, Outcome.Lost);
            screen.ShowResult();
            Assert.IsFalse(result.RewardsRow.gameObject.activeSelf, "no rewards on a defeat");
            Assert.AreEqual(0, result.Rewards.Count);
            Assert.AreEqual(ResultPanel.DefeatHeight, result.BoxRect.sizeDelta.y);
            Assert.AreEqual(top - ResultPanel.DefeatDrop, result.BoxRect.anchoredPosition.y, 0.01f, "centred in the same space");
        }

        [Test]
        public void TheFacesRow_IsYourFiveInTeamOrder_FallenGreyed()
        {
            var fight = AtP0();
            fight.Players[2].KnockedOut = true;
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            var faces = View.Result.Faces;
            Assert.AreEqual(5, faces.Count);
            for (int i = 0; i < 5; i++)
            {
                var fallen = i == 2;
                Assert.AreEqual(fallen ? ResultPanel.FallenFace : Color.white, faces[i].face.color, $"face {i}");
                if (fallen) Assert.AreEqual(1f, faces[i].face.material.GetFloat("_Desat"), $"face {i} greyed, not only darkened (B82)");
            }
        }

        [Test]
        public void EveryTextFitsItsBox_AndEveryPieceStaysInThePanel_AndThePanelOnScreen([Values(1920, 2340)] int width)
        {
            var fight = AtP0();
            screen.Data = Real();
            foreach (var outcome in new[] { Outcome.Won, Outcome.Lost })
            {
                Decide(fight, outcome);
                screen.ShowResult();
                var r = View.Result;
                r.Advance(ResultPanel.LetteringSeconds);
                var box = r.BoxRect;
                Assert.GreaterOrEqual(-box.anchoredPosition.y + box.sizeDelta.y, 0);
                Assert.LessOrEqual(-box.anchoredPosition.y + box.sizeDelta.y, 1080 - 24, $"{outcome}: panel bottom on screen");
                Assert.LessOrEqual(box.sizeDelta.x, width, "panel inside the width");
                for (int i = 0; i < 2; i++)
                {
                    var room = r.Wells[i].sizeDelta.x - 24;
                    Assert.LessOrEqual(r.WellLabels[i].preferredWidth, room, $"{r.WellLabels[i].text} fits its well");
                    Assert.LessOrEqual(r.Numbers[i].preferredWidth + 14 + r.Units[i].preferredWidth, room, "number and unit fit");
                }
                Assert.LessOrEqual(r.PlayAgainText.preferredWidth, ResultPanel.ButtonWidth - 32, "PLAY AGAIN fits");
                foreach (var (tile, _, amount) in r.Rewards)
                    Assert.LessOrEqual(amount.preferredWidth, ResultPanel.Tile - 20, amount.text + " fits its tile");
                var ringOut = ResultPanel.Face * 156 / 144f - ResultPanel.Face;   // the ring art reaches 4 px past the face's box
                var facesRow = 5 * ResultPanel.Face + 4 * ResultPanel.FaceGap + ringOut;
                Assert.LessOrEqual(facesRow, r.FacesWell.sizeDelta.x - 4, "faces and rings inside their well");
                var rewardsRow = 3 * ResultPanel.Tile + 2 * ResultPanel.TileGap;
                Assert.LessOrEqual(rewardsRow, ResultPanel.PanelWidth - 2 * ResultPanel.Margin, "rewards inside the panel");
            }
        }

        // Card 70 / B73 / B75: on the result only standing heroes show, each clear of the panel's rim and inside the screen.
        [Test]
        public void TheField_ShowsOnlyStandingHeroes_ClearOfThePanel_AndOnScreen([Values(1920, 2340)] int width)
        {
            var canvas = (RectTransform)View.SafeArea.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(width, 1080);
            var fight = AtP0();
            fight.Enemies[0].KnockedOut = true;
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            Assert.IsFalse(View.Figures[fight.Enemies[0]].Root.gameObject.activeSelf, "the fallen go");
            foreach (var pair in View.Figures)
            {
                if (pair.Key.KnockedOut) continue;
                var f = pair.Value;
                var x = Mathf.Abs(f.Root.anchoredPosition.x);
                var w = BattleView.ResultHalfWidth * f.Height * f.Root.localScale.x;
                Assert.GreaterOrEqual(x - w, ResultPanel.PanelWidth / 2 + BattleView.ResultRimClear - 0.01f, pair.Key.Hero.Name + ": clear of the panel");
                Assert.LessOrEqual(x + w, width / 2f - BattleView.ResultEdgeClear + 0.01f, pair.Key.Hero.Name + ": on screen");
                Assert.AreEqual(f.Rest.y, f.Root.anchoredPosition.y, 0.01f, "feet stay on their row");
            }
        }

        [Test]
        public void TheTurnCount_IsTheReportsCount_OverWholeFights([Values(1, 2, 3, 4)] int seed)
        {
            var data = Real();
            var counted = 0;
            var played = Play(data, data.Teams["greek_strike"], data.Teams["enemy_crew"], seed,
                              after: (_, batch) => counted += BattleScreen.TurnsIn(batch));
            Assert.Greater(played.Turns, 10, "set-up: a real fight");
            Assert.AreEqual(played.Turns, counted, "what the screen adds up is what the report counts, a skipped turn included");
        }

        // ---- what is cleared behind the panel -------------------------------------------------------------------------

        [Test]
        public void TheTurnBarIsEmpty_NobodyIsActing_AndTheButtonsAreAway_UnderThePanel()
        {
            var fight = AtP0();
            View.ShowBar(fight.PredictTurns(8));
            View.ShowActing(fight.Acting);
            Assert.Greater(View.Bar.Count, 0, "set-up: a bar is showing");
            Assert.IsTrue(View.ButtonsShown, "set-up: your hero is choosing");

            Decide(fight, Outcome.Won);
            screen.ShowResult();

            Assert.AreEqual(0, View.Bar.Count, "the bar is empty");
            Assert.AreEqual(0, View.BarRow.childCount, "and nothing of it is left to see");
            Assert.IsFalse(View.BottomBand.gameObject.activeSelf, "no rail");
            Assert.IsFalse(View.ButtonsShown);
            Assert.IsFalse(View.ButtonsTakeTaps);
        }

        // ---- taps ---------------------------------------------------------------------------------------------------

        // Bug B2 (owner's S24 screenshot): with a camera-hole cutout the shade still darkens the whole screen, while the
        // word, the panel and Play again stay inside the safe area.
        [Test]
        public void TheShade_CoversTheWholeScreen_WhenTheSafeAreaIsSmaller()
        {
            // a 2340 x 1080 phone with a 100 px camera-hole band on the left and 40 px on the right
            View.FitSafeArea(new Rect(100, 0, 2340 - 100 - 40, 1080), new Vector2(2340, 1080));
            var fight = AtP0();
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            Canvas.ForceUpdateCanvases();
            Vector3[] Corners(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return c; }
            var screenCorners = Corners((RectTransform)View.Canvas.transform);
            var shade = Corners(View.Result.Shade.rectTransform);
            for (int i = 0; i < 4; i++)
                Assert.That(Vector3.Distance(screenCorners[i], shade[i]), Is.LessThan(0.01f), $"shade corner {i} on the screen's corner");
            var safe = Corners(View.SafeArea);
            Assert.Greater(safe[0].x, screenCorners[0].x + 1, "set-up: the safe area really is smaller");
            Assert.IsTrue(View.Result.Box.transform.IsChildOf(View.SafeArea), "the panel stays in the safe area");
            Assert.IsTrue(View.Result.PlayAgainRect.IsChildOf(View.SafeArea), "and so does Play again");
            Assert.AreEqual(0, View.Result.Shade.transform.GetSiblingIndex(), "the shade is drawn under the word and the panel");
        }

        // Bug B25 (owner's S24 2026-12-09): every full-screen shade covers the camera-hole band too, not only the result's.
        void FakeCutout() => View.FitSafeArea(new Rect(100, 0, 2340 - 100 - 40, 1080), new Vector2(2340, 1080));

        void AssertCoversScreen(Graphic shade, string what)
        {
            Canvas.ForceUpdateCanvases();
            Vector3[] Corners(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return c; }
            var screenCorners = Corners((RectTransform)View.Canvas.transform);
            var got = Corners(shade.rectTransform);
            for (int i = 0; i < 4; i++)
                Assert.That(Vector3.Distance(screenCorners[i], got[i]), Is.LessThan(0.01f), $"{what}: shade corner {i} on the screen's corner");
            Assert.Greater(Corners(View.SafeArea)[0].x, screenCorners[0].x + 1, "set-up: the safe area really is smaller");
        }

        [Test]
        public void TheHeroCardShade_CoversTheWholeScreen_WhenTheSafeAreaIsSmaller()
        {
            FakeCutout();
            var fight = AtP0();
            View.ShowCard(HeroCard.Of(fight.Data, fight.Players[0], true));
            AssertCoversScreen(View.Card.Dim, "hero card");
            Assert.IsTrue(View.Card.Root.transform.IsChildOf(View.SafeArea), "the card itself stays in the safe area");
        }

        [Test]
        public void TheSettingsShade_CoversTheWholeScreen_WhenTheSafeAreaIsSmaller()
        {
            FakeCutout();
            View.Settings.Show(CutInSetting.AlwaysFull, 70, 100);
            AssertCoversScreen(View.Settings.Shade, "settings");
        }

        [Test]
        public void TheCutInDim_CoversTheWholeScreen_WhenTheSafeAreaIsSmaller()
        {
            FakeCutout();
            var fight = AtP0();
            var who = fight.Players[0];
            var (background, glow) = BattleScreen.Colours(fight.Data, who.Hero);
            var cutIn = CutIn.Show(View.Canvas.transform, who, CutInVersion.Full, background, glow, null, null);
            AssertCoversScreen(cutIn.Dim, "cut-in");
        }

        [Test]
        public void OnlyPlayAgainIsPressable_TheRestOfTheScreenTakesTheTapAndDoesNothing()
        {
            var fight = AtP0();
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            var result = View.Result;

            Assert.IsNull(result.GetComponent<UnityEngine.UI.Button>(), "no tap-anywhere box");
            Assert.IsTrue(result.Shade.raycastTarget, "the shade takes the taps");
            var root = (RectTransform)result.transform;
            Assert.AreEqual(Vector2.zero, root.anchorMin);
            Assert.AreEqual(Vector2.one, root.anchorMax, "the word and the panel in the whole safe area");
            var presses = result.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            Assert.AreEqual(1, presses.Length, "one button");
            Assert.AreSame(result.PlayAgain, presses[0]);
            Assert.IsFalse(result.PanelShown, "and until the panel is up it can't be pressed either");

            screen.PlayAgain();   // (the button's own onClick calls this; here nothing presses it)
            screen.ShowResult();
            Assert.IsFalse(screen.PlayAgainPressed, "a new result starts with no press");
        }

        [Test]
        public void PlayAgain_IsAtLeast144Px_ItsTextAtLeast40_AndInsideThePanel_AndPressingItAsksForANewFight()
        {
            var fight = AtP0();
            Decide(fight, Outcome.Lost);
            screen.ShowResult();
            var result = View.Result;
            Assert.GreaterOrEqual(result.PlayAgainRect.sizeDelta.x, 144f);
            Assert.GreaterOrEqual(result.PlayAgainRect.sizeDelta.y, 144f);
            Assert.GreaterOrEqual(ResultPanel.MinPress, 144f);
            Assert.GreaterOrEqual(result.PlayAgainText.fontSize, 40);
            Assert.AreEqual("PLAY AGAIN", result.PlayAgainText.text);

            var box = ((RectTransform)result.Box.transform).sizeDelta;
            var press = result.PlayAgainRect;
            Assert.LessOrEqual(press.sizeDelta.x, box.x);
            Assert.LessOrEqual(press.anchoredPosition.y + press.sizeDelta.y, box.y - ResultPanel.Margin - ResultPanel.WellHeight - ResultPanel.RowGap - ResultPanel.FacesHeight, "under the faces row");

            Assert.IsFalse(screen.PlayAgainPressed);
            result.PlayAgain.onClick.Invoke();
            Assert.IsTrue(screen.PlayAgainPressed, "the loop will start a new fight");
        }

        [Test]
        public void TheResultSitsUnderTheGearAndThePanel_APlainChildOfTheSafeArea_AndLast()
        {
            var fight = AtP0();
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            var result = View.Result;

            Assert.IsNull(result.GetComponent<Canvas>(), "no sorting of its own");
            Assert.AreSame(View.SafeArea, result.transform.parent);
            Assert.AreEqual(View.SafeArea.childCount - 1, result.transform.GetSiblingIndex(), "the last box in the safe area, over the card");
            Assert.IsTrue(View.Settings.Gear.GetComponent<Canvas>().overrideSorting, "the gear has its own, so it stays above");
            Assert.IsTrue(View.Settings.Panel.GetComponent<Canvas>().overrideSorting);
        }

        [Test]
        public void QuitFight_WhileTheResultShows_TakesTheResultAway()
        {
            var fight = AtP0();
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            Assert.IsTrue(View.End.activeSelf, "set-up");

            screen.QuitFight();

            Assert.IsFalse(View.End.activeSelf);
        }

        // ---- the gear on the result screen (R43 g) ------------------------------------------------------------------------

        [Test]
        public void TheGearsPanel_MidFight_TheCrossAndQuit_OverTheResult_OneWideClose_BackToTheResult()   // 02 GDD 17.16
        {
            var fight = AtP0();
            try
            {
                screen.OpenSettings();
                Assert.IsTrue(View.Settings.PausedNote.gameObject.activeSelf, "mid-fight: paused");
                Assert.AreEqual(SettingsPanel.PausedWords, View.Settings.PausedNote.text);
                screen.Resume();

                foreach (var outcome in new[] { Outcome.Won, Outcome.Lost })
                {
                    Decide(fight, outcome);
                    screen.ShowResult();
                    foreach (var close in new[] { View.Settings.WideClose, View.Settings.CloseButton })
                    {
                        screen.OpenSettings();
                        Assert.IsTrue(View.Settings.IsOpen);
                        Assert.AreEqual(SettingsPanel.TeamSelectHeight, View.Settings.Box.sizeDelta.y);
                        Assert.IsFalse(View.Settings.PausedNote.gameObject.activeSelf, "the fight is over: no \"paused\" line");
                        Assert.IsFalse(View.Settings.QuitButton.gameObject.activeSelf, "nor a fight to quit");
                        Assert.AreEqual("CLOSE", View.Settings.WideCloseText.text);
                        Assert.Greater(((RectTransform)View.Settings.WideClose.transform).sizeDelta.x, 1000, "the one wide button");
                        close.onClick.Invoke();
                        Assert.IsFalse(View.Settings.IsOpen);
                        Assert.IsTrue(View.End.activeSelf, "back on the result");
                    }
                }

                View.Result.Hide();      // a new fight starts: the line is back
                screen.OpenSettings();
                Assert.IsTrue(View.Settings.PausedNote.gameObject.activeSelf, "a new fight: paused again");
                Assert.IsTrue(View.Settings.QuitButton.gameObject.activeSelf);
                Assert.IsFalse(View.Settings.WideClose.gameObject.activeSelf);
            }
            finally { screen.Resume(); }
        }
    }
}

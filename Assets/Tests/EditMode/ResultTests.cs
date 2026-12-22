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
            screen.uiArt = BattleSceneBuilder.UiArt();
            screen.BuildView();
        }

        [TearDown]
        public void Destroy()
        {
            Object.DestroyImmediate(root);
            BattleView.SetUiArt(null);
        }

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

        [TestCase(Outcome.Won, "ink_victory")]
        [TestCase(Outcome.Lost, "ink_defeat")]
        public void TheWord_SlamsInFromBigAndFaint_LandsInAQuarterSecond_AndStays(Outcome outcome, string word)
        {
            var result = View.Result;
            result.Hide();
            View.ShowEnd(outcome, 40, 2, 5, () => { });

            Assert.AreEqual(word, result.Title.sprite.name, "the painted word");
            Assert.Greater(result.Title.rectTransform.localScale.x, 2.5f, "starts big");
            Assert.Less(result.Title.color.a, 0.1f, "and faint");

            result.Advance(ResultPanel.SlamSeconds / 2);
            Assert.Less(result.Title.rectTransform.localScale.x, ResultPanel.SlamStartScale);
            Assert.Greater(result.Title.rectTransform.localScale.x, 1f);

            result.Advance(ResultPanel.SlamSeconds);
            Assert.AreEqual(1f, result.Title.rectTransform.localScale.x, 1e-4f, "landed");
            Assert.AreEqual(1f, result.Title.color.a, 1e-4f);

            result.Advance(ResultPanel.LetteringSeconds);
            Assert.AreEqual(1f, result.Title.rectTransform.localScale.x, 1e-4f, "stays at its size");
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
            Assert.IsFalse(View.Result.Won);
            Assert.AreEqual("0", View.Result.Numbers[1].text);
        }

        // ---- card 76: the inked look (01 Vision *Ink look*, step 3) -------------------------------------------------------------------------

        [Test]
        public void Victory_ShowsTheThreePlaceholderRewardsFromTuning_Defeat_ShowsNone_AndSitsLower()
        {
            var fight = AtP0();
            screen.Data = Real();
            Decide(fight, Outcome.Won);
            screen.ShowResult();
            var result = View.Result;
            CollectionAssert.AreEqual(new[] { "x250", "x10", "x5" }, result.Rewards.Select(r => r.amount.text).ToArray(), "tuning.json's reward_*");
            Assert.AreEqual(ResultPanel.RewardsHeight, result.BoxRect.sizeDelta.y);
            Assert.AreEqual(-ResultPanel.RewardsTop, result.BoxRect.anchoredPosition.y);
            Assert.IsTrue(result.Rewards.All(t => t.icon.sprite != null), "each with its inked icon");

            Decide(fight, Outcome.Lost);
            screen.ShowResult();
            Assert.AreEqual(0, result.Rewards.Count, "no rewards on a defeat");
            Assert.AreEqual(ResultPanel.PlainHeight, result.BoxRect.sizeDelta.y);
            Assert.AreEqual(-ResultPanel.PlainTop, result.BoxRect.anchoredPosition.y);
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
                Assert.AreEqual(fallen, faces[i].ring.color == ResultPanel.FallenRing, $"ring {i}");
                if (fallen) Assert.AreEqual(1f, faces[i].face.material.GetFloat("_Desat"), $"face {i} greyed, not only darkened (B82)");
            }
        }

        // Every text in its room, every piece in the panel, and word, panel and hero on screen, clear of the gear and of each other.
        [Test]
        public void EverythingFits_OnBothWidths_WithAndWithoutTheBigHero([Values(1920, 2340)] int width, [Values("thordis", "nobody")] string leader, [Values] bool won)
        {
            var fight = AtP0();
            screen.Data = Real();
            screen.PlayerLeaderId = screen.EnemyLeaderId = leader;
            View.FitSafeArea(new Rect(0, 0, width, 1080), new Vector2(width, 1080));
            View.Canvas.renderMode = RenderMode.WorldSpace;   // else Unity sets the size back to its own window, and 2340 is never tested
            ((RectTransform)View.Canvas.transform).sizeDelta = new Vector2(width, 1080);
            Canvas.ForceUpdateCanvases();
            Decide(fight, won ? Outcome.Won : Outcome.Lost);
            screen.ShowResult();
            var r = View.Result;
            r.Advance(ResultPanel.LetteringSeconds);
            Canvas.ForceUpdateCanvases();
            Rect Area(RectTransform t)
            {
                var c = new Vector3[4];
                t.GetWorldCorners(c);
                Vector2 low = r.transform.InverseTransformPoint(c[0]), high = r.transform.InverseTransformPoint(c[2]);
                return Rect.MinMaxRect(low.x + width / 2f, low.y + 540, high.x + width / 2f, high.y + 540);
            }
            bool In(Rect a, Rect b) => a.xMin >= b.xMin - 0.5f && a.xMax <= b.xMax + 0.5f && a.yMin >= b.yMin - 0.5f && a.yMax <= b.yMax + 0.5f;
            var all = new Rect(0, 0, width, 1080);
            Rect panel = Area(r.BoxRect), word = Area(r.Title.rectTransform);
            Assert.IsTrue(In(panel, all), $"panel {panel}");
            Assert.IsTrue(In(word, all), $"word {word}");
            Assert.LessOrEqual(word.xMax, width - ResultPanel.GearSide, "the word is clear of the gear");
            Assert.IsFalse(word.Overlaps(panel), "and of the panel");
            Assert.AreEqual(leader == "thordis", r.Hero.gameObject.activeSelf);
            Assert.AreEqual(leader == "thordis", r.Paint.gameObject.activeSelf);
            if (leader == "thordis")
            {
                var hero = Area(r.Hero.rectTransform);
                Assert.IsTrue(In(hero, all), $"hero {hero}");
                Assert.IsTrue(won ? hero.xMax <= panel.xMin + 0.5f : hero.xMin >= panel.xMax - 0.5f, "beside the panel");
                Assert.IsTrue(View.Figures.Values.All(f => !f.Root.gameObject.activeSelf), "the little ones are away");
            }
            else
            {
                var shift = (width == 1920 ? 140 : 200) * (won ? 1 : -1);   // away from the winners (B136), the word with it
                Assert.AreEqual(width / 2f + shift, panel.center.x, 0.5f, "beside the winners");
                Assert.AreEqual(panel.center.x, word.center.x, 0.5f, "the word over the panel");
            }

            for (int i = 0; i < 2; i++)
            {
                Assert.LessOrEqual(r.StatLabels[i].preferredWidth, 290, $"{r.StatLabels[i].text} on its side of the line");
                Assert.LessOrEqual(r.Numbers[i].preferredWidth + 12 + r.Units[i].preferredWidth, 290, "number and unit");
            }
            Assert.IsTrue(r.Faces.All(f => In(Area(f.ring.rectTransform), panel)), "faces");
            Assert.AreEqual(won ? 3 : 0, r.Rewards.Count);
            var button = Area(r.PlayAgainRect);
            foreach (var (tile, icon, amount) in r.Rewards)
            {
                Assert.IsTrue(In(Area(tile), panel), "tile");
                Assert.IsFalse(Area(tile).Overlaps(button), "tile over the button");
                Assert.IsTrue(In(Area(icon.rectTransform), Area(tile)), "icon");
                Assert.LessOrEqual(amount.preferredWidth, ResultPanel.TileWidth - 16, amount.text);
            }
            Assert.IsTrue(In(button, panel), "button");
            Assert.IsTrue(r.Faces.All(f => !Area(f.ring.rectTransform).Overlaps(button)), "faces over the button");
            Assert.LessOrEqual(r.PlayAgainText.preferredWidth, ResultPanel.ButtonWidth - 120, "PLAY AGAIN");
        }

        // The paint reaches the screen's edge past a camera hole.
        [Test]
        public void ThePaint_ReachesTheScreensEdge_PastACameraHole([Values] bool won)
        {
            FakeCutout();
            var fight = AtP0();
            screen.PlayerLeaderId = screen.EnemyLeaderId = "thordis";
            Decide(fight, won ? Outcome.Won : Outcome.Lost);
            screen.ShowResult();
            Vector3[] paint = new Vector3[4], all = new Vector3[4];
            View.Result.Paint.rectTransform.GetWorldCorners(paint);
            ((RectTransform)View.Canvas.transform).GetWorldCorners(all);
            Assert.IsTrue(won ? paint[0].x <= all[0].x : paint[2].x >= all[2].x);
        }

        // Card 70 / B73 / B75: on the result only standing heroes show, each clear of the panel's rim and inside the screen.
        [Test]
        public void TheField_ShowsOnlyStandingHeroes_ClearOfThePanel_InTheMiddleOfTheirRoom([Values(1920, 2340)] int width, [Values] bool won)
        {
            var canvas = (RectTransform)View.SafeArea.GetComponentInParent<Canvas>().transform;
            canvas.sizeDelta = new Vector2(width, 1080);
            var fight = AtP0();
            foreach (var h in won ? fight.Enemies : fight.Players) h.KnockedOut = true;
            Decide(fight, won ? Outcome.Won : Outcome.Lost);
            screen.ShowResult();
            Assert.IsTrue(View.Figures.All(p => p.Value.Root.gameObject.activeSelf != p.Key.KnockedOut), "the fallen go");
            var sign = won ? -1 : 1;
            float inner = ResultPanel.PanelWidth / 2 - Mathf.Abs(ResultPanel.PanelX(won, width / 2f)) + BattleView.ResultRimClear, outer = width / 2f - BattleView.ResultEdgeClear;
            float near = 9999, far = -9999;
            foreach (var pair in View.Figures)
            {
                if (pair.Key.KnockedOut) continue;
                var f = pair.Value;
                var x = sign * f.Root.anchoredPosition.x;
                var w = BattleView.ResultHalfWidth * f.Height * f.Root.localScale.x;
                near = Mathf.Min(near, x - w);
                far = Mathf.Max(far, x + w);
                Assert.AreEqual(f.Rest.y, f.Root.anchoredPosition.y, 0.01f, "feet stay on their row");
            }
            Assert.GreaterOrEqual(near, inner - 0.1f, "clear of the panel");
            Assert.LessOrEqual(far, outer + 0.1f, "on screen");
            Assert.AreEqual(inner + outer, near + far, 0.5f, "in the middle of the room beside the panel");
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
            AssertCoversScreen(View.Card.Shade, "hero card");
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
            Assert.GreaterOrEqual(result.PlayAgainText.fontSize, 40);
            Assert.AreEqual("PLAY AGAIN", result.PlayAgainText.text);

            var box = ((RectTransform)result.Box.transform).sizeDelta;
            var press = result.PlayAgainRect;
            Assert.LessOrEqual(press.sizeDelta.x, box.x);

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

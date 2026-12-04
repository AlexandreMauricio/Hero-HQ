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
    // Hero-card fast lane (OWNER 2026-11-20, 02 GDD 17.1.1; 03 Architecture 8.10): every hero's portrait crop (D1c) in the card,
    // the turn bar and the acting corner, each inside its mask, and the Leader skill row on every hero's card. Team select's faces are tested in
    // TeamSelectViewTests. Built in EditMode under a throwaway object; nothing here has been looked at on a screen.
    public class HeroFaceTests
    {
        GameObject root;
        BattleScreen screen;
        BattleView View => screen.View;

        [SetUp]
        public void BuildScreen()
        {
            root = new GameObject("HeroFaceTests");
            screen = root.AddComponent<BattleScreen>();
            screen.cutInArt = BattleSceneBuilder.CutInArt();
            screen.portraitArt = BattleSceneBuilder.PortraitArt();
            screen.BuildView();
        }

        [TearDown]
        public void DestroyScreen() => Object.DestroyImmediate(root);

        static GameData real;
        static GameData Real()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));
        }

        static Fight RealFight() => Fight.Create(Real(), Real().Teams["greek_strike"], Real().Teams["enemy_crew"], 1);

        static Fighter Kal(Fight f) => f.Players.Concat(f.Enemies).First(h => h.Hero.Id == "kal");
        static Fighter NotKal(Fight f) => f.Players.Concat(f.Enemies).First(h => h.Hero.Id != "kal");

        // ---- the crop: one place, the eight portraits (D1c) --------------------------------------------------------------

        [Test]
        public void TheCropBoxes_FitEveryPortrait_AreSquareAndTheCardsShape()
        {
            Assert.AreEqual(8, screen.portraitArt.Length);
            foreach (var picture in screen.portraitArt)
            {
                Assert.AreEqual(HeroFace.PictureWidth, picture.rect.width, picture.name);
                Assert.AreEqual(HeroFace.PictureHeight, picture.rect.height, picture.name);
            }
            var whole = new RectInt(0, 0, HeroFace.PictureWidth, HeroFace.PictureHeight);
            foreach (var shape in new[] { HeroFace.Shape.Square, HeroFace.Shape.Tall, HeroFace.Shape.Roster })
            {
                var box = HeroFace.Boxes.Of(shape);
                Assert.IsTrue(whole.Contains(box.min) && box.xMax <= whole.xMax && box.yMax <= whole.yMax, $"{shape} inside the picture");
            }
            Assert.AreEqual(HeroFace.Boxes.Square.width, HeroFace.Boxes.Square.height);
            var tall = HeroFace.Boxes.Tall;
            Assert.AreEqual((HeroCardView.PortraitWidth - 16) / (HeroCardView.HeaderHeight - 16), (float)tall.width / tall.height, 0.01f,
                            "the card's portrait slot shape, inside its 8 px frame");
        }

        [Test]
        public void EveryHero_HasAFace_CutFromTheirPortrait_AndKeptOnce()
        {
            Assert.AreEqual(8, Real().Heroes.Count);
            foreach (var hero in Real().Heroes.Values)
            {
                var picture = screen.portraitArt.Single(p => p.name == hero.Id);
                foreach (var shape in new[] { HeroFace.Shape.Square, HeroFace.Shape.Tall, HeroFace.Shape.Roster })
                {
                    var face = screen.FaceOf(hero, shape);
                    Assert.IsNotNull(face, $"{hero.Id} {shape}");
                    Assert.AreSame(picture.texture, face.texture, hero.Id);
                    var box = HeroFace.Boxes.Of(shape);
                    Assert.AreEqual(box.width, face.rect.width);
                    Assert.AreEqual(box.height, face.rect.height);
                    Assert.AreEqual(HeroFace.PictureHeight - box.y - box.height, face.rect.y, "Unity counts from the bottom left");
                    Assert.AreSame(face, screen.FaceOf(hero, shape), "cut once");
                }
            }
        }

        [Test]
        public void WithoutThePortraits_EveryHeroKeepsTheirLetters()
        {
            screen.portraitArt = null;
            foreach (var hero in Real().Heroes.Values) Assert.IsNull(screen.FaceOf(hero, HeroFace.Shape.Square), hero.Id);
        }

        // ---- where faces are drawn, each inside its mask (the inset rule) -----------------------------------------------

        [Test]
        public void EveryCard_ShowsItsHerosTallCrop_InsideTheMask()
        {
            var fight = RealFight();
            foreach (var who in fight.Players.Concat(fight.Enemies))
            {
                View.ShowCard(HeroCard.Of(Real(), who, false));
                Assert.IsTrue(View.Card.PortraitFace.gameObject.activeSelf, who.Hero.Id);
                Assert.AreSame(screen.FaceOf(who.Hero, HeroFace.Shape.Tall), View.Card.PortraitFace.sprite);
                Assert.IsFalse(View.Card.PortraitLetters.gameObject.activeSelf);
                Assert.IsNotNull(View.Card.SideBadge, "the side badge stays");
                Canvas.ForceUpdateCanvases();
                PortraitArtTests.AssertInsideItsMask(View.Card.PortraitFace.rectTransform, who.Hero.Id);
            }
        }

        [Test]
        public void ThePortraitFace_TakesNoTaps()
        {
            View.ShowCard(HeroCard.Of(Real(), Kal(RealFight()), false));
            Assert.IsFalse(View.Card.PortraitFace.raycastTarget);
        }

        [Test]
        public void TheTurnBar_ShowsEveryHerosFace_InsideTheMask()
        {
            var fight = RealFight();
            View.ShowFight(fight, fight.Data.Board);
            View.ShowBar(fight.PredictTurns(12));
            Canvas.ForceUpdateCanvases();
            foreach (var entry in View.Bar)
            {
                Assert.IsNotNull(entry.Face, entry.Who.Hero.Id);
                Assert.AreSame(screen.FaceOf(entry.Who.Hero, HeroFace.Shape.Square), entry.Face.sprite);
                PortraitArtTests.AssertInsideItsMask(entry.Face.rectTransform, entry.Who.Hero.Id);
            }
        }

        [Test]
        public void TheCorner_ShowsTheActingHerosFace_InsideTheMask()
        {
            var fight = RealFight();
            View.ShowFight(fight, fight.Data.Board);
            foreach (var who in new[] { Kal(fight), NotKal(fight) })
            {
                View.ShowActing(who);
                Assert.IsTrue(View.CornerFace.gameObject.activeSelf, who.Hero.Id);
                Assert.AreSame(screen.FaceOf(who.Hero, HeroFace.Shape.Square), View.CornerFace.sprite);
                Assert.IsFalse(View.CornerInitials.gameObject.activeSelf);
                Canvas.ForceUpdateCanvases();
                PortraitArtTests.AssertInsideItsMask(View.CornerFace.rectTransform, who.Hero.Id);
            }
        }

        // ---- the Leader skill row on every card ------------------------------------------------------------------------

        [Test]
        public void EveryHeroesCard_HasTheLeaderSkillRow_LeaderOrNot_AndTheLabelSaysWhenTheyDontLead()
        {
            var fight = RealFight();
            foreach (var who in fight.Players.Concat(fight.Enemies))
            {
                var leading = HeroCard.Of(Real(), who, true);
                var following = HeroCard.Of(Real(), who, false);
                Assert.AreEqual(5, leading.Lines.Count, who.Hero.Name);
                Assert.AreEqual(5, following.Lines.Count, who.Hero.Name);
                Assert.AreEqual("Leader skill", leading.Lines.Last().Label);
                Assert.AreEqual(HeroCard.LeaderLabelWhenNot, following.Lines.Last().Label);
                Assert.AreEqual("Leader skill (when leading)", HeroCard.LeaderLabelWhenNot);
                Assert.AreEqual(SkillText.LeaderSentence(who.Hero.Leader), following.Lines.Last().Text, "the same sentence the leader's row says");
                Assert.AreEqual(leading.Lines.Last().Text, following.Lines.Last().Text);
                Assert.IsFalse(following.IsLeader, "the LEADER tag still marks only the one who leads");
            }
        }

        [Test]
        public void TheCardView_DrawsFiveRows_ForALeaderAndForAHeroWhoIsNot()
        {
            var fight = RealFight();
            foreach (var leader in new[] { true, false })
            {
                View.ShowCard(HeroCard.Of(Real(), fight.Players[0], leader));
                Assert.AreEqual(5, View.Card.Rows.Count, "leader " + leader);
                Assert.AreEqual(leader, View.Card.LeaderTag.activeSelf);
                Assert.AreEqual(leader ? "Leader skill" : HeroCard.LeaderLabelWhenNot, View.Card.Rows.Last().Label.text);
                foreach (var row in View.Card.Rows)
                    Assert.IsTrue(row.Label.rectTransform.rect.height >= HeroCardView.HeightAt(row.Label, row.Label.fontSize) - 0.5f,
                                  row.Label.text + ": the label's lines fit their row");
            }
        }
    }
}

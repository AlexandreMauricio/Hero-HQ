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
    // Hero-card fast lane (OWNER 2026-11-20, 02 GDD 17.1.1; 03 Architecture 8.10): Kal's face crop in the portraits (the card,
    // the turn bar, the acting corner), and the Leader skill row on every hero's card. Team select's faces are tested in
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

        // ---- the crop: one place, the cut-in drawing, no new art -------------------------------------------------------

        [Test]
        public void TheCropBoxes_FitTheCutInDrawing_AreSquareAndTheCardsShape()
        {
            var picture = screen.Art("kal");
            Assert.IsNotNull(picture, "Kal's cut-in drawing is the source: nothing new is drawn");
            Assert.AreEqual(HeroFace.PictureWidth, picture.rect.width, "the boxes were measured on this size: a re-import means measuring again");
            Assert.AreEqual(HeroFace.PictureHeight, picture.rect.height);

            var boxes = HeroFace.Boxes["kal"];
            var whole = new RectInt(0, 0, HeroFace.PictureWidth, HeroFace.PictureHeight);
            foreach (var shape in new[] { HeroFace.Shape.Square, HeroFace.Shape.Tall })
            {
                var box = boxes.Of(shape);
                Assert.IsTrue(whole.Contains(box.min) && whole.Contains(box.max - Vector2Int.one), shape + " is inside the picture");
            }
            Assert.AreEqual(boxes.Square.width, boxes.Square.height, "the square crop is square");
            var slot = new Vector2(HeroCardView.PortraitWidth - 16, HeroCardView.HeaderHeight - 16);   // inside the portrait's 8 px frame
            Assert.AreEqual(slot.x / slot.y, (float)boxes.Tall.width / boxes.Tall.height, 0.01f, "the tall crop has the portrait slot's shape: no stretching");
        }

        [Test]
        public void OnlyKalHasAFace_TheOtherSevenKeepTheirLetters()
        {
            Assert.AreEqual(8, Real().Heroes.Count);
            foreach (var hero in Real().Heroes.Values)
            {
                var square = screen.FaceOf(hero, HeroFace.Shape.Square);
                var tall = screen.FaceOf(hero, HeroFace.Shape.Tall);
                if (hero.Id != "kal")
                {
                    Assert.IsNull(square, hero.Id);
                    Assert.IsNull(tall, hero.Id);
                    continue;
                }
                var boxes = HeroFace.Boxes["kal"];
                Assert.AreSame(screen.Art("kal").texture, square.texture, "cut from the picture already imported");
                Assert.AreEqual(boxes.Square.width, square.rect.width);
                Assert.AreEqual(boxes.Square.height, square.rect.height);
                Assert.AreEqual(boxes.Tall.width, tall.rect.width);
                Assert.AreEqual(boxes.Tall.height, tall.rect.height);
                // counted from the top: Unity's texture origin is the bottom left
                Assert.AreEqual(HeroFace.PictureHeight - boxes.Square.y - boxes.Square.height, square.rect.y);
                Assert.AreSame(square, screen.FaceOf(hero, HeroFace.Shape.Square), "cut once and kept");
            }
        }

        [Test]
        public void WithoutTheCutInPictures_EveryHeroKeepsTheirLetters()
        {
            screen.cutInArt = null;
            foreach (var hero in Real().Heroes.Values) Assert.IsNull(screen.FaceOf(hero, HeroFace.Shape.Square), hero.Id);
        }

        // ---- the hero card's portrait ----------------------------------------------------------------------------------

        [Test]
        public void KalsCard_ShowsHisFaceInThePortrait_TheOthersShowLetters()
        {
            var fight = RealFight();
            View.ShowCard(HeroCard.Of(Real(), Kal(fight), false));
            Assert.IsTrue(View.Card.PortraitFace.gameObject.activeSelf, "Kal: a face");
            Assert.AreSame(screen.FaceOf(Real().Heroes["kal"], HeroFace.Shape.Tall), View.Card.PortraitFace.sprite, "the tall crop");
            Assert.IsFalse(View.Card.PortraitLetters.gameObject.activeSelf, "no letters over a face");
            Assert.IsNotNull(View.Card.SideBadge, "the side badge stays");

            View.ShowCard(HeroCard.Of(Real(), NotKal(fight), false));
            Assert.IsFalse(View.Card.PortraitFace.gameObject.activeSelf, "the next card, an other hero, is not left with Kal's face");
            Assert.IsTrue(View.Card.PortraitLetters.gameObject.activeSelf);
            Assert.AreEqual(BattleView.Initials(NotKal(fight).Hero.Name), View.Card.PortraitLetters.text);

            View.ShowCard(HeroCard.Of(Real(), Kal(fight), true));
            Assert.IsTrue(View.Card.PortraitFace.gameObject.activeSelf, "and Kal's face comes back");
        }

        [Test]
        public void ThePortraitFace_TakesNoTaps()
        {
            View.ShowCard(HeroCard.Of(Real(), Kal(RealFight()), false));
            Assert.IsFalse(View.Card.PortraitFace.raycastTarget, "the card shows only while held; taps pass through");
        }

        // ---- the turn bar and the acting corner ------------------------------------------------------------------------

        [Test]
        public void TheTurnBar_ShowsKalsFace_AndEveryoneElsesLetters()
        {
            var fight = RealFight();
            View.ShowFight(fight, fight.Data.Board);
            View.ShowBar(fight.PredictTurns(12));
            var kals = View.Bar.Where(e => e.Who.Hero.Id == "kal").ToList();
            Assert.IsNotEmpty(kals, "set-up: Kal is in the bar");
            foreach (var entry in View.Bar)
            {
                if (entry.Who.Hero.Id == "kal")
                {
                    Assert.IsNotNull(entry.Face, "Kal's entry has a face");
                    Assert.AreSame(screen.FaceOf(entry.Who.Hero, HeroFace.Shape.Square), entry.Face.sprite);
                    Assert.IsFalse(entry.Initials.gameObject.activeSelf, "no letters over it");
                }
                else
                {
                    Assert.IsNull(entry.Face, entry.Who.Hero.Id);
                    Assert.IsTrue(entry.Initials.gameObject.activeSelf);
                    Assert.AreEqual(BattleView.Initials(entry.Who.Hero.Name), entry.Initials.text);
                }
            }
        }

        [Test]
        public void TheCorner_ShowsKalsFaceWhenHeActs_AndLettersWhenAnotherDoes()
        {
            var fight = RealFight();
            View.ShowFight(fight, fight.Data.Board);
            View.ShowActing(Kal(fight));
            Assert.IsTrue(View.CornerFace.gameObject.activeSelf);
            Assert.AreSame(screen.FaceOf(Real().Heroes["kal"], HeroFace.Shape.Square), View.CornerFace.sprite);
            Assert.IsFalse(View.CornerInitials.gameObject.activeSelf);

            View.ShowActing(NotKal(fight));
            Assert.IsFalse(View.CornerFace.gameObject.activeSelf);
            Assert.IsTrue(View.CornerInitials.gameObject.activeSelf);
            Assert.AreEqual(BattleView.Initials(NotKal(fight).Hero.Name), View.CornerInitials.text);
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

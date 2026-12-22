using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Tests
{
    // Card 111: Thordis's drawn moves (01 Vision Battle animation, OWNER 2026-12-21), with the real pictures. Time is moved by hand.
    public class FigureMovesTests
    {
        GameObject root;
        BattleScreen screen;
        GameData data;
        Fight fight;

        [SetUp]
        public void Build()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                 Read("tuning.json"), Read("teams.json"), Read("board.json"));
            root = new GameObject("FigureMovesTests");
            screen = root.AddComponent<BattleScreen>();
            screen.figureArt = BattleSceneBuilder.FigureArt();
            screen.moveArt = BattleSceneBuilder.MoveArt();
            screen.figureShader = BattleSceneBuilder.FigureShader();
            screen.BuildView();
            fight = Fight.Create(data, data.Teams["outlaw_burn"], data.Teams["glass_crew"], 1);   // Thordis on F4 against Thordis on B5
            screen.View.ShowFight(fight, data.Board);
        }

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(root);

        HeroFigure Of(Side side, string id = "thordis") =>
            screen.View.Figures.Single(p => p.Key.Side == side && p.Key.Hero.Id == id).Value;

        static void Pass(float seconds, params HeroFigure[] figures)
        {
            for (var t = 0f; t < seconds; t += 0.01f)
                foreach (var f in figures)
                {
                    f.Motion.Advance(0.01f);
                    if (f.Moves != null && f.Moves.enabled) f.Moves.Advance(0.01f);
                    foreach (var part in new[] { f.Root, f.Ground, f.Marks, f.PlateRoot })
                        if (part.TryGetComponent<Mover>(out var m)) m.Advance(0.01f);
                }
        }

        static string Drawing(HeroFigure f) => f.Drawing.sprite.name;

        // The drawing's feet point from the figure's own.
        static Vector2 Out(HeroFigure f) => f.Drawing.rectTransform.anchoredPosition;

        [Test]
        public void EveryStepOfEveryMove_HasItsDrawing_ImportedAsTheFiguresAre()
        {
            var look = screen.FigureLook("thordis");
            var used = new[] { FigureMoves.WindUp, FigureMoves.Attack, FigureMoves.Throw, FigureMoves.ThrowShort, FigureMoves.Hit, FigureMoves.Dodge, FigureMoves.Fall, FigureMoves.Win }
                .SelectMany(m => m).Select(s => s.Drawing).Concat(new[] { "chain", "anchor", "ready_bend" }).Distinct().ToArray();
            foreach (var name in used) Assert.IsTrue(look.Moves.ContainsKey(name), name);
            Assert.AreEqual(used.Length, look.Moves.Count, "no picture in the build that nothing shows");
            foreach (var sprite in look.Moves.Values.Where(s => s.name != "thordis_ready_bend"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));
                Assert.IsTrue(importer.mipmapEnabled, sprite.name);
                if (sprite.name != "thordis_chain")   // the tile is 22 px wide
                    Assert.IsTrue(Mathf.IsPowerOfTwo(sprite.texture.width) && Mathf.IsPowerOfTwo(sprite.texture.height), sprite.name + ": or Unity ships it uncompressed");
                Assert.IsFalse(importer.isReadable, sprite.name);
                Assert.AreEqual(new Vector2(sprite.texture.width, sprite.texture.height), sprite.rect.size, sprite.name + ": the whole picture, so the bend's marks fit it");
            }
        }

        [Test]
        public void OnlyAHeroWithDrawings_HasMoves()
        {
            foreach (var f in screen.View.Figures.Values)
                Assert.AreEqual(f.Who.Hero.Id == "thordis", f.Moves != null, f.Who.Hero.Id);
            Assert.AreEqual("kal", Of(Side.Player, "kal").Drawing.sprite.name);
        }

        [TestCase(Side.Player)]
        [TestCase(Side.Enemy)]
        public void Ready_StandsAtFullHeight_AndBreathesByBending_NotBySquashing(Side side)
        {
            var f = Of(side);
            Assert.AreEqual("thordis_ready", Drawing(f));
            Assert.AreEqual(Vector2.zero, Out(f));
            var rect = f.Drawing.rectTransform;
            Assert.AreEqual(512f / 432 * f.Height, rect.sizeDelta.y, 0.01f, "432 px of the drawing, head to feet, are the figure's height");
            Pass(0.6f, f);
            Assert.AreEqual(Vector3.one, f.Root.localScale, "the box doesn't squash, so the boots stay still");
            Assert.AreNotEqual(0, f.Drawing.material.GetFloat("_Rise"));
            Assert.IsTrue(f.Drawing.material.IsKeywordEnabled("BEND"));
            var other = Of(side == Side.Player ? Side.Enemy : Side.Player);
            Pass(0.6f, other);
            Assert.AreNotEqual(f.Drawing.material.GetFloat("_Rise"), other.Drawing.material.GetFloat("_Rise"), "the two don't breathe in step");
        }

        [TestCase(Side.Player)]
        [TestCase(Side.Enemy)]
        public void Attack_StrikesAtTheTarget_WhereverItStands_AndOnlyTheDrawingTravels(Side side)
        {
            var f = Of(side);
            var toward = side == Side.Player ? 1 : -1;
            foreach (var foe in screen.View.Figures.Values.Where(x => x.Who.Side != side))
            {
                var rest = (f.Root.anchoredPosition, f.Ground.anchoredPosition, f.PlateRoot.anchoredPosition);
                var reach = f.Attack(foe, special: false, lands: true, Vector2.zero);
                Assert.AreEqual("thordis_windup", Drawing(f));
                Pass(reach + 0.06f, f);
                Assert.AreEqual("thordis_strike", Drawing(f));
                var feet = f.Root.anchoredPosition + Out(f);
                Assert.AreEqual(foe.Rest.y, feet.y, 1, foe.Who.Square + ": on the target's own line");
                var anchorX = feet.x + toward * 0.668f * f.Height * foe.Scale / f.Scale;
                Assert.AreEqual(foe.Rest.x, anchorX, 1, foe.Who.Square + ": the anchor's head on it");
                Assert.AreEqual(foe.Scale / f.Scale, f.Drawing.rectTransform.localScale.y, 1e-3, "as big as it is there");
                Assert.AreEqual(rest, (f.Root.anchoredPosition, f.Ground.anchoredPosition, f.PlateRoot.anchoredPosition), "disc, plate and touch shape stay");
                Pass(1, f);
                Assert.IsFalse(f.Moves.Playing);
                Assert.AreEqual("thordis_ready", Drawing(f));
                Assert.AreEqual(Vector2.zero, Out(f));
            }
        }

        [Test]
        public void TheLights_ChangeDrawingWithTheFigure()
        {
            var f = Of(Side.Player);
            f.ShowActing(true);
            f.Attack(Of(Side.Enemy), false, true, Vector2.zero);
            Pass(0.3f, f);
            var copies = f.Ring.GetComponentsInChildren<Image>().Append(f.TargetRing.GetComponent<Image>()).Append(f.Root.Find("Overlay").GetComponent<Image>()).ToList();
            foreach (var copy in copies)
            {
                Assert.AreSame(f.Drawing.sprite, copy.sprite);
                Assert.Less((copy.rectTransform.anchoredPosition - Out(f)).magnitude, 6.1f, "round the drawing, not left at home");
            }
        }

        [Test]
        public void HitDodgeAndMiss_PlayInPlace_AndEndReady()
        {
            var f = Of(Side.Enemy);
            f.Hit();
            Pass(0.1f, f);
            Assert.AreEqual("thordis_hit1", Drawing(f));
            Assert.Greater(Out(f).x, 0, "the rival is knocked right, away from the middle");
            Assert.AreEqual(f.Rest, f.PlateRoot.anchoredPosition);
            Pass(1, f);
            Assert.AreEqual("thordis_ready", Drawing(f));
            screen.View.ShowEvent(new FightEvent(FightEventKind.Missed, f.Who), new Playback(fight), 0.4f);
            Assert.AreEqual("thordis_dodge1", Drawing(f), "a miss: she dodges");
            Pass(1, f);
            Assert.AreEqual("thordis_ready", Drawing(f));
        }

        [Test]
        public void KnockedOut_SheFallsAndLiesInACopy_ThenTheSquareIsEmpty()
        {
            var f = Of(Side.Player);
            f.ShowKnockedOut();
            Assert.IsFalse(f.Box.activeSelf || f.Plate.activeSelf || f.Shadow.activeSelf);
            Pass(0.3f, f);
            Assert.AreEqual("thordis_down", f.Root.Find("Falling box").GetComponent<Image>().sprite.name);
            f.ShowKnockedOut();   // the screen says it again after every action
            Pass(1.2f, f);
            Assert.IsNull(f.Root.Find("Falling box"), "gone (OWNER 2026-12-03: a fallen hero's square shows nothing)");
            Assert.IsFalse(f.Root.GetComponentsInChildren<Image>().Any(i => i.enabled), "nothing of her is left on");
        }

        [Test]
        public void OnlyTheWinningSide_CelebratesAndKeepsAtIt()
        {
            Assert.IsTrue(screen.View.ShowWin(Side.Player));
            var mine = Of(Side.Player);
            Pass(5, mine);
            Assert.AreEqual("thordis_win2", Drawing(mine));
            Assert.AreEqual("thordis_ready", Drawing(Of(Side.Enemy)));
            mine.ShowKnockedOut();
            Assert.IsFalse(screen.View.ShowWin(Side.Player), "nobody with a win to show");
        }

        [TestCase(Side.Player)]
        [TestCase(Side.Enemy)]
        public void Throw_TheChainGoesFromTheHandToTheTarget_AndDragsItOutAndBack(Side side)
        {
            var f = Of(side);
            var toward = side == Side.Player ? 1 : -1;
            var chain = (RectTransform)f.Root.Find("Chain"); var anchor = f.Anchor;
            foreach (var foe in screen.View.Figures.Values.Where(x => x.Who.Side != side))
            {
                var name = foe.Who.Square;
                var reach = f.Attack(foe, special: true, lands: true, Vector2.zero);
                Assert.IsFalse(chain.gameObject.activeSelf, name + ": still whirling it");
                Pass(reach + 0.02f, f, foe);
                Assert.AreEqual("thordis_throw", Drawing(f));
                Assert.IsTrue(chain.gameObject.activeSelf && anchor.gameObject.activeSelf);
                Assert.Greater(anchor.GetSiblingIndex(), screen.View.Figures.Values.Max(x => x.Root.GetSiblingIndex()), name + ": the anchor over every body");
                var ring = anchor.anchoredPosition;
                Assert.Less(Mathf.Abs(ring.x - foe.Rest.x), 0.2f * foe.Height, name + ": the anchor is on the target");
                Assert.Less(Mathf.Abs(ring.y - foe.Rest.y - HeroFigure.BiteUp * foe.Height), 1, name);
                // The chain's far end is the anchor's ring.
                var end = (Vector2)(chain.localRotation * new Vector3(chain.sizeDelta.x * chain.localScale.x, 0));
                Assert.Less((f.Root.anchoredPosition + chain.anchoredPosition + end - ring).magnitude, 0.5f, name + ": no gap between chain and anchor");
                var plate = foe.PlateRoot.anchoredPosition;
                Pass(0.33f, f, foe);
                Assert.AreEqual("thordis_pull", Drawing(f));
                Assert.Greater((foe.Rest.x - foe.Root.anchoredPosition.x) * toward, 20, name + ": dragged toward her");
                Assert.AreEqual(plate, foe.PlateRoot.anchoredPosition, "its Health bar stays");
                Pass(1.2f, f, foe);
                Assert.AreEqual(foe.Rest, foe.Root.anchoredPosition, name + ": back in its place");
                Assert.IsFalse(chain.gameObject.activeSelf || anchor.gameObject.activeSelf || f.Moves.Playing);
                Assert.AreEqual("thordis_ready", Drawing(f));
            }
        }

        [TestCase(Side.Player)]
        [TestCase(Side.Enemy)]
        public void B126_ADodgedThrow_DropsShortOnTheFloor_AndDragsNobody(Side side)
        {
            var f = Of(side);
            var toward = side == Side.Player ? 1 : -1;
            var anchor = f.Anchor;
            foreach (var foe in screen.View.Figures.Values.Where(x => x.Who.Side != side))
            {
                var reach = f.Attack(foe, true, lands: false, Vector2.zero);
                for (var t = 0f; t < 1.5f; t += 0.01f)
                {
                    Pass(0.01f, f, foe);
                    Assert.AreEqual(foe.Rest, foe.Root.anchoredPosition, foe.Who.Square + ": nobody is dragged");
                    if (!anchor.gameObject.activeSelf) continue;
                    var at = anchor.anchoredPosition;
                    if (Mathf.Abs(t - reach - 0.05f) > 0.005f) continue;
                    Assert.Less(at.y, Mathf.Max(f.Rest.y, foe.Rest.y) + 0.07f * f.Height, foe.Who.Square + ": on the floor as MISS shows");
                    foreach (var rival in screen.View.Figures.Values.Where(x => x.Who.Side != side))
                        Assert.IsTrue(at.y < rival.Rest.y || Mathf.Abs(rival.Rest.x - at.x) > HeroFigure.BodyShare / 2 * rival.Height,
                                      $"{foe.Who.Square}: on nobody's body, {rival.Who.Square}");
                }
                Assert.IsFalse(f.Moves.Playing || anchor.gameObject.activeSelf);
            }
        }

        [TestCase(Side.Player)]
        [TestCase(Side.Enemy)]
        public void B125_AwayFromHerSquare_SheIsBehindAnyoneNearer_AndInFrontOfHerTarget(Side side)
        {
            var f = Of(side);
            screen.View.ShowActing(f.Who);
            int Layer(HeroFigure x) => x.Root.GetSiblingIndex();
            var home = screen.View.Figures.Values.Count(x => x.Rest.y > f.Rest.y);
            foreach (var foe in screen.View.Figures.Values.Where(x => x.Who.Side != side))
            {
                Assert.AreEqual(home, Layer(f), "at home far to near, acting or not (B137)");
                f.Attack(foe, special: false, lands: true, Vector2.zero);
                for (var t = 0f; t < 1; t += 0.01f)
                {
                    Pass(0.01f, f);
                    if (f.Moves.Now?.Way > 0.9f) Assert.Greater(Layer(f), Layer(foe), foe.Who.Square + ": in front of the one she strikes");
                    if (!(f.Moves.Now?.Way > 0)) continue;
                    var feet = f.Root.anchoredPosition.y + Out(f).y;
                    foreach (var other in screen.View.Figures.Values.Where(x => x != f && x != foe && x.Rest.y < Mathf.Min(feet, foe.Rest.y) - 1))
                        Assert.Less(Layer(f), Layer(other), $"{foe.Who.Square}: behind {other.Who.Side} {other.Who.Square}, who stands nearer");
                }
            }
            Assert.AreEqual(home, Layer(f), "home again");
        }

        [Test]
        public void AfterAnUltimatesWindUp_SheStrikesAtOnce()
        {
            var f = Of(Side.Player);
            f.WindUp();
            Pass(3, f);
            Assert.AreEqual("thordis_windup", Drawing(f), "held through the cut-in");
            Assert.AreEqual(Vector3.one, f.Root.localScale);
            Assert.Less(f.Attack(Of(Side.Enemy), false, true, Vector2.zero), 0.05f);
            Assert.AreEqual("thordis_strike", Drawing(f));
            Assert.IsFalse(f.Motion.WindingUp);
        }

        [Test]
        public void B123_AHealOrAShieldTouchesNoEnemy_AnAttackDoes()
        {
            bool Lunges(string id, string button)
            {
                var hero = data.Heroes[id];
                return SkillResolver.TouchesEnemies(button == "basic" ? hero.Basic : button == "special" ? hero.Special : hero.Ultimate);
            }
            foreach (var id in data.Heroes.Keys) Assert.IsTrue(Lunges(id, "basic"), id);
            Assert.IsFalse(Lunges("halvard", "special"), "Shield Wall");
            Assert.IsFalse(Lunges("doc_nefer", "special"), "Patch Job");
            foreach (var id in new[] { "halvard", "doc_nefer" }) Assert.IsFalse(Lunges(id, "ultimate"), id);
            Assert.IsTrue(Lunges("thordis", "special") && Lunges("ibis", "ultimate"));
        }
    }
}

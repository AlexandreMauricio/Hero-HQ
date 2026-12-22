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
    // P2b-09b (03 Architecture 8.10 row P2b-09b, 8.11 F1-F7): Kal's battle figure. The pictures' import, where the figure
    // stands, the rival's flip and brightness, the rims and the dimmed look. How the shader LOOKS is not testable here:
    // it is checked in the editor (see the handoff).
    public class FigureArtTests
    {
        GameObject root;
        BattleScreen screen;
        GameData data;

        [SetUp]
        public void BuildScreen()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                 Read("tuning.json"), Read("teams.json"), Read("board.json"));
            root = new GameObject("FigureArtTests");
            screen = root.AddComponent<BattleScreen>();
            screen.figureArt = BattleSceneBuilder.FigureArt();
            screen.figureShader = BattleSceneBuilder.FigureShader();
            screen.BuildView();
        }

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(root);

        // The Greek strike (yours: Kal on B5) against the crew (Kal on F2, the rival's picture).
        Fight Show()
        {
            var fight = Fight.Create(data, data.Teams["greek_strike"], data.Teams["enemy_crew"], 1);
            screen.View.ShowFight(fight, fight.Data.Board);
            return fight;
        }

        static Fighter Kal(System.Collections.Generic.IEnumerable<Fighter> team) => team.Single(f => f.Hero.Id == "kal");

        // A box's corners in the field's own space (x from the middle, y up from the field's top).
        Rect InField(RectTransform box)
        {
            var corners = new Vector3[4];
            box.GetWorldCorners(corners);
            var low = (Vector2)screen.View.Field.InverseTransformPoint(corners[0]);
            var high = (Vector2)screen.View.Field.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        // ---- the files -----------------------------------------------------------------------------------------

        [Test]
        public void EveryPictureInFigures_ImportsAsOneSprite_Compressed_PivotAtTheFeet_MipmapsOn_AndIsNamedAfterAHeroId()
        {
            var files = Directory.GetFiles(BattleSceneBuilder.FigureArtFolder, "*.png");
            Assert.IsNotEmpty(files, "Kal's picture is in Assets/Art/Figures");
            foreach (var file in files)
            {
                var path = file.Replace('\\', '/');
                var id = Path.GetFileNameWithoutExtension(path);
                Assert.IsTrue(data.Heroes.ContainsKey(id), $"{path}: a figure is named after a hero id, or the hero would quietly stay a placeholder");

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, path);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, path + ": one whole picture (2D mode would cut it up)");
                Assert.IsTrue(importer.mipmapEnabled, path + ": mipmaps on, so the small figure doesn't shimmer (8.11 F4)");
                Assert.IsFalse(importer.isReadable, path + ": Read/Write off");
                Assert.AreEqual(FilterMode.Bilinear, importer.filterMode, path);
                Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, path);

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(sprite, path);
                Assert.AreEqual(new Vector2(512, 1024), sprite.rect.size, path + ": run pack_for_game.py (HeroHQ-ArtSource/figures): Unity ships a mipmapped picture uncompressed unless its sides are powers of two");
                Assert.AreEqual(TextureImporterFormat.ASTC_5x5, importer.GetPlatformTextureSettings("Android").format, path);
                var pivot = sprite.pivot / sprite.rect.size;
                // 17.17: Strix and Skipjack are drawn 40 px off, so their feet point is too.
                var feetX = path.EndsWith("strix.png") || path.EndsWith("skipjack.png") ? 286 : 246;
                Assert.AreEqual(feetX / 512f, pivot.x, 0.001f, $"{path}: the feet point, x {feetX} of 512");
                Assert.AreEqual(40 / 1024f, pivot.y, 0.001f, path + ": the feet point, 40 px up");
            }
        }

        [Test]
        public void TheBuildersList_HasAllEightHeroes_AndTheShaderCompiles()
        {
            // 03 Architecture 11.3 (look pass D3): Kal plus the seven, one picture each.
            var names = BattleSceneBuilder.FigureArt().Select(s => s.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(data.Heroes.Keys.OrderBy(n => n).ToArray(), names, "one figure per hero, all eight");
            Assert.AreEqual(8, names.Length);
            var shader = BattleSceneBuilder.FigureShader();
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "FigureLook.shader has a compile error");
            Assert.IsTrue(shader.isSupported);
        }

        // ---- who stands as a picture ----------------------------------------------------------------------------

        [Test]
        public void EveryHero_StandsAsItsOwnPicture()
        {
            var fight = Show();
            foreach (var hero in fight.Players.Concat(fight.Enemies))
            {
                var figure = screen.View.Figures[hero];
                Assert.IsNotNull(figure.Drawing, $"{hero.Side} {hero.Hero.Id} is a picture");
                Assert.AreSame(screen.figureArt.Single(s => s.name == hero.Hero.Id), figure.Drawing.sprite);
                Assert.IsNull(figure.Initial, "no initial on a picture");
            }
        }

        [Test]
        public void AHeroWithoutAPicture_StillFallsBackToThePlaceholder()
        {
            // 11.3: the placeholder path stays as the fallback for a missing file.
            screen.figureArt = screen.figureArt.Where(s => s.name != "hori").ToArray();
            var fight = Show();
            foreach (var hero in fight.Players.Concat(fight.Enemies).Where(h => h.Hero.Id == "hori"))
            {
                var figure = screen.View.Figures[hero];
                Assert.IsNull(figure.Drawing, "hori: placeholder");
                Assert.IsNotNull(figure.Box.transform.Find("Torso"), "hori: legs, torso, head and arm");
            }
        }

        [Test]
        public void WithoutTheShaderOrThePictures_EveryHeroIsAPlaceholder()
        {
            screen.figureShader = null;
            Assert.IsNull(screen.FigureLook("kal"));
            screen.figureShader = BattleSceneBuilder.FigureShader();
            screen.figureArt = null;
            Assert.IsNull(screen.FigureLook("kal"));
            Assert.IsNull(screen.FigureLook(null));
        }

        // ---- where it stands ------------------------------------------------------------------------------------

        [TestCase(Side.Player)]
        [TestCase(Side.Enemy)]
        public void Kals_Box_IsHTimes1024Over700Tall_ItsPivotThePicturesFeetPoint_PutOnTheSquaresFeet(Side side)
        {
            var fight = Show();
            var hero = Kal(side == Side.Player ? fight.Players : fight.Enemies);
            var figure = screen.View.Figures[hero];
            var square = fight.Data.Board[hero.Square];
            var (feet, scale) = BattleView.Place(square, side);
            var h = 330 * scale * 1.15f * (float)hero.Hero.HeightCm / 180;   // 17.17

            var box = figure.Drawing.rectTransform;
            Assert.AreEqual(h * 1024 / 700, box.sizeDelta.y, 0.01f, "H x 1024/700 tall");
            Assert.AreEqual(h * 512 / 700, box.sizeDelta.x, 0.01f, "H x 512/700 wide");
            Assert.AreEqual(246 / 512f, box.pivot.x, 0.001f);
            Assert.AreEqual(40 / 1024f, box.pivot.y, 0.001f);
            Assert.AreEqual(Vector2.zero, box.anchoredPosition, "the pivot IS the feet point, which is the figure's own origin");

            // The pivot's place, in the field: on the square's feet. The rival's flip must not move it.
            var pivot = (Vector2)screen.View.Field.InverseTransformPoint(box.position);
            Assert.Less((pivot - feet).magnitude, 0.01f, $"{side} Kal's feet: expected {feet}, was {pivot}");
        }

        [Test]
        public void Kals_Box_FollowsTheSquaresScale_AtF5AndF1()
        {
            // The diagonal board (17.14.1): scale 0.98 at F5, 0.65 at F1.
            foreach (var (square, scale) in new[] { ("F5", 0.98f), ("F1", 0.65f) })
            {
                var placed = new[] { ("kal", square) };
                var fight = Fight.Create(data, Team(placed), data.Teams["enemy_crew"], 1);
                screen.View.ShowFight(fight, fight.Data.Board);
                var box = screen.View.Figures[Kal(fight.Players)].Drawing.rectTransform;
                Assert.AreEqual(330 * scale * 1.15f * 178 / 180 * 1024 / 700, box.sizeDelta.y, 0.01f, square);
                Assert.AreEqual(330 * scale * 1.15f * 178 / 180 * 512 / 700, box.sizeDelta.x, 0.01f, square);
            }
        }

        // The greek strike with Kal moved to another square (the one who stood there goes to Kal's old place).
        TeamDef Team((string id, string square)[] kal)
        {
            var greek = data.Teams["greek_strike"];
            var placed = greek.Placed.ToDictionary(p => p.Key, p => p.Value);
            var oldSquare = placed.Single(p => p.Value == "kal").Key;
            var newSquare = kal[0].square;
            var other = placed.TryGetValue(newSquare, out var who) ? who : null;
            placed.Remove(oldSquare);
            if (other != null) placed[oldSquare] = other;
            placed[newSquare] = "kal";
            return new TeamDef(greek.Id, greek.Kind, greek.Leader, placed);
        }

        [Test]
        public void TheRival_IsThePictureFlipped_AtEightyFivePercent_YoursIsNot()
        {
            var fight = Show();
            var mine = screen.View.Figures[Kal(fight.Players)].Drawing;
            var rival = screen.View.Figures[Kal(fight.Enemies)].Drawing;

            Assert.AreEqual(1f, mine.rectTransform.localScale.x, "yours faces right as drawn");
            Assert.AreEqual(Color.white, mine.color);
            Assert.AreEqual(-1f, rival.rectTransform.localScale.x, "the rival is mirrored");
            Assert.AreEqual(1f, rival.rectTransform.localScale.y);
            Assert.AreEqual(new Color(0.85f, 0.85f, 0.85f, 1), rival.color, "each colour at 85 % of its brightness (OWNER)");
        }

        [Test]
        public void ThePlate_Sits20PxOverTheHead_ForKalAndAPlaceholderAlike()
        {
            var fight = Show();
            foreach (var hero in fight.Players.Concat(fight.Enemies))
            {
                var figure = screen.View.Figures[hero];
                var (feet, scale) = BattleView.Place(fight.Data.Board[hero.Square], hero.Side);
                var h = 330 * scale * 1.15f * (float)hero.Hero.HeightCm / 180;   // 17.17
                var plate = InField((RectTransform)figure.Plate.transform);
                Assert.AreEqual(feet.y + h + HeroFigure.PlateGap, plate.yMin, 0.01f, $"{hero.Hero.Id} ({hero.Side}): the plate 20 px over the head (UI Kit B22), whatever the figure is");
                Assert.AreEqual(feet.x, plate.center.x, 0.01f);
            }
        }

        // ---- the looks ------------------------------------------------------------------------------------------

        [Test]
        public void TheRims_AreTheFiguresShapeInTheLightsColour_OnlyWhileTheirLightIsOn()
        {
            var fight = Show();
            var figure = screen.View.Figures[Kal(fight.Players)];

            foreach (var (name, light, colour, distance) in new[]
            {
                ("Glow", figure.Glow, HeroFigure.MayPickPale, HeroFigure.OutlineWidth),
                ("Aim edge", figure.AimEdge, HeroFigure.EdgeNavy, HeroFigure.OutlineWidth + HeroFigure.EdgeWidth),
                ("Aim outline", figure.AimOutline, Color.white, HeroFigure.OutlineWidth),
                ("Spot ring", figure.SpotRing, BattleView.LightBlue, HeroFigure.SpotRim),
                ("Target ring", figure.TargetRing, BattleView.Red, HeroFigure.TargetRim),
            })
            {
                Assert.IsFalse(light.activeSelf, name + ": off at rest");
                var image = light.GetComponent<Image>();
                Assert.AreSame(figure.Drawing.sprite, image.sprite, name + ": the figure's own shape");
                Assert.AreEqual("HeroHQ/FigureLook", image.material.shader.name, name);
                Assert.AreEqual(1f, image.material.GetFloat("_Fill"), name + ": painted flat");
                Assert.AreEqual(colour, image.color, name);
                var outline = light.GetComponent<Outline>();
                Assert.AreEqual(new Vector2(distance, -distance), outline.effectDistance, name + ": the rim's width");
                Assert.AreEqual(colour, outline.effectColor, name);
                Assert.AreEqual(figure.Drawing.rectTransform.sizeDelta, image.rectTransform.sizeDelta, name + ": the same box as the picture");
                Assert.AreEqual(figure.Drawing.rectTransform.pivot, image.rectTransform.pivot, name);
                Assert.Less(light.transform.GetSiblingIndex(), figure.Box.transform.GetSiblingIndex(), name + ": behind the figure");
            }

            figure.ShowChoosing(glow: true, dim: false, aimed: true, hitChance: null);
            Assert.IsTrue(figure.Glow.activeSelf && figure.AimOutline.activeSelf && figure.AimEdge.activeSelf);
            figure.ShowActing(true);
            Assert.IsTrue(figure.Ring.activeSelf);
            figure.ShowChoosing(false, false, false, null);
            figure.ShowActing(false);
            Assert.IsFalse(figure.Glow.activeSelf || figure.AimOutline.activeSelf || figure.Ring.activeSelf);
            Assert.IsFalse(figure.AimEdge.activeSelf);
        }

        [Test]
        public void TheAimEdge_IsOnExactlyWhenEitherAimLightIs_BehindTheWhite_AndOffOnAFallenHero()
        {
            // 02 GDD 17.3.1 (OWNER 2026-11-28): a 3 px navy #0a1022 edge outside the white; may pick solid pale; held ring 15 px.
            Assert.AreEqual((Color)new Color32(0x0A, 0x10, 0x22, 0xFF), HeroFigure.EdgeNavy);
            Assert.AreEqual((Color)new Color32(0xD0, 0xD6, 0xE2, 0xFF), HeroFigure.MayPickPale);
            Assert.AreEqual(3f, HeroFigure.EdgeWidth);
            Assert.AreEqual(15f, HeroFigure.SpotRim, "the held ring: 6 px of it still shows outside the 9 px edge");
            var fight = Show();
            var figure = screen.View.Figures[Kal(fight.Enemies)];
            foreach (var (glow, aimed) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                figure.ShowChoosing(glow, false, aimed, null);
                Assert.AreEqual(glow || aimed, figure.AimEdge.activeSelf, $"glow {glow}, aimed {aimed}");
            }
            int At(GameObject g) => g.transform.GetSiblingIndex();
            Assert.Less(At(figure.SpotRing), At(figure.AimEdge), "the held ring shows outside the edge");
            Assert.Less(At(figure.AimEdge), At(figure.Glow));
            Assert.Less(At(figure.AimEdge), At(figure.AimOutline));
            Assert.Less(At(figure.AimEdge), At(figure.Ring));
            figure.ShowKnockedOut();
            figure.ShowChoosing(true, false, true, null);
            Assert.IsFalse(figure.AimEdge.activeSelf, "off on a fallen hero");
        }

        [Test]
        public void ClarityFix1_TheActingGlow_IsSoftCopiesOfTheFiguresShapeInGold_StrongNearFaintFar()
        {
            var fight = Show();
            var figure = screen.View.Figures[Kal(fight.Players)];
            Assert.IsFalse(figure.Ring.activeSelf, "off at rest");
            var copies = figure.Ring.GetComponentsInChildren<Image>(true);
            Assert.AreEqual(3 * HeroFigure.SoftRimCopies, copies.Length);
            foreach (var image in copies)
            {
                Assert.AreSame(figure.Drawing.sprite, image.sprite, "the figure's own shape");
                Assert.AreEqual(1f, image.material.GetFloat("_Fill"), "painted flat");
                Assert.AreEqual((Color32)BattleView.Gold, (Color32)new Color(image.color.r, image.color.g, image.color.b, 1));
                Assert.LessOrEqual(image.rectTransform.anchoredPosition.magnitude, 3.01f, "B131: a thin line, no copy past 3 px");
                Assert.IsNull(image.GetComponent<Outline>(), "no stepped Outline effect");
            }
            var near = copies.Where(i => i.rectTransform.anchoredPosition.magnitude < 1.5f).Max(i => i.color.a);
            var far = copies.Where(i => i.rectTransform.anchoredPosition.magnitude > 2.5f).Max(i => i.color.a);
            Assert.Greater(near, far, "strong near, faint far: a glow, not a hard edge");
        }

        [Test]
        public void TheRival_AlsoHasItsRimsFlippedWithIt()
        {
            var fight = Show();
            var figure = screen.View.Figures[Kal(fight.Enemies)];
            Assert.AreEqual(-1f, figure.Glow.GetComponent<Image>().rectTransform.localScale.x, "the rim covers the flipped picture, not the unflipped one");
            foreach (Transform copy in figure.Ring.transform) Assert.AreEqual(-1f, copy.localScale.x, "17.15: each copy of the soft glow flipped too");
        }

        [Test]
        public void Dimmed_SwapsToTheDimmedMaterial_AndBackToTheDefaultOne()
        {
            var fight = Show();
            var figure = screen.View.Figures[Kal(fight.Players)];
            var normal = figure.Drawing.material;
            Assert.AreNotEqual("HeroHQ/FigureLook", normal.shader.name, "a figure that isn't dimmed keeps Unity's default UI material");

            figure.ShowChoosing(glow: false, dim: true, aimed: false, hitChance: null);
            Assert.IsTrue(figure.Dimmed);
            Assert.AreEqual("HeroHQ/FigureLook", figure.Drawing.material.shader.name);
            Assert.AreEqual(0.5f, figure.Drawing.material.GetFloat("_Grey"), "halfway to grey (17.3.1)");
            Assert.AreEqual(0f, figure.Drawing.material.GetFloat("_Fill"));

            // One shared material: dimming Kal on your side doesn't change a number on a material another figure uses.
            var rival = screen.View.Figures[Kal(fight.Enemies)];
            Assert.AreEqual(Image.defaultGraphicMaterial, rival.Drawing.material, "the rival, not dimmed, is untouched");

            figure.ShowChoosing(false, false, false, null);
            Assert.IsFalse(figure.Dimmed);
            Assert.AreEqual(normal, figure.Drawing.material, "back to the default material");
        }

        [Test]
        public void AFallenKal_LeavesTheSameWayAsAPlaceholder_ThePictureSlidingOffAsAGreyCopy()
        {
            var fight = Show();
            var kal = Kal(fight.Players);
            var figure = screen.View.Figures[kal];
            figure.ShowKnockedOut();
            Assert.IsFalse(figure.Box.activeSelf, "the picture goes at once");
            Assert.IsFalse(figure.Plate.activeSelf || figure.Shadow.activeSelf);
            var copy = figure.Root.Find("Falling box");
            Assert.IsNotNull(copy, "a grey copy slides off");
            Assert.IsNotNull(copy.GetComponent<Image>().sprite);
            Assert.IsNotNull(copy.GetComponent<Mover>());
        }
    }
}

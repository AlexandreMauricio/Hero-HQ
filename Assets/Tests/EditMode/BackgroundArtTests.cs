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
    // Look pass D batch D2 (03 Architecture 11.2): the two painted backgrounds. Their import, where the picture sits on the
    // Canvas (first child, outside the safe area, never catching a tap), and which screen shows which file. How they LOOK
    // is checked in the editor and on the S24 (see the handoff).
    public class BackgroundArtTests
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
            root = new GameObject("BackgroundArtTests");
            screen = root.AddComponent<BattleScreen>();
            screen.backgroundArt = BattleSceneBuilder.BackgroundArt();
            screen.BuildView();
            screen.Data = data;
        }

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(root);

        [Test]
        public void TheFolderHoldsExactlyTheTwoBackgrounds_ImportedAsSprites_4096_NoMipmaps_NoAlpha_ASTC6x6OnAndroid()
        {
            var files = Directory.GetFiles(BattleSceneBuilder.BackgroundArtFolder, "*.png").Select(Path.GetFileName).OrderBy(f => f);
            CollectionAssert.AreEqual(new[] { "bg_skyport_battle.png", "bg_skyport_team.png" }, files);
            foreach (var file in files)
            {
                var path = BattleSceneBuilder.BackgroundArtFolder + "/" + file;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, path);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, path);
                Assert.AreEqual(4096, importer.maxTextureSize, path + ": Max Size 4096, or the 2400-wide picture is halved");
                Assert.IsFalse(importer.mipmapEnabled, path + ": mipmaps off (drawn at full size)");
                Assert.AreEqual(FilterMode.Bilinear, importer.filterMode, path);
                Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, path);
                Assert.AreEqual(TextureImporterAlphaSource.None, importer.alphaSource, path + ": no alpha");
                var android = importer.GetPlatformTextureSettings("Android");
                Assert.IsTrue(android.overridden, path + ": Android override on");
                Assert.AreEqual(TextureImporterFormat.ASTC_6x6, android.format, path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.AreEqual(new Vector2(2400, 1080), sprite.rect.size, path);
            }
        }

        [Test]
        public void TheBuildersList_HasBoth()
        {
            CollectionAssert.AreEquivalent(new[] { BattleScreen.BattleBackground, BattleScreen.TeamBackground },
                                           BattleSceneBuilder.BackgroundArt().Select(s => s.name));
        }

        [Test]
        public void TheBackground_IsTheCanvassFirstChild_OutsideTheSafeArea_AndCatchesNoTap()
        {
            var background = screen.View.Backdrop;
            Assert.AreSame(screen.View.Canvas.transform, background.transform.parent);
            Assert.AreEqual(0, background.transform.GetSiblingIndex());
            Assert.IsFalse(background.raycastTarget);
            var size = background.rectTransform.rect.size;
            Assert.AreEqual(2400 / 1080f, size.x / size.y, 0.001f, "2400 × 1080, kept in shape");
        }

        [Test]
        public void TeamSelect_ShowsTheTeamFile()
        {
            screen.ShowTeamSelect();
            Assert.IsTrue(screen.View.Backdrop.enabled);
            Assert.AreEqual(BattleScreen.TeamBackground, screen.View.Backdrop.sprite.name);
            var back = screen.TeamSelect.Root.GetComponent<Image>();
            Assert.AreEqual(0f, back.color.a, "team select's own back is see-through, so the picture shows");
            Assert.IsTrue(back.raycastTarget, "but it still catches a tap on bare ground");
        }

        [Test]
        public void TheFight_AndItsResult_ShowTheBattleFile()
        {
            screen.ShowTeamSelect();
            var fight = Fight.Create(data, data.Teams["greek_strike"], data.Teams["enemy_crew"], 1);
            screen.View.ShowFight(fight, fight.Data.Board);
            Assert.AreEqual(BattleScreen.BattleBackground, screen.View.Backdrop.sprite.name);
            screen.View.ShowEnd(Outcome.Won, 1, 5, 5, () => { });
            Assert.AreEqual(BattleScreen.BattleBackground, screen.View.Backdrop.sprite.name);
        }

        [Test]
        public void WithoutThePictures_NoBackgroundIsDrawn_AndTheClearColourShows()
        {
            Object.DestroyImmediate(root);
            root = new GameObject("BackgroundArtTests");
            screen = root.AddComponent<BattleScreen>();
            screen.BuildView();
            screen.Data = data;
            screen.ShowTeamSelect();
            Assert.IsFalse(screen.View.Backdrop.enabled);
        }
    }
}

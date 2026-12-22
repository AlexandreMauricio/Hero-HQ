using System.IO;
using System.Linq;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HeroHQ.Tests
{
    // The game's drawn pieces. Card 137: with team select inked, one piece of the old steel kit is left, the gold chip over
    // the enemy you aim at; the others are "-retired" in the art source's kit_manifest.md and stay there and in git.
    public class KitArtTests
    {
        [Test]
        public void OfTheOldKit_OnlyTheGoldChipIsLeft()
        {
            var art = BattleSceneBuilder.UiArt().Where(s => !s.name.StartsWith("ink_")).Select(s => s.name).ToArray();
            CollectionAssert.AreEqual(new[] { "chip_gold_graphite" }, art);
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/UI/Frames/chip_gold_graphite.png");
            Assert.AreEqual(200, importer.spritePixelsPerUnit, "PPU 200 (files are 2x reference)");
            Assert.AreEqual(new Vector4(52, 52, 52, 52), importer.spriteBorder);
        }

        // No picture in the game's folder that no code draws: it would only make the app bigger.
        [Test]
        public void EveryTeamSelectPiece_IsDrawnByTheCode()
        {
            var code = string.Join("\n", Directory.GetFiles("Assets/Scripts/Screens", "*.cs").Select(File.ReadAllText));
            foreach (var path in Directory.GetFiles("Assets/Art/UI/Ink", "ink_team_*.png"))
                StringAssert.Contains('"' + Path.GetFileNameWithoutExtension(path) + '"', code);
        }

        // Card 119 (01 Vision *Ink look*): the inked battle pieces, saved by the art source's ink_look_v2/export_game.py.
        [Test]
        public void TheInkPieces_ImportAt150PxPerUnit_AndEachHasItsOwnName()
        {
            var paths = Directory.GetFiles("Assets/Art/UI/Ink", "*.png");
            Assert.IsNotEmpty(paths);
            foreach (var path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                StringAssert.StartsWith("ink_", Path.GetFileName(path));
                Assert.AreEqual(150, importer.spritePixelsPerUnit, path + ": files are 1.5 times their size on screen");
                Assert.IsFalse(importer.mipmapEnabled, path);
                Assert.AreEqual(path.Contains("ink_band") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, importer.wrapModeU, path);
                Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapModeV, path);
                Assert.IsTrue(importer.GetPlatformTextureSettings("Android").overridden, path);
            }
            var names = BattleSceneBuilder.UiArt().Select(x => x.name).ToList();
            CollectionAssert.AllItemsAreUnique(names);
            foreach (HeroHQ.Rules.Button kind in System.Enum.GetValues(typeof(HeroHQ.Rules.Button)))
                CollectionAssert.Contains(names, "ink_" + HeroHQ.Screens.BattleView.EmblemFor(kind));
        }

        // Every effect in the game has its inked badge symbol.
        [Test]
        public void EveryEffect_HasItsInkSymbol()
        {
            foreach (var kind in HeroHQ.Rules.Effects.Kinds)
                Assert.IsTrue(File.Exists($"Assets/Art/UI/Ink/ink_fx_{kind}.png"), kind);
        }

        [Test]
        public void TheBattleButtons_WearTheInkEmblems_WhenTheKitIsLoaded()
        {
            HeroHQ.Screens.BattleView.SetUiArt(BattleSceneBuilder.UiArt());
            var root = new GameObject("Kit battle test");
            try
            {
                var view = new HeroHQ.Screens.BattleView();
                view.Build(root.transform);
                var ultimate = view.Buttons[2];
                Assert.AreEqual("ink_emblem_flame", ultimate.Emblem.sprite.name);
                Assert.AreEqual("ink_emblem_fist", view.Buttons[0].Emblem.sprite.name);
            }
            finally
            {
                Object.DestroyImmediate(root);
                HeroHQ.Screens.BattleView.SetUiArt(null);
            }
        }
    }
}

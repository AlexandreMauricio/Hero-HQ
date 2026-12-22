using System.IO;
using System.Linq;
using HeroHQ.Rules.Data;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Tests
{
    // Look pass D1c (03 Architecture 11.1): the eight portraits, their import settings, and the inset rule's check that
    // the other face tests share. Where they are drawn is tested in HeroFaceTests and TeamSelectViewTests.
    public class PortraitArtTests
    {
        static readonly string[] Ids = { "doc_nefer", "halvard", "hori", "ibis", "kal", "skipjack", "strix", "thordis" };

        [Test]
        public void TheFolder_HoldsTheEightPortraits_AndNothingElse()
        {
            var files = Directory.GetFiles(BattleSceneBuilder.PortraitArtFolder, "*.png").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n);
            CollectionAssert.AreEqual(Ids, files.ToArray());
            Assert.IsEmpty(Directory.GetFiles(BattleSceneBuilder.PortraitArtFolder).Where(f => !f.EndsWith(".png") && !f.EndsWith(".png.meta")));
        }

        [Test]
        public void EveryPortrait_ImportsAsOneSprite_1024Square_MipmapsOn_Trilinear_Clamp_AndroidAstc4x4()
        {
            foreach (var id in Ids)
            {
                var path = $"{BattleSceneBuilder.PortraitArtFolder}/{id}.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, id);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, id);
                Assert.AreEqual(Vector4.zero, importer.spriteBorder, id + ": no border");
                Assert.IsTrue(importer.mipmapEnabled, id);
                Assert.AreEqual(FilterMode.Trilinear, importer.filterMode, id);
                Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, id);
                Assert.AreEqual(1024, importer.maxTextureSize, id);
                var android = importer.GetPlatformTextureSettings("Android");
                Assert.IsTrue(android.overridden, id);
                Assert.AreEqual(TextureImporterFormat.ASTC_4x4, android.format, id);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.AreEqual(new Vector2(1024, 1024), sprite.rect.size, id + ": run pack_for_game.py (HeroHQ-ArtSource/figures): only a power-of-two picture with mipmaps is compressed");
            }
        }

        [Test]
        public void EveryHeroInTheData_HasAPortrait_InTheBuildersList()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            var data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
            var names = BattleSceneBuilder.PortraitArt().Select(s => s.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(data.Heroes.Keys.OrderBy(k => k).ToArray(), names);
        }

        /// <summary>The inset rule: <paramref name="picture"/> has a RectMask2D above it and its corners sit inside that mask's.</summary>
        public static void AssertInsideItsMask(RectTransform picture, string what)
        {
            var mask = picture.GetComponentInParent<RectMask2D>(true);
            Assert.IsNotNull(mask, $"{what}: a RectMask2D above the picture");
            var p = new Vector3[4];
            var m = new Vector3[4];
            picture.GetWorldCorners(p);
            mask.rectTransform.GetWorldCorners(m);
            const float slack = 0.01f;
            Assert.GreaterOrEqual(p[0].x, m[0].x - slack, what);
            Assert.GreaterOrEqual(p[0].y, m[0].y - slack, what);
            Assert.LessOrEqual(p[2].x, m[2].x + slack, what);
            Assert.LessOrEqual(p[2].y, m[2].y + slack, what);
        }
    }
}

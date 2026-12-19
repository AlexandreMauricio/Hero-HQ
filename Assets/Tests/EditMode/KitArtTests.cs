using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HeroHQ.Tests
{
    // Look pass D1d (03 Architecture 11.1; Hero HQ — UI Kit v2): every row of the art source's kit_manifest.md is in its
    // folder with its 9-slice border, PPU 200 and import settings; nothing the manifest lacks; none of the 12 old kit
    // pieces a frames piece replaces; the builder's list holds exactly the manifest's count (125).
    public class KitArtTests
    {
        const string Manifest = "../HeroHQ-ArtSource/ui/kit_manifest.md";
        static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
            { { "frames", "Assets/Art/UI/Frames" }, { "kit", "Assets/Art/UI/Kit" }, { "icons", "Assets/Art/UI/Icons" } };
        static readonly string[] Shadowed = { "band", "btn_main", "btn_main_off", "btn_square", "card_empty", "header_tab", "panel",
                                              "plate", "plate_ready", "row_frame", "stat_tile", "tag_now" };

        static readonly string[] Fine = { "header_tab", "v3_panel", "v3_btn_on", "v3_slider_thumb_on" };

        struct Row { public string Name, Folder; public Vector4 Border; }

        // Border as Unity stores it: x left, y bottom, z right, w top (the manifest writes left, top, right, bottom).
        static List<Row> Rows()
        {
            var path = Path.Combine(Path.GetDirectoryName(Application.dataPath), Manifest);
            var rows = new List<Row>();
            foreach (var line in File.ReadAllLines(path))
            {
                var c = line.Split('|').Select(x => x.Trim()).ToArray();
                if (c.Length < 9 || !Folders.ContainsKey(c[2])) continue;
                var b = c[5].Length == 0 ? new[] { 0f } : c[5].Split(',').Select(x => float.Parse(x.Trim())).ToArray();
                if (b.Length == 1) b = new[] { b[0], b[0], b[0], b[0] };
                rows.Add(new Row { Name = c[1], Folder = Folders[c[2]], Border = new Vector4(b[0], b[3], b[2], b[1]) });
            }
            return rows;
        }

        [Test]
        public void TheManifest_Has125Rows()
        {
            var rows = Rows();
            Assert.AreEqual(58, rows.Count(r => r.Folder.EndsWith("Frames")));   // + the team-select fixes four (make_ts_fixes.py) + B4's five (make_hud_b4_kit.py) + v3's eleven (make_v3_kit.py) + card 95's four, less btn_skill_ready (make_ult_button.py) + card 99's four slider pieces (make_sound_panel.py)
            Assert.AreEqual(23, rows.Count(r => r.Folder.EndsWith("Kit")));   // + B22's two discs + card 76's graded backing and ring
            Assert.AreEqual(44, rows.Count(r => r.Folder.EndsWith("Icons")));   // + B22's eleven white symbols + card 76's three rewards + card 95's navy flame
        }

        [Test]
        public void EveryRow_ImportsWithItsBorder_Ppu200_NoMipmaps_Bilinear_2048_Astc()
        {
            foreach (var row in Rows())
            {
                var path = $"{row.Folder}/{row.Name}.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsNotNull(importer, path);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, path);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, path);
                Assert.AreEqual(row.Border, importer.spriteBorder, path + ": border");
                Assert.AreEqual(200, importer.spritePixelsPerUnit, path + ": PPU 200 (files are 2x reference)");
                Assert.IsFalse(importer.mipmapEnabled, path);
                Assert.AreEqual(FilterMode.Bilinear, importer.filterMode, path);
                Assert.AreEqual(row.Name == "hex_tile" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, importer.wrapMode, path);
                Assert.AreEqual(2048, importer.maxTextureSize, path);
                var android = importer.GetPlatformTextureSettings("Android");
                Assert.IsTrue(android.overridden, path);
                // header_tab is stretched seven times its width: coarser blocks drew a dotted line along its edge (B105);
                // v3_panel four times its height: they drew bands across the settings panel; and they left steps in the two gold glows (card 99).
                Assert.AreEqual(row.Folder.EndsWith("Icons") || Fine.Contains(row.Name) ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6, android.format, path);
            }
        }

        [Test]
        public void TheFolders_HoldNothingTheManifestLacks_AndNoShadowedKitPiece()
        {
            var expected = Rows().Select(r => $"{r.Folder}/{r.Name}.png").OrderBy(p => p).ToArray();
            var found = Folders.Values.SelectMany(f => Directory.GetFiles(f, "*.png")).Select(p => p.Replace(Path.DirectorySeparatorChar, '/')).OrderBy(p => p).ToArray();
            CollectionAssert.AreEqual(expected, found);
            foreach (var name in Shadowed) Assert.IsFalse(File.Exists($"{Folders["kit"]}/{name}.png"), name + " must not be in Kit/");
        }

        [Test]
        public void TheBuildersList_HoldsExactly125_FramesFirst()
        {
            var art = BattleSceneBuilder.UiArt();
            Assert.AreEqual(125, art.Length, "the manifest's rows (72 + the team-select square's 5 + B11's sym_damage + B14's cover_shield + B4's five + v3's eleven + B22's thirteen + the team-select fixes four + card 76's five + card 95's four more + card 99's four)");
            Assert.AreEqual(125, art.Select(s => s.name).Distinct().Count());
            Assert.AreEqual("btn_main", art.Take(58).Single(s => s.name == "btn_main").name);
        }

        // D1e (03 Architecture 11.1): each skill-button state shows its kit sprite, and every sprite it names is in the kit.
        [TestCase(HeroHQ.Screens.BattleView.ButtonLook.Ready, HeroHQ.Rules.Button.Basic, "btn_skill")]
        [TestCase(HeroHQ.Screens.BattleView.ButtonLook.Charging, HeroHQ.Rules.Button.Ultimate, "btn_skill")]   // B4: the live round
        [TestCase(HeroHQ.Screens.BattleView.ButtonLook.Armed, HeroHQ.Rules.Button.Special, "btn_skill_armed")]
        [TestCase(HeroHQ.Screens.BattleView.ButtonLook.Waiting, HeroHQ.Rules.Button.Special, "btn_skill_cool")]
        [TestCase(HeroHQ.Screens.BattleView.ButtonLook.UltimateReady, HeroHQ.Rules.Button.Ultimate, "btn_ult_ready")]
        [TestCase(HeroHQ.Screens.BattleView.ButtonLook.Armed, HeroHQ.Rules.Button.Ultimate, "btn_ult_armed")]
        public void EachSkillState_ShowsItsKitSprite(HeroHQ.Screens.BattleView.ButtonLook look, HeroHQ.Rules.Button kind, string sprite)
        {
            Assert.AreEqual(sprite, HeroHQ.Screens.BattleView.SkillSprite(look, kind));
            var names = BattleSceneBuilder.UiArt().Select(x => x.name).ToList();
            CollectionAssert.Contains(names, sprite);
            CollectionAssert.Contains(names, HeroHQ.Screens.BattleView.EmblemFor(kind));
        }

        [Test]
        public void TheBattleButtons_WearTheStateSprite_WhenTheKitIsLoaded()
        {
            HeroHQ.Screens.BattleView.SetUiArt(BattleSceneBuilder.UiArt());
            var root = new GameObject("Kit battle test");
            try
            {
                var view = new HeroHQ.Screens.BattleView();
                view.Build(root.transform);
                var ultimate = view.Buttons[2];
                Assert.AreEqual("btn_skill", ultimate.Frame.sprite.name, "hidden / rest");
                Assert.AreEqual("emblem_flame", ultimate.Emblem.sprite.name);
                Assert.AreEqual("emblem_fist", view.Buttons[0].Emblem.sprite.name);
            }
            finally
            {
                Object.DestroyImmediate(root);
                HeroHQ.Screens.BattleView.SetUiArt(null);
            }
        }
    }
}

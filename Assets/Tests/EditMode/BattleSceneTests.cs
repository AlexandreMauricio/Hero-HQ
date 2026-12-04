using System;
using System.Linq;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HeroHQ.Tests
{
    // P2a-04 (03 Architecture 7.7): the Battle scene that BattleSceneBuilder makes (run tools/make-scene.sh before
    // these tests when the builder changes), and the empty battle screen BattleView builds (02 GDD 17.1, 17.3).
    public class BattleSceneTests
    {
        static void WithBattleScene(Action<Scene> check)
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(BattleSceneBuilder.ScenePath),
                $"{BattleSceneBuilder.ScenePath} is missing: run tools/make-scene.sh");
            // Opened beside whatever is open, then closed, so the test leaves the editor as it found it.
            var scene = EditorSceneManager.OpenScene(BattleSceneBuilder.ScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        // ---- the scene -----------------------------------------------------------------------------------------

        [Test]
        public void TheBattleScene_HoldsOneBattleScreen_WithTheSixDataFiles_ThatLoadWithNoProblem()
        {
            WithBattleScene(scene =>
            {
                var screens = All<BattleScreen>(scene);
                Assert.AreEqual(1, screens.Length, "one BattleScreen, the scene's only script (7.2)");
                var s = screens[0];
                var files = new[] { s.heroes, s.classes, s.traits, s.tuning, s.teams, s.board };
                for (int i = 0; i < files.Length; i++)
                {
                    var expected = $"Assets/Data/{BattleSceneBuilder.DataFiles[i]}.json";
                    Assert.IsNotNull(files[i], $"{expected} is not set");
                    Assert.AreEqual(expected, AssetDatabase.GetAssetPath(files[i]));
                }
                Assert.DoesNotThrow(() => GameData.Load(s.heroes.text, s.classes.text, s.traits.text,
                                                        s.tuning.text, s.teams.text, s.board.text));
                Assert.AreEqual(0.4f, s.beatSeconds, 1e-6, "a beat is 0.4 s (02 GDD 17.6)");
            });
        }

        [Test]
        public void TheBattleScene_HoldsEveryCutInPicture_TheDataNames()
        {
            // P2b-01 (03 Architecture 8.5): the builder fills BattleScreen's sprite list from Assets/Art/CutIns, so the
            // cut-in finds each drawing and behind-layer by name, in the editor and in a build.
            WithBattleScene(scene =>
            {
                var s = All<BattleScreen>(scene)[0];
                var data = GameData.Load(s.heroes.text, s.classes.text, s.traits.text, s.tuning.text, s.teams.text, s.board.text);
                var named = data.Heroes.Values.SelectMany(h => new[] { h.Cutin.Drawing, h.Cutin.Behind }).Where(n => n != null).ToList();
                Assert.IsNotEmpty(named);
                foreach (var name in named)
                {
                    var sprite = s.Art(name);
                    Assert.IsNotNull(sprite, name + " is in the scene");
                    Assert.AreEqual(BattleSceneBuilder.CutInArtFolder + "/" + name + ".png", AssetDatabase.GetAssetPath(sprite));
                }
            });
        }

        [Test]
        public void TheBattleScene_HasItsLetteringFontSet_ByTheBuilder()
        {
            // 03 Architecture 8.5, Step 5 verdict (QA, 2026-11-19): the builder fills BattleScreen.letteringFont with Bangers.
            // Left empty, the game would quietly fall back to the built-in font and no other test would notice, because
            // CutInTests set the field by hand. This reads it back from the made scene.
            WithBattleScene(scene =>
            {
                var s = All<BattleScreen>(scene)[0];
                Assert.IsNotNull(s.letteringFont, "the made scene's BattleScreen has no lettering font: run tools/make-scene.sh");
                Assert.AreEqual(BattleSceneBuilder.LetteringFontPath, AssetDatabase.GetAssetPath(s.letteringFont));
            });
        }

        [Test]
        public void TheBattleScene_HasItsLabelFontSet_AsAPlainFont_ByTheBuilder()
        {
            // D1b (03 Architecture 11.1, TD5): Barlow imported as a Unity Font, not a TextMeshPro asset, and set on the scene.
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Font>(BattleSceneBuilder.LabelFontPath), "Barlow is missing or not a Font");
            WithBattleScene(scene =>
            {
                var s = All<BattleScreen>(scene)[0];
                Assert.IsNotNull(s.labelFont, "the made scene's BattleScreen has no label font: run tools/make-scene.sh");
                Assert.AreEqual(BattleSceneBuilder.LabelFontPath, AssetDatabase.GetAssetPath(s.labelFont));
            });
        }

        [Test]
        public void TheBattleScene_HoldsKalsFigure_AndTheFigureShader_SetByTheBuilder()
        {
            // P2b-09b (03 Architecture 8.11): like the cut-in pictures and the font, the scene refers to the figures and the
            // shader so a build carries them; left empty, Kal would quietly stay a placeholder.
            WithBattleScene(scene =>
            {
                var s = All<BattleScreen>(scene)[0];
                Assert.IsNotNull(s.figureShader, "the made scene has no figure shader: run tools/make-scene.sh");
                Assert.AreEqual(BattleSceneBuilder.FigureShaderPath, AssetDatabase.GetAssetPath(s.figureShader));
                var kal = s.figureArt.SingleOrDefault(sprite => sprite != null && sprite.name == "kal");
                Assert.IsNotNull(kal, "Kal's figure is in the made scene");
                Assert.AreEqual(BattleSceneBuilder.FigureArtFolder + "/kal.png", AssetDatabase.GetAssetPath(kal));
                Assert.IsNotNull(s.FigureLook("kal"), "and the screen finds it by hero id");
            });
        }

        [Test]
        public void TheBattleScene_HoldsTheEightPortraits_SetByTheBuilder()
        {
            // D1c: the scene refers to the portraits so a build carries them.
            WithBattleScene(scene =>
            {
                var s = All<BattleScreen>(scene)[0];
                Assert.AreEqual(8, s.portraitArt.Count(p => p != null), "run tools/make-scene.sh");
                Assert.IsTrue(s.portraitArt.All(p => AssetDatabase.GetAssetPath(p).StartsWith(BattleSceneBuilder.PortraitArtFolder + "/")));
            });
        }

        [Test]
        public void TheBattleScene_HasOneCamera_AndAnEventSystemOnTheInputSystem()
        {
            WithBattleScene(scene =>
            {
                Assert.AreEqual(1, All<Camera>(scene).Length);
                var systems = All<EventSystem>(scene);
                Assert.AreEqual(1, systems.Length);
                Assert.IsNotNull(systems[0].GetComponent<InputSystemUIInputModule>(),
                    "the project's only input handler is the Input System, so the old StandaloneInputModule would fail");
                Assert.AreEqual(0, All<Canvas>(scene).Length, "the canvas is built by code when the scene plays, not saved in it");
            });
        }

        // ---- the empty screen ----------------------------------------------------------------------------------

        static void WithView(Action<BattleView> check)
        {
            var root = new GameObject("BattleSceneTests root");
            try
            {
                var view = new BattleView();
                view.Build(root.transform);
                check(view);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // y measured down from the top of the 1080 reference screen, as 02 GDD 17.3 writes it.
        static void AssertZone(RectTransform zone, float top, float bottom, string name)
        {
            Assert.IsNotNull(zone, name);
            Assert.AreEqual(name, zone.name);
            Assert.AreEqual(1 - bottom / 1080f, zone.anchorMin.y, 1e-5, $"{name}: bottom edge at y {bottom}");
            Assert.AreEqual(1 - top / 1080f, zone.anchorMax.y, 1e-5, $"{name}: top edge at y {top}");
            Assert.AreEqual(0f, zone.anchorMin.x);
            Assert.AreEqual(1f, zone.anchorMax.x);
            Assert.AreEqual(new Vector2(90, 0), zone.offsetMin, $"{name}: 90 px from the left edge (17.1)");
            Assert.AreEqual(new Vector2(-90, 0), zone.offsetMax, $"{name}: 90 px from the right edge (17.1)");
        }

        [Test]
        public void TheEmptyScreen_IsACanvasScaledFrom1920x1080_ThatKeepsItsHeight()
        {
            WithView(view =>
            {
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, view.Canvas.renderMode);
                var scaler = view.Canvas.GetComponent<CanvasScaler>();
                Assert.IsNotNull(scaler);
                Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
                Assert.AreEqual(new Vector2(1920, 1080), scaler.referenceResolution);
                Assert.AreEqual(1f, scaler.matchWidthOrHeight,
                    "match the height, so a wider phone (20:9) only gets more margin at the sides (17.1)");
                Assert.IsNotNull(view.Canvas.GetComponent<GraphicRaycaster>(), "taps reach the boxes");
            });
        }

        [Test]
        public void TheEmptyScreen_HasTheFourZonesOf17_3_InsideTheSafeArea()
        {
            WithView(view =>
            {
                Assert.AreEqual(view.Canvas.transform, view.SafeArea?.parent, "the safe-area panel sits on the canvas");
                AssertZone(view.TopStrip, 24, 170, "Top strip");
                AssertZone(view.Banner, 170, 240, "Banner");
                AssertZone(view.BottomBand, 800, 1050, "Bottom band");
                // P2b-09 (reading R45): the field is the board's one tap catcher, from the turn bar's bottom (170) to the
                // bottom band's top (800), across the whole safe area: 17.3.1's plates reach y 179 and its rings y 793.
                Assert.AreEqual(1 - 800 / 1080f, view.Field.anchorMin.y, 1e-6, "Field bottom");
                Assert.AreEqual(1 - 170 / 1080f, view.Field.anchorMax.y, 1e-6, "Field top");
                Assert.AreEqual(Vector2.zero, view.Field.offsetMin, "Field: the whole safe-area width");
                Assert.AreEqual(Vector2.zero, view.Field.offsetMax);
                foreach (var zone in new[] { view.TopStrip, view.Banner, view.Field, view.BottomBand })
                    Assert.AreEqual(view.SafeArea, zone.parent, $"{zone.name} is inside the safe area");
                Assert.Greater(view.Banner.GetSiblingIndex(), view.Field.GetSiblingIndex(),
                    "the banner is drawn after the field, so it sits on top where they overlap");
                Assert.LessOrEqual(view.BottomBand.anchorMax.y, view.Field.anchorMin.y, "the buttons never cover the field");
            });
        }

        [Test]
        public void FitSafeArea_PutsThePanelOnUnitysSafeArea()
        {
            WithView(view =>
            {
                // A 2400 x 1080 phone with a 120 px notch on the left and a 60 px rounded corner on the right.
                view.FitSafeArea(new Rect(120, 0, 2400 - 120 - 60, 1080), new Vector2(2400, 1080));
                Assert.AreEqual(120 / 2400f, view.SafeArea.anchorMin.x, 1e-6);
                Assert.AreEqual(0f, view.SafeArea.anchorMin.y, 1e-6);
                Assert.AreEqual((2400 - 60) / 2400f, view.SafeArea.anchorMax.x, 1e-6);
                Assert.AreEqual(1f, view.SafeArea.anchorMax.y, 1e-6);
                Assert.AreEqual(Vector2.zero, view.SafeArea.offsetMin);
                Assert.AreEqual(Vector2.zero, view.SafeArea.offsetMax);

                // Turned to the other landscape side: the notch is now on the right.
                view.FitSafeArea(new Rect(60, 0, 2400 - 120 - 60, 1080), new Vector2(2400, 1080));
                Assert.AreEqual(60 / 2400f, view.SafeArea.anchorMin.x, 1e-6);
                Assert.AreEqual((2400 - 120) / 2400f, view.SafeArea.anchorMax.x, 1e-6);
            });
        }
    }
}

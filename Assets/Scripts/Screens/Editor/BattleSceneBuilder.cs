using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace HeroHQ.Screens.Editor
{
    // Makes Assets/Scenes/Battle.unity from nothing (03 Architecture 7.2, 7.4). The scene is never edited by hand:
    // change this file and run it again, from the menu "Hero HQ > Make the Battle scene" or with tools/make-scene.sh.
    public static class BattleSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Battle.unity";
        public static readonly string[] DataFiles = { "heroes", "classes", "traits", "tuning", "teams", "board" };
        /// <summary>The cut-in pictures (03 Architecture 8.5); the data names them by file name.</summary>
        public const string CutInArtFolder = "Assets/Art/CutIns";
        /// <summary>The battle figures (03 Architecture 8.11), named by hero id, and the shader that draws their rims and dimming.</summary>
        public const string FigureArtFolder = "Assets/Art/Figures";
        /// <summary>The two painted backgrounds (03 Architecture 11.2), battle and team select.</summary>
        /// <summary>The eight hero portraits, 640 x 960 in the top-left corner of 1024 x 1024, named by hero id (03 Architecture 11.1 D1c).</summary>
        public const string PortraitArtFolder = "Assets/Art/Portraits";
        public const string BackgroundArtFolder = "Assets/Art/Backgrounds";
        public const string FigureShaderPath = "Assets/Art/Shaders/FigureLook.shader";
        /// <summary>The cut-in lettering's font, Bangers (OFL; its licence sits beside it).</summary>
        public const string LetteringFontPath = "Assets/Art/Fonts/Bangers-Regular.ttf";
        /// <summary>The label and number font, Barlow Condensed ExtraBold Italic (OFL; D1b, TD5: a plain Font, not TextMeshPro).</summary>
        public const string LabelFontPath = "Assets/Art/Fonts/BarlowCondensed-ExtraBoldItalic.ttf";
        /// <summary>The sentence font, plain Barlow Medium (OFL; B20: the rail's hint, as the HUD B still).</summary>
        public const string SentenceFontPath = "Assets/Art/Fonts/Barlow-Medium.ttf";

        [MenuItem("Hero HQ/Make the Battle scene")]
        static void BuildFromMenu()
        {
            // Building replaces the open scene, so ask first if it has unsaved changes.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        // Called by tools/make-scene.sh: Unity.exe -batchmode -quit -executeMethod HeroHQ.Screens.Editor.BattleSceneBuilder.Build
        // An exception here makes Unity exit with an error code, so the script notices.
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // A camera only to clear the background: every box is on a Screen Space Overlay canvas (BattleView).
            var camera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(0x1E, 0x24, 0x30, 0xFF);
            camera.transform.position = new Vector3(0, 0, -10);
            camera.gameObject.AddComponent<AudioListener>();   // the game's ears: nothing is heard without it

            // Taps reach the canvas through the Input System (the project's only input handler). The module fills
            // in Unity's default UI actions itself when the scene starts.
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var screen = new GameObject("Battle", typeof(BattleScreen)).GetComponent<BattleScreen>();
            screen.heroes = Data("heroes");
            screen.classes = Data("classes");
            screen.traits = Data("traits");
            screen.tuning = Data("tuning");
            screen.teams = Data("teams");
            screen.board = Data("board");
            screen.cutInArt = CutInArt();
            screen.letteringFont = LetteringFont();
            screen.labelFont = LabelFont();
            screen.sentenceFont = SentenceFont();
            screen.figureArt = FigureArt();
            screen.moveArt = MoveArt();
            screen.figureShader = FigureShader();
            screen.portraitArt = PortraitArt();
            screen.uiArt = UiArt();
            screen.backgroundArt = BackgroundArt();
            screen.sounds = Sounds();
            screen.sound = Data("sound");

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Could not save {ScenePath}");
            Debug.Log($"BattleSceneBuilder: made {ScenePath}");
        }

        // Every picture in the cut-in folder, as sprites. Unity packs a sprite the scene refers to into the build, so the
        // cut-in finds it by name on a phone too (8.5). A picture that did not import as a sprite stops the build.
        public static Sprite[] CutInArt()
        {
            var paths = Directory.GetFiles(CutInArtFolder, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();
            return paths.Select(path =>
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new InvalidDataException($"{path} did not import as a sprite");
                return sprite;
            }).ToArray();
        }

        // Every picture in the figures folder, as sprites: the scene refers to them so a build carries them (8.11 F5). A
        // picture that did not import as a sprite stops the build.
        public static Sprite[] FigureArt() => SpritesIn(FigureArtFolder);

        /// <summary>The drawings of the quick moves (card 111), named hero id, underscore, drawing.</summary>
        public const string MoveArtFolder = "Assets/Art/Moves";
        public static Sprite[] MoveArt() => SpritesIn(MoveArtFolder);

        // The portraits (D1c), loaded the same way: the scene refers to them so a build carries them.
        public static Sprite[] PortraitArt() => SpritesIn(PortraitArtFolder);

        /// <summary>UI kit v2 (D1d): the kit's folders, frames first (a frames piece wins over a kit piece of the same name); Ink holds the inked battle pieces (card 119).</summary>
        public static readonly string[] UiArtFolders = { "Assets/Art/UI/Frames", "Assets/Art/UI/Kit", "Assets/Art/UI/Icons", "Assets/Art/UI/Ink" };
        public static Sprite[] UiArt() => UiArtFolders.SelectMany(SpritesIn).ToArray();

        static Sprite[] SpritesIn(string folder)
        {
            if (!Directory.Exists(folder)) return new Sprite[0];
            var paths = Directory.GetFiles(folder, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();
            return paths.Select(path =>
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new InvalidDataException($"{path} did not import as a sprite");
                return sprite;
            }).ToArray();
        }

        // The backgrounds, as sprites, so a build carries them (as the figures, 8.11 F5).
        public static Sprite[] BackgroundArt()
        {
            if (!Directory.Exists(BackgroundArtFolder)) return new Sprite[0];
            return Directory.GetFiles(BackgroundArtFolder, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p).Select(path =>
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new InvalidDataException($"{path} did not import as a sprite");
                return sprite;
            }).ToArray();
        }

        /// <summary>The effects and the two music loops (01 Vision S7; sources and licences in CREDITS.md beside them).</summary>
        public const string AudioFolder = "Assets/Audio";
        public static AudioClip[] Sounds() =>
            Directory.GetFiles(AudioFolder, "*.ogg").Select(p => p.Replace('\\', '/')).OrderBy(p => p).Select(path =>
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) throw new InvalidDataException($"{path} did not import as a sound");
                return clip;
            }).ToArray();

        public static Shader FigureShader()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(FigureShaderPath);
            if (shader == null) throw new FileNotFoundException($"{FigureShaderPath} is missing or did not compile", FigureShaderPath);
            return shader;
        }

        /// <summary>Bangers, the cut-in lettering's font (03 Architecture 8.5). Like the pictures, the scene refers to it so
        /// Unity packs it into a build. A font that did not import stops the build.</summary>
        public static Font LabelFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(LabelFontPath);
            if (font == null) throw new FileNotFoundException($"{LabelFontPath} is missing or not imported as a Font", LabelFontPath);
            return font;
        }

        public static Font SentenceFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(SentenceFontPath);
            if (font == null) throw new FileNotFoundException($"{SentenceFontPath} is missing or not imported as a Font", SentenceFontPath);
            return font;
        }

        public static Font LetteringFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(LetteringFontPath);
            if (font == null) throw new FileNotFoundException($"{LetteringFontPath} is missing or not imported as a Font", LetteringFontPath);
            return font;
        }

        static TextAsset Data(string name)
        {
            var path = $"Assets/Data/{name}.json";
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (asset == null) throw new FileNotFoundException($"{path} is missing or not imported as a TextAsset", path);
            return asset;
        }
    }
}

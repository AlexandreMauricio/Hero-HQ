using System;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The gear and the settings panel (P2b-05; 02 GDD 17.8; 03 Architecture 8.1 A5), drawn by code like every other box.
    /// The <b>gear</b> sits in the top strip's right corner (120 px, clear of the turn bar). The <b>panel</b> covers the
    /// whole screen with a dark shade that takes every tap (so nothing under it can be pressed while it is open) and holds
    /// <b>Cut-ins</b>: <i>first time full, then short</i> / <i>always full</i> / <i>off</i>, the <b>Music</b> and <b>Effects</b>
    /// sliders (card 99), then <b>Quit fight</b> in a fight or a wide <b>Close</b> without one, and the music's credit. In a fight only the
    /// gold cross goes back to it (OWNER 2026-12-22). Look: 01 Vision <i>Ink look</i>, step 5. This class only draws and passes taps on;
    /// <see cref="BattleScreen"/> pauses the game, keeps the choice and restarts the fight.
    ///
    /// The gear and the panel each carry their own small Canvas with "override sorting" (a Unity switch that lets a box
    /// draw and take taps above its siblings whatever the order they were made in), so the gear can still be pressed during
    /// a cut-in, which is made later and covers the whole screen, and the panel draws over a cut-in that is already playing.
    /// </summary>
    public sealed class SettingsPanel
    {
        /// <summary>17.1: a must-press button is at least 144 px; the gear is 120 px by 17.8 and 03 8.1 A5 (the top strip is 146 px tall).</summary>
        public const float GearSize = 120, OptionHeight = 150, ActionHeight = 144, MinPress = 144;
        /// <summary>The panel's width and its height per screen; the cross's touch box.</summary>
        public const float BoxWidth = 1140, BattleHeight = 970, TeamSelectHeight = 910, CloseTouch = 144;
        public const int GearOrder = 10, PanelOrder = 20;

        /// <summary>Taps, passed on to BattleScreen.</summary>
        public Action GearTapped, CloseTapped, QuitTapped;
        public Action<CutInSetting> CutInChosen;

        public VolumeSlider Music { get; private set; }
        public VolumeSlider Effects { get; private set; }
        public Text Credits { get; private set; }

        public RectTransform Gear { get; private set; }
        public GameObject Panel { get; private set; }
        /// <summary>The full-screen dark shade: it takes every tap while the panel is open.</summary>
        public Image Shade { get; private set; }
        public RectTransform Box { get; private set; }
        public Text Title { get; private set; }
        public Text CutInsLabel { get; private set; }
        public Text PausedNote { get; private set; }
        /// <summary>The three Cut-ins choices in the order of <see cref="CutInSetting"/>.</summary>
        public UnityEngine.UI.Button[] CutInButtons { get; } = new UnityEngine.UI.Button[3];
        public Text[] CutInTexts { get; } = new Text[3];
        public UnityEngine.UI.Button QuitButton { get; private set; }
        /// <summary>The cross in the title bar: gold in a fight, where it is the only way back, red without one.</summary>
        public UnityEngine.UI.Button CloseButton { get; private set; }
        /// <summary>CLOSE, as wide as the panel; only without a fight. The same as the cross.</summary>
        public UnityEngine.UI.Button WideClose { get; private set; }
        public Text WideCloseText { get; private set; }
        public Text QuitText { get; private set; }

        Image cross;
        readonly Image[] plates = new Image[3];
        bool inFight = true;
        CutInSetting shown;

        public bool IsOpen => Panel != null && Panel.activeSelf;
        /// <summary>The choice that is lit.</summary>
        public CutInSetting Shown => shown;

        static readonly string[] ChoiceWords = { "FIRST TIME FULL,\nTHEN SHORT", "ALWAYS FULL", "OFF" };
        const float Margin = 44;
        // From the panel's top: the middle of the CUT-INS line, the choices, the two sliders, the paused line; the buttons and credits from its bottom.
        const float CutInsMiddle = 150, ChoicesY = 190, MusicY = 354, EffectsY = 474, PausedMiddle = 630, ActionsUp = 288, CreditsUp = 119, CreditsHeight = 80;
        const float RuleFrom = Margin + 206;   // right of CUT-INS
        public const string PausedWords = "Fight paused. Tap X to go back.";
        /// <summary>The battle music's makers (OWNER 2026-12-19: must not be forgotten), broken so it stays at 32 px.</summary>
        public const string CreditWords = "Battle music: Battle Theme A by Alex Smith\n(cynicmusic.com, pixelsphere.org), loop version by Ferk";
        public static readonly Color InkGold = new Color32(236, 184, 92, 255), QuitRed = new Color32(236, 98, 88, 255);
        static readonly Color SmallPrint = new Color32(150, 156, 172, 255), Slate = new Color32(66, 71, 86, 255), Cloth = new Color32(33, 35, 45, 255);

        /// <summary>Builds the gear in <paramref name="topStrip"/> and the panel under <paramref name="canvas"/> (hidden).</summary>
        public void Build(RectTransform topStrip, Transform canvas)
        {
            BuildGear(topStrip);
            BuildPanel(canvas);
        }

        RectTransform inkGear, kitGear;

        RectTransform GearLook(string name)
        {
            var look = BattleView.NewRect(name, Gear);
            look.anchorMin = Vector2.zero;
            look.anchorMax = Vector2.one;
            look.sizeDelta = Vector2.zero;
            return look;
        }

        /// <summary>The ink gear in a fight, the kit's on team select, which keeps the kit's look.</summary>
        public void ShowGearLook(bool inFight)
        {
            if (inkGear == null) return;   // built without the pictures
            inkGear.gameObject.SetActive(inFight);
            kitGear.gameObject.SetActive(!inFight);
        }

        void BuildGear(RectTransform topStrip)
        {
            Gear = BattleView.NewRect("Gear", topStrip);
            Gear.anchorMin = Gear.anchorMax = new Vector2(1, 1);
            Gear.pivot = new Vector2(1, 1);
            Gear.sizeDelta = new Vector2(GearSize, GearSize);
            Gear.anchoredPosition = new Vector2(0, -(146 - GearSize) / 2);   // centred in the 146 px strip

            var face = Gear.gameObject.AddComponent<Image>();
            face.sprite = BattleView.Rounded;
            face.type = Image.Type.Sliced;
            face.color = BattleView.Grey;
            var button = Gear.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => GearTapped?.Invoke());
            if (BattleView.Ui("ink_gear_plate") != null)
            {
                // In a fight the torn ink plate (01 Vision *Ink look*), on team select the square kit button; shrinks when pressed (Q2).
                face.color = Color.clear;
                inkGear = GearLook("Ink look");
                BattleView.Inked("Plate", inkGear, "ink_gear_plate");
                BattleView.Panel("Icon", inkGear, BattleView.InkBone, BattleView.Ui("ink_gear")).rectTransform.Inset(26);
                kitGear = GearLook("Kit look");
                BattleView.Kit("Button", kitGear, "btn_square_graphite", 10, BattleView.Grey);
                BattleView.Panel("Icon", kitGear, Color.white, BattleView.Ui("gear")).rectTransform.Inset(28);
                ShowGearLook(inFight: true);
                Gear.gameObject.AddComponent<PressShrink>();
            }
            else
            {
                var inside = BattleView.Panel("Inside", Gear, BattleView.Body, BattleView.Rounded);
                inside.type = Image.Type.Sliced;
                inside.rectTransform.Inset(5);

                // A gear is a ring of teeth round a hole: the eight-pointed burst drawn for bad effects, with a dark hole.
                var teeth = BattleView.Panel("Teeth", Gear, BattleView.MissGrey, BattleView.Spiked);
                teeth.rectTransform.Inset(18);
                BattleView.Panel("Hole", Gear, BattleView.Body, BattleView.Rounded).rectTransform.Inset(44);
            }

            OnTop(Gear.gameObject, GearOrder);
        }

        void BuildPanel(Transform canvas)
        {
            var root = BattleView.NewRect("Settings panel", canvas);
            root.Inset(0);
            Panel = root.gameObject;
            Shade = Panel.AddComponent<Image>();
            Shade.color = new Color(0, 0, 0, BattleView.FromStill(0.8f));   // the still's 80 % (UI Kit; B80)
            Shade.raycastTarget = true;   // nothing under the panel can be pressed while it is open
            OnTop(Panel, PanelOrder);

            Box = BattleView.NewRect("Box", root);
            Box.anchorMin = Box.anchorMax = new Vector2(0.5f, 0.5f);
            Box.sizeDelta = new Vector2(BoxWidth, BattleHeight);
            // The cloth is drawn 10 px inside the box (8 at the foot); its picture has 24 px of air for the pen lines.
            var cloth = BattleView.Kit("Cloth", Box, "ink_panel", 0, Cloth).rectTransform;
            cloth.offsetMin = new Vector2(-14, -16);
            cloth.offsetMax = new Vector2(14, 14);

            Ink("Title stroke", Box, "ink_title", BoxWidth / 2, 65.5f, 640, 93, BattleView.Blue);
            Title = BattleView.Lettering(Words("Title", Box, "SETTINGS", 74, BattleView.InkBone, BoxWidth / 2, 67));
            BattleView.InkEdge(Title, 3);

            CloseButton = Press("Cross", Box, CloseTouch, CloseTouch, () => CloseTapped?.Invoke());
            cross = Ink("Picture", CloseButton.transform, "ink_cross_gold", CloseTouch / 2, CloseTouch / 2, 116, 110, InkGold);
            if (cross.sprite == null) Words("X", CloseButton.transform, "X", 64, HeroFigure.Ink, CloseTouch / 2, CloseTouch / 2);

            CutInsLabel = SectionWord(Box, "CUT-INS", CutInsMiddle);
            Rule(Box, RuleFrom, BoxWidth - Margin, CutInsMiddle);
            var width = (BoxWidth - 2 * Margin - 2 * 24) / 3;
            for (int i = 0; i < 3; i++)
            {
                var setting = (CutInSetting)i;
                CutInButtons[i] = Press(ChoiceWords[i].Replace("\n", " "), Box, width, OptionHeight, () => CutInChosen?.Invoke(setting));
                Place((RectTransform)CutInButtons[i].transform, Margin + i * (width + 24), ChoicesY, width, OptionHeight);
                plates[i] = Ink("Plate", CutInButtons[i].transform, "ink_choice", width / 2, OptionHeight / 2, 334, 142, Slate);
                CutInTexts[i] = BattleView.Lettering(Words("Label", CutInButtons[i].transform, ChoiceWords[i], 40, BattleView.InkBone, width / 2, OptionHeight / 2 + 2));
            }

            Music = VolumeSlider.Build(Box, "MUSIC", MusicY);
            Effects = VolumeSlider.Build(Box, "EFFECTS", EffectsY);

            PausedNote = Sentence(Words("Paused", Box, PausedWords, 40, BattleView.InkBone, BoxWidth / 2, PausedMiddle));
            var noteHalf = PausedNote.preferredWidth / 2 + 28;
            Rule(PausedNote.transform, -BoxWidth / 2 + Margin, -noteHalf, 0);
            Rule(PausedNote.transform, noteHalf, BoxWidth / 2 - Margin, 0);

            (QuitButton, QuitText) = FootButton("QUIT FIGHT", "ink_button_quit", 514, 64, QuitRed, Slate, () => QuitTapped?.Invoke());
            BattleView.InkEdge(QuitText, 3);
            (WideClose, WideCloseText) = FootButton("CLOSE", "ink_button_close", BoxWidth - 2 * Margin, 72, HeroFigure.Ink, InkGold, () => CloseTapped?.Invoke());

            Credits = Sentence(Words("Credits", Box, CreditWords, 32, SmallPrint, BoxWidth / 2, 0));
            Panel.SetActive(false);
        }

        // An inked picture with its middle at (x, y) from the parent's top left; without the pictures a plain box of its size.
        internal static Image Ink(string name, Transform parent, string piece, float x, float y, float width, float height, Color plain)
        {
            var image = BattleView.Inked(name, parent, piece);
            if (image == null)
            {
                image = BattleView.Panel(name, parent, plain);
                image.rectTransform.sizeDelta = new Vector2(width, height);
            }
            Middle(image.rectTransform, x, y);
            return image;
        }

        static void Middle(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, -y);
        }

        // Words in the label font with their middle at (x, y); their box has no size, they run past it on every side.
        static Text Words(string name, Transform parent, string words, int size, Color colour, float x, float y)
        {
            var text = BattleView.Label(name, parent, words, size, colour, TextAnchor.MiddleCenter);
            text.rectTransform.sizeDelta = Vector2.zero;
            Middle(text.rectTransform, x, y);
            return text;
        }

        static Text Sentence(Text text)
        {
            if (BattleView.SentenceFont != null) text.font = BattleView.SentenceFont;
            return text;
        }

        // CUT-INS, MUSIC, EFFECTS: at the left margin, their middle at y.
        internal static Text SectionWord(Transform parent, string words, float y)
        {
            var text = Words("Label", parent, words, 40, BattleView.InkBone, Margin + 4, y);
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        // A touch box that shrinks and darkens while pressed; what is drawn in it lets taps through.
        static UnityEngine.UI.Button Press(string name, RectTransform parent, float width, float height, Action tapped)
        {
            var rect = BattleView.NewRect(name, parent);
            rect.sizeDelta = new Vector2(width, height);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => tapped());
            rect.gameObject.AddComponent<PressShrink>().Darkens = true;
            return button;
        }

        // One of the big buttons at the panel's foot, in its middle.
        (UnityEngine.UI.Button button, Text text) FootButton(string words, string piece, float width, int size, Color colour, Color plain, Action tapped)
        {
            var button = Press(words, Box, width, ActionHeight, tapped);
            Ink("Stroke", button.transform, piece, width / 2, ActionHeight / 2, width - 12, ActionHeight - 12, plain);
            return (button, BattleView.Lettering(Words("Label", button.transform, words, size, colour, width / 2, ActionHeight / 2 + 2)));
        }

        // The thin pen line from x to x, y from the parent's top left (or, under a text, from its middle).
        static void Rule(Transform parent, float from, float to, float y)
        {
            var picture = BattleView.Kit("Rule", parent, "ink_rule", 0, Slate);
            picture.type = Image.Type.Simple;   // one stroke, squeezed whole: nine parts would leave a step in it
            var line = picture.rectTransform;
            line.sizeDelta = new Vector2(to - from + 12, picture.sprite == null ? 3 : 16);   // the picture has 6 px of air all round
            Middle(line, (from + to) / 2, y);
        }

        // A box at (x, y) from the top left of its parent, with the given size.
        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // Draws and takes taps above everything made before or after it (a cut-in is made later and covers the screen).
        static void OnTop(GameObject box, int order)
        {
            var canvas = box.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            box.AddComponent<GraphicRaycaster>();
        }

        /// <summary>Lights the chosen Cut-ins button: ink with a torn edge and a tick, gold, or grey in a fight, where only the cross is gold (OWNER 2026-12-22).</summary>
        public void ShowChoice(CutInSetting setting)
        {
            shown = setting;
            for (int i = 0; i < 3; i++)
            {
                var on = i == (int)setting;
                if (plates[i].sprite != null) BattleView.SetKit(plates[i], !on ? "ink_choice" : inFight ? "ink_choice_on_grey" : "ink_choice_on_gold");
                else plates[i].color = on ? HeroFigure.Ink : Slate;
                CutInTexts[i].color = on && !inFight ? InkGold : BattleView.InkBone;
            }
        }

        /// <summary>
        /// Opens the panel. <paramref name="noFight"/> (team select, P2b-11; over the result, 02 GDD 17.16): there is no fight to
        /// go back to or quit, so the wide Close takes the place of Quit fight and the paused line, and the panel is 910 tall instead of 970.
        /// <paramref name="music"/> and <paramref name="effects"/>: where the two sliders stand, 0–100.
        /// </summary>
        public void Show(CutInSetting current, int music, int effects, bool noFight = false)
        {
            inFight = !noFight;
            ShowChoice(current);
            Music.Show(music);
            Effects.Show(effects);
            var height = inFight ? BattleHeight : TeamSelectHeight;
            Box.sizeDelta = new Vector2(BoxWidth, height);
            BattleView.SetKit(cross, inFight ? "ink_cross_gold" : "ink_cross_red");
            Middle((RectTransform)CloseButton.transform, BoxWidth - 86, inFight ? 72 : 68);
            PausedNote.gameObject.SetActive(inFight);
            QuitButton.gameObject.SetActive(inFight);
            WideClose.gameObject.SetActive(!inFight);
            foreach (var button in new[] { QuitButton, WideClose }) Middle((RectTransform)button.transform, BoxWidth / 2, height - ActionsUp + ActionHeight / 2);
            Middle(Credits.rectTransform, BoxWidth / 2, height - CreditsUp + CreditsHeight / 2);
            Panel.SetActive(true);
        }

        public void Hide() => Panel.SetActive(false);
    }
}

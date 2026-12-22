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
    /// sliders (card 99; UI Kit <i>Settings panel with sound</i>), then <b>Resume</b>, <b>Quit fight</b> and the music's credit. This class only draws and passes taps on; <see cref="BattleScreen"/> pauses the game, keeps the
    /// choice and restarts the fight.
    ///
    /// The gear and the panel each carry their own small Canvas with "override sorting" (a Unity switch that lets a box
    /// draw and take taps above its siblings whatever the order they were made in), so the gear can still be pressed during
    /// a cut-in, which is made later and covers the whole screen, and the panel draws over a cut-in that is already playing.
    /// </summary>
    public sealed class SettingsPanel
    {
        /// <summary>17.1: a must-press button is at least 144 px; the gear is 120 px by 17.8 and 03 8.1 A5 (the top strip is 146 px tall).</summary>
        public const float GearSize = 120, OptionHeight = 150, ActionHeight = 144, MinPress = 144;
        /// <summary>UI Kit v3: the panel's width and its height per screen; the close's touch box (17.8: 120, like the gear).</summary>
        public const float BoxWidth = 1140, BattleHeight = 970, TeamSelectHeight = 910, CloseTouch = 120;
        public const int GearOrder = 10, PanelOrder = 20;

        /// <summary>Taps, passed on to BattleScreen.</summary>
        public Action GearTapped, ResumeTapped, QuitTapped;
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
        public UnityEngine.UI.Button ResumeButton { get; private set; }
        public UnityEngine.UI.Button QuitButton { get; private set; }
        /// <summary>The round red close in the title bar: the same as Resume / Close.</summary>
        public UnityEngine.UI.Button CloseButton { get; private set; }
        public Text ResumeText { get; private set; }
        public Text QuitText { get; private set; }

        readonly Image[] optionFrames = new Image[3];
        readonly GameObject[] ticks = new GameObject[3];
        CutInSetting shown;

        public bool IsOpen => Panel != null && Panel.activeSelf;
        /// <summary>The choice that is lit.</summary>
        public CutInSetting Shown => shown;

        static readonly string[] Words = { "First time full,\nthen short", "Always full", "Off" };
        const float Rim = 14, BarTop = Rim - 8, BarHeight = 96, Margin = 44;
        // From the panel's top (UI Kit): the cut-ins tab and choices, the two sliders, the paused line; the buttons and credits from its bottom.
        const float TabY = 126, ChoicesY = 190, MusicY = 354, EffectsY = 474, PausedY = 594, PausedHeight = 72, ActionsUp = 288, CreditsUp = 116, CreditsHeight = 80;
        public const float TabHeight = 48;
        /// <summary>The battle music's makers (OWNER 2026-12-19: must not be forgotten), broken so it stays at 32 px.</summary>
        public const string CreditWords = "Battle music: Battle Theme A by Alex Smith\n(cynicmusic.com, pixelsphere.org), loop version by Ferk";
        static readonly Color TabWord = new Color32(236, 230, 216, 255);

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

            // UI Kit v3 (OWNER 2026-12-09, Round 9): the graphite panel with its 96 px title bar, SETTINGS centred in it and the
            // round red close at its right end; a CUT-INS tab over three equal chunky choices; the paused note between bronze
            // hairlines; RESUME (gold, the one main action) and QUIT FIGHT (red) at the bottom. Height per screen (Show).
            Box = BattleView.NewRect("Box", root);
            Box.anchorMin = Box.anchorMax = new Vector2(0.5f, 0.5f);
            Box.sizeDelta = new Vector2(BoxWidth, BattleHeight);
            if (BattleView.Ui("v3_panel") != null) BattleView.Kit("Panel", Box, "v3_panel", 8, BattleView.Body);
            else
            {
                BattleView.Panel("Edge", Box, BattleView.Grey);
                BattleView.Panel("Body", Box, BattleView.Body).rectTransform.Inset(6);
            }

            Title = TeamSelectView.Heading(BattleView.Label("Title", Box, "SETTINGS", 64, Color.white, TextAnchor.MiddleCenter), 4);
            Place(Title.rectTransform, Rim, BarTop, BoxWidth - 2 * Rim, BarHeight);

            // The round red close: 84 px drawn in a 120 px touch box, does what Resume / Close does (OWNER 2026-12-09, "Yes, add it").
            var close = BattleView.NewRect("Close", Box);
            Place(close, BoxWidth - Rim - 22 - 42 - CloseTouch / 2, BarTop + BarHeight / 2 - CloseTouch / 2, CloseTouch, CloseTouch);
            var hit = close.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            CloseButton = close.gameObject.AddComponent<UnityEngine.UI.Button>();
            CloseButton.targetGraphic = hit;
            CloseButton.transition = Selectable.Transition.None;
            CloseButton.onClick.AddListener(() => ResumeTapped?.Invoke());
            var drawn = BattleView.Kit("Round close", close, "v3_close", 0, BattleView.Red);
            drawn.raycastTarget = false;
            drawn.rectTransform.Inset((CloseTouch - 84) / 2 - 10);   // 84 px drawn + the piece's 10 px pad
            if (BattleView.Ui("v3_close") == null)
                BattleView.Label("X", close, "X", 48, Color.white, TextAnchor.MiddleCenter);
            close.gameObject.AddComponent<PressShrink>();

            // CUT-INS: the tab and a bronze hairline to the right edge.
            CutInsLabel = Tab(Box, "CUT-INS", TabY);
            Hairline(Box, Margin + 206, TabY + 23, BoxWidth - 2 * Margin - 206);

            var width = (BoxWidth - 2 * Margin - 2 * 24) / 3;
            for (int i = 0; i < 3; i++)
            {
                var setting = (CutInSetting)i;
                var (button, frame, text) = Choice(Box, Words[i], width, OptionHeight, 40, "v3_btn", BattleView.Grey);
                Place((RectTransform)button.transform, Margin + i * (width + 24), ChoicesY, width, OptionHeight);
                button.onClick.AddListener(() => CutInChosen?.Invoke(setting));
                CutInButtons[i] = button;
                optionFrames[i] = frame;
                CutInTexts[i] = text;
                text.gameObject.AddComponent<TitleFill>();   // the pale blue shade; off on the chosen one (ShowChoice)
                // The gold tick disc on the chosen one (the shape that backs the colour). B115: a plain disc; the kit's has a navy face.
                var tick = BattleView.Panel("Tick", button.transform, BattleView.Gold, BattleView.Rounded);
                Place(tick.rectTransform, width - 51, 13, 34, 34);
                BattleView.Panel("Check", tick.rectTransform, BattleView.Body, BattleView.Ui("check")).rectTransform.Inset(3);
                tick.raycastTarget = false;
                ticks[i] = tick.gameObject;
            }

            Music = VolumeSlider.Build(Box, "MUSIC", MusicY);
            Effects = VolumeSlider.Build(Box, "EFFECTS", EffectsY);

            PausedNote = BattleView.Label("Paused", Box, "The fight is paused.", 40, new Color32(170, 182, 206, 255), TextAnchor.MiddleCenter);
            if (BattleView.SentenceFont != null) PausedNote.font = BattleView.SentenceFont;
            Place(PausedNote.rectTransform, 0, PausedY, BoxWidth, PausedHeight);
            var noteHalf = PausedNote.preferredWidth / 2 + 28;
            Hairline(PausedNote.rectTransform, Margin, PausedHeight / 2 - 1, BoxWidth / 2 - noteHalf - Margin);
            Hairline(PausedNote.rectTransform, BoxWidth / 2 + noteHalf, PausedHeight / 2 - 1, BoxWidth / 2 - noteHalf - Margin);

            var actionWidth = (BoxWidth - 2 * Margin - 24) / 2;
            var (resume, _, resumeText) = Choice(Box, "Resume", actionWidth, ActionHeight, 56, "v3_btn_gold", BattleView.Blue);
            resumeText.color = BattleView.Body;   // navy on gold
            resume.onClick.AddListener(() => ResumeTapped?.Invoke());
            ResumeButton = resume;
            ResumeText = resumeText;

            var (quit, _, quitText) = Choice(Box, "Quit fight", actionWidth, ActionHeight, 56, "v3_btn_red", BattleView.Red);
            quitText.gameObject.AddComponent<TitleFill>();   // the still's pale blue shade; before the outline, which keeps its own colour
            BattleView.InkEdge(quitText, 2);
            quit.onClick.AddListener(() => QuitTapped?.Invoke());
            QuitButton = quit;
            QuitText = quitText;
            Place((RectTransform)quit.transform, BoxWidth - Margin - actionWidth, BattleHeight - ActionsUp, actionWidth, ActionHeight);

            Credits = BattleView.Label("Credits", Box, CreditWords, 32, new Color32(0x8C, 0x98, 0xB2, 255), TextAnchor.MiddleCenter);
            if (BattleView.SentenceFont != null) Credits.font = BattleView.SentenceFont;

            Panel.SetActive(false);
        }

        // A chunky v3 button: the kit piece (or a plain coloured box without the kit) with its words in Bangers, capitals.
        static (UnityEngine.UI.Button button, Image frame, Text text) Choice(RectTransform parent, string words, float width, float height, int size, string piece, Color fallback)
        {
            var rect = BattleView.NewRect(words.Replace("\n", " "), parent);
            Place(rect, 0, 0, width, height);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            var frame = BattleView.Kit("Face", rect, piece, 14, fallback);
            frame.raycastTarget = false;
            var text = BattleView.Lettering(BattleView.Label("Label", rect, words.ToUpperInvariant(), size, Color.white, TextAnchor.MiddleCenter));
            text.lineSpacing = 0.9f;
            rect.gameObject.AddComponent<PressShrink>();
            return (button, frame, text);
        }

        // A section's label on its graphite tab, at the left margin.
        internal static Text Tab(RectTransform parent, string words, float y)
        {
            var tab = BattleView.NewRect(words + " tab", parent);
            Place(tab, Margin, y, 190, TabHeight);
            BattleView.Kit("Back", tab, "v3_tab", 4, BattleView.Track).raycastTarget = false;
            return BattleView.Label("Label", tab, words, 32, TabWord, TextAnchor.MiddleCenter);
        }

        // A 2 px bronze line (the section rule).
        static Image Hairline(Transform parent, float x, float y, float width)
        {
            var line = BattleView.Panel("Hairline", parent, new Color32(150, 112, 60, 160));
            Place(line.rectTransform, x, y, Mathf.Max(0, width), 2);
            return line;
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

        /// <summary>Lights the chosen Cut-ins button (gold rim, gold words and the tick disc; the others graphite and white).</summary>
        public void ShowChoice(CutInSetting setting)
        {
            shown = setting;
            for (int i = 0; i < 3; i++)
            {
                var on = i == (int)setting;
                if (BattleView.Ui("v3_btn_on") != null) BattleView.SetKit(optionFrames[i], on ? "v3_btn_on" : "v3_btn");
                else optionFrames[i].color = on ? BattleView.Blue : BattleView.Grey;
                CutInTexts[i].color = on ? BattleView.Gold : Color.white;
                CutInTexts[i].GetComponent<TitleFill>().enabled = !on;
                ticks[i].SetActive(on);
            }
        }

        /// <summary>
        /// Opens the panel. <paramref name="noFight"/> (team select, P2b-11; over the result, 02 GDD 17.16): there is no fight to
        /// resume or quit, so the Resume button reads "Close" and fills the width, and Quit fight and "The fight is paused." are
        /// hidden (reading R49 c). The panel is 970 tall in a fight, 910 without one.
        /// <paramref name="music"/> and <paramref name="effects"/>: where the two sliders stand, 0–100.
        /// </summary>
        public void Show(CutInSetting current, int music, int effects, bool noFight = false)
        {
            ShowChoice(current);
            Music.Show(music);
            Effects.Show(effects);
            var height = noFight ? TeamSelectHeight : BattleHeight;
            Box.sizeDelta = new Vector2(BoxWidth, height);
            PausedNote.gameObject.SetActive(!noFight);
            QuitButton.gameObject.SetActive(!noFight);
            ResumeText.text = (noFight ? CloseWords : "Resume").ToUpperInvariant();
            var actionWidth = (BoxWidth - 2 * Margin - 24) / 2;
            Place((RectTransform)ResumeButton.transform, Margin, height - ActionsUp, noFight ? BoxWidth - 2 * Margin : actionWidth, ActionHeight);
            Place(Credits.rectTransform, Margin, height - CreditsUp, BoxWidth - 2 * Margin, CreditsHeight);
            Panel.SetActive(true);
        }

        /// <summary>What the Resume button reads with no fight to resume, where it only closes the panel.</summary>
        public const string CloseWords = "Close";

        public void Hide() => Panel.SetActive(false);
    }
}

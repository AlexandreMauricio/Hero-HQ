using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    // Builds every box of the battle screen by code under one Canvas, and knows no rules (03 Architecture 7.2).
    // P2a-04: the canvas scaled from 1920 x 1080, the safe-area panel and the four zones of 02 GDD 17.3.
    // P2a-07: the ten figures at their squares' places (board.json since P2b-07), the turn-order bar (17.4, no sliding yet), the seed in a
    // corner and the end text. P2a-08: the beats, numbers and banner. P2a-09: the three buttons, the turn line and the
    // info strip in the bottom band, and the taps (passed on to BattleScreen through HeroTapped, EmptyTapped, ButtonTapped).
    // P2b-04: the bar's entries slide, and the three buttons exist only while your hero is choosing (they slide in and out;
    // the bottom band's right corner shows the acting hero's face and turn line the rest of the time).
    // P2b-05: the gear in the top strip and the settings panel (SettingsPanel); ClearShow takes a cut-in and banner away.
    // P2b-06: the end part is ResultPanel (VICTORY or DEFEAT in the cut-in's lettering, then the turns, your heroes standing and Play again).
    // P2b-09: the board of 02 GDD 17.3.1 (option 5): each hero a standing figure, a ground ring and a plate, in four drawing
    // layers; empty squares not drawn (OWNER 2026-12-03); one tap catcher over the field, and FieldTap decides which hero a finger means.
    public class BattleView
    {
        const float ReferenceWidth = 1920, ReferenceHeight = 1080;
        const float SideMargin = 90; // 02 GDD 17.1: what the player must see or press stays 90 px from the sides

        // 02 GDD 17.1's colours: yours blue, the rival red, gold for the ultimate, green for a buff.
        public static readonly Color Blue = new Color32(0x2F, 0x7B, 0xEA, 0xFF);
        public static readonly Color Red = new Color32(0xE0, 0x43, 0x3D, 0xFF);
        public static readonly Color Gold = new Color32(0xF2, 0xC2, 0x30, 0xFF);
        public static readonly Color Green = new Color32(0x3B, 0xB2, 0x73, 0xFF);
        public static readonly Color LightBlue = new Color32(0x7F, 0xD3, 0xFF, 0xFF);
        internal static readonly Color Grey = new Color32(0x5A, 0x61, 0x70, 0xFF);
        public static readonly Color Body = new Color32(0x26, 0x2C, 0x38, 0xFF);
        public static readonly Color Track = new Color32(0x10, 0x13, 0x1A, 0xFF);
        internal static readonly Color HealthColor = new Color32(0x8E, 0x9B, 0xB0, 0xFF);
        internal static readonly Color Background = new Color32(0x1E, 0x24, 0x30, 0xFF);   // the camera's clear colour
        /// <summary>17.1: amber is a hit chance below 100 %.</summary>
        public static readonly Color Amber = new Color32(0xFF, 0xA8, 0x2E, 0xFF);
        internal static readonly Color ShieldColor = new Color32(0xE6, 0xEA, 0xF2, 0xFF);

        const float NowSize = 140, EntrySize = 120, EntryGap = 12;   // 17.4: NOW larger; the top strip is 146 px tall

        /// <summary>One entry of the turn-order bar as drawn.</summary>
        public sealed class BarEntry
        {
            public Fighter Who;
            public bool Skipped, Now, Diamond, Dimmed;
            public RectTransform Rect;
            public Text Initials;
            /// <summary>The hero's face crop where they have drawn art (hidden letters), else null (hero-card fast lane, <see cref="HeroFace"/>).</summary>
            public Image Face;
            public GameObject Strike;
            /// <summary>P2b-03 (17.4): the white outline a hold on one of this hero's entries lights on all of them (a UI Outline effect on the frame, off until asked).</summary>
            public Outline LitOutline;
            public Hold Hold;
            public bool Lit => LitOutline != null && LitOutline.enabled;
        }

        public Canvas Canvas { get; private set; }
        /// <summary>Look pass D2 (03 Architecture 11.2): the painted background, the Canvas's first child, outside the safe
        /// area, catching no tap. Off (the camera's clear colour shows) until a picture is given.</summary>
        public Image Backdrop { get; private set; }
        /// <summary>The picture the fight and its result stand on (set by BattleScreen); none = the clear colour.</summary>
        public Sprite BattleBackdrop;
        public RectTransform SafeArea { get; private set; }
        public RectTransform TopStrip { get; private set; }
        public RectTransform Banner { get; private set; }
        public RectTransform Field { get; private set; }
        public RectTransform BottomBand { get; private set; }

        /// <summary>The bar's entries live here, centred in the top strip.</summary>
        public RectTransform BarRow { get; private set; }
        public Text Seed { get; private set; }
        /// <summary>The result screen (P2b-06): VICTORY or DEFEAT, then the panel with Play again.</summary>
        public ResultPanel Result { get; private set; }
        /// <summary>The result screen's box, on while the result shows.</summary>
        public GameObject End => Result.gameObject;

        readonly Dictionary<Fighter, HeroFigure> figures = new Dictionary<Fighter, HeroFigure>();
        readonly List<BarEntry> bar = new List<BarEntry>();

        public IReadOnlyDictionary<Fighter, HeroFigure> Figures => figures;
        public IReadOnlyList<BarEntry> Bar => bar;

        Rect fittedSafeArea;
        Vector2 fittedScreen;

        // ---- taps (P2a-09): BattleScreen sets these; the view only passes the taps on ---------------------------------

        /// <summary>A hero's box was tapped.</summary>
        public Action<Fighter> HeroTapped;
        /// <summary>The field was tapped where no hero stands.</summary>
        public Action EmptyTapped;
        /// <summary>One of the three skill buttons was tapped.</summary>
        public Action<HeroHQ.Rules.Button> ButtonTapped;

        // ---- holds (P2b-03; 02 GDD 17.1, 17.4, 17.5): BattleScreen sets these; the view only passes them on ------------

        /// <summary>A finger has been held 0.4 s on a hero's figure (<c>false</c>) or on one of their turn-bar entries (<c>true</c>).</summary>
        public Action<Fighter, bool> HeroHeld;
        /// <summary>A finger has been held 0.4 s on a skill button.</summary>
        public Action<HeroHQ.Rules.Button> ButtonHeld;
        /// <summary>The finger lifted after any hold (or the held box was destroyed): the card closes, the lights go out.</summary>
        public Action HoldEnded;

        /// <summary>The fight on show (set by <see cref="ShowFight"/>); the hero card reads the class and trait names from its data.</summary>
        public Fight Fight { get; private set; }

        /// <summary>The hero card's box (P2b-03).</summary>
        public HeroCardView Card { get; } = new HeroCardView();

        /// <summary>The gear in the top strip and the settings panel (P2b-05).</summary>
        public SettingsPanel Settings { get; } = new SettingsPanel();

        public void Build(Transform parent)
        {
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Canvas = go.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            // Scale with the screen, keeping the full 1080 height: a wider phone shows more at the sides (17.1).
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1;

            // D2: 2400 x 1080 centred, grown to cover the whole screen past 20:9 (the sides are cut on a narrower one).
            var background = NewRect("Background", Canvas.transform);
            background.anchorMin = background.anchorMax = new Vector2(0.5f, 0.5f);
            background.sizeDelta = new Vector2(2400, 1080);
            var cover = background.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = 2400f / 1080f;
            Backdrop = background.gameObject.AddComponent<Image>();
            Backdrop.raycastTarget = false;
            Backdrop.enabled = false;

            SafeArea = NewRect("Safe area", Canvas.transform);
            SafeArea.anchorMin = Vector2.zero;
            SafeArea.anchorMax = Vector2.one;
            FitSafeArea();

            // Later siblings draw on top: the banner overlaps the top of the field and must be above it.
            TopStrip = Zone("Top strip", 24, 170);
            // P2b-09 (reading R45): the field runs from the turn bar's bottom to the bottom band's top across the whole safe
            // area, because 17.3.1's far plates reach up to y 179 and the near rings down to y 793, and a finger anywhere
            // between them is "on the field" (17.3.1's tap steps). Its origin is its top middle (y 170).
            Field = NewRect("Field", SafeArea);
            Field.anchorMin = new Vector2(0, 1 - FieldBottom / ReferenceHeight);
            Field.anchorMax = new Vector2(1, 1 - FieldTop / ReferenceHeight);
            Field.offsetMin = Field.offsetMax = Vector2.zero;
            Field.pivot = new Vector2(0.5f, 1);
            Banner = Zone("Banner", 170, 240);
            BottomBand = Zone("Bottom band", 800, 1050);

            BarRow = NewRect("Turn-order bar", TopStrip);
            BarRow.Inset(0);

            // The seed, small in the top-left corner, so a strange fight can be replayed (7.2).
            Seed = Label("Seed", TopStrip, "", 28, Grey, TextAnchor.UpperLeft);
            Seed.rectTransform.Band(0, 40, left: 0, right: 1400);

            // P2b-09: the one tap catcher over the field (17.3.1 *Taps on the field*). Nothing drawn on the board catches a
            // tap itself (every figure, ring and plate lets taps through), so every finger on the field lands here, and
            // FieldTap decides which hero it meant. The Hold opens the hero card (P2b-03), with every hero counting.
            var fieldTap = Field.gameObject.AddComponent<Image>();
            fieldTap.color = Color.clear;
            FieldButton = Field.gameObject.AddComponent<UnityEngine.UI.Button>();
            FieldButton.targetGraphic = fieldTap;
            FieldButton.transition = Selectable.Transition.None;
            FieldHold = Field.gameObject.AddComponent<Hold>();
            FieldHold.Down = screen => pressedAt = ToField(screen);
            FieldHold.Started = () =>
            {
                var hero = HeroAt(pressedAt);
                if (hero != null) HeroHeld?.Invoke(hero, false);
            };
            FieldHold.Ended = () => HoldEnded?.Invoke();
            FieldButton.onClick.AddListener(() => { if (!FieldHold.ConsumeClick()) TapField(pressedAt); });

            BuildBottomBand();
            Result = ResultPanel.Build(SafeArea);   // a plain child, no sorting of its own: the gear and panel (own Canvas) stay above it
            Result.CoverScreen(SafeArea.anchorMin, SafeArea.anchorMax);
            Card.Build(SafeArea);   // last, so it draws over everything in the safe area
            Settings.Build(TopStrip, Canvas.transform);   // P2b-05: both carry their own sorting, so they stay above a cut-in
        }

        // ---- the fight on the field ------------------------------------------------------------------------------

        /// <summary>The field's top and bottom, down from the screen's top (reading R45: the turn bar's bottom, the bottom band's top).</summary>
        public const float FieldTop = 170, FieldBottom = 800;

        /// <summary>The four drawing layers of the board (17.3.1's order), remade for every fight.</summary>
        public HeroFigure.Layers Layers { get; private set; }

        /// <summary>
        /// Where a square's feet are drawn, as a place in the board's layers: board.json's <c>at</c> and <c>scale</c> on your
        /// side (x to the left of the middle), <c>rival_at</c> and <c>rival_scale</c> on the rival's (to the right); y down
        /// from the screen's top becomes "down from the field's top" (17.3.1, 8.2 B4).
        /// </summary>
        public static (Vector2 feet, float scale) Place(BoardSquareDef square, Side side, float spread = 1)
        {
            var mine = side == Side.Player;
            var at = mine ? square.At : square.RivalAt;
            var x = (float)at[0] * (mine ? -1 : 1) * spread;
            return (new Vector2(x, -((float)at[1] - FieldTop)), (float)(mine ? square.Scale : square.RivalScale));
        }

        /// <summary>
        /// How far the lines spread sideways on a wide screen (02 GDD 17.13, OWNER 2026-12-03): every square's x is multiplied
        /// by half the canvas width ÷ 960, kept between 1.0 and 1.25. 16:9 and narrower stay at 1.
        /// </summary>
        public static float Spread(float canvasWidth) => Mathf.Clamp(canvasWidth / 2 / 960f, 1f, 1.25f);

        /// <summary>The spread used by the fight on show (from the canvas width when it began).</summary>
        public float SpreadNow { get; private set; } = 1;

        /// <summary>
        /// A new fight: the old board, bar and end text go; each hero stands as figure, ring and plate on their square
        /// (<see cref="Place"/>), yours on the left facing right, the rival's mirrored; a square nobody stands on shows
        /// nothing (OWNER 2026-12-03). Figures and plates are drawn far to near (17.3.1).
        /// </summary>
        public void ShowFight(Fight fight, IReadOnlyDictionary<string, BoardSquareDef> board)
        {
            Fight = fight;
            ShowBackground(BattleBackdrop);
            // The lists go first: a box destroyed while held calls HoldEnded, which walks them (P2b-03).
            figures.Clear();
            bar.Clear();
            Clear(Field);
            Clear(BarRow);
            Result.Hide();
            Layers = new HeroFigure.Layers
            {
                Rings = Layer("Rings"), Bodies = Layer("Figures"), Marks = Layer("Shields and hit chips"), Plates = Layer("Plates"),
            };
            SpreadNow = Spread(((RectTransform)Canvas.transform).rect.width);
            foreach (var team in new[] { fight.Players, fight.Enemies })
            {
                foreach (var hero in team)
                {
                    var (feet, scale) = Place(board[hero.Square], hero.Side, SpreadNow);
                    var figure = new HeroFigure(hero, Layers, feet, scale, ArtFor?.Invoke(hero.Hero.Id));
                    figure.ShowShield(Targeting.Covered(fight, hero));
                    figures[hero] = figure;
                }
            }
            // Far to near: the higher feet (higher on screen) are drawn first. Plates the same.
            var farToNear = figures.Values.OrderByDescending(f => f.Rest.y).ToList();
            for (int i = 0; i < farToNear.Count; i++) farToNear[i].Root.SetSiblingIndex(i);
            OrderPlates();
            HideButtons(slide: false);   // a new fight starts with the buttons away, mid-slide or not
            ShowActing(null);
        }

        RectTransform Layer(string name)
        {
            var layer = NewRect(name, Field);
            layer.Inset(0);
            layer.pivot = new Vector2(0.5f, 1);
            return layer;
        }

        /// <summary>
        /// Plates far to near, whoever is acting or aimed at (17.3.1, OWNER 2026-11-26 "Yes, none jump"): a nearer plate
        /// covers the far plate's lower inner corner, so no plate ever lies over a nearer neighbour's Health row.
        /// </summary>
        public void OrderPlates()
        {
            var order = figures.Values.OrderByDescending(f => f.Rest.y).ToList();
            for (int i = 0; i < order.Count; i++) order[i].PlateRoot.SetSiblingIndex(i);
        }

        /// <summary>The leaders' crowns (17.3.1): on the plate of the hero whose id leads their side.</summary>
        public void ShowLeaders(string playerLeaderId, string enemyLeaderId)
        {
            foreach (var pair in figures)
                pair.Value.ShowCrown(pair.Key.Hero.Id == (pair.Key.Side == Side.Player ? playerLeaderId : enemyLeaderId));
        }

        // ---- taps on the field (P2b-09; 02 GDD 17.3.1 *Taps on the field*) ------------------------------------------------

        /// <summary>The field's tap catcher (the Button sends a short press, <see cref="FieldHold"/> a press-and-hold).</summary>
        public UnityEngine.UI.Button FieldButton { get; private set; }
        public Hold FieldHold { get; private set; }

        /// <summary>Who you may pick for the armed skill now (BattleScreen sets it). Unset: no hero may be picked.</summary>
        public Func<Fighter, bool> MayPick;

        /// <summary>P2b-09b (03 Architecture 8.11): a hero's id to the picture that hero stands as, or null for the placeholder. Set before <see cref="ShowFight"/>; null = every hero a placeholder.</summary>
        public Func<string, HeroFigure.ArtLook> ArtFor;

        /// <summary>
        /// Hero-card fast lane (OWNER 2026-11-20; <see cref="HeroFace"/>): a hero and the crop shape wanted to the hero's face
        /// sprite, or null for the hero's letters. Set by BattleScreen; null = every hero shows letters. Used by the turn bar, the corner and the card.
        /// </summary>
        public Func<HeroDef, HeroFace.Shape, Sprite> FaceFor;

        Sprite FaceOf(HeroDef hero, HeroFace.Shape shape) => FaceFor?.Invoke(hero, shape);

        Vector2 pressedAt;

        /// <summary>A finger goes down on the field at a field point (what a real finger does through <see cref="FieldHold"/>; public so a test can press).</summary>
        public void PressField(Vector2 at)
        {
            pressedAt = at;
            FieldHold.Press();
        }

        // A finger's screen pixels to a field point: x from the middle, y down from the screen's top, in reference pixels.
        Vector2 ToField(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Field, screen, null, out var local);   // null: an overlay canvas
            return new Vector2(local.x, FieldTop - local.y);
        }

        /// <summary>
        /// Every standing hero's touch shape (17.3.1): the body (0.38 x height wide, feet to head, where the figure stands
        /// now, a step included) and the plate, with their places in the drawing order. Field points: x from the middle
        /// (yours negative), y down from the screen's top.
        /// </summary>
        public List<FieldTap.Shape> Shapes()
        {
            var shapes = new List<FieldTap.Shape>();
            foreach (var figure in figures.Values)
            {
                if (figure.KnockedOut) continue;
                var at = figure.Root.anchoredPosition;
                var feet = new Vector2(at.x, FieldTop - at.y);
                var h = figure.Height;
                var w = HeroFigure.BodyShare * h;
                shapes.Add(new FieldTap.Shape
                {
                    Who = figure.Who,
                    Body = new Rect(feet.x - w / 2, feet.y - h, w, h),
                    Plate = new Rect(feet.x - HeroFigure.PlateWidth / 2, feet.y - h - HeroFigure.PlateGap - HeroFigure.PlateHeight,
                                     HeroFigure.PlateWidth, HeroFigure.PlateHeight),
                    BodyOrder = figure.Root.GetSiblingIndex(),
                    PlateOrder = figure.PlateRoot.GetSiblingIndex(),
                });
            }
            return shapes;
        }

        /// <summary>
        /// A short press on the field at a field point: FieldTap's steps 1–3 with <see cref="MayPick"/>. A hero picked, or one
        /// you can't pick under the finger (the screen shakes them and says why), goes to <see cref="HeroTapped"/>; empty
        /// field to <see cref="EmptyTapped"/>.
        /// </summary>
        public void TapField(Vector2 at)
        {
            var result = FieldTap.Decide(at, Shapes(), s => MayPick != null && MayPick(s.Who));
            if (result.Outcome == FieldTap.Outcome.Nothing) EmptyTapped?.Invoke();
            else HeroTapped?.Invoke(result.Shape.Who);
        }

        /// <summary>The hero a press-and-hold at this field point means: FieldTap's step 4, every hero counting; null for none.</summary>
        public Fighter HeroAt(Vector2 at)
        {
            var result = FieldTap.Decide(at, Shapes(), _ => true);
            return result.Outcome == FieldTap.Outcome.Pick ? result.Shape.Who : null;
        }

        /// <summary>
        /// After an action (7.2): Health and charge as <see cref="Playback"/> counted them from the events (finding 3),
        /// the effects and the Barrier from the fighters, and the shields from <see cref="Targeting.Covered"/> (a back-row
        /// hero loses theirs when the last hero covering them has fallen). A hero whose shown Health is 0 has fallen (R22).
        /// </summary>
        public void SyncAfterAction(Fight fight, Playback playback)
        {
            foreach (var pair in figures)
            {
                var hero = pair.Key;
                var figure = pair.Value;
                var health = playback.Health(hero);
                if (health == 0)
                {
                    figure.ShowKnockedOut();
                    continue;
                }
                figure.ShowHealth(health, hero.MaxHealth, BarrierOf(hero));
                figure.ShowCharge(playback.Charge(hero));
                figure.ShowEffects(hero.Effects, hero.TurnsStarted);
                figure.ShowShield(Targeting.Covered(fight, hero));
            }
        }

        /// <summary>The ring goes on the acting hero (null: nobody), and the bottom band says whose turn it is (17.3).</summary>
        public void ShowActing(Fighter acting)
        {
            foreach (var pair in figures) pair.Value.ShowActing(pair.Key == acting);
            OrderPlates();
            TurnLine.color = acting != null && acting.Side == Side.Enemy ? Red : Blue;
            actingNow = acting;
            ShowCorner();
        }

        // ---- the bottom band: whose turn, the info strip, the three buttons (P2a-09; 02 GDD 17.3, 17.5) ----------------

        /// <summary>How a skill button looks (17.5's states).</summary>
        public enum ButtonLook
        {
            Ready,
            Armed,
            /// <summary>The Special on cooldown: grey, with the turns left.</summary>
            Waiting,
            /// <summary>The Ultimate under 100: grey, with the charge.</summary>
            Charging,
            UltimateReady,
            /// <summary>Not your hero's choice (an enemy's turn, the show, the result): the buttons are off the screen (17.3.1, OWNER 2026-11-18).</summary>
            Hidden,
        }

        /// <summary>One of the three skill buttons as drawn.</summary>
        public sealed class SkillButton
        {
            public HeroHQ.Rules.Button Kind;
            public UnityEngine.UI.Button Ui;
            public RectTransform Rect;
            public Image Frame;
            public Text Name;
            /// <summary>The big line: the turns left, the charge, READY, or nothing.</summary>
            public Text State;
            /// <summary>D1e: the Ultimate's charge, a gold radial arc on the rim (filled 0–1).</summary>
            public Image ChargeArc;
            /// <summary>B12: the charge's track under the arc, a full gold ring at 32 % (shows at every charge, 0 included).</summary>
            public Image ChargeTrack;
            /// <summary>The emblem's black shadow (off while charging: B12's faint emblem has none).</summary>
            public Image EmblemShadow;
            /// <summary>D1e: the skill's emblem on top (fist, burst, flame).</summary>
            public Image Emblem;
            /// <summary>D1e: a second btn_skill_ready that pulses and turns while the Ultimate is ready.</summary>
            public GameObject ReadyShine;
            /// <summary>B11: the part that lifts 12 px when armed (pieces 1–7); the name plate stays.</summary>
            public RectTransform Lift;
            /// <summary>B11: the symbol pill on the rim's top (the row of symbols, divider and target mark sits in it).</summary>
            public Image Pill;
            public Image NamePlate;
            public float Diameter;
            public GameObject Outline;
            public CanvasGroup Group;
            public Hold Hold;
            public ButtonLook Look;
            public float RestY;
            /// <summary>P2b-02 (17.5): the small symbols for the skill's pieces and the target mark, in one row near the bottom.</summary>
            public RectTransform SymbolRow;
            public SkillDef Shown;
            public readonly List<EffectLook.Symbol> Symbols = new List<EffectLook.Symbol>();
            public EffectLook.Reach? Reach;
            /// <summary>The dots (or the one ring, for self) of the target mark.</summary>
            public readonly List<Image> Dots = new List<Image>();
        }

        /// <summary>"Skipjack's turn" in the bottom band's left part.</summary>
        public Text TurnLine { get; private set; }
        /// <summary>The info strip: the armed skill's sentence, or why a tap did nothing (17.5).</summary>
        public Text InfoStrip { get; private set; }

        readonly List<SkillButton> buttons = new List<SkillButton>();
        /// <summary>Basic, Special, Ultimate, in that order.</summary>
        public IReadOnlyList<SkillButton> Buttons => buttons;

        /// <summary>Button sizes (17.1: at least 144 px; 17.3: the Ultimate largest, nearest the right thumb).</summary>
        public const float ButtonWidth = 230, ButtonHeight = 200, UltimateWidth = 270, UltimateHeight = 230, ButtonGap = 24;
        /// <summary>B11 (Hero HQ — UI Kit, OWNER 2026-12-04): round diameters, the sprite's shadow pad, centre y in the band
        /// (892 on screen), centre gaps (Basic–Special 210, Special–Ultimate 234), the Ultimate's centre from the band's right,
        /// the armed lift, the name plate's top below the centre, its widest and the one-line limit.</summary>
        public const float SkillD = 152, UltimateD = 176, SkillPad = 22, SkillCentreY = 92, GapBasicSpecial = 210, GapSpecialUltimate = 234,
                           UltimateCentreFromRight = 135, ArmedLift = 12, NameTop = 92, NamePlateMax = 210, OneLineMax = 196;
        public static readonly Color SkillGold = new Color32(0xFF, 0xD2, 0x3F, 0xFF), SkillPale = new Color32(0xD6, 0xE0, 0xF4, 0xFF),
                                     SkillDim = new Color32(0xA9, 0xBC, 0xE0, 0xFF);
        /// <summary>B12: the charging Ultimate's faint emblem, pale steel blue at 24 %.</summary>
        public static readonly Color FaintEmblem = new Color32(150, 175, 225, 61);

        void BuildBottomBand()
        {
            // D1e: the kit's band behind the whole bottom band, full width (none without the kit).
            if (Ui("band") != null)
            {
                var band = Kit("Band", BottomBand, "band", 0, Color.clear);
                band.rectTransform.offsetMin = new Vector2(-ReferenceWidth, 0);   // past the safe area's sides to the screen's
                band.rectTransform.offsetMax = new Vector2(ReferenceWidth, 0);
                band.transform.SetAsFirstSibling();
            }
            // B13: a step of the panel behind the skill group, so the bigger pills sit inside the band: left edge at x 1136
            // (784 from the right on 16:9), top at y 756 (44 above the band), 370 tall, past the screen's right edge.
            if (Ui("panel") != null)
            {
                var step = Kit("Band step", BottomBand, "panel", 0, Color.clear);
                var sr = step.rectTransform;
                sr.anchorMin = sr.anchorMax = new Vector2(1, 1);
                sr.pivot = new Vector2(0, 1);
                sr.anchoredPosition = new Vector2(-BandStepFromRight, BandStepRise);
                sr.sizeDelta = new Vector2(BandStepFromRight + ReferenceWidth, BandStepHeight);
                step.transform.SetSiblingIndex(Ui("band") != null ? 1 : 0);
            }
            // Left part: the turn line and the info strip, clear of the buttons.
            var buttonsWidth = 2 * ButtonWidth + UltimateWidth + 3 * ButtonGap;
            TurnLine = Label("Turn", BottomBand, "", 44, Blue, TextAnchor.MiddleLeft);
            TurnLine.fontStyle = FontStyle.Bold;
            TurnLine.rectTransform.Band(0, 56, left: 0, right: buttonsWidth);
            InfoStrip = Label("Info strip", BottomBand, "", 40, Color.white, TextAnchor.UpperLeft);
            InfoStrip.rectTransform.Band(64, 250, left: 0, right: buttonsWidth);
            InfoStrip.horizontalOverflow = HorizontalWrapMode.Wrap;
            InfoStrip.resizeTextForBestFit = true;   // a long sentence shrinks a little, never under 32 px (17.1)
            InfoStrip.resizeTextMinSize = 32;
            InfoStrip.resizeTextMaxSize = 40;

            // Right part: the corner (the acting hero's face and turn, shown while the buttons are away), then the three
            // buttons on top of it, in one box that slides them in and out together (P2b-04).
            BuildCorner();
            buttonsRoot = NewRect("Buttons", BottomBand);
            buttonsRoot.Inset(0);
            buttonsGroup = buttonsRoot.gameObject.AddComponent<CanvasGroup>();
            buttonsMover = buttonsRoot.gameObject.AddComponent<Mover>();
            // B11: centres on one line, the Ultimate nearest the right thumb, gaps 234 and 210.
            buttons.Add(SkillButtonAt(HeroHQ.Rules.Button.Basic, SkillD, UltimateCentreFromRight + GapSpecialUltimate + GapBasicSpecial));
            buttons.Add(SkillButtonAt(HeroHQ.Rules.Button.Special, SkillD, UltimateCentreFromRight + GapSpecialUltimate));
            buttons.Add(SkillButtonAt(HeroHQ.Rules.Button.Ultimate, UltimateD, UltimateCentreFromRight));
            foreach (var b in buttons)
            {
                SetName(b, b.Kind.ToString());
                Draw(b, ButtonLook.Hidden, "", 0);
            }
            HideButtons(slide: false);
        }

        SkillButton SkillButtonAt(HeroHQ.Rules.Button kind, float d, float centreFromRight)
        {
            // The button's root: a square of the round plus its shadow pad, centred on the round (B11 spec).
            var side = d + 2 * SkillPad;
            var rect = NewRect(kind.ToString(), buttonsRoot);
            rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(side, side);
            rect.anchoredPosition = new Vector2(-centreFromRight, -SkillCentreY);
            var group = rect.gameObject.AddComponent<CanvasGroup>();

            // Pieces 1–7 sit in the lift, which rises 12 px when armed; the name (8–9) stays.
            var lift = NewRect("Lift", rect);
            lift.Inset(0);

            Image Centred(string name, float size, Color colour, Sprite sprite)
            {
                var image = Panel(name, lift, colour, sprite);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                image.rectTransform.sizeDelta = new Vector2(size, size);
                image.preserveAspect = true;
                return image;
            }

            // 1 the armed light: a soft white ring just outside the round.
            var light = Centred("Armed light", d + 8, new Color(1, 1, 1, 0.9f), SoftRing(5 / (d + 8), 9 / (d + 8)));
            light.gameObject.SetActive(false);
            // 2 the round, its sprite set by state; Simple, never sliced. A plain circle without the kit (tests).
            var round = Centred("Round", side, Blue, Rounded);
            // 3 the ready shine: a second btn_skill_ready, pulsed and turned.
            var shine = Centred("Ready shine", side, Color.white, Ui("btn_skill_ready"));
            shine.gameObject.AddComponent<Pulse>().Turn = true;
            shine.gameObject.SetActive(false);
            // 4 the charge arc on the rim: outer edge = the round, line 11 / 176 of it; gold replaces the steel as it fills.
            var track = Centred("Charge track", d, new Color(SkillGold.r, SkillGold.g, SkillGold.b, 0.32f), SoftRing(11f / 176f, 0));
            track.gameObject.SetActive(false);   // B12: the track under the fill, so a charge of 0 reads "filling"
            var arc = Centred("Charge arc", d, SkillGold, SoftRing(11f / 176f, 0));
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Top;
            arc.fillClockwise = true;
            arc.fillAmount = 0;
            arc.gameObject.SetActive(false);
            // 5 the emblem, 0.58 D, centred, with a black copy 4 px lower at 55 % as its shadow.
            var emblemSprite = Ui(EmblemFor(kind));
            var shadow = Centred("Emblem shadow", 0.58f * d, new Color(0, 0, 0, 0.55f), emblemSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0, -4);
            var emblem = Centred("Emblem", 0.58f * d, Color.white, emblemSprite);
            shadow.gameObject.SetActive(emblemSprite != null);
            emblem.gameObject.SetActive(emblemSprite != null);
            // 6 the big number (turns left / charge), centred 2 px low; no emblem while it shows.
            var state = Label("State", lift, "", 88, SkillPale, TextAnchor.MiddleCenter);
            state.fontStyle = FontStyle.Bold;
            state.rectTransform.anchorMin = state.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            state.rectTransform.sizeDelta = new Vector2(d, 100);
            state.rectTransform.anchoredPosition = new Vector2(0, -2);
            state.horizontalOverflow = HorizontalWrapMode.Overflow;
            state.verticalOverflow = VerticalWrapMode.Overflow;

            // The tap target is the round (D), as before; the pill and the name are not targets.
            var hit = Centred("Hit", d, Color.clear, Rounded);
            hit.raycastTarget = true;
            var ui = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            ui.targetGraphic = hit;
            ui.transition = Selectable.Transition.None;
            rect.gameObject.AddComponent<PressShrink>();   // every kit button (D1d Q2)
            var hold = rect.gameObject.AddComponent<Hold>();   // P2b-03 (17.5): a hold reads the sentence and arms nothing
            ui.onClick.AddListener(() => { if (!hold.ConsumeClick()) ButtonTapped?.Invoke(kind); });
            hold.Started = () => ButtonHeld?.Invoke(kind);
            hold.Ended = () => HoldEnded?.Invoke();

            // 7 the symbol pill (B13): 56 px tall, centred on x, its top 30 px above the round's top (straddling the rim).
            var pill = Kit("Symbol pill", lift, "chip", 0, Body);
            var pr = pill.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.pivot = new Vector2(0.5f, 1);
            pr.anchoredPosition = new Vector2(0, d / 2 + PillRise);
            pr.sizeDelta = new Vector2(80, PillHeight);
            var symbolRow = NewRect("Symbols", pr);
            symbolRow.Inset(0);

            // 8–9 the name plate and the name: the plate's top 92 px below the centre, the same for all three.
            var plate = Kit("Name plate", rect, "label_plate", 0, Color.clear);
            var nr = plate.rectTransform;
            nr.anchorMin = nr.anchorMax = new Vector2(0.5f, 0.5f);
            nr.pivot = new Vector2(0.5f, 1);
            nr.anchoredPosition = new Vector2(0, -NameTop);
            var name = Label("Name", nr, "", 32, Color.white, TextAnchor.MiddleCenter);
            name.fontStyle = FontStyle.Bold;
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            name.verticalOverflow = VerticalWrapMode.Overflow;
            name.lineSpacing = 34f / 32f / 1.15f;   // lines 34 px apart (INFERENCE: the font's line height is about 1.15 em)
            name.rectTransform.Inset(0);

            return new SkillButton
            {
                Kind = kind, Ui = ui, Rect = lift, Frame = round, Name = name, State = state, ChargeArc = arc, ChargeTrack = track, Emblem = emblem, EmblemShadow = shadow,
                ReadyShine = shine.gameObject, Outline = light.gameObject, Group = group, RestY = 0, SymbolRow = symbolRow,
                Hold = hold, Lift = lift, Pill = pill, NamePlate = plate, Diameter = d,
            };
        }

        /// <summary>
        /// The name in capitals: one line when it fits in 196 px, else two lines split at the space nearest the middle; the
        /// plate is 4 + 34 per line tall and the text + 60 wide, at most 210 (B11).
        /// </summary>
        void SetName(SkillButton b, string text)
        {
            text = (text ?? "").ToUpperInvariant();
            b.Name.text = text;
            if (b.Name.preferredWidth > OneLineMax)
            {
                var mid = text.Length / 2;
                int best = -1;
                for (int i = 0; i < text.Length; i++)
                    if (text[i] == ' ' && (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid))) best = i;
                if (best > 0) text = text.Substring(0, best) + "\n" + text.Substring(best + 1);
                b.Name.text = text;
            }
            var lines = text.Split('\n').Length;
            var widest = 0f;
            foreach (var line in text.Split('\n'))
            {
                b.Name.text = line;
                widest = Mathf.Max(widest, b.Name.preferredWidth);
            }
            b.Name.text = text;
            b.NamePlate.rectTransform.sizeDelta = new Vector2(Mathf.Min(widest + 60, NamePlateMax), 4 + 34 * lines);
        }

        /// <summary>The pill (B13): 56 px tall, top 30 px above the round; symbols 47 px apart from x 16 (framed 44 px with a
        /// 30 px icon; sym_damage 38 px at +4, +9); a 3 x 28 divider 8 px after the last symbol, dots 9 px after it; dots
        /// 12 px, 16 apart, or a 20 px self ring (4 px line), the mark counted 2 px wider; 16 px end margin (widest 221).</summary>
        public const float PillHeight = 56, PillRise = 30, SymbolStep = 47, SymbolSize = 44, PillMargin = 16, DividerGap = 8,
                           DividerWidth = 3, DividerAfter = 9, MarkEnd = 2, DotSize = 12, DotStep = 16, SelfRing = 20;
        /// <summary>B13: the band's step behind the skill group (from the safe area's right, above the band's top, tall).</summary>
        public const float BandStepFromRight = 784, BandStepRise = 44, BandStepHeight = 370;
        public static readonly Color BuffTint = new Color32(90, 220, 120, 255), BadTint = new Color32(255, 84, 84, 255);

        // The fx picture inside a framed symbol: the skill's first effect of that kind (INFERENCE: the spec says "the fx icon";
        // a heal shows plus, a meter push momentum, a cleanse check).
        static string SymbolIcon(EffectLook.Symbol symbol, SkillDef skill)
        {
            switch (symbol)
            {
                case EffectLook.Symbol.Heal: return "plus";
                case EffectLook.Symbol.Meter: return "fx_momentum";
            }
            var bad = symbol == EffectLook.Symbol.BadEffect;
            foreach (var piece in skill.Pieces)
                if (piece.Do == "effect" && Effects.IsBad(piece.Effect) == bad) return "fx_" + piece.Effect;
            return "check";   // a "clear" piece
        }

        /// <summary>
        /// 17.5's small symbols and the target mark, in the pill on the rim's top (B11): the symbols, a divider, then the target
        /// mark (one dot, three dots, all five dots, or a ring for self). Drawn again only when the button's skill changes. A
        /// null skill (the buttons are locked) clears the row.
        /// </summary>
        void ShowSymbols(SkillButton b, SkillDef skill)
        {
            if (b.Shown == skill) return;
            b.Shown = skill;
            Clear(b.SymbolRow);
            b.Symbols.Clear();
            b.Dots.Clear();
            b.Reach = null;
            if (skill == null) return;

            RectTransform At(string name, float x, float size)
            {
                var rect = NewRect(name, b.SymbolRow);
                rect.anchorMin = rect.anchorMax = new Vector2(0, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(size, size);
                rect.anchoredPosition = new Vector2(x, 0);
                return rect;
            }

            var x = PillMargin;
            foreach (var symbol in EffectLook.Symbols(skill))
            {
                b.Symbols.Add(symbol);
                var centre = x + SymbolSize / 2;
                if (symbol == EffectLook.Symbol.Damage)
                {
                    var rect = At(symbol.ToString(), x + 4 + 38 / 2f, 38);   // 4 px into its slot, 9 px below the pill's top
                    var image = Panel("Picture", rect, Color.white, Ui("sym_damage") ?? Spiked);
                    image.preserveAspect = true;
                }
                else
                {
                    var bad = symbol == EffectLook.Symbol.BadEffect;
                    var rect = At(symbol.ToString(), centre, SymbolSize);
                    var frame = Panel("Frame", rect, bad ? BadTint : BuffTint, Ui(bad ? "fx_frame_bad" : "fx_frame_buff") ?? (bad ? Spiked : Rounded));
                    frame.preserveAspect = true;
                    var icon = Ui(SymbolIcon(symbol, skill));
                    if (icon != null)
                    {
                        var picture = Panel("Picture", rect, Color.white, icon);
                        picture.preserveAspect = true;
                        picture.rectTransform.Inset((SymbolSize - 30) / 2);
                    }
                    else Label("Mark", rect, EffectLook.Mark(symbol), 26, Color.white, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
                }
                x += SymbolStep;
            }

            // The divider, then the target mark (the last step's 3 px gap is not the symbol's).
            x += DividerGap - (SymbolStep - SymbolSize);
            var divider = Panel("Divider", b.SymbolRow, SkillDim);
            divider.rectTransform.anchorMin = divider.rectTransform.anchorMax = new Vector2(0, 0.5f);
            divider.rectTransform.sizeDelta = new Vector2(DividerWidth, 28);
            divider.rectTransform.anchoredPosition = new Vector2(x, 0);
            x += DividerWidth + DividerAfter;

            var reach = EffectLook.ReachOf(skill);
            b.Reach = reach;
            var count = EffectLook.Dots(reach);
            for (int i = 0; i < count; i++)
            {
                var self = reach == EffectLook.Reach.Self;
                var size = self ? SelfRing : DotSize;
                var rect = At(self ? "Self ring" : "Dot", x + size / 2, size);
                var dot = rect.gameObject.AddComponent<Image>();
                dot.sprite = self ? SoftRing(4 / SelfRing, 0) : Rounded;
                dot.color = Color.white;
                dot.raycastTarget = false;
                b.Dots.Add(dot);
                x += self ? size : (i < count - 1 ? DotStep : DotSize);
            }
            b.Pill.rectTransform.sizeDelta = new Vector2(x + MarkEnd + PillMargin, PillHeight);
        }

        /// <summary>
        /// Your hero is choosing (17.5): each button shows its skill's name and its state from <paramref name="options"/>
        /// (<c>Fight.Options</c>), the Special's turns left from <paramref name="cooldown"/>, the Ultimate's charge from
        /// <paramref name="charge"/>; the <paramref name="armed"/> one is raised with a thick outline.
        /// </summary>
        public void ShowButtons(IReadOnlyList<ButtonOption> options, HeroHQ.Rules.Button? armed, int cooldown, double charge)
        {
            ShowButtonsPanel();
            foreach (var b in buttons)
            {
                var option = options[(int)b.Kind];
                if (b.Shown != option.Skill) SetName(b, option.Skill.Name);
                ShowSymbols(b, option.Skill);
                var look = !option.Usable
                    ? (b.Kind == HeroHQ.Rules.Button.Ultimate ? ButtonLook.Charging : ButtonLook.Waiting)
                    : armed == b.Kind ? ButtonLook.Armed
                    : b.Kind == HeroHQ.Rules.Button.Ultimate ? ButtonLook.UltimateReady : ButtonLook.Ready;
                var state = look == ButtonLook.Waiting ? cooldown.ToString()
                          : look == ButtonLook.Charging ? Mathf.FloorToInt((float)charge).ToString()
                          : "";   // B11: no word on a ready Ultimate; its gold name and shine say it
                Draw(b, look, state, Mathf.Clamp01((float)(charge / 100)));
            }
        }

        // ---- the buttons only exist on your hero's choice (17.3.1 *No buttons off-turn*, OWNER 2026-11-18) -------------------

        /// <summary>How long the three buttons take to slide in or out (17.3.1), and how far down they go (clear of the screen's bottom edge).</summary>
        public const float ButtonSlideSeconds = 0.15f, ButtonHideDrop = 340;

        RectTransform buttonsRoot;
        CanvasGroup buttonsGroup;
        Mover buttonsMover;

        /// <summary>The three buttons are on the screen (or sliding in): only while one of your heroes is choosing.</summary>
        public bool ButtonsShown { get; private set; }
        /// <summary>The box the three buttons slide in. Its <c>Mover.Home</c> says where it is going: 0 when shown, <see cref="ButtonHideDrop"/> down when hidden.</summary>
        public RectTransform ButtonsBox => buttonsRoot;
        /// <summary>True while the buttons accept taps: shown, and not sliding out.</summary>
        public bool ButtonsTakeTaps => buttonsGroup.blocksRaycasts;

        // Your hero is choosing: the buttons slide up from the bottom (once; later taps only redraw them).
        void ShowButtonsPanel()
        {
            if (ButtonsShown) return;
            ButtonsShown = true;
            buttonsGroup.blocksRaycasts = true;
            buttonsMover.MoveTo(Vector2.zero, ButtonSlideSeconds);
            ShowCorner();
        }

        /// <summary>
        /// Not your hero's choice: the buttons slide out (17.3.1: hidden during playback, cut-ins, the result and every
        /// enemy turn, not greyed) and no tap reaches them from this moment. They keep what they showed while they leave;
        /// the next choice redraws them. <paramref name="slide"/> false puts them away at once (a new fight; the build).
        /// </summary>
        public void HideButtons(bool slide = true)
        {
            ButtonsShown = false;
            buttonsGroup.blocksRaycasts = false;
            var away = new Vector2(0, -ButtonHideDrop);
            if (slide) buttonsMover.MoveTo(away, ButtonSlideSeconds);
            else buttonsMover.SnapTo(away);
            foreach (var b in buttons) b.Look = ButtonLook.Hidden;
            if (InfoStrip != null) InfoStrip.text = "";
            ShowCorner();
        }

        // ---- the corner: whose turn it is while the buttons are away (17.3.1) ---------------------------------------------

        /// <summary>The acting hero's face and "name's turn" in the bottom band's right corner (a placeholder block with the initials, as on the bar).</summary>
        public RectTransform Corner { get; private set; }
        public Text CornerText { get; private set; }
        public Text CornerInitials { get; private set; }
        /// <summary>The acting hero's face crop, on instead of the letters where the hero has drawn art.</summary>
        public Image CornerFace { get; private set; }
        Image cornerFrame, cornerBadge;
        Fighter actingNow;
        const float CornerWidth = 600, CornerHeight = 200, FaceSize = 160;

        void BuildCorner()
        {
            Corner = NewRect("Acting corner", BottomBand);
            Corner.anchorMin = Corner.anchorMax = new Vector2(1, 0);
            Corner.pivot = new Vector2(1, 0);
            Corner.sizeDelta = new Vector2(CornerWidth, CornerHeight);
            Corner.anchoredPosition = new Vector2(0, 10);

            cornerFrame = Panel("Face", Corner, Blue, Ui("face_slant"));   // D1e: the kit's slanted face frame, tinted by side
            if (cornerFrame.sprite != null && cornerFrame.sprite.border != Vector4.zero) cornerFrame.type = Image.Type.Sliced;
            var face = cornerFrame.rectTransform;
            face.anchorMin = face.anchorMax = new Vector2(1, 0.5f);
            face.pivot = new Vector2(1, 0.5f);
            face.sizeDelta = new Vector2(FaceSize, FaceSize);
            face.anchoredPosition = Vector2.zero;
            var inside = Panel("Inside", face, Body).rectTransform;
            inside.Inset(6);
            inside.gameObject.AddComponent<RectMask2D>(); // the inset rule (D1c): the face stops at the frame's inner edge
            CornerInitials = Label("Initials", inside, "", 64, Color.white, TextAnchor.MiddleCenter);
            CornerInitials.fontStyle = FontStyle.Bold;
            CornerFace = Panel("Face picture", inside, Color.white);
            CornerFace.gameObject.SetActive(false);
            cornerBadge = Panel("Badge", inside, Blue, Rounded);
            cornerBadge.rectTransform.anchorMin = cornerBadge.rectTransform.anchorMax = new Vector2(0, 1);
            cornerBadge.rectTransform.sizeDelta = new Vector2(28, 28);
            cornerBadge.rectTransform.anchoredPosition = new Vector2(20, -20);

            CornerText = Label("Turn", Corner, "", 52, Blue, TextAnchor.MiddleRight);
            CornerText.fontStyle = FontStyle.Bold;
            CornerText.rectTransform.offsetMax = new Vector2(-(FaceSize + 16), 0);
            CornerText.horizontalOverflow = HorizontalWrapMode.Wrap;
            CornerText.resizeTextForBestFit = true;
            CornerText.resizeTextMinSize = 36;
            CornerText.resizeTextMaxSize = 52;
            Corner.gameObject.SetActive(false);
        }

        // On while somebody is acting and the buttons are away; yours blue with a round badge, the rival's red with a diamond.
        void ShowCorner()
        {
            if (Corner == null) return;
            // Never both (R42 b, OWNER 2026-11-19 "Corner only"): the left line while the buttons are in, the corner while they are away.
            TurnLine.text = actingNow != null && ButtonsShown ? $"{actingNow.Hero.ShortName}'s turn" : "";
            Corner.gameObject.SetActive(actingNow != null && !ButtonsShown);
            if (actingNow == null) return;
            var mine = actingNow.Side == Side.Player;
            var name = actingNow.Hero.Name;
            CornerInitials.text = name.Substring(0, Math.Min(2, name.Length));
            var face = FaceOf(actingNow.Hero, HeroFace.Shape.Square);
            CornerFace.sprite = face;
            CornerFace.gameObject.SetActive(face != null);
            CornerInitials.gameObject.SetActive(face == null);
            CornerText.text = $"{actingNow.Hero.ShortName}'s turn";
            CornerText.color = mine ? Blue : Red;
            cornerFrame.color = mine ? Blue : Red;
            cornerBadge.color = mine ? Blue : Red;
            cornerBadge.sprite = mine ? Rounded : null;
            cornerBadge.rectTransform.localRotation = mine ? Quaternion.identity : Quaternion.Euler(0, 0, 45);
        }

        void Draw(SkillButton b, ButtonLook look, string state, float charge)
        {
            b.Look = look;
            b.State.text = state;
            b.State.fontSize = state.Length >= 2 ? 72 : 88;
            var number = state.Length > 0;
            // B12: a charging Ultimate keeps a faint steel-blue emblem behind its number, without the shadow.
            var faint = look == ButtonLook.Charging;
            b.Emblem.gameObject.SetActive((!number || faint) && b.Emblem.sprite != null);
            b.Emblem.color = faint ? FaintEmblem : Color.white;
            b.EmblemShadow.gameObject.SetActive(!number && !faint && b.Emblem.sprite != null);
            var grey = look == ButtonLook.Waiting || look == ButtonLook.Charging || look == ButtonLook.Hidden;
            // Without the kit (tests), the round's tint says the state.
            b.Frame.color = look == ButtonLook.UltimateReady || (look == ButtonLook.Armed && b.Kind == HeroHQ.Rules.Button.Ultimate) ? Gold
                          : grey ? Grey : Blue;
            b.Name.color = look == ButtonLook.UltimateReady ? SkillGold
                         : look == ButtonLook.Waiting || look == ButtonLook.Charging ? SkillDim : Color.white;
            b.Group.alpha = 1;
            b.Outline.SetActive(look == ButtonLook.Armed);
            b.Lift.anchoredPosition = new Vector2(0, look == ButtonLook.Armed ? ArmedLift : 0);
            b.ChargeArc.gameObject.SetActive(look == ButtonLook.Charging);
            b.ChargeTrack.gameObject.SetActive(look == ButtonLook.Charging);
            b.ChargeArc.fillAmount = charge;
            // The kit's round for this state (B11 mapping), Simple, never sliced.
            var sprite = Ui(SkillSprite(look, b.Kind));
            if (sprite != null)
            {
                b.Frame.sprite = sprite;
                b.Frame.type = Image.Type.Simple;
                b.Frame.color = Color.white;
            }
            b.ReadyShine.SetActive(look == ButtonLook.UltimateReady && Ui("btn_skill_ready") != null);
        }

        /// <summary>
        /// The kit sprite for a skill button's state (03 Architecture 11.1 D1e): btn_skill at rest and while the Ultimate
        /// charges, btn_skill_armed when tapped and waiting for a target, btn_skill_cool while the Special cools down,
        /// btn_skill_ready when the Ultimate is ready.
        /// </summary>
        public static string SkillSprite(ButtonLook look, HeroHQ.Rules.Button kind)
        {
            switch (look)
            {
                case ButtonLook.Armed: return "btn_skill_armed";
                case ButtonLook.Waiting:
                case ButtonLook.Charging: return "btn_skill_cool";   // B11: a charging Ultimate is grey too (02 GDD 17.5)
                case ButtonLook.UltimateReady: return "btn_skill_ready";
                default: return "btn_skill";   // Ready, Hidden
            }
        }

        /// <summary>The emblem on a skill button: a fist for the Basic, a burst for the Special, a flame for the Ultimate.</summary>
        public static string EmblemFor(HeroHQ.Rules.Button kind) =>
            kind == HeroHQ.Rules.Button.Basic ? "emblem_fist" : kind == HeroHQ.Rules.Button.Special ? "emblem_burst" : "emblem_flame";

        /// <summary>Not choosing any more: every glow, dim, outline and hit chip off, the buttons slide out.</summary>
        public void ClearChoosing()
        {
            foreach (var figure in figures.Values) figure.ShowChoosing(false, false, false, null);
            OrderPlates();
            HideButtons();
        }

        /// <summary>
        /// OWNER 2026-11-27 (S24 playtest finding P1; 02 GDD 17.8): the gear hides while a cut-in shows, so nothing sits
        /// on the ultimate's full screen; any tap skips a cut-in, so nothing needs the gear then. Called every frame by
        /// BattleScreen, so the gear comes back however the cut-in went (finished, skipped, Quit fight).
        /// </summary>
        public void ShowGearUnlessCutIn()
        {
            if (Settings.Gear == null) return;
            // A cut-in is the Canvas child named "Cut-in" (CutIn.Show); a finished or cleared one is unparented first (Mover.Remove).
            bool cutInShowing = Canvas.transform.Find("Cut-in") != null;
            if (Settings.Gear.gameObject.activeSelf == cutInShowing) Settings.Gear.gameObject.SetActive(!cutInShowing);
        }

        /// <summary>
        /// Team select (bug B1): the fight's figures, rings, plates and turn bar go, so nothing of it shows through team
        /// select's see-through back. The lists go first, as in <see cref="ShowFight"/>.
        /// </summary>
        public void ClearFight()
        {
            figures.Clear();
            bar.Clear();
            Clear(Field);
            Clear(BarRow);
        }

        /// <summary>
        /// Takes away whatever the show has put over the battle: a cut-in that is playing, the off look, the banner
        /// (P2b-05: Quit fight mid-cut-in leaves no cut-in behind).
        /// </summary>
        public void ClearShow()
        {
            for (int i = Canvas.transform.childCount - 1; i >= 0; i--)
            {
                var child = Canvas.transform.GetChild(i).gameObject;
                if (child.name == "Cut-in" || child.name == "Off look" || child.name == "Off look flash") Mover.Remove(child);
            }
            Clear(Banner);
            Result.Hide();
        }

        /// <summary>D2: draws this picture behind everything, or nothing (the clear colour) when it is missing.</summary>
        public void ShowBackground(Sprite picture)
        {
            Backdrop.sprite = picture;
            Backdrop.enabled = picture != null;
        }

        /// <summary>The info strip's words: the armed skill's sentence, a reason, or nothing.</summary>
        public void ShowInfo(string text) => InfoStrip.text = text ?? "";

        // ---- the show (P2a-08; 02 GDD 17.6 and 17.7) -----------------------------------------------------------------

        /// <summary>How long the banner stays, the white flash of the <i>off</i> look, the whole look, and a floating number.</summary>
        public const float BannerSeconds = 0.8f, FlashSeconds = 0.1f, OffLookSeconds = 0.3f, NumberSeconds = 1f;

        public static readonly Color Yellow = new Color32(0xFF, 0xE2, 0x3A, 0xFF);
        public static readonly Color MissGrey = new Color32(0xB4, 0xBA, 0xC6, 0xFF);

        /// <summary>What a floating number says, in which colour and how big (reference pixels).</summary>
        public readonly struct FloatingText
        {
            public FloatingText(string text, Color color, int size)
            {
                Text = text;
                Color = color;
                Size = size;
            }

            public string Text { get; }
            public Color Color { get; }
            public int Size { get; }
        }

        /// <summary>The words of the banner now showing (null until the first one).</summary>
        public Text BannerText { get; private set; }
        /// <summary>The newest floating number (null until the first).</summary>
        public Text LastNumber { get; private set; }
        /// <summary>How many times the <i>off</i> look has played, and the shout of the last one.</summary>
        public int OffLooks { get; private set; }
        public string LastShout { get; private set; }

        /// <summary>
        /// What an event shows over its hero, or null when it shows nothing (17.6): a hit in white 64 px, a critical hit
        /// "CRIT!" over the number in yellow and bigger, a hit the Barrier soaked whole in light blue, MISS in grey, a heal
        /// "+N" in green, WARDED, COUNTER!, and (reading R26) the effect put on in words, green for a buff, red for a bad
        /// one, because "effect put on" gets a beat and a beat needs something to look at.
        /// </summary>
        public static FloatingText? NumberFor(FightEvent e)
        {
            switch (e.Kind)
            {
                case FightEventKind.Damaged:
                    if (e.Crit) return new FloatingText($"CRIT!\n{e.Amount}", Yellow, 88);
                    var soakedWhole = e.Soaked > 0 && e.Soaked >= e.Amount;
                    return new FloatingText(e.Amount.ToString(), soakedWhole ? LightBlue : Color.white, 64);
                case FightEventKind.Missed:
                    return new FloatingText("MISS", MissGrey, 64);
                case FightEventKind.Healed:
                    return new FloatingText("+" + e.Amount, Green, 64);
                case FightEventKind.EffectBlocked:
                    return new FloatingText("WARDED", Color.white, 56);
                case FightEventKind.CounterAttack:
                    return new FloatingText("COUNTER!", Color.white, 56);
                case FightEventKind.EffectApplied:
                    return new FloatingText(SkillText.Words(e.Effect), Effects.IsBad(e.Effect) ? Red : Green, 44);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Shows one event of an action and says how many seconds the screen should now wait. Takes the event into
        /// <paramref name="playback"/> itself, then draws from it: a hit or a heal moves that hero's Health bar to the
        /// Health Playback counts (finding 3, never the fighter's own), a charge change moves the gold bar, a knockout
        /// takes the box away (the hit before it only emptied the bar), and anything that shows over a hero floats its
        /// number there. Waits: a beat for the kinds <see cref="Playback.GetsBeat"/> names, 0.3 s for an ultimate's
        /// <i>off</i> look, 0.8 s for a skipped turn's banner, nothing for bookkeeping. Effect chips and the Barrier
        /// are redrawn after the whole action by <see cref="SyncAfterAction"/> (P2a-08's plan).
        /// </summary>
        public float ShowEvent(FightEvent e, Playback playback, float beatSeconds)
        {
            playback.Apply(e);
            HeroFigure figure = null;
            if (e.Who != null) figures.TryGetValue(e.Who, out figure);

            switch (e.Kind)
            {
                case FightEventKind.SkillUsed:
                    if (e.Button != HeroHQ.Rules.Button.Ultimate) return 0;
                    ShowOffLook(e.Who.Hero.Cutin.Shout);
                    return OffLookSeconds;
                case FightEventKind.TurnSkipped:
                    ShowBanner($"{e.Who.Hero.Name} is stunned: turn skipped");
                    return BannerSeconds;
                case FightEventKind.ChargeChanged:
                    figure?.ShowCharge(playback.Charge(e.Who));
                    break;
                case FightEventKind.Damaged:
                case FightEventKind.Healed:
                    figure?.ShowHealth(playback.Health(e.Who), e.Who.MaxHealth, BarrierOf(e.Who));
                    break;
                case FightEventKind.KnockedOut:
                    figure?.ShowKnockedOut();
                    break;
            }

            var number = NumberFor(e);
            if (number.HasValue && figure != null) FloatNumber(figure, number.Value);
            return Playback.GetsBeat(e.Kind) ? beatSeconds : 0;
        }

        static int BarrierOf(Fighter hero) => hero.Effects.FirstOrDefault(e => e.Kind == "barrier")?.Amount ?? 0;

        const float NumberWidth = 280;

        void FloatNumber(HeroFigure figure, FloatingText number)
        {
            var label = Label("Number", Field, number.Text, number.Size, number.Color, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);   // readable on any box
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.sizeDelta = new Vector2(NumberWidth, 220);
            rect.anchoredPosition = figure.Root.anchoredPosition + new Vector2(0, 0.6f * figure.Height);   // over the chest
            var floater = label.gameObject.AddComponent<Floater>();
            floater.seconds = NumberSeconds;
            floater.rise = 70;
            LastNumber = label;
        }

        /// <summary>
        /// The banner just under the turn bar (R20): "Strix uses Mark" for an enemy action, "&lt;name&gt; is stunned:
        /// turn skipped". It replaces the one before and goes by itself after <see cref="BannerSeconds"/>.
        /// </summary>
        public void ShowBanner(string text)
        {
            Clear(Banner);
            var box = Panel("Banner box", Banner, new Color(0, 0, 0, 0.75f));
            BannerText = Label("Text", box.rectTransform, text, 48, Color.white, TextAnchor.MiddleCenter);
            BannerText.fontStyle = FontStyle.Bold;
            var floater = box.gameObject.AddComponent<Floater>();
            floater.seconds = BannerSeconds;
            floater.fade = false;
        }

        /// <summary>
        /// An enemy is about to act (17.7): the banner says what it does and its target is outlined in red; the screen
        /// holds a beat, then calls <see cref="ClearAim"/>. A skill with no tap (it needs no chosen hero) outlines nobody.
        /// </summary>
        public void ShowEnemyAction(Fighter actor, Choice choice)
        {
            var hero = actor.Hero;
            var skill = choice.Button == HeroHQ.Rules.Button.Basic ? hero.Basic
                      : choice.Button == HeroHQ.Rules.Button.Special ? hero.Special : hero.Ultimate;
            ShowBanner($"{hero.Name} uses {skill.Name}");
            if (choice.Target != null && figures.TryGetValue(choice.Target, out var figure)) figure.ShowTargeted(true);
        }

        public void ClearAim()
        {
            foreach (var figure in figures.Values) figure.ShowTargeted(false);
        }

        /// <summary>
        /// The <i>off</i> look of an ultimate (01 Vision, 17.6): a 0.1 s white flash over the whole screen, then the
        /// hero's shout across a black band in the middle, 0.3 s in all. Since P2b-01 it is what the "off" setting shows;
        /// full and short play the real cut-in (<see cref="CutIn"/>, started by BattleScreen.Show).
        /// </summary>
        void ShowOffLook(string shout)
        {
            var band = Panel("Off look", Canvas.transform, Color.black);
            var rect = band.rectTransform;
            rect.anchorMin = new Vector2(0, 0.5f);
            rect.anchorMax = new Vector2(1, 0.5f);
            rect.sizeDelta = new Vector2(0, 220);
            rect.anchoredPosition = Vector2.zero;
            var text = Label("Shout", rect, shout, 110, Color.white, TextAnchor.MiddleCenter);
            text.fontStyle = FontStyle.Bold;
            var life = band.gameObject.AddComponent<Floater>();
            life.seconds = OffLookSeconds;
            life.fade = false;

            var flash = Panel("Off look flash", Canvas.transform, Color.white);
            var flashLife = flash.gameObject.AddComponent<Floater>();
            flashLife.seconds = FlashSeconds;

            OffLooks++;
            LastShout = shout;
        }

        // ---- the turn-order bar (17.4) ---------------------------------------------------------------------------

        /// <summary>How long the bar's entries take to slide to their new places (17.4).</summary>
        public const float BarSlideSeconds = 0.3f;

        /// <summary>The centre x of entry <paramref name="index"/> in a bar of <paramref name="count"/> entries: NOW larger, the bar centred.</summary>
        public static float BarX(int count, int index)
        {
            var width = count == 0 ? 0 : NowSize + (count - 1) * (EntrySize + EntryGap);
            var left = -width / 2 + (index == 0 ? 0 : NowSize + EntryGap + (index - 1) * (EntrySize + EntryGap));
            return left + (index == 0 ? NowSize : EntrySize) / 2;
        }

        /// <summary>
        /// Redraws the bar from <c>PredictTurns</c>: next to act on the left, the first one larger with NOW; a blue
        /// frame and round badge for yours, red with a diamond for the rival; the first two letters of the name; a
        /// stunned (skipped) turn dimmed and struck through. P2b-04 (17.4): when the order has changed, the entries slide
        /// to their new places in 0.3 s instead of jumping: the first one (who has acted) slides out to the left, each
        /// other entry goes from where its hero's entry was to where it now is, a new one arrives from the right, and an
        /// entry with no place left (a hero who fell) fades where it stood. The slides run on their own and add no waiting.
        /// </summary>
        public void ShowBar(IReadOnlyList<PredictedTurn> turns)
        {
            var old = bar.ToList();
            bar.Clear();   // first: see ShowFight
            var same = old.Count == turns.Count;
            for (int i = 0; same && i < old.Count; i++) same = old[i].Who == turns[i].Who && old[i].Skipped == turns[i].Skipped;
            if (same || old.Count == 0) Clear(BarRow);   // nothing moved: a plain redraw

            // Which old entry each new one comes from (the first old one has acted, so it is never one of them).
            var pool = old.Skip(1).ToList();
            var from = new float[turns.Count];
            for (int i = 0; i < turns.Count; i++)
            {
                var came = same ? null : pool.FirstOrDefault(e => e.Who == turns[i].Who);
                if (came != null) pool.Remove(came);
                from[i] = came != null ? came.Rect.anchoredPosition.x
                        : same || old.Count == 0 ? BarX(turns.Count, i)
                        : BarX(turns.Count, turns.Count - 1) + EntrySize + EntryGap;   // arrives from the right
                if (came != null) Mover.Remove(came.Rect.gameObject);
            }

            // What is left of the old bar leaves: the first slides out to the left, the others fade where they stood.
            if (!same && old.Count > 0)
            {
                foreach (var leaving in pool.Prepend(old[0]).Where(e => e.Rect != null))
                {
                    leaving.Rect.GetComponent<Image>().raycastTarget = false;   // not in the way of the new entries
                    leaving.Hold.enabled = false;
                    var place = leaving.Rect.anchoredPosition;
                    var away = leaving == old[0] ? place - new Vector2(NowSize + EntryGap, 0) : place;
                    leaving.Rect.gameObject.AddComponent<Mover>().MoveTo(away, BarSlideSeconds, vanish: true);
                }
            }

            for (int i = 0; i < turns.Count; i++)
            {
                var now = i == 0;
                var entry = Entry(turns[i], now, now ? NowSize : EntrySize, from[i]);
                bar.Add(entry);
                var to = BarX(turns.Count, i);
                if (Mathf.Approximately(from[i], to)) continue;
                entry.Rect.gameObject.AddComponent<Mover>().MoveTo(new Vector2(to, 0), BarSlideSeconds);
            }
        }

        BarEntry Entry(PredictedTurn turn, bool now, float size, float x)
        {
            var who = turn.Who;
            var mine = who.Side == Side.Player;

            // D1e: the kit's frame on top, round for yours, a diamond for the rival's; without the kit, the side's box.
            var kitFrame = Ui(mine ? "frame_round" : "frame_diamond");
            var frame = Panel(who.Hero.Name, BarRow, kitFrame != null ? Color.clear : mine ? Blue : Red);
            var rect = frame.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(x, 0);
            // A hold on an entry opens that hero's card (17.4); a plain tap on it does nothing, so there is no Button.
            frame.raycastTarget = true;
            var lit = frame.gameObject.AddComponent<Outline>();   // a thick white edge round the frame while lit
            lit.effectColor = Color.white;
            lit.effectDistance = new Vector2(8, -8);
            lit.enabled = false;
            var hold = frame.gameObject.AddComponent<Hold>();
            hold.Started = () => HeroHeld?.Invoke(who, true);
            hold.Ended = () => HoldEnded?.Invoke();
            var insideImage = Panel("Inside", rect, Body);
            var inside = insideImage.rectTransform;
            inside.Inset(kitFrame != null ? size * 0.14f : 6);
            // B10: in the rival's diamond frame the inside (and the face) is cut to a diamond, not a square.
            var diamond = kitFrame != null && !mine;
            if (diamond)
            {
                insideImage.sprite = Diamond;
                inside.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            }

            // A hero with drawn art shows a face crop over the whole square instead of the letters (the NOW tag and the
            // badge are drawn on top of it); every other hero keeps the two letters.
            var faceSprite = FaceOf(who.Hero, HeroFace.Shape.Square);
            Image face = null;
            if (faceSprite != null)
            {
                if (!diamond) inside.gameObject.AddComponent<RectMask2D>(); // the inset rule (D1c); the diamond's Mask clips it
                face = Panel("Face picture", inside, Color.white, faceSprite);
            }
            var initials = Label("Initials", inside, Initials(who.Hero.Name),
                                 now ? 56 : 48, Color.white, TextAnchor.MiddleCenter);
            initials.fontStyle = FontStyle.Bold;
            initials.gameObject.SetActive(face == null);
            if (now)
            {
                initials.rectTransform.Band(0, 90, left: 0, right: 0);
            }

            // The side's badge in the top-left corner: a circle for yours, a square turned 45 degrees for the rival.
            SideBadge(inside, mine, 24, new Vector2(18, -18));
            if (kitFrame != null)
            {
                var over = Panel("Kit frame", rect, Color.white, kitFrame);
                over.preserveAspect = true;
            }
            if (now)
            {
                // B9: NOW on the entry's bottom edge, over the frame (D1e had put it inside the inset, where the mask cut it).
                var tag = Label("NOW", rect, "NOW", 32, Gold, TextAnchor.MiddleCenter);
                tag.fontStyle = FontStyle.Bold;
                tag.rectTransform.Band(size - 40, size, left: 16, right: 16);
                if (Ui("tag_now") != null)   // the kit's NOW tag behind the word
                {
                    var back = Kit("NOW tag", rect, "tag_now", 0, Color.clear);
                    back.rectTransform.Band(size - 40, size, left: 16, right: 16);
                    tag.transform.SetAsLastSibling();
                    tag.color = Color.white;
                }
                tag.gameObject.AddComponent<Outline>().effectColor = Color.black;   // readable over the picture
                NowTag = tag;
            }

            var strike = Panel("Struck through", rect, Color.white);
            strike.rectTransform.anchorMin = strike.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            strike.rectTransform.sizeDelta = new Vector2(size * 1.3f, 6);
            strike.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
            strike.gameObject.SetActive(turn.Skipped);
            if (turn.Skipped) frame.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;

            return new BarEntry
            {
                Who = who, Skipped = turn.Skipped, Now = now, Diamond = !mine, Dimmed = turn.Skipped,
                Rect = rect, Initials = initials, Face = face, Strike = strike.gameObject, LitOutline = lit, Hold = hold,
            };
        }

        /// <summary>The first two letters of a hero's name: the bar's picture of them (and the hero card's portrait, P2b-03b).</summary>
        public static string Initials(string name) => name.Substring(0, Math.Min(2, name.Length));

        /// <summary>
        /// The side's badge, centred <paramref name="at"/> from the top left corner of <paramref name="parent"/>: a circle for
        /// yours, a square turned 45 degrees for the rival. Shared by the turn bar's entries and the hero card.
        /// </summary>
        internal static Image SideBadge(Transform parent, bool mine, float size, Vector2 at)
        {
            var badge = Panel("Badge", parent, Blue);
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(0, 1);
            badge.rectTransform.sizeDelta = new Vector2(size, size);
            badge.rectTransform.anchoredPosition = at;
            SetSideBadge(badge, mine);
            return badge;
        }

        /// <summary>Turns a badge into yours (blue circle) or the rival's (red diamond).</summary>
        internal static void SetSideBadge(Image badge, bool mine)
        {
            badge.color = mine ? Blue : Red;
            badge.sprite = mine ? Rounded : null;
            badge.rectTransform.localRotation = mine ? Quaternion.identity : Quaternion.Euler(0, 0, 45);
        }

        // ---- holds: what a hold shows (P2b-03) -------------------------------------------------------------------------

        /// <summary>Opens the hero card with this content.</summary>
        public void ShowCard(HeroCard card) => Card.Show(card, FaceOf(card.Hero, HeroFace.Shape.Tall));

        /// <summary>
        /// A hold on a turn-bar entry (17.4): every entry of <paramref name="hero"/> lights up and their figure on the
        /// field gets the bright ring. Null puts every light out.
        /// </summary>
        public void ShowSpot(Fighter hero)
        {
            foreach (var entry in bar) entry.LitOutline.enabled = hero != null && entry.Who == hero;
            foreach (var pair in figures) pair.Value.ShowSpot(hero != null && pair.Key == hero);
        }

        /// <summary>The card closes and every hold light goes out.</summary>
        public void HideHold()
        {
            Card.Hide();
            ShowSpot(null);
        }

        // ---- the seed and the end --------------------------------------------------------------------------------

        public void ShowSeed(int seed) => Seed.text = $"Seed {seed}";

        /// <summary>
        /// The result (P2b-06; 02 GDD 17.8): the turn bar clears, nobody is acting (the corner's face and "name's turn" go)
        /// and the buttons are away, then <see cref="ResultPanel"/> slams VICTORY or DEFEAT in and, after about 1.5 s,
        /// shows "Fight took N turns · M of 5 heroes standing" with one Play again button that calls
        /// <paramref name="onPlayAgain"/>. <paramref name="standing"/> counts your heroes on their feet. No tap anywhere else does anything.
        /// </summary>
        public void ShowEnd(Outcome outcome, int turns, int standing, int of, Action onPlayAgain)
        {
            if (outcome == Outcome.Going) throw new ArgumentException("The fight is still going.", nameof(outcome));
            bar.Clear();   // first: a box destroyed while held calls HoldEnded, which walks the list (see ShowFight)
            Clear(BarRow);
            ShowActing(null);
            if (ButtonsShown) HideButtons();
            Result.Show(outcome, turns, standing, of, onPlayAgain);
            Result.transform.SetAsLastSibling();
        }

        // ---- the safe area (P2a-04) ------------------------------------------------------------------------------

        // Called every frame by BattleScreen; only does work when the safe area or the screen size changed.
        public void FitSafeArea() => FitSafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height));

        public void FitSafeArea(Rect safe, Vector2 screen)
        {
            if (SafeArea == null || screen.x <= 0 || screen.y <= 0) return;
            if (safe == fittedSafeArea && screen == fittedScreen) return;
            fittedSafeArea = safe;
            fittedScreen = screen;
            SafeArea.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
            SafeArea.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
            SafeArea.offsetMin = SafeArea.offsetMax = Vector2.zero;
            if (Result != null) Result.CoverScreen(SafeArea.anchorMin, SafeArea.anchorMax);
        }

        // A full-width band of the safe area between two heights measured down from the top of the 1080 reference
        // screen (17.3's numbers), 90 px in from each side.
        RectTransform Zone(string name, float top, float bottom)
        {
            var zone = NewRect(name, SafeArea);
            zone.anchorMin = new Vector2(0, 1 - bottom / ReferenceHeight);
            zone.anchorMax = new Vector2(1, 1 - top / ReferenceHeight);
            zone.offsetMin = new Vector2(SideMargin, 0);
            zone.offsetMax = new Vector2(-SideMargin, 0);
            return zone;
        }

        // ---- small drawing helpers shared with HeroFigure ----------------------------------------------------------

        internal static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>A plain coloured box filling its parent (narrow it with the layout helpers). Taps pass through it.</summary>
        internal static Image Panel(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var rect = NewRect(name, parent);
            rect.Inset(0);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A text filling its parent, in the label font (<see cref="LabelFont"/>, Barlow; D1b).</summary>
        internal static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor anchor)
        {
            var rect = NewRect(name, parent);
            rect.Inset(0);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Puts a title or button word in the lettering font, Bangers (03 Architecture 11.1 D1b: titles and buttons
        /// keep Bangers, labels and numbers are Barlow). Bangers has no bold, so the style goes back to normal.</summary>
        internal static Text Lettering(Text text)
        {
            if (CutIn.LetteringFont != null) { text.font = CutIn.LetteringFont; text.fontStyle = FontStyle.Normal; }
            return text;
        }

        static Font font;
        /// <summary>The label font, Barlow Condensed ExtraBold Italic (look pass D1b, 03 Architecture 11.1); set by BattleScreen before Build. Empty = Unity's built-in font.</summary>
        internal static Font LabelFont;
        static Font Font => LabelFont != null ? LabelFont : (font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")));

        // ---- UI kit v2 (D1d, 03 Architecture 11.1; Hero HQ — UI Kit) ------------------------------------------------------

        static readonly Dictionary<string, Sprite> uiArt = new Dictionary<string, Sprite>();
        /// <summary>Loads the kit by file name; the first of a name wins (the builder lists frames first).</summary>
        public static void SetUiArt(IEnumerable<Sprite> sprites)
        {
            uiArt.Clear();
            if (sprites == null) return;
            foreach (var s in sprites) if (s != null && !uiArt.ContainsKey(s.name)) uiArt[s.name] = s;
        }
        internal static int UiArtCount => uiArt.Count;
        /// <summary>A kit sprite by file name, or null when the kit is not loaded (tests without art).</summary>
        internal static Sprite Ui(string name) => uiArt.TryGetValue(name, out var s) ? s : null;

        /// <summary>A kit piece filling its parent, <paramref name="pad"/> reference px bigger on every side (shadow and glow
        /// sit outside the layout rect; taps pass through). Sliced when the sprite has a border; without the kit, a plain
        /// <paramref name="fallback"/> box.</summary>
        internal static Image Kit(string name, Transform parent, string piece, float pad, Color fallback)
        {
            var sprite = Ui(piece);
            var image = Panel(name, parent, sprite != null ? Color.white : fallback, sprite);
            if (sprite != null)
            {
                image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                image.rectTransform.Inset(-pad);
            }
            return image;
        }

        /// <summary>Sets a kit piece on an existing image (sliced when it has a border); no change without the kit.</summary>
        internal static void SetKit(Image image, string piece)
        {
            var sprite = Ui(piece);
            if (sprite == null) return;
            image.sprite = sprite;
            image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
        }

        static Sprite rounded;
        /// <summary>
        /// A white circle drawn by code (no art file): whole, it is a round badge; sliced (corners kept, middle
        /// stretched), it gives a box with rounded ends, the buff chips' shape.
        /// </summary>
        internal static Sprite Rounded
        {
            get
            {
                if (rounded != null) return rounded;
                const int size = 32;
                const float radius = size / 2f;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Rounded (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var d = new Vector2(x + 0.5f - radius, y + 0.5f - radius).magnitude;
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255));
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                rounded = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0,
                                        SpriteMeshType.FullRect, new Vector4(15, 15, 15, 15));
                rounded.hideFlags = HideFlags.DontSave;
                return rounded;
            }
        }

        static Sprite spiked;
        /// <summary>
        /// A white eight-pointed burst drawn by code (no art file): the frame of a bad effect and of the damage and
        /// bad-effect symbols (P2b-02, 17.3.1: "spiked red frame = bad effect"), a shape so it reads without colour.
        /// </summary>
        internal static Sprite Spiked
        {
            get
            {
                if (spiked != null) return spiked;
                const int size = 48, points = 8;
                const float inner = 0.72f, outer = 1f, half = size / 2f;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Spiked (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var dx = x + 0.5f - half;
                        var dy = y + 0.5f - half;
                        var turn = Mathf.Atan2(dy, dx) / (2 * Mathf.PI) * points;       // whole numbers are the tips
                        var wave = Mathf.Abs(turn - Mathf.Round(turn)) * 2;             // 0 at a tip, 1 between two tips
                        var edge = Mathf.Lerp(outer, inner, wave) * half;               // how far out the burst reaches this way
                        var reach = new Vector2(dx, dy).magnitude;
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(edge - reach + 0.5f) * 255));
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                spiked = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
                spiked.hideFlags = HideFlags.DontSave;
                return spiked;
            }
        }

        /// <summary>The NOW tag of the turn bar's first entry (null before a bar is shown).</summary>
        public Text NowTag { get; private set; }

        static Sprite diamond;
        /// <summary>A white diamond drawn by code: the mask of a face in the rival's diamond turn-bar frame (B10).</summary>
        internal static Sprite Diamond
        {
            get
            {
                if (diamond != null) return diamond;
                const int size = 64;
                const float half = size / 2f;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Diamond (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var d = Mathf.Abs(x + 0.5f - half) + Mathf.Abs(y + 0.5f - half);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(half - d + 0.5f) * 255));
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                diamond = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
                diamond.hideFlags = HideFlags.DontSave;
                return diamond;
            }
        }

        static readonly Dictionary<(float, float), Sprite> softRings = new Dictionary<(float, float), Sprite>();
        /// <summary>A white ring drawn by code whose outer edge is the sprite's edge: <paramref name="line"/> and
        /// <paramref name="blur"/> are shares of its diameter (B11: the armed light, the charge arc, the self ring).</summary>
        internal static Sprite SoftRing(float line, float blur)
        {
            if (softRings.TryGetValue((line, blur), out var made) && made != null) return made;
            const int size = 256;
            float r = size / 2f, w = line * size, f = Mathf.Max(1, blur * size);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Ring, soft (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                    var mid = r - f / 2 - w / 2;   // the line's middle, kept inside the edge by half the blur
                    var a = Mathf.Clamp01((w / 2 + f / 2 - Mathf.Abs(d - mid)) / f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            made = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
            made.hideFlags = HideFlags.DontSave;
            softRings[(line, blur)] = made;
            return made;
        }

        static Sprite ring;
        /// <summary>A white ring drawn by code: the "self" mark on a button (a dot you can't miss, but hollow).</summary>
        internal static Sprite Ring
        {
            get
            {
                if (ring != null) return ring;
                const int size = 32;
                const float outer = size / 2f, thickness = 4;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Ring (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var d = new Vector2(x + 0.5f - outer, y + 0.5f - outer).magnitude;
                        var alpha = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - (outer - thickness) + 0.5f);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                ring = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
                ring.hideFlags = HideFlags.DontSave;
                return ring;
            }
        }

        static Sprite shieldShape;
        /// <summary>
        /// A white shield drawn by code (no art file): straight sides for the top half, then narrowing to a point at the
        /// bottom. The mark a covered back-row hero wears (17.5).
        /// </summary>
        internal static Sprite ShieldShape
        {
            get
            {
                if (shieldShape != null) return shieldShape;
                const int width = 40, height = 48;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "Shield (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)          // y counts up from the bottom row of pixels
                    for (int x = 0; x < width; x++)
                    {
                        var up = (y + 0.5f) / height;        // 0 at the bottom tip, 1 at the top
                        var halfWidth = up >= 0.5f ? width / 2f : width / 2f * (up / 0.5f);
                        var inside = Mathf.Abs(x + 0.5f - width / 2f) <= halfWidth;
                        pixels[y * width + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                shieldShape = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100);
                shieldShape.hideFlags = HideFlags.DontSave;
                return shieldShape;
            }
        }

        /// <summary>Removes every child at once (in the editor's edit mode too, where Unity can't wait for the frame's end).</summary>
        internal static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    child.transform.SetParent(null, false);   // gone from the count now, destroyed at the frame's end
                    UnityEngine.Object.Destroy(child);
                }
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }
    }

    /// <summary>Three ways to place a box inside its parent, in reference pixels.</summary>
    static class Layout
    {
        /// <summary>Fills the parent, <paramref name="by"/> px in from every edge (a negative number sticks out).</summary>
        public static void Inset(this RectTransform rect, float by)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(by, by);
            rect.offsetMax = new Vector2(-by, -by);
        }

        /// <summary>A band across the parent between two heights measured down from its top, inset from the sides.</summary>
        public static void Band(this RectTransform rect, float top, float bottom, float left, float right)
        {
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.offsetMin = new Vector2(left, -bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>The parent's full height, from one fraction of its width to another (a bar's fill).</summary>
        public static void Span(this RectTransform rect, float from, float to)
        {
            rect.anchorMin = new Vector2(from, 0);
            rect.anchorMax = new Vector2(to, 1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}

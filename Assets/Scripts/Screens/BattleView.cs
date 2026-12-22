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

        /// <summary>
        /// A black shade's see-through value as a still gives it (drawn in screen colour) turned into the value that looks
        /// the same here (B80): Unity blends in linear colour, so the still's 62 % reads lighter unless raised. Over any
        /// field, still: c·(1 − a); here: c·(1 − a')^(1/2.2); equal when 1 − a' = (1 − a)^2.2.
        /// </summary>
        public static float FromStill(float alpha) => 1 - Mathf.Pow(1 - alpha, 2.2f);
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
            /// <summary>B91: the NOW word and its tag (empty unless this is the first entry); hidden the moment the entry starts leaving.</summary>
            public GameObject[] NowParts = new GameObject[0];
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
            // P2b-09 (reading R45): the field runs from the turn bar's bottom to under the nearest heroes' feet across the whole
            // safe area; a finger anywhere on it is "on the field" (17.3.1's tap steps). Its origin is its top middle (y 170).
            Field = NewRect("Field", SafeArea);
            Field.anchorMin = new Vector2(0, 1 - FieldBottom / ReferenceHeight);
            Field.anchorMax = new Vector2(1, 1 - FieldTop / ReferenceHeight);
            Field.offsetMin = Field.offsetMax = Vector2.zero;
            Field.pivot = new Vector2(0.5f, 1);
            BottomBand = Zone("Bottom band", 800, 1050);

            // One ink stroke behind the row, its torn ends as drawn, sized to the entries in ShowBar.
            BarTrack = NewRect("Turn track", TopStrip);
            Kit("Stroke", BarTrack, "ink_turnbar", 0, HeroFigure.Ink);
            BarTrack.anchorMin = BarTrack.anchorMax = new Vector2(0.5f, 0.5f);
            BarTrack.gameObject.SetActive(false);   // B23: no track until the bar has entries (team select, before turn 1)
            BarRow = NewRect("Turn-order bar", TopStrip);
            BarRow.Inset(0);

            // The seed, small in the top-left corner, so a strange fight can be replayed (7.2).
            Seed = Label("Seed", TopStrip, "", 28, Grey, TextAnchor.UpperLeft);
            Seed.rectTransform.Band(0, 40, left: 0, right: 1400);
            Seed.gameObject.SetActive(Debug.isDebugBuild);   // debug text: never in a release build (B4 card)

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
            CoverScreen(Card.Dim.rectTransform, SafeArea.anchorMin, SafeArea.anchorMax);
            Settings.Build(TopStrip, Canvas.transform);   // P2b-05: both carry their own sorting, so they stay above a cut-in
        }

        // ---- the fight on the field ------------------------------------------------------------------------------

        /// <summary>The field's top and bottom, down from the screen's top (reading R45: the turn bar's bottom; 17.17: under the nearest heroes' feet, the skill buttons lie on top of it).</summary>
        public const float FieldTop = 170, FieldBottom = 940;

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
            floats.Clear();
            shownCharge.Clear();
            bar.Clear();
            Clear(Field);
            Clear(BarRow);
            Result.Hide();
            Layers = new HeroFigure.Layers
            {
                Rings = Layer("Rings"), Bodies = Layer("Figures"),
            };
            Banner = Layer("Banner");   // B124: over the heroes, under every icon and bar
            Layers.Icons = Layer("Icon rows");
            Layers.Plates = Layer("Hit chips and plates");
            SpreadNow = Spread(((RectTransform)Canvas.transform).rect.width);
            Vector2 Between(string square) => (Place(board[square], Side.Player, SpreadNow).Item1 + Place(board[square], Side.Enemy, SpreadNow).Item1) / 2;
            var gap = (Between("F1"), Between("F5"));
            var size = fight.Data.Tuning.TryGetValue("figure_size", out var tuned) ? (float)tuned : 1;
            foreach (var team in new[] { fight.Players, fight.Enemies })
            {
                foreach (var hero in team)
                {
                    var (feet, scale) = Place(board[hero.Square], hero.Side, SpreadNow);
                    var figure = new HeroFigure(hero, Layers, feet, scale, size, ArtFor?.Invoke(hero.Hero.Id));
                    figure.ShowShield(Targeting.Covered(fight, hero));
                    figure.Gap = gap;
                    figure.Travelled = () => OrderFigures(actingNow);
                    figures[hero] = figure;
                }
            }
            OrderFigures(null);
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
        /// Figures far to near (higher feet first), the acting hero in front of its teammates (B29 option 2, OWNER 2026-12-10) but
        /// behind every nearer hero of the other side its body meets (B127). A drawing away from its square goes by where its feet
        /// are, in front of the hero it strikes and behind anyone nearer (B125). Plates stay on a layer above every figure, so no
        /// Health bar is ever covered.
        /// </summary>
        void OrderFigures(Fighter acting)
        {
            var order = figures.Values.OrderByDescending(f => f.AwayAt ?? f.Rest.y).ThenBy(f => f.AwayAt != null).ToList();
            if (acting != null && figures.TryGetValue(acting, out var actor) && actor.AwayAt == null)
            {
                var own = order.IndexOf(actor);
                order.RemoveAt(own);
                var nearer = order.FindIndex(own, f => f.Who.Side != acting.Side && !f.KnockedOut && BodyRoom(actor, true).Overlaps(BodyRoom(f, false)));
                order.Insert(nearer < 0 ? order.Count : nearer, actor);
            }
            for (int i = 0; i < order.Count; i++) order[i].Root.SetSiblingIndex(i);
        }

        /// <summary>Half the width of a hero's drawing, arms and coat included, in shares of its height.</summary>
        const float BodyReach = 0.3f;

        // Where a figure's drawing is on the field; an acting one also needs its lunge toward the middle.
        static Rect BodyRoom(HeroFigure f, bool lunges)
        {
            float half = BodyReach * f.Height, lunge = lunges ? FigureMotion.Tune.LungePixels : 0;
            var mine = f.Who.Side == Side.Player;
            return Rect.MinMaxRect(f.Stands.x - half - (mine ? 0 : lunge), f.Stands.y, f.Stands.x + half + (mine ? lunge : 0), f.Stands.y + f.Height);
        }

        /// <summary>
        /// Plates and icon rows far to near, whoever is acting or aimed at (17.3.1, OWNER 2026-11-26 "Yes, none jump"), so no plate
        /// ever lies over a nearer neighbour's Health row.
        /// </summary>
        public void OrderPlates()
        {
            var order = figures.Values.OrderByDescending(f => f.Rest.y).ToList();
            // Each hero's hit chip just under its own plate (17.14.1), so the pair goes far to near together.
            for (int i = 0; i < order.Count; i++) { order[i].Marks.SetSiblingIndex(2 * i); order[i].PlateRoot.SetSiblingIndex(2 * i + 1); order[i].IconRoot.SetSiblingIndex(i); }
        }

        /// <summary>
        /// B92: where <paramref name="actor"/>'s lunge goes. Along the floor toward the middle, never up or down (card 88: a tilt
        /// read as a hop); when the full length would put its body over a teammate's head or plate it stands clear of now,
        /// it is shortened, down to half of anim_lunge_pixels at least.
        /// Bodies are compared as their boxes (feet up, <see cref="HeroFigure.BodyShare"/> of the height wide).
        /// </summary>
        public Vector2 LungeBy(HeroFigure actor)
        {
            var reach = FigureMotion.Tune.LungePixels;
            var toward = actor.Who.Side == Side.Player ? 1 : -1;
            var mates = figures.Values.Where(f => f != actor && f.Who.Side == actor.Who.Side && !f.KnockedOut).ToList();
            // A hero's body and plate (anchored space, y up from the feet).
            Rect[] Boxes(HeroFigure f, Vector2 feet) => new[]
            {
                new Rect(feet.x - HeroFigure.BodyShare * f.Height / 2, feet.y, HeroFigure.BodyShare * f.Height, f.Height),
                new Rect(feet.x - HeroFigure.PlateWidth / 2, feet.y + f.Height + HeroFigure.PlateGap, HeroFigure.PlateWidth, HeroFigure.PlateHeight),
            };
            float Cover(Rect[] mine, Rect[] theirs) => mine.Sum(m => theirs.Sum(t => Overlap(m, t)));
            float Covered(Vector2 by)
            {
                var worst = 0f;
                foreach (var m in mates)
                {
                    var them = Boxes(m, m.Rest);
                    worst = Mathf.Max(worst, Cover(Boxes(actor, actor.Stands + by), them) - Cover(Boxes(actor, actor.Stands), them));
                }
                return worst;
            }
            // B92 (card 88): along the floor only (a tilt read as a hop); shortened, never below half, when the full lunge
            // would cover a teammate's head or plate.
            var best = new Vector2(toward * reach, 0);
            var bestCover = float.MaxValue;
            foreach (var share in LungeShares)
            {
                var by = new Vector2(toward * reach * share, 0);
                var cover = Covered(by);
                if (cover <= LungeOverlapAllowed) return by;
                if (cover < bestCover) { best = by; bestCover = cover; }
            }
            return best;   // boxed in on every side: the way that covers least
        }

        /// <summary>B92: the lunge lengths tried, as shares of anim_lunge_pixels (never below half).</summary>
        public static readonly float[] LungeShares = { 1f, 0.85f, 0.7f, 0.6f, 0.5f };

        /// <summary>B92: how many square pixels of a teammate's body a lunge may newly cover (a fingertip, not a head).</summary>
        public const float LungeOverlapAllowed = 400;

        static float Overlap(Rect a, Rect b)
        {
            var w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            var h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0 && h > 0 ? w * h : 0;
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
                var plate = figure.PlateRoot.anchoredPosition;
                var h = figure.Height;
                var w = HeroFigure.BodyShare * h;
                shapes.Add(new FieldTap.Shape
                {
                    Who = figure.Who,
                    Body = new Rect(feet.x - w / 2, feet.y - h, w, h),
                    Plate = new Rect(plate.x - HeroFigure.PlateWidth / 2, FieldTop - plate.y - h - HeroFigure.PlateGap - HeroFigure.PlateHeight,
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

        /// <summary>The fight is decided: the winning side's standing heroes who have a win to show play it. False: nobody has.</summary>
        public bool ShowWin(Side winners)
        {
            var any = false;
            foreach (var figure in figures.Values)
                if (figure.Who.Side == winners && figure.Win()) any = true;
            return any;
        }

        /// <summary>The ring goes on the acting hero (null: nobody), and the bottom band says whose turn it is (17.3).</summary>
        public void ShowActing(Fighter acting)
        {
            foreach (var pair in figures) pair.Value.ShowActing(pair.Key == acting);
            actingNow = acting;
            OrderFigures(acting);
            OrderPlates();
            ShowRailState();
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
            /// <summary>The big line: the turns left, the charge, READY, or nothing.</summary>
            public Text State;
            /// <summary>The Ultimate's charge: a gold ring filled round from the top (0–1).</summary>
            public Image ChargeArc;
            /// <summary>The skill's picture in the round (01 Vision *Ink look*): the hero's inked one, darker and grey while it waits or charges, else a plain disc under the emblem.</summary>
            public Image Picture;
            /// <summary>The skill's emblem on a plain disc (fist, burst, flame); off when the hero has an inked picture.</summary>
            public Image Emblem;
            /// <summary>The brush ring round the picture: bone, gold for a full Ultimate, grey while it waits or charges.</summary>
            public Image Ring;
            /// <summary>The part that lifts 12 px when armed; the tags stay.</summary>
            public RectTransform Lift;
            /// <summary>UI Kit 93.4 (OWNER 2026-12-19): the Ultimate's tag at the round's foot: gold "ULTIMATE" ready or armed,
            /// slate "ULTIMATE 62" while it charges. It doesn't lift. Null on the other two buttons.</summary>
            public RectTransform Tag;
            public Text TagText;
            /// <summary>UI Kit 93.5: the Ultimate's fill burst. Null on the other two buttons.</summary>
            public UltBurst Burst;
            /// <summary>17.15: the slate tag under a waiting Special, "NEXT TURN" or "N TURNS".</summary>
            public RectTransform WaitPill;
            public Text WaitText;
            public float Diameter;
            /// <summary>The strokes round an armed button.</summary>
            public GameObject Rays;
            public Hold Hold;
            public ButtonLook Look;
            /// <summary>17.5: the skill's symbols and target mark, on one ink tag over the rim.</summary>
            public RectTransform SymbolRow;
            public SkillDef Shown;
            public readonly List<EffectLook.Symbol> Symbols = new List<EffectLook.Symbol>();
            public EffectLook.Reach? Reach;
            /// <summary>The dots (or the one ring, for self) of the target mark, last on the tag.</summary>
            public readonly List<Image> Dots = new List<Image>();
        }

        /// <summary>B4: "KAL'S TURN" on the rail, in the lettering font, right of the face (only while your hero chooses).</summary>
        public Text TurnLine { get; private set; }
        /// <summary>B4: the hint after the turn name: the armed or held skill's sentence, a reason, or the start hint (17.5).</summary>
        public Text InfoStrip { get; private set; }
        /// <summary>B4: the armed or held skill's name in gold, leading the hint (the buttons carry no names).</summary>
        public Text SkillName { get; private set; }
        /// <summary>B4: the acting hero's round face on the rail's left, half above it, in a gold ring.</summary>
        public RectTransform RailFace { get; private set; }
        /// <summary>The face picture inside <see cref="RailFace"/>, scaled to cover its circle with the top kept.</summary>
        public Image RailFacePicture { get; private set; }
        Text railInitials;
        string infoText = "", infoName;

        readonly List<SkillButton> buttons = new List<SkillButton>();
        /// <summary>Basic, Special, Ultimate, in that order.</summary>
        public IReadOnlyList<SkillButton> Buttons => buttons;

        /// <summary>The Ultimate button's gold fill starts (UI Kit 93.5), once per fill.</summary>
        public Action UltimateFills;

        /// <summary>17.5's hint on the rail while your hero chooses and nothing is armed.</summary>
        public const string StartHint = "Tap a skill, then a target.";

        /// <summary>The round diameters inside the rim (01 Vision *Ink look*; the rim reaches <see cref="SkillRim"/> px farther, and
        /// all of it takes taps), and UI Kit B4's places (OWNER 2026-12-08): the pad to the button's box, centre y in the band (952 on screen), centre gaps (Basic–Special 198, Special–Ultimate 220), the
        /// Ultimate's centre from the band's right (the screen's right − 214), the armed lift.</summary>
        public const float SkillD = 142, UltimateD = 160, SkillRim = 11, SkillPad = 22, SkillCentreY = 152, GapBasicSpecial = 198, GapSpecialUltimate = 220,
                           UltimateCentreFromRight = 124, ArmedLift = 12;
        /// <summary>The rail, all down from the band's top (y 800 on screen) or in from its left (x 90): the ink band's top (its torn
        /// edge starts at y 930) and height, the face's centre and size (centre x 160, y 960), the title's left (252) and centre
        /// (1022), the hint's centre (1024), the gaps after the title and the gold name, and the words' right end (86 px before the
        /// Basic round).</summary>
        public const float RailTop = 130, RailHeight = 156, FaceCentreX = 70, FaceCentreY = 160, FaceSize = 118,
                           TitleLeft = 162, TitleCentreY = 222, HintCentreY = 224, TitleGap = 26, NameGap = 12,
                           WordsEndBeforeBasic = 86, RailPastBottom = 40, BandBottom = 1050;
        /// <summary>The ink look's lettering and symbols on ink, and the band's black.</summary>
        public static readonly Color InkBone = new Color32(242, 234, 216, 255), BandInk = new Color32(17, 15, 20, 255);
        public static readonly Color SkillGold = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        static float BasicFromRight => UltimateCentreFromRight + GapSpecialUltimate + GapBasicSpecial;

        void BuildBottomBand()
        {
            // B95: everything below sits in one box that slides off the screen's bottom and back (its CanvasGroup stops taps while away).
            railBox = NewRect("Rail box", BottomBand);
            railBox.Inset(0);
            railGroup = railBox.gameObject.AddComponent<CanvasGroup>();
            railMover = railBox.gameObject.AddComponent<Mover>();

            // The ink band across the whole screen, past the safe area's sides and bottom; its picture repeats sideways.
            var band = Panel("Rail", railBox, Color.white, Ui("ink_band"));
            if (band.sprite == null) band.color = BandInk;
            band.type = Image.Type.Tiled;
            band.rectTransform.anchorMin = new Vector2(0, 1);
            band.rectTransform.Band(RailTop, RailTop + RailHeight, -ReferenceWidth, -ReferenceWidth);
            var foot = Panel("Rail foot", railBox, BandInk).rectTransform;
            foot.anchorMin = Vector2.zero;
            foot.anchorMax = Vector2.one;
            foot.offsetMin = new Vector2(-ReferenceWidth, -(ReferenceHeight - BandBottom) - RailPastBottom);
            foot.offsetMax = new Vector2(ReferenceWidth, -(RailTop + RailHeight - 2));

            // The acting hero's face, half over the band, in a gold ring.
            var face = Portrait(railBox, true, FaceSize, 52);
            face.Ring.color = HeroFigure.ChargeGold;
            RailFace = face.Rect;
            RailFace.anchorMin = RailFace.anchorMax = new Vector2(0, 1);
            RailFace.anchoredPosition = new Vector2(FaceCentreX, -FaceCentreY);
            RailFacePicture = face.Face;
            railInitials = face.Initials;

            // One line on the rail: TITLE (Bangers 48, bone, slanted), the gold skill name (32), the hint (40).
            TurnLine = Lettering(Label("Turn", railBox, "", 48, InkBone, TextAnchor.MiddleLeft));
            TurnLine.fontStyle = FontStyle.Italic;   // slant only: Bangers has no bold (8.5)
            SkillName = Label("Skill name", railBox, "", 32, SkillGold, TextAnchor.MiddleLeft);
            InfoStrip = Label("Info strip", railBox, "", HintMax, InkBone, TextAnchor.MiddleLeft);
            if (SentenceFont != null) InfoStrip.font = SentenceFont;   // B20: the plain sans, as the still
            InfoStrip.horizontalOverflow = HorizontalWrapMode.Wrap;   // HintSize picks the size; two lines only past 32 px

            // Right part, the three buttons. B4: centres on one line (y 952), the Ultimate nearest the right thumb, gaps 220 and 198; no names.
            buttons.Add(SkillButtonAt(HeroHQ.Rules.Button.Basic, SkillD, BasicFromRight));
            buttons.Add(SkillButtonAt(HeroHQ.Rules.Button.Special, SkillD, UltimateCentreFromRight + GapSpecialUltimate));
            buttons.Add(SkillButtonAt(HeroHQ.Rules.Button.Ultimate, UltimateD, UltimateCentreFromRight));
            foreach (var b in buttons) Draw(b, ButtonLook.Hidden, "", 0);
            HideButtons(slide: false);
        }

        // The rail's line, laid out from its words: the title from x 252, the gold name 26 px after it, the hint 12 px after
        // that (or 26 after the title), up to 86 px before the Basic round; the hint may wrap to two lines.
        void LayoutRail() => LayoutRail(BottomBand.rect.width);

        /// <summary>Lays the rail out in a band <paramref name="bandWidth"/> wide: the hint box is the one the device draws.</summary>
        public void LayoutRail(float bandWidth)
        {
            void Place(Text t, float x, float cy)
            {
                var r = t.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0, 1);
                r.pivot = new Vector2(0, 0.5f);
                r.sizeDelta = new Vector2(t.preferredWidth, 64);
                r.anchoredPosition = new Vector2(x, -cy);
            }
            var x = TitleLeft;
            Place(TurnLine, x, TitleCentreY);
            x += TurnLine.preferredWidth + TitleGap;
            var named = SkillName.text.Length > 0;
            SkillName.gameObject.SetActive(named);
            if (named)
            {
                Place(SkillName, x, HintCentreY);
                x += SkillName.preferredWidth + NameGap;
            }
            var h = InfoStrip.rectTransform;
            h.anchorMin = h.anchorMax = new Vector2(0, 1);
            h.pivot = new Vector2(0, 0.5f);
            var room = bandWidth - x - (BasicFromRight + WordsEndBeforeBasic);
            h.sizeDelta = new Vector2(room, 104);
            h.anchoredPosition = new Vector2(x, -HintCentreY);
            InfoStrip.fontSize = HintSize(InfoStrip, room);
        }

        /// <summary>The hint's largest and smallest size (17.1: never under 32 px).</summary>
        public const int HintMax = 40, HintMin = 32;

        /// <summary>B20: the largest size from 40 down to 32 that keeps <paramref name="t"/>'s text on one line in
        /// <paramref name="width"/>; 32 (and two lines) when none does. Unity's best fit took two lines at 40 instead.</summary>
        public static int HintSize(Text t, float width)
        {
            var settings = t.GetGenerationSettings(Vector2.zero);
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            for (var size = HintMax; size > HintMin; size -= 2)
            {
                settings.fontSize = size;
                if (t.cachedTextGeneratorForLayout.GetPreferredWidth(t.text, settings) / t.pixelsPerUnit <= width) return size;
            }
            return HintMin;
        }

        /// <summary>OWNER 2026-12-08: after the gold name the rail shows only the sentence's first clause, cut at ", then" and
        /// ending in "…"; the full sentence stays in the press-and-hold card.</summary>
        /// <summary>The words the rail hints with: the skill's own shorter words (B18) or its full sentence.</summary>
        public static string RailHintOf(SkillDef skill) => skill.RailHint ?? SkillText.Sentence(skill);

        public static string RailClause(string sentence, string skillName)
        {
            var text = sentence ?? "";
            if (skillName != null && text.StartsWith(SkillText.Lead(skillName))) text = text.Substring(SkillText.Lead(skillName).Length);   // the gold name says it
            var cut = text.IndexOf(", then", StringComparison.Ordinal);
            return cut < 0 ? text : text.Substring(0, cut) + "…";
        }

        // The rail's words from what is shown. Only while your hero chooses: a rail sliding away keeps its words.
        void ShowRailWords()
        {
            if (!ButtonsShown) return;
            TurnLine.text = actingNow != null ? $"{actingNow.Hero.ShortName}'s turn".ToUpperInvariant() : "";
            SkillName.text = !string.IsNullOrEmpty(infoName) ? infoName.ToUpperInvariant() : "";
            var text = infoText;
            if (SkillName.text.Length > 0) text = RailClause(text, infoName);
            InfoStrip.text = string.IsNullOrEmpty(text) ? StartHint : text;
            LayoutRail();
        }

        SkillButton SkillButtonAt(HeroHQ.Rules.Button kind, float d, float centreFromRight)
        {
            // The button's root: a square of the round plus its shadow pad, centred on the round (B11 spec).
            var side = d + 2 * SkillPad;
            var rect = NewRect(kind.ToString(), railBox);
            rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(side, side);
            rect.anchoredPosition = new Vector2(-centreFromRight, -SkillCentreY);
            // Everything sits in the lift, which rises 12 px when armed.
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

            // From the back: the strokes round an armed button, the rim, the picture or the emblem on its disc, the brush ring, the
            // Ultimate's charge on it, the big number (the Special's turns left).
            var grow = d / SkillD;
            var kit = Ui("ink_button_rim") != null;
            var rays = Centred("Rays", 260 * grow, Color.white, Ui("ink_rays") ?? SoftRing(0.03f, 0));
            rays.gameObject.SetActive(false);
            Centred("Rim", kit ? 180 * grow : d + 2 * SkillRim, kit ? Color.white : HeroFigure.Ink, Ui("ink_button_rim") ?? Rounded);
            var picture = Centred("Picture", d + 2, Color.white, FaceDisc);
            var emblem = Centred("Emblem", 0.58f * d, InkBone, Ui("ink_" + EmblemFor(kind)));
            var ring = Centred("Ring", kit ? 180 * grow : d + 7, InkBone, Ui("ink_button_ring") ?? SoftRing(0.03f, 0));
            var arc = Centred("Charge arc", kit ? 180 * grow : d + 7, HeroFigure.ChargeGold, Ui("ink_charge") ?? SoftRing(0.05f, 0));
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Top;
            arc.fillClockwise = true;
            arc.fillAmount = 0;
            arc.gameObject.SetActive(false);
            var state = Label("State", lift, "", 88, InkBone, TextAnchor.MiddleCenter);
            state.rectTransform.anchorMin = state.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            state.rectTransform.sizeDelta = new Vector2(d, 100);
            state.rectTransform.anchoredPosition = new Vector2(-2, -4);
            state.horizontalOverflow = HorizontalWrapMode.Overflow;
            state.verticalOverflow = VerticalWrapMode.Overflow;
            InkEdge(state, 5);
            // 17.15: the waiting tag over the round's foot. Like the Ultimate's, outside the lift.
            var (pill, waitText) = FootTag("Wait pill", rect, false);
            pill.gameObject.SetActive(false);

            // The tap target is the round with its rim; the tags are not targets.
            var hit = Centred("Hit", d + 2 * SkillRim, Color.clear, Rounded);
            hit.raycastTarget = true;
            var ui = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            ui.targetGraphic = hit;
            ui.transition = Selectable.Transition.None;
            rect.gameObject.AddComponent<PressShrink>();   // every kit button (D1d Q2)
            var hold = rect.gameObject.AddComponent<Hold>();   // P2b-03 (17.5): a hold reads the sentence and arms nothing
            ui.onClick.AddListener(() => { if (!hold.ConsumeClick()) ButtonTapped?.Invoke(kind); });
            hold.Started = () => ButtonHeld?.Invoke(kind);
            hold.Ended = () => HoldEnded?.Invoke();

            // The Ultimate only: its fill burst and its tag.
            UltBurst burst = null;
            RectTransform tag = null;
            Text tagText = null;
            if (kind == HeroHQ.Rules.Button.Ultimate)
            {
                // The burst's flash over the picture and its ring (UI Kit 93.5), under the tags.
                var flash = Centred("Burst flash", d, Color.white, FaceDisc);
                var burstRing = Centred("Burst ring", UltBurst.RingFrom, Color.white, SoftRing(0.012f, 0.03f));
                flash.gameObject.SetActive(false);
                burstRing.gameObject.SetActive(false);
                burst = rect.gameObject.AddComponent<UltBurst>();
                burst.enabled = false;
                burst.Flash = flash;
                burst.Ring = burstRing;

                (tag, tagText) = FootTag("Ultimate tag", rect, true);
                burst.Tag = tag;
            }

            // The symbols' tag over the rim, at one height on all three; it does not lift when armed (OWNER 2026-12-08).
            var symbolRow = NewRect("Symbols", rect);
            symbolRow.anchorMin = symbolRow.anchorMax = new Vector2(0.5f, 0.5f);
            symbolRow.anchoredPosition = new Vector2(0, SymbolsUp);

            var made = new SkillButton
            {
                Kind = kind, Ui = ui, Rect = lift, Picture = picture, State = state, ChargeArc = arc, Emblem = emblem, Ring = ring,
                Rays = rays.gameObject, SymbolRow = symbolRow, Hold = hold, Lift = lift, Tag = tag, TagText = tagText, Diameter = d,
                WaitPill = pill, WaitText = waitText, Burst = burst,
            };
            if (burst != null)
            {
                burst.Started = () => UltimateFills?.Invoke();
                burst.DrawReady = () => Draw(made, ButtonLook.UltimateReady, "", 1);
                burst.DrawCharge = charge =>
                {
                    Draw(made, ButtonLook.Charging, Mathf.Min(99, Mathf.FloorToInt(charge * 100)).ToString(), charge);
                    made.Look = ButtonLook.UltimateReady;   // it is ready; only the picture is catching up
                };
            }
            return made;
        }

        /// <summary>The symbols' tag: its middle over the round's middle, its height, its least width, the empty space at each end, the
        /// gap between symbols (wider when there are only two things), and the size of a symbol, a single dot, the dots of three or
        /// five and their step, and the ring for "self".</summary>
        public const float SymbolsUp = 78.5f, SymbolsHeight = 43, SymbolsMinWidth = 104, SymbolsPad = 16, SymbolGap = 12, SymbolGapTwo = 24,
                           SymbolSize = 34, OneDot = 13, DotSize = 10, DotStep = 13, SelfRing = 20;

        public static readonly Color BuffTint = new Color32(90, 220, 120, 255), BadTint = new Color32(255, 84, 84, 255);

        // The picture inside a symbol: the skill's first effect of that kind (INFERENCE: the spec says "the fx icon";
        // a heal shows plus, a meter push momentum, a cleanse check).
        static string SymbolIcon(EffectLook.Symbol symbol, SkillDef skill)
        {
            switch (symbol)
            {
                case EffectLook.Symbol.Heal: return "ink_plus";
                case EffectLook.Symbol.Meter: return "ink_fx_momentum";
            }
            var bad = symbol == EffectLook.Symbol.BadEffect;
            foreach (var piece in skill.Pieces)
                if (piece.Do == "effect" && Effects.IsBad(piece.Effect) == bad) return "ink_fx_" + piece.Effect;
            return "ink_check";   // a "clear" piece
        }

        /// <summary>
        /// 17.5's small symbols and the target mark on one ink tag over the rim, centred on the button: a sword for damage, a green
        /// round badge for good effects, a red jagged one for bad, then the mark (one dot, three dots, all five, or a ring for self).
        /// UI Kit 93.11 (OWNER 2026-12-19): at most two symbols; with three or more kinds, the first, then "+N". Drawn again only
        /// when the button's skill changes.
        /// </summary>
        void ShowSymbols(SkillButton b, SkillDef skill)
        {
            if (b.Shown == skill) return;
            b.Shown = skill;
            Clear(b.SymbolRow);
            b.Symbols.Clear();
            b.Dots.Clear();
            b.Symbols.AddRange(EffectLook.Symbols(skill));
            var reach = EffectLook.ReachOf(skill);
            b.Reach = reach;
            var self = reach == EffectLook.Reach.Self;
            var dots = EffectLook.Dots(reach);
            var more = b.Symbols.Count > 2 ? b.Symbols.Count - 1 : 0;
            var symbols = Mathf.Min(b.Symbols.Count, 2);

            var dotSize = self ? SelfRing : dots == 1 ? OneDot : DotSize;
            var markWidth = dots == 0 ? 0 : (dots - 1) * DotStep + dotSize;
            var things = symbols + (dots > 0 ? 1 : 0);
            var gap = things == 2 ? SymbolGapTwo : SymbolGap;
            var inside = symbols * SymbolSize + markWidth + (things - 1) * gap;
            b.SymbolRow.sizeDelta = new Vector2(Mathf.Max(SymbolsMinWidth, inside + 2 * SymbolsPad), SymbolsHeight);
            Kit("Back", b.SymbolRow, "ink_chip", 6, HeroFigure.Ink);

            var x = -inside / 2;
            RectTransform Next(string name, float width, float height)
            {
                var rect = NewRect(name, b.SymbolRow);
                rect.sizeDelta = new Vector2(width, height);
                rect.anchoredPosition = new Vector2(x + width / 2, 0);
                x += width + gap;
                return rect;
            }
            for (int i = 0; i < symbols; i++)
            {
                var symbol = b.Symbols[i];
                if (more > 0 && i == 1)
                {
                    var count = Label("Count", Next("More", SymbolSize, SymbolSize), $"+{more}", 32, InkBone, TextAnchor.MiddleCenter);
                    count.horizontalOverflow = HorizontalWrapMode.Overflow;
                    continue;
                }
                var slot = Next(symbol.ToString(), SymbolSize, SymbolSize);
                if (symbol == EffectLook.Symbol.Damage)
                {
                    Panel("Picture", slot, InkBone, Ui("ink_sym_damage") ?? Spiked);
                    continue;
                }
                var bad = symbol == EffectLook.Symbol.BadEffect;
                if (Inked("Frame", slot, bad ? "ink_badge_bad_small" : "ink_badge_good_small", SymbolSize / HeroFigure.BadgeHeight) == null)
                    Panel("Frame", slot, bad ? HeroFigure.BadgeBad : HeroFigure.BadgeGood, bad ? Spiked : Rounded);
                var icon = Ui(SymbolIcon(symbol, skill));
                if (icon != null) Panel("Picture", slot, InkBone, icon).rectTransform.Inset(4);
                else Label("Mark", slot, EffectLook.Mark(symbol), 24, Color.white, TextAnchor.MiddleCenter);
            }
            if (dots == 0) return;
            var mark = Next("Target mark", markWidth, dotSize);
            for (int i = 0; i < dots; i++)
            {
                var dot = Panel(self ? "Self ring" : "Dot", mark, InkBone, self ? SoftRing(4 / SelfRing, 0) : Rounded);
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                dot.rectTransform.sizeDelta = new Vector2(dotSize, dotSize);
                dot.rectTransform.anchoredPosition = new Vector2((i - (dots - 1) / 2f) * DotStep, 0);
                b.Dots.Add(dot);
            }
        }

        /// <summary>
        /// Your hero is choosing (17.5): each button shows its skill's name and its state from <paramref name="options"/>
        /// (<c>Fight.Options</c>), the Special's turns left from <paramref name="cooldown"/>, the Ultimate's charge from
        /// <paramref name="charge"/>; the <paramref name="armed"/> one is raised with a thick outline.
        /// </summary>
        public void ShowButtons(IReadOnlyList<ButtonOption> options, HeroHQ.Rules.Button? armed, int cooldown, double charge)
        {
            // 93.5: this hero's charge got to 100 since their button was last shown, and the rail is only now coming in.
            var burstFrom = 0.0;
            var bursts = !ButtonsShown && actingNow != null && charge >= 100
                         && (burstFrom = shownCharge.TryGetValue(actingNow, out var shown) ? shown : 0) < 100;
            if (actingNow != null) shownCharge[actingNow] = charge;
            ShowButtonsPanel();
            foreach (var b in buttons)
            {
                if (b.Burst != null) b.Burst.Stop();   // a tap on the rail: show what is so now
                var option = options[(int)b.Kind];
                ShowSymbols(b, option.Skill);
                var look = !option.Usable
                    ? (b.Kind == HeroHQ.Rules.Button.Ultimate ? ButtonLook.Charging : ButtonLook.Waiting)
                    : armed == b.Kind ? ButtonLook.Armed
                    : b.Kind == HeroHQ.Rules.Button.Ultimate ? ButtonLook.UltimateReady : ButtonLook.Ready;
                // 17.15: a waiting Special keeps its icon, dimmed, unless 2 or more turns are left (the number stays big).
                var state = look == ButtonLook.Waiting ? (cooldown >= 2 ? cooldown.ToString() : "")
                          : look == ButtonLook.Charging ? Mathf.FloorToInt((float)charge).ToString()
                          : "";
                Draw(b, look, state, Mathf.Clamp01((float)(charge / 100)), look == ButtonLook.Waiting ? WaitWords(cooldown) : "");
                if (bursts && look == ButtonLook.UltimateReady) b.Burst.Play((float)(burstFrom / 100), RailSlideSeconds);
            }
        }

        // UI Kit 93.5: the charge each hero's button last showed; back down to what is left when the Ultimate is spent unseen.
        readonly Dictionary<Fighter, double> shownCharge = new Dictionary<Fighter, double>();

        /// <summary>17.15: the waiting pill's words: "NEXT TURN" for one turn left, else "N TURNS".</summary>
        public static string WaitWords(int turnsLeft) => turnsLeft <= 1 ? "NEXT TURN" : $"{turnsLeft} TURNS";
        /// <summary>17.15: the rail's hint after a tap on a waiting Special.</summary>
        public static string ReadyWhen(string skillName, int turnsLeft) =>
            $"{skillName}: ready {(turnsLeft <= 1 ? "next turn" : $"in {turnsLeft} turns")}.";
        /// <summary>The tags at a round's foot (the waiting Special's, the Ultimate's): height, room past the words, and how far their
        /// middle sits under the round's. The torn right end is longer, so the picture sits a little right of its words.</summary>
        public const float TagHeight = 43, TagPad = 58, TagDrop = 72.5f, TagRight = 6, TagTorn = 8;

        static (RectTransform tag, Text words) FootTag(string name, Transform parent, bool gold)
        {
            var tag = NewRect(name, parent);
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 0.5f);
            tag.anchoredPosition = new Vector2(TagRight, -TagDrop);
            tag.gameObject.AddComponent<CanvasGroup>();   // hidden while a hero card is open (B99)
            if (gold) Kit("Gold", tag, "ink_tag_gold", TagTorn, HeroFigure.ChargeGold);
            Kit("Slate", tag, "ink_tag_slate", TagTorn, HeroFigure.Slate);
            var words = Label("Words", tag, "", 34, InkBone, TextAnchor.MiddleCenter);
            words.rectTransform.anchoredPosition = new Vector2(-TagRight - 2, 0);
            words.horizontalOverflow = HorizontalWrapMode.Overflow;
            return (tag, words);
        }

        static void SayOnTag(RectTransform tag, Text words, string text)
        {
            words.text = text;
            tag.sizeDelta = new Vector2(words.preferredWidth + TagPad, TagHeight);
        }

        static readonly Color RingGrey = new Color32(110, 114, 128, 255), DiscGold = new Color32(236, 184, 92, 255), DiscDark = new Color32(44, 47, 58, 255);

        /// <summary>17.15: a tap on a waiting button shakes it (the figures' shake) and arms nothing.</summary>
        public void ShakeButton(HeroHQ.Rules.Button kind)
        {
            var root = (RectTransform)buttons[(int)kind].Ui.transform;
            var mover = root.TryGetComponent<Mover>(out var m) ? m : root.gameObject.AddComponent<Mover>();
            mover.Shake(HeroFigure.ShakeSeconds, HeroFigure.ShakePixels);
        }

        // ---- the rail only exists on your hero's choice (17.3.1 *No buttons off-turn*, OWNER 2026-11-18; 17.15 B95, OWNER 2026-12-19) --

        /// <summary>How long the rail takes to slide in or out (17.15 B95), and how far down it goes (its badges clear of the screen's bottom edge).</summary>
        public const float RailSlideSeconds = 0.2f, RailDrop = 340;

        RectTransform railBox;
        CanvasGroup railGroup;
        Mover railMover;

        /// <summary>The rail and its three buttons are on the screen (or sliding in): only while one of your heroes is choosing.</summary>
        public bool ButtonsShown { get; private set; }
        /// <summary>The box the whole rail slides in. Its <c>Mover.Home</c> says where it is going: 0 when shown, <see cref="RailDrop"/> down when hidden.</summary>
        public RectTransform RailBox => railBox;
        /// <summary>True while the buttons accept taps: shown, and not sliding out.</summary>
        public bool ButtonsTakeTaps => railGroup.blocksRaycasts;

        // Your hero is choosing: the rail slides up from the bottom (once; later taps only redraw them).
        void ShowButtonsPanel()
        {
            if (ButtonsShown) return;
            ButtonsShown = true;
            railGroup.blocksRaycasts = true;
            railMover.MoveTo(Vector2.zero, RailSlideSeconds);
            ShowRailState();
        }

        /// <summary>
        /// Not your hero's choice: the rail slides out, buttons and all (17.15 B95: away during playback, cut-ins, the result
        /// and every enemy turn) and no tap reaches it from this moment. It keeps what it showed while it leaves;
        /// the next choice redraws it. <paramref name="slide"/> false puts it away at once (a new fight; the build).
        /// </summary>
        public void HideButtons(bool slide = true)
        {
            ButtonsShown = false;
            railGroup.blocksRaycasts = false;
            var away = new Vector2(0, -RailDrop);
            if (slide) railMover.MoveTo(away, RailSlideSeconds);
            else railMover.SnapTo(away);
            foreach (var b in buttons)
            {
                if (b.Burst != null && b.Burst.Playing)   // leaves as it would have ended
                {
                    b.Burst.Stop();
                    b.Burst.DrawReady();
                }
                b.Look = ButtonLook.Hidden;
            }
            infoText = "";
            infoName = null;
            ShowRailState();
        }

        // ---- whose turn: the rail's face and words on your choices; on enemy turns the rail is away (B95) --

        Fighter actingNow;

        void ShowRailState()
        {
            var choosing = actingNow != null && ButtonsShown;
            ShowRailWords();
            if (choosing) ShowRailFace(actingNow.Hero);
            if (actingNow != null && figures.TryGetValue(actingNow, out var figure)) figure.ShowPointer(choosing);   // 17.15
        }

        void ShowRailFace(HeroDef hero)
        {
            var face = SmallFace(hero);
            RailFacePicture.sprite = face;
            RailFacePicture.enabled = face != null;
            railInitials.text = face == null ? Initials(hero.Name) : "";
        }

        void Draw(SkillButton b, ButtonLook look, string state, float charge, string pill = "")
        {
            b.Look = look;
            var charging = look == ButtonLook.Charging;
            var off = charging || look == ButtonLook.Waiting;
            var gold = b.Kind == HeroHQ.Rules.Button.Ultimate && !off;
            // The Ultimate's number sits on its tag.
            b.State.text = charging ? "" : state;
            b.State.fontSize = state.Length >= 2 ? 72 : 88;
            var art = actingNow == null ? null : Ui($"ink_{actingNow.Hero.Id}_{b.Kind.ToString().ToLowerInvariant()}" + (off ? "_dim" : ""));
            b.Picture.sprite = art ?? FaceDisc;
            b.Picture.color = art != null ? Color.white : off ? DiscDark : gold ? DiscGold : HeroFigure.Slate;
            b.Emblem.gameObject.SetActive(art == null && b.Emblem.sprite != null && b.State.text.Length == 0);
            b.Emblem.color = off ? RingGrey : gold ? HeroFigure.Ink : InkBone;
            b.Ring.color = off ? RingGrey : gold ? HeroFigure.ChargeGold : InkBone;
            b.ChargeArc.gameObject.SetActive(charging);
            b.ChargeArc.fillAmount = charge;
            b.Rays.SetActive(look == ButtonLook.Armed);
            b.Lift.anchoredPosition = new Vector2(0, look == ButtonLook.Armed ? ArmedLift : 0);
            b.WaitPill.gameObject.SetActive(pill.Length > 0);
            SayOnTag(b.WaitPill, b.WaitText, pill);
            if (b.Tag == null) return;
            b.Tag.Find("Gold").gameObject.SetActive(!off);
            b.Tag.Find("Slate").gameObject.SetActive(off);
            b.TagText.color = off ? InkBone : HeroFigure.Ink;
            SayOnTag(b.Tag, b.TagText, off ? "ULTIMATE " + state : "ULTIMATE");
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
            floats.Clear();
            bar.Clear();
            Clear(Field);
            Clear(BarRow);
            BarTrack.gameObject.SetActive(false);   // B23: Quit fight lays no bar out again, so the empty track goes here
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
            if (Banner != null) Clear(Banner);   // none before the first fight
            Result.Hide();
        }

        /// <summary>D2: draws this picture behind everything, or nothing (the clear colour) when it is missing.</summary>
        public void ShowBackground(Sprite picture)
        {
            Backdrop.sprite = picture;
            Backdrop.enabled = picture != null;
        }

        /// <summary>The rail's hint: the armed or held skill's sentence led by its <paramref name="skillName"/> in gold, a
        /// reason, or (empty) the start hint.</summary>
        public void ShowInfo(string text, string skillName = null)
        {
            infoText = text ?? "";
            infoName = skillName;
            ShowRailWords();
        }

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
        /// What an event shows over its hero, or null when it shows nothing (17.6): a hit in white, a critical hit "CRIT!" over the
        /// number in gold, a hit the Barrier soaked whole in light blue, MISS in grey, a heal "+N" in green, WARDED, COUNTER!, and
        /// (reading R26) the effect put on in words, green for a buff, red for a bad one, because "effect put on" gets a beat and a
        /// beat needs something to look at. <paramref name="size"/> is the number's (17.17).
        /// </summary>
        public static FloatingText? NumberFor(FightEvent e, int size = NumberSize)
        {
            switch (e.Kind)
            {
                case FightEventKind.Damaged:
                    if (e.Crit) return new FloatingText($"<size={size * 6 / 10}>CRIT!</size>\n{e.Amount}", SkillGold, size);   // UI Kit B22: gold
                    var soakedWhole = e.Soaked > 0 && e.Soaked >= e.Amount;
                    return new FloatingText(e.Amount.ToString(), soakedWhole ? LightBlue : Color.white, size);
                case FightEventKind.Missed:
                    return new FloatingText("MISS", MissGrey, 64);
                case FightEventKind.Healed:
                    return new FloatingText("+" + e.Amount, FloatGreen, NumberSize);
                case FightEventKind.EffectBlocked:
                    return new FloatingText("WARDED", Color.white, 56);
                case FightEventKind.CounterAttack:
                    return new FloatingText("COUNTER!", Color.white, 56);
                case FightEventKind.EffectApplied:
                    return new FloatingText(SkillText.Words(e.Effect), Effects.IsBad(e.Effect) ? FloatRed : FloatGreen, 52);
                default:
                    return null;
            }
        }

        /// <summary>17.17: a hit's number, a neighbour's of the hero hit, an Ultimate's.</summary>
        public const int NumberSize = 84, NeighbourNumberSize = 76, UltimateNumberSize = 112;
        /// <summary>The hero the skill now playing was aimed at (BattleScreen sets it); null for a skill that picks nobody.</summary>
        public Fighter AimedAt;
        FightEvent skillPlaying;

        int SizeOf(FightEvent e)
        {
            if (skillPlaying == null || e.Who == null || e.Who.Side == skillPlaying.Who.Side) return NumberSize;
            if (skillPlaying.Button == HeroHQ.Rules.Button.Ultimate) return UltimateNumberSize;
            return AimedAt != null && AimedAt != e.Who && AimedAt.Side == e.Who.Side ? NeighbourNumberSize : NumberSize;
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
                case FightEventKind.TurnStarted:
                    skillPlaying = null;
                    break;
                case FightEventKind.SkillUsed:
                    skillPlaying = e;
                    if (e.Button != HeroHQ.Rules.Button.Ultimate) return 0;
                    ShowOffLook(e.Who.Hero.Cutin.Shout);
                    return OffLookSeconds;
                case FightEventKind.TurnSkipped:
                    ShowBanner(StunnedText(e.Who.Hero.Name));
                    return BannerSeconds;
                case FightEventKind.ChargeChanged:
                    figure?.ShowCharge(playback.Charge(e.Who));
                    if (shownCharge.TryGetValue(e.Who, out var last) && e.Charge < last) shownCharge[e.Who] = e.Charge;   // 93.5: spent
                    break;
                case FightEventKind.Damaged:
                case FightEventKind.Healed:
                    if (e.Kind == FightEventKind.Damaged) figure?.Hit();   // flash and recoil (01 Vision Battle animation)
                    figure?.ShowHealth(playback.Health(e.Who), e.Who.MaxHealth, BarrierOf(e.Who));
                    break;
                case FightEventKind.Missed:
                    figure?.Dodge();
                    break;
                case FightEventKind.KnockedOut:
                    figure?.ShowKnockedOut();
                    // B109: the killing number leaves with the hero, gone when the slide ends.
                    if (figure != null && floats.TryGetValue(figure, out var killing) && killing.label != null)
                        killing.label.GetComponent<Floater>().EndIn(HeroFigure.FallSeconds);
                    break;
            }

            var number = NumberFor(e, SizeOf(e));
            if (number.HasValue && figure != null) FloatNumber(figure, number.Value);
            return Playback.GetsBeat(e.Kind) ? beatSeconds : 0;
        }

        static int BarrierOf(Fighter hero) => hero.Effects.FirstOrDefault(e => e.Kind == "barrier")?.Amount ?? 0;

        const float NumberWidth = 280;
        /// <summary>UI Kit B22: floating words in pale green / pale red so they glow on any art (colour backs the word).</summary>
        public static readonly Color FloatGreen = new Color32(0x96, 0xFF, 0xAA, 0xFF), FloatRed = new Color32(0xFF, 0x96, 0x8C, 0xFF);
        /// <summary>
        /// 17.17 (OWNER 2026-12-22): a float stands on the lower legs of the hero it belongs to, the middle of its number at
        /// <see cref="NumberUp"/> of the height above the feet once it has risen ("CRIT!" stands over that). Where another hero's
        /// bar, icon or number is, it slides straight down until it is clear; never sideways or up. Returns the place of the
        /// text's bottom once risen.
        /// </summary>
        public const float NumberUp = 0.2f, NumberClear = 6;
        /// <summary>The middle of a line over its bottom, and the empty strip over and under its letters, in shares of the text size.</summary>
        public const float LineMiddle = 0.6f, LineAir = 0.22f;

        Vector2 NumberPlace(HeroFigure figure, Text label)
        {
            var foot = figure.Stands + new Vector2(0, NumberUp * figure.Height - LineMiddle * label.fontSize);
            var taken = figures.Values.Where(f => f != figure && !f.KnockedOut).SelectMany(f => f.PlateBoxes())
                               .Concat(floats.Where(f => f.Key != figure && f.Value.label != null).Select(f => f.Value.box)).ToList();
            return foot + new Vector2(0, Slide(LettersOf(label, foot), taken, up: false));
        }

        // How far a box moves straight up, or down (less than 0), until it is clear of every taken place.
        static float Slide(Rect box, List<Rect> taken, bool up)
        {
            var from = box.y;
            while (true)   // every slide goes the same way, so it ends
            {
                var under = taken.FindIndex(box.Overlaps);
                if (under < 0) return box.y - from;
                box.y = up ? taken[under].yMax + 0.5f : taken[under].yMin - box.height - 0.5f;
            }
        }

        /// <summary>
        /// Every hit chip on show stands on its hero's belt, or straight up from there until it is clear of every bar and icon,
        /// of the nearer heroes' chips (B128) and of the other heroes' heads: on a head it reads as that hero's (B133, 02 GDD 17.17).
        /// It goes no higher than just over its own hero's bar and icons, and never into the turn bar: with no room up to there it may
        /// cover a head, and with still none it slides down.
        /// </summary>
        public void PlaceHitChips()
        {
            var standing = figures.Values.Where(f => !f.KnockedOut).ToList();
            var chips = new List<Rect>();
            foreach (var figure in standing.Where(f => f.HitChip.activeSelf).OrderBy(f => f.Rest.y))
            {
                var taken = standing.SelectMany(f => f.PlateBoxes()).Concat(chips).ToList();
                var chip = (RectTransform)figure.HitChip.transform;
                var box = new Rect(figure.Stands + figure.HitChipPlace - chip.sizeDelta / 2, chip.sizeDelta);
                var room = new Rect(box.x, box.y - ChipGap, box.width, box.height + 2 * ChipGap);
                var up = Slide(room, taken.Concat(standing.Where(f => f != figure).Select(f => f.HeadBox)).ToList(), up: true);
                var highest = Mathf.Min(figure.PlateBoxes().Max(b => b.yMax) + 1, -room.height);   // the field's top is 0
                if (room.y + up > highest) up = Slide(room, taken, up: true);
                if (room.y + up > highest) up = Slide(room, taken, up: false);
                chip.anchoredPosition = figure.HitChipPlace + new Vector2(0, up);
                box.y += up;
                chips.Add(box);
            }
        }

        // Between a hit chip and a bar, icon or head over or under it.
        const float ChipGap = 5;

        /// <summary>Where a float's letters and their ink edge are, its bottom middle being at <paramref name="foot"/>.</summary>
        public static Rect LettersOf(Text label, Vector2 foot)
        {
            float half = label.preferredWidth / 2 + NumberClear, air = LineAir * label.fontSize - NumberClear;
            return Rect.MinMaxRect(foot.x - half, foot.y + air, foot.x + half, foot.y + label.preferredHeight - air);
        }

        void FloatNumber(HeroFigure figure, FloatingText number)
        {
            // UI Kit B22: Bangers, a 6 px ink edge all round and a tight drop shadow (2, 4 px, black 60 %).
            var label = Lettering(Label("Number", Field, number.Text, number.Size, number.Color, TextAnchor.MiddleCenter));
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            InkEdge(label, 6);
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.6f);
            shadow.effectDistance = new Vector2(2, -4);
            var rect = label.rectTransform;
            label.alignment = TextAnchor.LowerCenter;   // B38: grows upward from its start, clear of the plate
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = new Vector2(0.5f, 0);
            rect.sizeDelta = new Vector2(NumberWidth, 220);
            // B42: one float per hero: a new one ends the last, so two never stack into one smudge.
            var feet = figure.Stands;   // B93: from where the hero stands, its step included; Floater.Carry adds the lunge
            var foot = NumberPlace(figure, label);
            rect.anchoredPosition = foot - new Vector2(0, NumberRise);
            if (floats.TryGetValue(figure, out var last) && last.label != null) Mover.Remove(last.label.gameObject);
            floats[figure] = (label, LettersOf(label, foot));
            var floater = label.gameObject.AddComponent<Floater>();
            floater.seconds = NumberSeconds;
            floater.rise = NumberRise;
            floater.shrink = true;   // B93: never half see-through (the ink copies smear)
            floater.Carry = () => figure.Root.anchoredPosition - feet + figure.Fallen;   // B100, B109
            LastNumber = label;
        }

        /// <summary>17.17: how far a float rises over its second.</summary>
        public const float NumberRise = 18;
        readonly Dictionary<HeroFigure, (Text label, Rect box)> floats = new Dictionary<HeroFigure, (Text, Rect)>();

        /// <summary>
        /// The banner just under the turn bar (R20): "Strix uses Mark" for an enemy action, "&lt;name&gt; is stunned:
        /// turn skipped". It replaces the one before and goes by itself after <see cref="BannerSeconds"/>. A strip only as wide as
        /// its words (B124), placed once: in the middle, else up to <see cref="BannerSlide"/> px to a side where no hero's bar or
        /// icon is, else in smaller words, else where it is covered least.
        /// </summary>
        public void ShowBanner(string text)
        {
            Clear(Banner);
            var rect = NewRect("Banner box", Banner);
            Kit("Stroke", rect, "ink_strip", 4, HeroFigure.Ink).rectTransform.offsetMax = new Vector2(BannerTail, 4);
            BannerText = Label("Text", rect, text, BannerSizes[0], InkBone, TextAnchor.MiddleCenter);
            var taken = figures.Values.Where(f => !f.KnockedOut).SelectMany(f => f.PlateBoxes()).ToList();
            var best = (cover: float.MaxValue, x: 0f, size: 0);
            foreach (var size in BannerSizes)
            {
                BannerText.fontSize = size;
                var width = BannerText.preferredWidth + 2 * BannerPad;
                for (var slide = 0; slide <= BannerSlide && best.cover > 0; slide += 10)
                    foreach (var x in new[] { slide, -slide })
                    {
                        var strip = new Rect(x - width / 2, FieldTop - BannerTop - BannerHeight, width, BannerHeight);
                        var cover = taken.Sum(t => Overlap(strip, t));
                        if (cover < best.cover) best = (cover, x, size);
                    }
            }
            BannerText.fontSize = best.size;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.sizeDelta = new Vector2(BannerText.preferredWidth + 2 * BannerPad, BannerHeight);
            rect.anchoredPosition = new Vector2(best.x, FieldTop - BannerTop - BannerHeight / 2);
            var floater = rect.gameObject.AddComponent<Floater>();
            floater.seconds = BannerSeconds;
            floater.fade = false;
        }

        /// <summary>17.17's strip: its top and height on the screen, its reach past the words, how far it may slide, how far the torn right end of its stroke runs on, and its text sizes.</summary>
        public const float BannerTop = 176, BannerHeight = 60, BannerPad = 36, BannerSlide = 200, BannerTail = 84;
        static readonly int[] BannerSizes = { 44, 40, 36 };

        /// <summary>
        /// An enemy is about to act (17.7): the banner says what it does and its target is outlined in red; the screen
        /// holds a beat, then calls <see cref="ClearAim"/>. A skill with no tap (it needs no chosen hero) outlines nobody.
        /// </summary>
        public void ShowEnemyAction(Fighter actor, Choice choice)
        {
            var hero = actor.Hero;
            var skill = choice.Button == HeroHQ.Rules.Button.Basic ? hero.Basic
                      : choice.Button == HeroHQ.Rules.Button.Special ? hero.Special : hero.Ultimate;
            ShowBanner(UsesText(hero.Name, skill.Name));
            if (choice.Target != null && figures.TryGetValue(choice.Target, out var figure)) figure.ShowTargeted(true);
        }

        /// <summary>Banner wording (02 GDD 17.15, B71): a name joining two with "&amp;" takes the plural verb.</summary>
        public static string UsesText(string name, string skill) => $"{name} {(Pair(name) ? "use" : "uses")} {skill}";
        public static string StunnedText(string name) => $"{name} {(Pair(name) ? "are" : "is")} stunned: turn skipped";
        static bool Pair(string name) => name.Contains(" & ");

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

        /// <summary>The ink stroke behind the bar: its height and its torn ends' reach past the first and last entry.</summary>
        public const float TrackHeight = 78, TrackPad = 133;
        /// <summary>The track's width under a bar of <paramref name="count"/> entries (none: no track).</summary>
        public static float TrackWidth(int count) => count == 0 ? 0 : NowSize + (count - 1) * (EntrySize + EntryGap) + 2 * TrackPad;
        /// <summary>The ink stroke behind the turn bar (B19).</summary>
        public RectTransform BarTrack { get; private set; }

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
            BarTrack.sizeDelta = new Vector2(TrackWidth(turns.Count), TrackHeight);
            BarTrack.gameObject.SetActive(turns.Count > 0);   // B23: a sliced track drawn at width 0 still shows its round ends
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
                    // B91: only the new first entry says NOW, from the slide's first frame (the old one kept it for the 0.3 s it took to leave).
                    foreach (var part in leaving.NowParts) part.SetActive(false);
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

        /// <summary>B88: ends every turn-bar slide now (the entry that left is gone), so a pause can't freeze two NOW tags on the bar.</summary>
        public void SettleBar()
        {
            foreach (var mover in BarRow.GetComponentsInChildren<Mover>()) mover.Advance(BarSlideSeconds);
        }

        /// <summary>A face in its inked ring: round for yours, a diamond for the rival's (the shape and the colour say the side).</summary>
        internal sealed class FaceInRing
        {
            public RectTransform Rect;
            public Image Edge, Face, Ring;
            public Text Initials;
        }

        /// <summary>The entry's box is its tap size; the face inside it is this much smaller (112 and 92 px).</summary>
        const float EntryAir = 28;
        static readonly Color FaceBack = new Color32(66, 72, 88, 255), RingYours = new Color32(0x4E, 0x82, 0xCD, 0xFF), RingTheirs = new Color32(0xC5, 0x3A, 0x3C, 0xFF);

        // The face is cut to the ring's shape by a mask, whose edge is stepped, so it ends under the ring's line and inside the ink
        // disc behind it (B101). The ring's picture was drawn round a face of 102 px and is scaled with the size.
        internal static FaceInRing Portrait(Transform parent, bool mine, float size, int letters)
        {
            var shape = mine ? FaceDisc : Diamond;
            var rect = NewRect("Portrait", parent);
            rect.sizeDelta = new Vector2(size, size);
            var edge = Panel("Edge", rect, HeroFigure.Ink, shape);
            edge.rectTransform.Inset(mine ? -2 : -8);
            var inside = Panel("Inside", rect, FaceBack, shape);
            inside.rectTransform.Inset(mine ? 3 : -2);
            inside.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var face = Panel("Face picture", inside.rectTransform, Color.white);
            var initials = Label("Initials", inside.rectTransform, "", letters, Color.white, TextAnchor.MiddleCenter);
            var ring = Inked("Ring", rect, mine ? "ink_ring" : "ink_ring_diamond", size / 102) ?? Panel("Ring", rect, Color.white, SoftRing(0.05f, 0));
            ring.color = mine ? RingYours : RingTheirs;
            return new FaceInRing { Rect = rect, Edge = edge, Face = face, Ring = ring, Initials = initials };
        }

        // The small face of a hero: the inked one where there is one, else the portrait's square crop.
        Sprite SmallFace(HeroDef hero) => Ui("ink_face_" + hero.Id) ?? FaceOf(hero, HeroFace.Shape.Square);

        BarEntry Entry(PredictedTurn turn, bool now, float size, float x)
        {
            var who = turn.Who;
            var mine = who.Side == Side.Player;

            var touch = Panel(who.Hero.Name, BarRow, Color.clear);
            var rect = touch.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(x, 0);
            // A hold on an entry opens that hero's card (17.4); a plain tap on it does nothing, so there is no Button.
            touch.raycastTarget = true;
            var hold = touch.gameObject.AddComponent<Hold>();
            hold.Started = () => HeroHeld?.Invoke(who, true);
            hold.Ended = () => HoldEnded?.Invoke();

            var portrait = Portrait(rect, mine, size - EntryAir, now ? 56 : 48);
            portrait.Face.sprite = SmallFace(who.Hero);
            var drawn = portrait.Face.sprite != null;
            portrait.Face.enabled = drawn;
            portrait.Initials.text = Initials(who.Hero.Name);
            portrait.Initials.gameObject.SetActive(!drawn);
            var lit = portrait.Edge.gameObject.AddComponent<Outline>();   // a thick white edge round the ring while lit
            lit.effectColor = Color.white;
            lit.effectDistance = new Vector2(8, -8);
            lit.enabled = false;
            var nowParts = new List<GameObject>();
            if (now)
            {
                // B9: NOW over the ring's foot, outside the face's mask.
                var back = NewRect("NOW tag", rect);
                back.sizeDelta = new Vector2(112, 37);
                back.anchoredPosition = new Vector2(0, -55.5f);
                Kit("Stroke", back, "ink_tag_now", 8, HeroFigure.ChargeGold);
                var tag = Label("NOW", back, "NOW", 34, HeroFigure.Ink, TextAnchor.MiddleCenter);
                nowParts.Add(back.gameObject);
                NowTag = tag;
            }

            var strike = Panel("Struck through", rect, Color.white);
            strike.rectTransform.anchorMin = strike.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            strike.rectTransform.sizeDelta = new Vector2(size * 1.3f, 6);
            strike.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
            strike.gameObject.SetActive(turn.Skipped);
            if (turn.Skipped) touch.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;

            return new BarEntry
            {
                Who = who, Skipped = turn.Skipped, Now = now, Diamond = !mine, Dimmed = turn.Skipped,
                Rect = rect, Initials = portrait.Initials, Face = drawn ? portrait.Face : null, Strike = strike.gameObject, LitOutline = lit, Hold = hold,
                NowParts = nowParts.ToArray(),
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
        public void ShowCard(HeroCard card)
        {
            Card.Show(card, FaceOf(card.Hero, HeroFace.Shape.Tall));
            ShowPromptWords(false);
        }

        /// <summary>UI Kit v3 Round 9 (V3-2, OWNER 2026-12-09): the turn prompt's words hide while a hero card is held, so the
        /// card's bottom edge doesn't slice them; the rail itself stays. They come back when the card closes. B99: the
        /// waiting pill is words too, and stuck out from under the card.</summary>
        void ShowPromptWords(bool on)
        {
            foreach (var t in new[] { TurnLine, SkillName, InfoStrip }) if (t != null) t.enabled = on;
            foreach (var b in buttons)
            {
                b.WaitPill.GetComponent<CanvasGroup>().alpha = on ? 1 : 0;
                if (b.Tag != null) b.Tag.GetComponent<CanvasGroup>().alpha = on ? 1 : 0;
            }
        }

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
            ShowPromptWords(true);
            ShowSpot(null);
        }

        // ---- the seed and the end --------------------------------------------------------------------------------

        public void ShowSeed(int seed) => Seed.text = $"Seed {seed}";

        /// <summary>
        /// The result (P2b-06; 02 GDD 17.8): the turn bar clears, nobody is acting (the corner's face and "name's turn" go)
        /// and the buttons are away, then <see cref="ResultPanel"/> slams VICTORY or DEFEAT in and, after about 1.5 s,
        /// shows "Fight took N turns · M of 5 heroes standing" with one Play again button that calls
        /// <paramref name="onPlayAgain"/>. <paramref name="standing"/> counts your heroes on their feet. No tap anywhere else does anything.
        /// <paramref name="leader"/> is the winning team's: they stand big beside the panel if they have the inked drawing.
        /// </summary>
        public void ShowEnd(Outcome outcome, int turns, int standing, int of, Action onPlayAgain,
                            IReadOnlyList<(string icon, int amount)> rewards = null, string leader = null)
        {
            if (outcome == Outcome.Going) throw new ArgumentException("The fight is still going.", nameof(outcome));
            bar.Clear();   // first: a box destroyed while held calls HoldEnded, which walks the list (see ShowFight)
            Clear(BarRow);
            BarTrack.gameObject.SetActive(false);   // B33: no empty track on the result screen
            ShowActing(null);
            if (ButtonsShown) HideButtons();
            // B39: plates, effect icons and the strip go with the field, none over the letters.
            if (Layers != null) foreach (var layer in new[] { Banner, Layers.Icons, Layers.Plates }) layer.gameObject.SetActive(false);
            BottomBand.gameObject.SetActive(false);   // B34: the rail hides, the field runs the full height (no black strip)
            var hero = ResultPanel.HeroPicture(outcome == Outcome.Won, leader);
            if (hero == null) GroupForResult();
            else foreach (var f in figures.Values) { f.Root.gameObject.SetActive(false); f.Ground.gameObject.SetActive(false); }   // the big hero stands for the team
            var faces = Fight?.Players.Select(h => (SmallFace(h.Hero), !h.KnockedOut)).ToList();
            Result.Show(outcome, turns, standing, of, onPlayAgain, hero, faces, rewards);
            Result.transform.SetAsLastSibling();
        }

        /// <summary>Card 70 (UI Kit <i>Result screen</i>): each squad's x is pulled to this share of its width about its own middle, heroes this much bigger.</summary>
        public const float ResultGroup = 0.72f, ResultGrow = 1.10f, ResultSpread = 128;
        /// <summary>B73/B75: every hero's half-width this far from the panel's rim and from the screen's edge.</summary>
        public const float ResultRimClear = 24, ResultEdgeClear = 24;
        /// <summary>A figure's half-width on screen, as a share of its height (the picture is 640/700 H wide; the body fills about 0.6 of it).</summary>
        public const float ResultHalfWidth = 0.36f;

        /// <summary>
        /// Card 70's field on the result: only standing heroes show (the fallen go, B34); each squad is grouped towards its
        /// own middle (0.72 of its width), 1.10x bigger, and pushed 128 px out from the centre (yours left, the rival right),
        /// further if a hero would still touch the panel (≥ 24 px from its rim); if the squad then runs past the screen's
        /// edge it is scaled down about the panel's side until it fits (B75). Feet stay on their rows. Works for any team and
        /// both screen widths, not only the still's. Moves the figures' boxes and ground rings (the plates are already away).
        /// </summary>
        void GroupForResult()
        {
            if (Fight == null) return;
            var half = ((RectTransform)Canvas.transform).rect.width / 2;
            var rim = ResultPanel.PanelWidth / 2 + ResultRimClear;
            foreach (var team in new[] { Fight.Players, Fight.Enemies })
            {
                foreach (var h in team.Where(h => h.KnockedOut && figures.ContainsKey(h)))
                {
                    figures[h].Root.gameObject.SetActive(false);
                    figures[h].Ground.gameObject.SetActive(false);
                }
                var up = team.Where(h => !h.KnockedOut && figures.ContainsKey(h)).Select(h => figures[h]).ToList();
                if (up.Count == 0) continue;
                var sign = up[0].Who.Side == Rules.Side.Player ? -1 : 1;
                var mid = (up.Min(f => f.Rest.x) + up.Max(f => f.Rest.x)) / 2;
                // distances from the centre, outward positive; each hero's inner and outer edge
                var at = up.Select(f => (f, d: sign * (mid + (f.Rest.x - mid) * ResultGroup) + ResultSpread, w: ResultHalfWidth * f.Height * ResultGrow)).ToList();
                var push = Mathf.Max(0, at.Max(a => rim - (a.d - a.w)));
                var outer = at.Max(a => a.d + push + a.w);
                var fit = outer > half - ResultEdgeClear ? (half - ResultEdgeClear - rim) / (outer - rim) : 1f;
                foreach (var (f, d, _) in at)
                {
                    var x = sign * (rim + (d + push - rim) * fit);
                    var grow = ResultGrow * fit;
                    foreach (var part in new[] { f.Root, f.Ground })
                    {
                        // the last actor's step back (a Mover slide) would carry it to its old spot: stop it there
                        if (part.TryGetComponent<Mover>(out var mover)) mover.SnapTo(new Vector2(x, f.Rest.y));
                        else part.anchoredPosition = new Vector2(x, f.Rest.y);
                    }
                    f.Root.localScale = f.Ground.localScale = new Vector3(grow, grow, 1);
                }
            }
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
            if (Card.Dim != null) CoverScreen(Card.Dim.rectTransform, SafeArea.anchorMin, SafeArea.anchorMax);
        }

        /// <summary>
        /// Stretches a full-screen shade that lives inside the safe area out to the whole screen, camera hole included
        /// (bugs B2, B25). The safe area's anchors in the screen are <paramref name="safeMin"/>–<paramref name="safeMax"/>,
        /// so the shade's anchors are the screen's corners measured in the safe area's own 0–1 units. Shades built on
        /// the canvas itself (settings, cut-in) already cover the screen and don't need it.
        /// </summary>
        public static void CoverScreen(RectTransform shade, Vector2 safeMin, Vector2 safeMax)
        {
            var size = safeMax - safeMin;
            if (size.x <= 0 || size.y <= 0) return;
            shade.anchorMin = new Vector2(-safeMin.x / size.x, -safeMin.y / size.y);
            shade.anchorMax = new Vector2((1 - safeMin.x) / size.x, (1 - safeMin.y) / size.y);
            shade.offsetMin = shade.offsetMax = Vector2.zero;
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

        /// <summary>A text filling its parent, in the label font (<see cref="LabelFont"/>, Barlow; D1b). It is already extra bold: never add FontStyle.Bold, Unity's made-up bold smears it (B118).</summary>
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
        /// <summary>A solid ink edge <paramref name="px"/> wide all round (UI Kit B22): two Outline effects, one sideways and
        /// one up-down, so the copies fill all eight directions (one Outline only draws the four diagonals).</summary>
        internal static void InkEdge(Text text, float px)
        {
            var ink = (Color)HeroFigure.EdgeNavy;
            var across = text.gameObject.AddComponent<Outline>();
            across.effectColor = ink; across.effectDistance = new Vector2(px, 0.01f);
            var updown = text.gameObject.AddComponent<Outline>();
            updown.effectColor = ink; updown.effectDistance = new Vector2(0.01f, px);
        }

        internal static Text Lettering(Text text)
        {
            if (CutIn.LetteringFont != null) { text.font = CutIn.LetteringFont; text.fontStyle = FontStyle.Normal; }
            return text;
        }

        static Font font;
        /// <summary>The label font, Barlow Condensed ExtraBold Italic (look pass D1b, 03 Architecture 11.1); set by BattleScreen before Build. Empty = Unity's built-in font.</summary>
        internal static Font LabelFont;
        /// <summary>The sentence font, plain Barlow Medium (B20); set by BattleScreen before Build. Empty = the label font.</summary>
        public static Font SentenceFont;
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

        /// <summary>An inked piece in the middle of its parent at its drawn size times <paramref name="grow"/> (its files are 1.5 times
        /// their size on the 1080 px high screen); null without the kit.</summary>
        internal static Image Inked(string name, Transform parent, string piece, float grow = 1)
        {
            var sprite = Ui(piece);
            if (sprite == null) return null;
            var image = Panel(name, parent, Color.white, sprite);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.sizeDelta = sprite.rect.size / 1.5f * grow;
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

        /// <summary>A white shape drawn by code: <paramref name="inside"/> says how many pixels in from the edge a pixel (from the top left) is.</summary>
        internal static Sprite DrawnShape(string name, int width, int height, Func<float, float, float> inside) =>
            DrawnPicture(name, width, height, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(inside(x, y) + 0.5f)));

        /// <summary>A picture drawn by code, pixel by pixel from the top left.</summary>
        internal static Sprite DrawnPicture(string name, int width, int height, Func<float, float, Color> colour)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name + " (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) pixels[(height - 1 - y) * width + x] = colour(x + 0.5f, y + 0.5f);
            texture.SetPixels32(pixels);
            texture.Apply();
            var made = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            made.hideFlags = HideFlags.DontSave;
            return made;
        }

        static Sprite faceDisc, floorDisc;
        /// <summary>The mask of every face in a round frame (B101). A mask shows each pixel its picture touches at all, so the
        /// small <see cref="Rounded"/>, stretched, let the face out past the ring; this one is fine enough not to.</summary>
        public static Sprite FaceDisc => faceDisc != null ? faceDisc : faceDisc = Oval("Face disc", 256, 256, 1);

        /// <summary>The flat oval under a standing hero (B102), in the floor disc's own shape, its edge fading inside the picture.</summary>
        public static Sprite FloorDisc => floorDisc != null ? floorDisc
            : floorDisc = Oval("Floor disc", 256, Mathf.RoundToInt(256 * HeroFigure.DiscFlat), 2);

        // A white oval filling the picture, its edge fading over the last <soft> pixels.
        static Sprite Oval(string name, int width, int height, float soft)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name + " (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            float a = width / 2f, b = height / 2f;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float dx = x + 0.5f - a, dy = y + 0.5f - b;
                    var d = Mathf.Sqrt(dx * dx / (a * a) + dy * dy / (b * b));                       // 1 on the oval
                    var slope = Mathf.Sqrt(dx * dx / (a * a * a * a) + dy * dy / (b * b * b * b)) / Mathf.Max(d, 1e-4f);
                    var inside = (1 - d) / Mathf.Max(slope, 1e-4f);                                  // pixels in from the edge
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(inside / soft) * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            var made = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            made.hideFlags = HideFlags.DontSave;
            return made;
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
        public static Sprite Diamond
        {
            get
            {
                if (diamond != null) return diamond;
                const int size = 256;   // B101: fine enough that its faint edge pixels stay under the frame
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

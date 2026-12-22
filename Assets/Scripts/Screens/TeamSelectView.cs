using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Team select as a card grid (02 GDD 17.2, OWNER <i>Squad Assembly</i> grill Q1–Q12; 03 Architecture 8.10 P2b-11b): the
    /// second view of the one Battle scene, built by code and drawn over the battle while you pick. It only draws
    /// <see cref="TeamPicker"/> and <see cref="Synergies"/> and sends the picker your taps, drags and drops; every placing rule
    /// lives there. The battle keeps the perspective board; team select has none.
    ///
    /// Three columns (L1, OWNER 2026-12-03). Left: the roster, three across (the eight heroes of heroes.json; class icon,
    /// and a check mark and the square's name once placed). Middle: your ten squares as <b>two rows of five hero cards</b>
    /// (front row on top, F1–F5 above B1–B5) with row tabs. Bottom band: the hint bar and Start fight. Right: the <b>Squad Leader</b> panel, whose face frame is the <b>leader spot</b>
    /// (drop a placed card there, or tap a placed card and then the spot: that hero leads and stays on their square), the
    /// <b>Team synergies</b> rows (they scroll; a tap on one lights its heroes). A card whose hero gets
    /// a bonus ON wears a green "BONUS n" strip (T1, OWNER 2026-11-28).
    ///
    /// Sizes are 17.2's PROPOSAL, judged on screen. Press-and-hold on any card opens the hero card and places nothing.
    /// </summary>
    public sealed class TeamSelectView
    {
        // ---- sizes (1920 x 1080 reference pixels; 17.1, 17.2) ----------------------------------------------------------
        //
        // L1 (02 GDD 17.2, OWNER 2026-12-03 "3 wide, as concept"; D1a, 03 Architecture 11.1): three fixed-size columns and a
        // bottom band inside one 1920 x 1080 frame centred on the screen, so a wider phone (2340, 2400) only adds background
        // at the sides (17.1 Screen shapes). x is measured from the frame's left edge; a column's y from its top (y 178); the
        // bottom band's y from the frame's top.

        public const float Side = 90, Top = 178, FrameWidthPx = 1920, FrameHeightPx = 1080;
        /// <summary>Roster column x 90–562, y 178–786: header 56 ("YOUR HEROES", "n / 5"), cards 144 x 176, 3 across, gap 8.</summary>
        public const float RosterX = 90, RosterWidth = 472, RosterHeight = 890 - Top, RosterHeader = 56;
        /// <summary>Team select fixes B24 (OWNER 2026-12-10): cells 144 x 194 at a 152 x 200 pitch, the first at frame (102, 248).</summary>
        public const float CardWidth = 144, CardHeight = 194, CardGap = 8, CardRowGap = 6, CellX = 12, CellY = 248 - Top - RosterHeader;
        /// <summary>The panels behind the roster and the squares (B40: the passed still), frame px; 85 % opaque.</summary>
        public const float PanelTop = 170, PanelBottom = 890, PanelAlpha = 0.85f;
        /// <summary>The title row (B40): the back button 144 at (90, 24), the title tab 700 x 112 at (262, 40), 84 px words.</summary>
        public const float BackSize = 144, TitleTabX = 262, TitleTabTop = 40, TitleTabWidth = 700, TitleTabHeight = 112;
        public const int TitleSize = 84;
        /// <summary>B24 + B44 pass: the LVL chip 112 x 38 on the ring's foot, "LVL 1" at 32, a 26 px star; class badge 34, check 38.</summary>
        public const float LvlWidth = 112, LvlHeight = 38, LvlStar = 26, RosterBadge = 34, CheckSize = 38;
        /// <summary>Placed square (B31, B36): class badge 34 at (10, 10), leader badge 42 at (56.5, 8), remove 36 at (108, 11) in a 120 touch box.</summary>
        public const float SquareBadge = 34, LeaderBadge = 42, RemoveSize = 36, RemoveTouch = 120;
        /// <summary>B44 / B47: the synergy list's foot strip that holds the scroll cue.</summary>
        public const float ChipPad = 28, InactiveChipExtra = 12, RowFoot = 8, CueStrip = 52, CueSize = 40, FootHintSize = 22;   // B63: a fixed foot strip under a divider: the cue when rows are hidden, else a hint
        /// <summary>The roster ring's tint (the still's (96, 150, 240)).</summary>
        public static readonly Color RingTint = new Color32(96, 150, 240, 255);
        public static readonly Color Muted = new Color32(0xA9, 0xBC, 0xE0, 0xFF), WellWords = new Color32(0xE8, 0xEE, 0xFA, 0xFF),
                                     DimName = new Color32(0xAA, 0xB0, 0xBE, 0xFF), RowWords = new Color32(0xD6, 0xE0, 0xF4, 0xFF);
        /// <summary>Squares column x 578–1394, y 178–890: FRONT ROW tab, cards 230–460, "Closer to the enemy" 468–508, BACK ROW tab, cards 568–798.</summary>
        public const float MiddleX = 578, MiddleWidth = 816, MiddleHeight = 890 - Top;
        public const float SlotWidth = 155, SlotHeight = 230, SlotGap = 10, LabelHeight = 44, TabWidth = 260, FaceHeight = 182, BandHeight = 44;
        public const float FrontLabelTop = 0, FrontTop = 230 - Top, CloserTop = 468 - Top, CloserHeight = 40, BackLabelTop = 516 - Top, BackTop = 568 - Top;
        /// <summary>Bottom band: the hint bar x 90–1250, y 960–1040 (two lines at 32); Start fight x 1270–1830, y 900–1056.</summary>
        public const float HintX = 90, HintTop = 950, HintWidth = 1160, HintHeight = 96, HintLeft = 72, HintRight = 24, HintLift = 5;   // two 32 px lines of the label face with the band's rim clear
        /// <summary>A card's frame, its glow's halo, and how far a lifted card rises. SpotRim: the gold card's rim round the leader's face.</summary>
        public const float FrameWidth = 8, SpotRim = 6, Halo = 10, Lift = 10;
        /// <summary>The roster's old class icon size (ClassBadge's default) and the empty square's "+".</summary>
        public const float ClassIcon = 28, PlusSize = 64;
        /// <summary>T1 (OWNER 2026-11-28): the green "BONUS n" strip across the face's bottom, and the shield under the class icon.</summary>
        public const float Ring = 120, RingRim = 6, RingTop = 4, CrestSize = 160;
        public const float SquareTabWidth = 84, SquareTabHeight = 40;
        public const float PlateTop = 182, PlateBottom = 222, BonusTop = 154, BonusWidth = 120, BonusHeight = 32;
        public static readonly Color PlateGrey = new Color32(0xAA, 0xBA, 0xDE, 0xFF);
        public const float StripWidth = 150, StripHeight = 36, ShieldWidth = 32, ShieldHeight = 38;
        /// <summary>
        /// Right column x 1410–1830: Squad Leader panel y 178–482 (header 48, face frame 160 = the leader spot at y 236, the
        /// skill under it at 32 px, 16 px margins, two lines), TEAM SYNERGIES 486–884 (header 48; the last 44 px fade).
        /// </summary>
        public const float RightX = 1410, RightWidth = 420, RightHeight = 884 - Top;
        public const float LeaderHeight = 512 - Top, PanelHeader = 48, SpotSize = 160, SpotTop = 236 - Top, SkillMargin = 16;
        /// <summary>B24: the leader well keeps 12 px over and 18 px under two 32 px lines, so the panel ends at 512 (the still grows it to fit).</summary>
        public const float SynergyTop = 516 - Top, SynergyHeight = 884 - 516;
        public const float StartX = 1270, StartTop = 900, StartWidth = 560, StartHeight = 156;
        /// <summary>Start fight's words: 64 px; with "Pick n more" at 40 under a grey START FIGHT (stills, departure 6).</summary>
        public const int StartSize = 64;
        public const float GhostWidth = 220, GhostHeight = 64;
        /// <summary>17.1: names, skill text and bonus lines at least 40 px; tags and chips at least 32.</summary>
        public const int LineSize = 40, TagTextSize = 32;
        /// <summary>B24: the invite's line, 40 tall, under the LEADER tag (or under the name, at 48, when there is no tag); 8 px above the well.</summary>
        public const float LeaderHintTop = 98, InviteNoTag = 48;
        /// <summary>A synergy row's tag symbol: a 40 px disc with a 32 px letter (OWNER 2026-11-20, 02 GDD 17.12 question 3).</summary>
        public const float TagSymbol = 40;
        /// <summary>A synergy row: 4 px top and bottom, a 38 px title line, then the words (two 40 px lines make a 142 px row).</summary>
        public const float RowTop = 4, RowLead = 38;
        /// <summary>B59 (OWNER 2026-12-16): the Leader synergy row is the 62 px title row, no rule sentence.</summary>
        public const float LeaderRowHeight = 62;
        /// <summary>The synergy row title (36) as the passed stills; words at 32 (the kit's floor).</summary>
        public const int RowTitleSize = 36;
        const float Pad = 20, RowPad = 10, RowGap = 8, MeasureSlack = 12, StateWidth = 160;

        public static readonly Color OnGreen = new Color32(0x6F, 0xE0, 0x9E, 0xFF);   // ACTIVE words: the green of 17.1, lightened for the dark panel
        static readonly Color LitWhite = new Color(1, 1, 1, 0.6f);

        // ---- what is built ----------------------------------------------------------------------------------------------

        public GameObject Root { get; private set; }
        public bool Visible => Root != null && Root.activeSelf;
        public Text Title { get; private set; }

        /// <summary>One roster card.</summary>
        public sealed class Card
        {
            public string Hero;
            public RectTransform Rect;
            public UnityEngine.UI.Button Button;
            public Image Frame;
            public Text Name, Note;
            public GameObject ClassIcon, Check;
            public CanvasGroup Group;
            public Hold Hold;
            public Drag Drag;
            public Text Level;
            /// <summary>B40: what a placed hero's card darkens (face, ring, class badge, chip, star) and by how much: the still's
            /// colour dim, not a see-through card.</summary>
            public readonly List<(Graphic Part, float By, Color Base)> Dims = new List<(Graphic, float, Color)>();
            public bool Dimmed;
        }

        /// <summary>
        /// One of your ten squares as a card (17.2). The box, its frame, glow, tap, hold and drag are made once; what is on it
        /// (face, name, corners, or the dashed "+") is drawn again at every change, under <see cref="Content"/>.
        /// </summary>
        public sealed class Slot
        {
            public string Square;
            public RectTransform Rect;
            public UnityEngine.UI.Button Button;
            public Hold Hold;
            public Drag Drag;
            public Image Frame, Glow;
            public RectTransform Content;
            // Drawn for a placed hero (null on an empty square):
            public string Hero;
            public Text Name, Count, ClassLetter;
            public Image CountBack;
            public GameObject Crown, Shield;
            public UnityEngine.UI.Button RemoveButton;
            public Image RemoveMark;
            // Drawn on an empty square:
            public Text Plus, EmptyName;
        }

        /// <summary>One synergy row as drawn.</summary>
        public sealed class Row
        {
            public SynergyRow Data;
            public RectTransform Rect;
            public UnityEngine.UI.Button Button;
            public Image Back;
            public Text Title, Words, State;
            public float Top;
        }

        readonly List<Card> cards = new List<Card>();
        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
        readonly List<Row> rows = new List<Row>();
        readonly HashSet<string> lit = new HashSet<string>();

        public IReadOnlyList<Card> Cards => cards;
        /// <summary>Square → its card, all ten, F1–F5 then B1–B5.</summary>
        public IReadOnlyDictionary<string, Slot> Slots => slots;
        public IReadOnlyList<Row> Rows => rows;
        /// <summary>The heroes a tapped synergy row lights (empty when none is tapped).</summary>
        public IReadOnlyCollection<string> Lit => lit;
        /// <summary>The row whose heroes are lit, or -1.</summary>
        public int LitRow { get; private set; } = -1;

        public RectTransform Left { get; private set; }
        public RectTransform Right { get; private set; }
        /// <summary>L1's middle column: the ten squares, their row tabs and "Closer to the enemy".</summary>
        public RectTransform Middle { get; private set; }
        /// <summary>The 1920 x 1080 frame the columns and the bottom band sit in, centred on the screen.</summary>
        public RectTransform Frame { get; private set; }
        /// <summary>The roster header's "n / 5".</summary>
        public Text RosterCount { get; private set; }
        public Text CloserLabel { get; private set; }
        public RectTransform RosterBox { get; private set; }
        public Text FrontLabel { get; private set; }
        public Text BackLabel { get; private set; }
        public Text Hint { get; private set; }
        /// <summary>B40: the back button of the passed still (top-left). UNKNOWN what it opens: there is no screen before team select yet.</summary>
        public UnityEngine.UI.Button BackButton { get; private set; }
        /// <summary>B44: the scroll cue in its own strip at the list's foot, shown while rows are below.</summary>
        public GameObject Cue { get; private set; }
        /// <summary>B63: the foot strip's quiet line when every row fits.</summary>
        public Text FootHint { get; private set; }
        public GameObject FootDivider { get; private set; }
        RectTransform viewport;
        float lastRowEnds;

        public RectTransform LeaderPanel { get; private set; }
        /// <summary>Hero-card fast lane (OWNER 2026-11-20; <see cref="HeroFace"/>): a hero and a shape to the hero's face crop, or null for the letters. Set by BattleScreen.</summary>
        public Func<HeroDef, HeroFace.Shape, Sprite> FaceFor;

        /// <summary>The leader spot: the Squad Leader panel's face frame, a drop target and a tap target (Q7).</summary>
        public RectTransform LeaderSpot { get; private set; }
        public UnityEngine.UI.Button LeaderSpotButton { get; private set; }
        RectTransform spotFace;
        public Text LeaderName { get; private set; }
        public RectTransform LeaderTag { get; private set; }
        public Text LeaderHint { get; private set; }
        public Text LeaderSkill { get; private set; }

        public RectTransform SynergyPanel { get; private set; }
        public ScrollRect Scroll { get; private set; }
        public RectTransform RowsContent { get; private set; }

        public UnityEngine.UI.Button StartButton { get; private set; }
        public Image StartFrame { get; private set; }
        public Text StartText { get; private set; }
        /// <summary>The grey START FIGHT over "Pick n more" while the team is not full (stills, departure 6).</summary>
        public Text StartTitle { get; private set; }
        /// <summary>The box that follows the finger during a drag (the hero's short name).</summary>
        public RectTransform Ghost { get; private set; }
        Text ghostText;
        Transform cardRoot;

        // ---- what it draws, and who hears about it --------------------------------------------------------------------------

        public TeamPicker Picker { get; private set; }
        GameData data;

        /// <summary>Start fight was tapped with five placed.</summary>
        public Action StartTapped;
        /// <summary>A finger has been held 0.4 s on a roster card or a placed card: open their card.</summary>
        public Action<string> HeroHeld;
        /// <summary>The finger lifted after a hold.</summary>
        public Action HoldEnded;

        /// <summary>For the sounds: a hero landed on a square; any other tap that did something.</summary>
        public Action Placed, Tapped;

        /// <summary>The hero being dragged, or null.</summary>
        public string Dragging { get; private set; }

        // ---- building -------------------------------------------------------------------------------------------------------

        /// <summary>Builds the view's boxes under <paramref name="safeArea"/>, hidden, just under the hero card (so a hold's card shows over it).</summary>
        public void Build(RectTransform safeArea, Transform card)
        {
            var root = BattleView.NewRect("Team select", safeArea);
            root.Inset(0);
            Root = root.gameObject;
            var back = Root.AddComponent<Image>();
            back.color = Color.clear;   // D2 (03 Architecture 11.2): the painted team background shows through; still catches taps
            back.raycastTarget = true;   // nothing of the battle under it takes a tap
            var backButton = Root.AddComponent<UnityEngine.UI.Button>();   // a tap on bare ground clears a lit row ("until you tap elsewhere")
            backButton.targetGraphic = back;
            backButton.transition = Selectable.Transition.None;
            backButton.onClick.AddListener(TapElsewhere);
            cardRoot = card;
            if (card != null) root.SetSiblingIndex(card.GetSiblingIndex());

            Frame = BattleView.NewRect("Frame", root);
            Frame.anchorMin = Frame.anchorMax = Frame.pivot = new Vector2(0.5f, 0.5f);
            Frame.sizeDelta = new Vector2(FrameWidthPx, FrameHeightPx);
            // B40 (the OWNER-passed square-kit still): back button, the title on its tab, panels behind roster and squares.
            var backRect = Box("Back", Frame, Side, 24, BackSize, BackSize);
            var backImage = backRect.gameObject.AddComponent<Image>();
            backImage.color = Color.clear;
            BackButton = MakeButton(backRect.gameObject, backImage);
            BattleView.Kit("Button", backRect, "btn_square", 10, BattleView.Grey);
            if (BattleView.Ui("back") != null) BattleView.Panel("Icon", backRect, Color.white, BattleView.Ui("back")).rectTransform.Inset(28);
            backRect.gameObject.AddComponent<PressShrink>();
            var titleTab = Box("Title tab", Frame, TitleTabX, TitleTabTop, TitleTabWidth, TitleTabHeight);
            BattleView.Kit("Tab", titleTab, "header_tab", 8, BattleView.Body);
            Title = Heading(BattleView.Label("Title", titleTab, "PICK YOUR FIVE", TitleSize, Color.white, TextAnchor.MiddleLeft), 4);
            Title.rectTransform.offsetMin = new Vector2(38, 0);
            foreach (var (name, x, w, piece) in new[] { ("Roster panel", RosterX - 8, RosterWidth + 16, "panel_header"), ("Squares panel", MiddleX, MiddleWidth, "panel") })
            {
                var panel = BattleView.Kit(name, Box(name, Frame, x, PanelTop, w, PanelBottom - PanelTop), piece, 8, BattleView.Body);
                panel.color = new Color(panel.color.r, panel.color.g, panel.color.b, PanelAlpha);
                panel.raycastTarget = false;
            }
            Left = Box("Left column", Frame, RosterX, Top, RosterWidth, RosterHeight);
            Middle = Box("Middle column", Frame, MiddleX, Top, MiddleWidth, MiddleHeight);
            Right = Box("Right column", Frame, RightX, Top, RightWidth, RightHeight);
            var rosterHeader = Heading(BattleView.Label("Header", Box("Roster header", Left, 0, 0, RosterWidth, RosterHeader),
                                                "YOUR HEROES", LineSize, Color.white, TextAnchor.MiddleLeft), 3);
            rosterHeader.rectTransform.offsetMin = new Vector2(14, 0);
            // B24: "n / 5" right-aligned at the panel's right - 22, at least 40 px clear of YOUR HEROES.
            RosterCount = BattleView.Label("Count", rosterHeader.rectTransform.parent, "", LineSize, Color.white, TextAnchor.MiddleRight);
            RosterCount.rectTransform.offsetMax = new Vector2(-(RosterX + RosterWidth - (PanelRight - 22)), 0);
            BattleView.InkEdge(RosterCount, 2);
            RosterBox = Box("Roster", Left, 0, RosterHeader, RosterWidth, RosterHeight - RosterHeader);
            BuildGrid();
            BuildLeaderPanel();
            BuildSynergies();
            BuildStart();

            Ghost = BattleView.NewRect("Dragged hero", root);
            Ghost.anchorMin = Ghost.anchorMax = new Vector2(0.5f, 0.5f);
            Ghost.sizeDelta = new Vector2(GhostWidth, GhostHeight);
            var ghostFrame = BattleView.Panel("Frame", Ghost, BattleView.Gold);
            BattleView.Panel("Inside", ghostFrame.rectTransform, BattleView.Body).rectTransform.Inset(4);
            ghostText = BattleView.Label("Name", Ghost, "", TagTextSize, Color.white, TextAnchor.MiddleCenter);
            Ghost.gameObject.SetActive(false);

            Root.SetActive(false);
        }

        /// <summary>B116: the label face's capitals sit 2 px low in their line at 32–36 px; a word centred in a snug box goes up by that.</summary>
        const float CapsLift = 2;
        static void Raise(Text text, float up) => text.rectTransform.anchoredPosition += new Vector2(0, up);

        // A fixed-size box at (x, y) down from its parent's top-left corner.
        static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = BattleView.NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        /// <summary>The roster's panel right edge (frame px): the count keeps 22 px from it.</summary>
        public const float PanelRight = RosterX + RosterWidth + 8;

        /// <summary>B40: a kit title: Bangers, the white-to-blue fill top to bottom, an ink edge and a soft drop shadow (the kit's title role).</summary>
        internal static Text Heading(Text text, float edge)
        {
            BattleView.Lettering(text);
            text.color = Color.white;
            text.gameObject.AddComponent<TitleFill>();
            BattleView.InkEdge(text, edge);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0.01f, 0.05f, 0.6f);
            shadow.effectDistance = new Vector2(0, -4);
            return text;
        }

        static UnityEngine.UI.Button MakeButton(GameObject on, Image target)
        {
            var button = on.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            return button;
        }

        void BuildGrid()
        {
            // L1 change 4: FRONT ROW, "Closer to the enemy" between the rows, BACK ROW; row tabs 260 x 44 with 40 px words and
            // the line on a dark strip at 32 px (stills, departures 2, 3). The tab picture comes with D1d.
            FrontLabel = Tab("Front row", FrontLabelTop, "FRONT ROW");
            BackLabel = Tab("Back row", BackLabelTop, "BACK ROW");
            var strip = Box("Closer strip", Middle, (MiddleWidth - 420) / 2, CloserTop - 2, 420, 44);
            var stripBack = BattleView.Kit("Strip", strip, "label_plate", 0, BattleView.Body);   // D1d: the label plate
            if (BattleView.Ui("label_plate") == null) { stripBack.sprite = BattleView.Rounded; stripBack.type = Image.Type.Sliced; }
            CloserLabel = BattleView.Label("Closer", strip, "CLOSER TO THE ENEMY", TagTextSize, Muted, TextAnchor.MiddleCenter);   // B40: the still's muted caps

            foreach (var square in Rules.Board.Squares)
            {
                var front = Rules.Board.IsFront(square);
                var index = Rules.Board.Squares.ToList().IndexOf(square) % 5;
                var rect = Box(square, Middle, index * (SlotWidth + SlotGap), front ? FrontTop : BackTop, SlotWidth, SlotHeight);

                var glow = BattleView.Panel("Glow", rect, LitWhite, BattleView.Rounded);
                glow.type = Image.Type.Sliced;
                glow.rectTransform.Inset(-Halo);
                var frame = CardFrame(rect);
                var button = MakeButton(rect.gameObject, rect.GetComponent<Image>());
                var content = BattleView.NewRect("Content", rect);
                content.Inset(0);
                var hold = rect.gameObject.AddComponent<Hold>();
                var drag = rect.gameObject.AddComponent<Drag>();

                var slot = new Slot { Square = square, Rect = rect, Button = button, Hold = hold, Drag = drag, Frame = frame, Glow = glow, Content = content };
                hold.Started = () =>
                {
                    var hero = Picker?.HeroAt(square);
                    if (hero != null) HeroHeld?.Invoke(hero);
                };
                hold.Ended = () => HoldEnded?.Invoke();
                drag.Began = screen =>
                {
                    var hero = Picker?.HeroAt(square);
                    return hero != null && BeginDrag(hero, screen);
                };
                drag.Moved = MoveGhost;
                drag.Ended = DropAt;
                button.onClick.AddListener(() =>
                {
                    var held = hold.ConsumeClick();
                    var dragged = drag.ConsumeClick();
                    if (!held && !dragged) TapSlot(square);
                });
                slots[square] = slot;
            }

            // B40: the hint on the kit band with the info mark; the words in the label face (Barlow ExtraBold Italic, the
            // owner's "italic display face"), 72 px in from the band's left and 24 from its right, so no word nears an edge.
            var hintBar = Box("Hint bar", Frame, HintX, HintTop, HintWidth, HintHeight);
            BattleView.Kit("Band", hintBar, "band", 0, BattleView.Track).raycastTarget = false;
            if (BattleView.Ui("info") != null)
            {
                var info = Box("Info", hintBar, 14, (HintHeight - 40) / 2, 40, 40);
                BattleView.Panel("Icon", info, Color.white, BattleView.Ui("info")).preserveAspect = true;
            }
            Hint = BattleView.Label("Hint", hintBar, "", TagTextSize, Color.white, TextAnchor.MiddleLeft);   // white (D1b contrast)
            Hint.rectTransform.offsetMin = new Vector2(HintLeft, 0);
            Hint.rectTransform.offsetMax = new Vector2(-HintRight, 0);
            Hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            Hint.lineSpacing = 0.9f;
            Raise(Hint, HintLift);   // B117: the second line's tails clear of the rim
        }

        Text Tab(string name, float y, string words)
        {
            var tab = Box(name + " tab", Middle, 0, y, TabWidth, LabelHeight);
            var back = BattleView.Kit("Back", tab, "header_tab", 8, BattleView.Body);   // D1d: the slanted header tab
            if (BattleView.Ui("header_tab") == null) { back.sprite = BattleView.Rounded; back.type = Image.Type.Sliced; }
            return Heading(BattleView.Label(name, tab, words, LineSize, Color.white, TextAnchor.MiddleCenter), 3);
        }

        void BuildLeaderPanel()
        {
            LeaderPanel = Box("Squad leader", Right, 0, 0, RightWidth, LeaderHeight);
            if (BattleView.Ui("panel_header") != null) BattleView.Kit("Panel", LeaderPanel, "panel_header", 8, BattleView.Body);   // D1d: the headed panel
            else { BattleView.Panel("Edge", LeaderPanel, BattleView.Grey); BattleView.Panel("Body", LeaderPanel, BattleView.Body).rectTransform.Inset(4); }
            var header = Heading(BattleView.Label("Header", LeaderPanel, "SQUAD LEADER", LineSize, Color.white, TextAnchor.MiddleLeft), 3);
            header.rectTransform.Band(4, PanelHeader, left: 60, right: Pad);
            if (BattleView.Ui("crown") != null)   // the still: a gold crown before the words
                BattleView.Panel("Crown", Box("Crown", LeaderPanel, Pad, 8, 36, 36), Color.white, BattleView.Ui("crown")).preserveAspect = true;

            LeaderSpot = Box("Leader spot", LeaderPanel, SkillMargin, SpotTop, SpotSize, SpotSize);
            var spotFrame = LeaderSpot.gameObject.AddComponent<Image>();
            spotFrame.color = BattleView.Gold;
            if (BattleView.Ui("card_gold") != null)
                spotFrame.color = Color.clear;   // takes the tap; the gold card is drawn over the face (B119)
            LeaderSpotButton = MakeButton(LeaderSpot.gameObject, spotFrame);
            LeaderSpotButton.onClick.AddListener(TapLeaderSpot);
            spotFace = BattleView.NewRect("Face", LeaderSpot);
            spotFace.Inset(SpotRim);
            if (BattleView.Ui("card_gold") != null) BattleView.Kit("Card", LeaderSpot, "card_gold", 8, BattleView.Gold);   // B119: over the face, so its cut corners trim the picture's square ones

            // L1 is 420 wide: the name, then the LEADER tag under it, beside the face (no room for both on one line).
            const float textX = SkillMargin + SpotSize + SkillMargin;
            LeaderName = BattleView.Label("Name", LeaderPanel, "", LineSize, Color.white, TextAnchor.MiddleLeft);
            LeaderName.rectTransform.Band(SpotTop - 4, SpotTop + 44, left: textX, right: SkillMargin);

            LeaderTag = Box("LEADER tag", LeaderPanel, textX, SpotTop + 46, 150, 44);   // B40: the still's slanted gold tag
            var tagBack = BattleView.Kit("Back", LeaderTag, "tag_slant", 0, BattleView.Gold);
            tagBack.color = BattleView.Gold;   // tag_slant is a tint piece
            if (BattleView.Ui("tag_slant") == null) { tagBack.sprite = BattleView.Rounded; tagBack.type = Image.Type.Sliced; }
            var tagText = BattleView.Lettering(BattleView.Label("Text", LeaderTag, "LEADER", TagTextSize, BattleView.Body, TextAnchor.MiddleCenter));

            // B24: the invite in the muted label colour (the kit has no yellow words), one line under the tag (or the name).
            LeaderHint = BattleView.Label("Drag here", LeaderPanel, InviteWords, TagTextSize, Muted, TextAnchor.MiddleLeft);

            // Under the face at 32 px, 16 px margins, two lines (stills, departure 1; D1a in 03 Architecture 11.1).
            if (BattleView.Ui("well") != null)   // D1d: the leader skill sits in a sunk well
                BattleView.Kit("Well", LeaderPanel, "well", 0, BattleView.Body).rectTransform.Band(SpotTop + SpotSize - 2, LeaderHeight + 2, left: SkillMargin - 6, right: SkillMargin - 6);   // the text sits inside it
            LeaderSkill = BattleView.Label("Leader skill", LeaderPanel, "", TagTextSize, WellWords, TextAnchor.MiddleLeft);   // centred in its well (owner, D1d look)
            LeaderSkill.horizontalOverflow = HorizontalWrapMode.Wrap;
            LeaderSkill.verticalOverflow = VerticalWrapMode.Truncate;
            LeaderSkill.resizeTextMinSize = TagTextSize;
            LeaderSkill.resizeTextMaxSize = TagTextSize;
            // B24: 20 px from the well's sides, 12 from its top, 18 from its bottom.
            LeaderSkill.rectTransform.Band(SpotTop + SpotSize - 2 + 12, LeaderHeight + 2 - 18, left: SkillMargin - 6 + 20, right: SkillMargin - 6 + 20);
        }

        void BuildSynergies()
        {
            SynergyPanel = Box("Team synergies", Right, 0, SynergyTop, RightWidth, SynergyHeight);
            if (BattleView.Ui("panel_header") != null) BattleView.Kit("Panel", SynergyPanel, "panel_header", 8, BattleView.Body);   // D1d: the headed panel
            else { BattleView.Panel("Edge", SynergyPanel, BattleView.Grey); BattleView.Panel("Body", SynergyPanel, BattleView.Body).rectTransform.Inset(4); }
            var header = Heading(BattleView.Label("Header", SynergyPanel, "TEAM SYNERGIES", LineSize, Color.white, TextAnchor.MiddleLeft), 3);
            header.rectTransform.Band(4, PanelHeader, left: Pad, right: Pad);

            // B44 (OWNER 2026-12-10): rows are seen whole; the scroll cue sits alone in a 52 px strip at the list's foot, on a
            // graphite disc. The viewport's bottom is set per redraw (B47: it ends at the last whole line that fits).
            // B122: the finger is taken over the whole list area, the gap under the last row and the foot strip too.
            var list = BattleView.NewRect("List", SynergyPanel);
            list.Band(PanelHeader + 8, SynergyHeight - 8, left: 8, right: 8);   // rows from y 530, as 17.2 says
            list.gameObject.AddComponent<Image>().color = Color.clear;
            viewport = BattleView.NewRect("Viewport", list);
            viewport.Inset(0);
            viewport.gameObject.AddComponent<RectMask2D>();

            var cue = Box("Scroll cue", SynergyPanel, (RightWidth - CueSize) / 2, SynergyHeight - 8 - CueStrip + (CueStrip - CueSize) / 2, CueSize, CueSize);
            // B63: the still's cue, a full 40 px graphite disc with a white chevron (the kit's disc art draws much smaller than its box).
            var disc = BattleView.Panel("Disc", cue, new Color32(0x3A, 0x40, 0x50, 0xFF), BattleView.Rounded);
            disc.raycastTarget = false;
            if (BattleView.Ui("back") != null)
            {
                var arrow = BattleView.Panel("Arrow", cue, Color.white, BattleView.Ui("back"));   // the back arrow turned to point down
                arrow.raycastTarget = false;
                arrow.rectTransform.Inset(4);   // the back sprite has its own margin
                arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            Cue = cue.gameObject;

            // B63 (OWNER 2026-12-16): the strip's top edge is a 1 px divider in the panel's edge colour, inset 16 px.
            var divider = BattleView.Panel("Foot divider", SynergyPanel, BattleView.Grey).rectTransform;
            divider.Band(SynergyHeight - 8 - CueStrip, SynergyHeight - 8 - CueStrip + 1, left: 16, right: 16);
            divider.GetComponent<Image>().raycastTarget = false;
            FootDivider = divider.gameObject;
            FootHint = BattleView.Label("Foot hint", SynergyPanel, FootHintWords, (int)FootHintSize, Muted, TextAnchor.MiddleCenter);
            FootHint.rectTransform.Band(SynergyHeight - 8 - CueStrip, SynergyHeight - 8, left: Pad, right: Pad);

            RowsContent = BattleView.NewRect("Rows", viewport);
            RowsContent.anchorMin = RowsContent.anchorMax = new Vector2(0.5f, 1);
            RowsContent.pivot = new Vector2(0.5f, 1);
            RowsContent.sizeDelta = new Vector2(RowWidth, 0);

            Scroll = list.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = viewport;
            Scroll.content = RowsContent;
            Scroll.horizontal = false;
            Scroll.vertical = true;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 40;
            Scroll.onValueChanged.AddListener(_ => ShowCue());
        }

        /// <summary>A row's width: the panel less its frame and padding.</summary>
        public const float RowWidth = RightWidth - 16;
        /// <summary>How tall the visible part of the rows is.</summary>
        public const float ViewportHeight = SynergyHeight - 16 - PanelHeader - CueStrip;   // B63: the foot strip is always kept

        void BuildStart()
        {
            var rect = Box("Start fight", Frame, StartX, StartTop, StartWidth, StartHeight);
            StartFrame = rect.gameObject.AddComponent<Image>();
            StartButton = MakeButton(rect.gameObject, StartFrame);
            StartButton.onClick.AddListener(TapStart);
            if (BattleView.Ui("btn_main") != null)
            {
                // D1d: one Button with Sprite Swap: btn_main normal, btn_main_off disabled (Strike Force's M3PrimaryButton way).
                BattleView.SetKit(StartFrame, "btn_main");
                StartButton.transition = Selectable.Transition.SpriteSwap;
                StartButton.spriteState = new SpriteState { disabledSprite = BattleView.Ui("btn_main_off") };
                rect.gameObject.AddComponent<PressShrink>();
            }
            else BattleView.Panel("Face", rect, BattleView.Body).rectTransform.Inset(6);
            StartTitle = BattleView.Label("Title", rect, "Start fight", StartSize, BattleView.MissGrey, TextAnchor.MiddleCenter);
            Heading(StartTitle, 2);   // only shows while the button is off: the still's pale blue shade and ink edge
            StartTitle.rectTransform.Band(17, 97, 6, 6);
            StartText = BattleView.Label("Label", rect, "", StartSize, Color.white, TextAnchor.MiddleCenter);
            BattleView.Lettering(StartText);
            BattleView.InkEdge(StartText, 2);   // round "Pick n more"; off on the gold button (Refresh)
        }

        // ---- showing ------------------------------------------------------------------------------------------------

        /// <summary>The leader panel's sentence: the hero's <c>leader_short</c> if the data has one, else the generated one (02 GDD 8).</summary>
        public static string LeaderPanelSentence(HeroDef def) =>
            string.IsNullOrWhiteSpace(def.LeaderShort) ? SkillText.LeaderSentence(def.Leader) : def.LeaderShort;


        /// <summary>
        /// Shows team select for this picker (kept by BattleScreen, so Quit fight and Play again come back with the same five on
        /// the same squares and the same leader). The roster is made once, from the data.
        /// </summary>
        public void Show(TeamPicker picker, GameData data)
        {
            if (picker == null) throw new ArgumentNullException(nameof(picker));
            if (this.data != data || cards.Count == 0)
            {
                this.data = data;
                BuildRoster(picker.Roster);
            }
            Picker = picker;
            lit.Clear();
            LitRow = -1;
            Root.SetActive(true);
            Root.transform.SetAsLastSibling();
            if (cardRoot != null) cardRoot.SetAsLastSibling();   // the hold's card stays over team select
            Redraw();
            Scroll.verticalNormalizedPosition = 1;
            RowsContent.anchoredPosition = Vector2.zero;
        }

        public void Hide()
        {
            Dragging = null;
            if (Ghost != null) Ghost.gameObject.SetActive(false);
            if (Root != null) Root.SetActive(false);
        }

        void BuildRoster(IReadOnlyList<string> roster)
        {
            cards.Clear();
            BattleView.Clear(RosterBox);
            for (int i = 0; i < roster.Count; i++)
            {
                var id = roster[i];
                var hero = data.Heroes[id];
                var rect = Box(hero.Name, RosterBox, CellX + (i % 3) * (CardWidth + CardGap), CellY + (i / 3) * (CardHeight + CardRowGap), CardWidth, CardHeight);
                // L2 look (owner, 2026-12-04) with the team select fixes (B24, OWNER 2026-12-10): a round portrait in a 120 px
                // ring; class badge on its left shoulder, the check on its right; the LVL chip on the ring's foot; the name in
                // Bangers and the class word under it, both 32. The touch area is the whole 144 x 194 cell.
                var frame = rect.gameObject.AddComponent<Image>();
                frame.color = Color.clear;
                var button = MakeButton(rect.gameObject, frame);
                rect.gameObject.AddComponent<PressShrink>();   // Q2
                var group = rect.gameObject.AddComponent<CanvasGroup>();
                var dims = new List<(Graphic, float)>();

                var halo = Box("Halo", rect, (CardWidth - Ring) / 2 - 4, RingTop + 1, Ring + 8, Ring + 8);   // g2: a soft shadow lifts the ring off the panel
                BattleView.Panel("Shadow", halo, new Color(0.02f, 0.03f, 0.09f, 0.43f), BattleView.Rounded);
                var faceArea = Box("Face", rect, (CardWidth - Ring) / 2 + RingRim, RingTop + RingRim, Ring - 2 * RingRim, Ring - 2 * RingRim);
                faceArea.gameObject.AddComponent<RectMask2D>();   // the inset rule (D1c): never past the ring
                var circle = BattleView.Panel("Circle", faceArea, Color.white, BattleView.FaceDisc);   // B101: its edge under the middle of the ring's line
                circle.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                circle.color = BattleView.Body;
                var portrait = FaceFor?.Invoke(hero, HeroFace.Shape.Square);
                if (portrait != null) dims.Add((BattleView.Panel("Picture", circle.rectTransform, Color.white, portrait), 0.5f));
                var ring = Box("Ring", rect, (CardWidth - Ring) / 2, RingTop, Ring, Ring);
                var ringImage = BattleView.Kit("Ring", ring, "frame_round", 0, BattleView.Blue);

                // B24 + B44 pass: the LVL chip centred on the ring's foot (top at ring bottom - 29), "LVL 1" 32 px, the star at its right.
                var level = Box("Level", rect, (CardWidth - LvlWidth) / 2, RingTop + Ring - LvlHeight / 2 - 10, LvlWidth, LvlHeight);
                var chip = BattleView.Kit("Back", level, "ts_lvl", 3, BattleView.Body);
                dims.Add((chip, 0.7f));
                var levelText = BattleView.Label("Text", level, LevelWords, TagTextSize, Color.white, TextAnchor.MiddleLeft);
                levelText.rectTransform.offsetMin = new Vector2(10, 0);
                for (int s = 0; s < Stars; s++)
                {
                    var starSprite = BattleView.Ui("ts_star");
                    var star = BattleView.Panel("Star", level, starSprite != null ? Color.white : BattleView.Gold, starSprite ?? BattleView.Spiked);
                    var sr = star.rectTransform;
                    sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1, 0.5f);
                    sr.sizeDelta = new Vector2(LvlStar, LvlStar);
                    sr.anchoredPosition = new Vector2(-8 - s * (LvlStar + 2), 0);
                    dims.Add((star, 0.6f));
                }

                var classIcon = ClassBadge(rect, hero, 4, 2, BattleView.Blue, RosterBadge);
                foreach (var g in classIcon.GetComponentsInChildren<Graphic>()) dims.Add((g, 0.5f));
                var check = CheckMark(rect);

                var name = BattleView.Lettering(BattleView.Label("Name", rect, hero.ShortName.ToUpperInvariant(), 32, Color.white, TextAnchor.MiddleCenter));
                name.rectTransform.Band(138, 170, left: -4, right: -4);
                if (name.preferredWidth > CardWidth + 4) name.fontSize = 28;
                BattleView.InkEdge(name, 2);
                // B46 (OWNER 2026-12-10): the class word at the 32 px floor (was 26).
                var note = BattleView.Label("Note", rect, "", TagTextSize, RowWords, TextAnchor.MiddleCenter);
                note.rectTransform.Band(162, CardHeight, left: -4, right: -4);
                BattleView.InkEdge(note, 2);

                var hold = rect.gameObject.AddComponent<Hold>();
                hold.Started = () => HeroHeld?.Invoke(id);
                hold.Ended = () => HoldEnded?.Invoke();
                var drag = rect.gameObject.AddComponent<Drag>();
                drag.Began = screen => !Picker.IsPlaced(id) && BeginDrag(id, screen);   // a placed hero's card does nothing (R48 a)
                drag.Moved = MoveGhost;
                drag.Ended = DropAt;
                button.onClick.AddListener(() =>
                {
                    var held = hold.ConsumeClick();
                    var dragged = drag.ConsumeClick();
                    if (!held && !dragged) TapRoster(id);
                });

                cards.Add(new Card
                {
                    Hero = id, Rect = rect, Button = button, Frame = ringImage,   // the ring takes the held / placed tint
                     Name = name, Note = note, ClassIcon = classIcon.gameObject,
                    Check = check, Group = group, Hold = hold, Drag = drag, Level = levelText,
                });
                cards[cards.Count - 1].Dims.AddRange(dims.Select(d => (d.Item1, d.Item2, d.Item1.color)));
            }
        }

        // The class icon: a 28 px round badge with the class's letter (the placeholder the old name tag had), its top-left
        // corner at (x, y) in the parent.
        static RectTransform ClassBadge(RectTransform parent, HeroDef hero, float x, float y, Color colour, float size = ClassIcon)
        {
            var kit = BattleView.Ui("badge_square") != null;
            var badge = BattleView.Panel("Class icon", parent, colour, kit ? BattleView.Ui("badge_square") : BattleView.Rounded).rectTransform;
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0, 1);
            badge.sizeDelta = new Vector2(size, size);
            badge.anchoredPosition = new Vector2(x, -y);
            var icon = kit && hero.Class != null ? BattleView.Ui("class_" + hero.Class.ToLowerInvariant()) : null;
            if (icon != null) { BattleView.Panel("Icon", badge, Color.white, icon).rectTransform.Inset(3); return badge; }   // D1d: badge + class icon
            var letter = string.IsNullOrEmpty(hero.Class) ? "?" : hero.Class.Substring(0, 1).ToUpperInvariant();
            BattleView.Label("Letter", badge, letter, 20, Color.white, TextAnchor.MiddleCenter);
            return badge;
        }

        // The check mark on a placed hero's roster card, top-right: a green disc with a tick drawn from two bars (the built-in
        // font has no tick sign).
        static GameObject CheckMark(RectTransform parent)
        {
            var kitCheck = BattleView.Ui("check");
            if (kitCheck != null)
            {
                // B24: the kit's green tick, 38 px at the cell's top-right (x - 4, y + 2), as the passed still.
                var tick = BattleView.Panel("Check", parent, Color.white, kitCheck);
                tick.preserveAspect = true;
                var tr = tick.rectTransform;
                tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(1, 1);
                tr.sizeDelta = new Vector2(CheckSize, CheckSize);
                tr.anchoredPosition = new Vector2(-4, -2);
                tick.gameObject.SetActive(false);
                return tick.gameObject;
            }
            var disc = BattleView.Panel("Check", parent, BattleView.Green, BattleView.Rounded).rectTransform;
            disc.anchorMin = disc.anchorMax = disc.pivot = new Vector2(1, 1);
            disc.sizeDelta = new Vector2(36, 36);
            disc.anchoredPosition = new Vector2(-8, -8);
            void Bar(string name, Vector2 at, float length, float angle)
            {
                var bar = BattleView.Panel(name, disc, Color.white).rectTransform;
                bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.5f);
                bar.sizeDelta = new Vector2(length, 5);
                bar.anchoredPosition = at;
                bar.localRotation = Quaternion.Euler(0, 0, angle);
            }
            Bar("Short", new Vector2(-6, -2), 12, -45);
            Bar("Long", new Vector2(4, 1), 20, 50);
            disc.gameObject.SetActive(false);
            return disc.gameObject;
        }

        /// <summary>
        /// <b>The one place team select draws a hero's face</b> (a slot card and the Squad Leader panel's spot): today the
        /// placeholder of 17.2, a side-coloured panel with the hero's initials as the turn bar shows them; where the hero has
        /// drawn art (<paramref name="picture"/>, the full-width Roster crop of <see cref="HeroFace"/>, B66) the picture fills the panel instead of the letters
        /// (hero-card fast lane, OWNER 2026-11-20).
        /// </summary>
        public static Image Face(RectTransform parent, HeroDef hero, int letterSize, Sprite picture = null)
        {
            var face = BattleView.Panel("Face", parent, BattleView.Blue);
            if (picture != null)
            {
                // B70/B72 (UI Kit *Team-select squares*): a graded backing, steel-blue light behind the head to navy, with
                // a 14 px inner shade along the frame; the flat blue only without the kit.
                if (BattleView.Ui(GradedBacking) != null)
                {
                    BattleView.SetKit(face, GradedBacking);
                    face.pixelsPerUnitMultiplier = BackingBorderPpu;
                }
                face.gameObject.AddComponent<RectMask2D>(); // the inset rule (D1c): the picture never shows past its frame
                // B4 (UI Kit *Team-select square*): scale to cover, aspect kept, top aligned: the sprite is cut to the window's shape.
                var size = face.rectTransform.rect.size;
                BattleView.Panel("Picture", face.rectTransform, Color.white, size.x > 0 && size.y > 0 ? CoverCrop(picture, size.x / size.y) : picture);
                return face;
            }
            BattleView.Label("Initials", face.rectTransform, BattleView.Initials(hero.Name), letterSize, Color.white, TextAnchor.MiddleCenter);
            return face;
        }

        /// <summary>B70/B72: the graded portrait backing's kit name; its 16 px slice border drawn 14 px wide.</summary>
        public const string GradedBacking = "backing_graded", GradedRing = "ring_graded";
        /// <summary>B101: frame_round has a shadow round its line and ring_graded has none, so the held card's is drawn this much
        /// bigger on every side: both lines then cover the face's edge, <see cref="RingRim"/> in.</summary>
        public const float HeldRingGrow = Ring * (156f / 144f - 1) / 2;
        public const float BackingBorderPpu = 16 * 0.5f / 14;

        static readonly Dictionary<(Sprite, int), Sprite> covers = new Dictionary<(Sprite, int), Sprite>();

        /// <summary>B4: the part of <paramref name="picture"/> with the window's aspect, as big as fits, centred sideways and kept
        /// at the top (so the eyes stay in view); drawn into the window it covers it without stretching.</summary>
        public static Sprite CoverCrop(Sprite picture, float aspect)
        {
            var r = picture.rect;
            if (Mathf.Abs(r.width / r.height - aspect) < 0.01f) return picture;
            var key = (picture, Mathf.RoundToInt(aspect * 1000));
            if (covers.TryGetValue(key, out var made) && made != null) return made;
            var crop = r.width / r.height > aspect
                ? new Rect(r.x + (r.width - r.height * aspect) / 2, r.y, r.height * aspect, r.height)   // too wide: trim both sides
                : new Rect(r.x, r.yMax - r.width / aspect, r.width, r.width / aspect);                  // too tall: keep the top
            made = Sprite.Create(picture.texture, crop, new Vector2(0.5f, 0.5f), picture.pixelsPerUnit, 0, SpriteMeshType.FullRect);   // FullRect: no trimming, the crop stays the crop
            made.name = picture.name;
            made.hideFlags = HideFlags.DontSave;
            return covers[key] = made;
        }

        /// <summary>Draws everything again from the picker: roster, the ten cards, the leader panel, the rows, the hint and Start fight.</summary>
        public void Redraw()
        {
            if (Picker == null) return;
            foreach (var card in cards)
            {
                var square = Picker.SquareOf(card.Hero);
                var held = Picker.Held == card.Hero;
                // B40: a placed hero's card darkens as the passed still does (face, ring, class badge, chip and star by
                // colour; the name, class word and LVL grey), not see-through; the green check says where it went.
                var dim = square != null && !held;
                card.Dimmed = dim;
                // B74: the graded ring (light top, navy foot, dark rim) untinted, darkened when placed; held, the gold ring.
                var graded = !held && BattleView.Ui(GradedRing) != null;
                if (BattleView.Ui("frame_round") != null)
                {
                    card.Frame.sprite = BattleView.Ui(graded ? GradedRing : "frame_round");
                    card.Frame.rectTransform.Inset(graded ? 0 : -HeldRingGrow);
                }
                card.Frame.color = held ? BattleView.Gold
                    : graded ? (dim ? new Color(0.6f, 0.6f, 0.6f, 1) : Color.white)
                    : BattleView.Ui("frame_round") != null ? (dim ? RingTint * 0.6f + new Color(0, 0, 0, 0.4f) : RingTint) : dim ? BattleView.Grey : BattleView.LightBlue;
                CardLook(card.Frame, held);
                foreach (var (part, by, colour) in card.Dims)
                    part.color = dim ? new Color(colour.r * by, colour.g * by, colour.b * by, colour.a) : colour;
                card.Note.text = data.Classes[data.Heroes[card.Hero].Class].Name;   // the still: the class word stays; the check marks placed
                card.Note.color = dim ? DimName : RowWords;
                card.Name.color = card.Level.color = dim ? DimName : Color.white;
                card.Check.SetActive(square != null);
            }
            var badges = Picker.Bonuses.ToDictionary(b => b.Hero.Id, b => b.Badge);
            foreach (var slot in slots.Values) DrawSlot(slot, badges);
            DrawLeader();
            DrawRows();
            Hint.text = "Drag heroes to the squares, or tap a hero and then a square.\n" + (Picker.LeaderChosen ? ChangeLeaderWords : LeadWords);   // B56a: one sentence a line; B60: the wording changes once a dragged hero leads
            RosterCount.text = Picker.Count + " / " + (Picker.Count + Picker.Missing);
            StartText.text = Picker.StartLabel;
            StartTitle.gameObject.SetActive(!Picker.CanStart);
            foreach (var ink in StartText.GetComponents<Outline>()) ink.enabled = !Picker.CanStart;
            StartText.fontSize = Picker.CanStart ? StartSize : LineSize;
            // B49: "Pick 2 more" in the label font as the still has it; Bangers (all capitals) only for START FIGHT.
            if (Picker.CanStart) BattleView.Lettering(StartText);
            else if (BattleView.LabelFont != null) StartText.font = BattleView.LabelFont;
            if (Picker.CanStart) StartText.rectTransform.Inset(0);
            else StartText.rectTransform.Band(82, 134, 6, 6);   // B117: even margins; the drawn button ends 14 px inside its box
            StartText.color = Picker.CanStart ? Color.white : BattleView.MissGrey;
            StartFrame.color = Picker.CanStart ? BattleView.Green : BattleView.Grey;
            if (BattleView.Ui("btn_main") != null)
            {
                // Sprite Swap: off = not interactable, so Unity draws btn_main_off (a tap did nothing before either).
                // L2 look (g2): off is the dim steel button tinted blue, white words; on is the gold one with navy words.
                StartFrame.color = Picker.CanStart ? Color.white : new Color(0.55f, 0.72f, 1f);
                StartButton.interactable = Picker.CanStart;
                StartText.color = Picker.CanStart ? Navy : Color.white;
            }
        }

        void DrawSlot(Slot slot, IReadOnlyDictionary<string, int> badges)
        {
            BattleView.Clear(slot.Content);
            var hero = Picker.HeroAt(slot.Square);
            slot.Hero = hero;
            slot.Name = slot.Count = slot.ClassLetter = slot.Plus = slot.EmptyName = null;
            slot.CountBack = null;
            slot.Crown = slot.Shield = null;
            slot.RemoveButton = null;
            var front = Rules.Board.IsFront(slot.Square);
            slot.Rect.anchoredPosition = new Vector2(slot.Rect.anchoredPosition.x, -(front ? FrontTop : BackTop));

            if (hero == null)
            {
                slot.Frame.color = Color.clear;   // still takes the tap
                slot.Glow.gameObject.SetActive(false);
                if (BattleView.Ui("square_empty") != null)
                    BattleView.Kit("Empty", slot.Content, "square_empty", 8, Color.clear);   // B5: one composed piece (crest, light, plate baked in)
                else if (BattleView.Ui("card") != null)
                {
                    // L2 look (g2): an empty square is the same steel card as a placed one over dark navy glass; the dim crest says "empty".
                    BattleView.Panel("Glass", slot.Content, new Color(0.05f, 0.08f, 0.18f, 1f)).rectTransform.Inset(FrameWidth);
                    BattleView.Kit("Empty", slot.Content, "card", 8, Color.clear);
                }
                else Dashes(slot.Content, new Color(BattleView.Blue.r, BattleView.Blue.g, BattleView.Blue.b, 0.6f));
                slot.Plus = BattleView.Label("Plus", slot.Content, "+", (int)PlusSize, BattleView.LightBlue, TextAnchor.MiddleCenter);
                slot.Plus.rectTransform.Band(0, FaceHeight, 0, 0);
                if (BattleView.Ui("card_empty") != null) slot.Plus.color = Color.clear;   // card_empty draws its own glass plus (D1d)
                if (BattleView.Ui("crest") != null && BattleView.Ui("square_empty") == null)
                {
                    // L2 (OWNER "Yes, use crests"; g2): a gold winged crest, dimmer than a placed card, so the square still reads as empty.
                    var crest = Box("Crest", slot.Content, (SlotWidth - CrestSize) / 2, (FaceHeight - CrestSize) / 2 + 4, CrestSize, CrestSize);
                    BattleView.Panel("Crest", crest, new Color(1, 1, 1, 0.9f), BattleView.Ui("crest")).preserveAspect = true;
                }
                slot.EmptyName = BattleView.Label("Square", slot.Content, slot.Square, TagTextSize, BattleView.LightBlue, TextAnchor.MiddleCenter);
                if (BattleView.Ui("square_plate") != null)
                {
                    // B5: the name sits on square_empty's own foot plate (y 182-222), #aabade.
                    slot.EmptyName.color = PlateGrey;
                    slot.EmptyName.rectTransform.Band(PlateTop, PlateBottom, FrameWidth, FrameWidth);
                    return;
                }
                // L2 (OWNER): the square's name on a small tab at the card's foot, as in the Gemini picture.
                var tab = Box("Square tab", slot.Content, (SlotWidth - SquareTabWidth) / 2, SlotHeight - SquareTabHeight - 6, SquareTabWidth, SquareTabHeight);
                BattleView.Kit("Tab", tab, "tag_pill", 0, BattleView.Body).color = BattleView.Body;   // tag_pill is a tint row
                slot.EmptyName.transform.SetParent(tab, false);
                slot.EmptyName.rectTransform.Inset(0);
                return;
            }

            var def = data.Heroes[hero];
            var count = badges.TryGetValue(hero, out var c) ? c : 0;
            var held = Picker.Held == hero;
            var isLit = lit.Contains(hero);
            // T1 (OWNER 2026-11-28): no green frame or glow at rest; a card lights only for a tapped row (white) or when picked up (gold).
            slot.Frame.color = held ? BattleView.Gold : isLit ? Color.white : BattleView.Grey;
            CardLook(slot.Frame, held || Picker.Leader == hero);   // B31: the leader's card wears the gold frame
            slot.Glow.gameObject.SetActive(isLit);
            slot.Glow.color = LitWhite;
            if (held) slot.Rect.anchoredPosition += new Vector2(0, Lift);   // a placed card lifted by a tap rises a little

            var faceBox = BattleView.NewRect("Face box", slot.Content);
            faceBox.Band(FrameWidth, FaceHeight, FrameWidth, FrameWidth);
            Face(faceBox, def, 64, FaceFor?.Invoke(def, HeroFace.Shape.Roster));

            var plate = BattleView.Ui("square_plate") != null;
            var band = (plate ? BattleView.Kit("Name plate", slot.Content, "square_plate", 0, BattleView.Body)   // B6: solid foot plate
                              : BattleView.Kit("Name band", slot.Content, "name_shade", 0, BattleView.Body)).rectTransform;
            if (plate) band.Band(PlateTop - 2, PlateBottom, FrameWidth, FrameWidth);
            else band.Band(FaceHeight, SlotHeight - FrameWidth, FrameWidth, FrameWidth);
            slot.Name = BattleView.Label("Name", band, def.ShortName, TagTextSize, Color.white, TextAnchor.MiddleCenter);

            slot.ClassLetter = ClassBadge(slot.Content, def, 10, 10, BattleView.Body, SquareBadge).GetComponentInChildren<Text>();

            // B36: the round red close (the v3 settings close at card size), 36 px at (108, 11), in a 120 px touch box centred on it (17.1).
            var touch = Box("Remove", slot.Content, 108 + RemoveSize / 2 - RemoveTouch / 2, 11 + RemoveSize / 2 - RemoveTouch / 2, RemoveTouch, RemoveTouch);
            var area = touch.gameObject.AddComponent<Image>();
            area.color = Color.clear;
            slot.RemoveButton = MakeButton(touch.gameObject, area);
            var square = slot.Square;
            slot.RemoveButton.onClick.AddListener(() => TapRemove(square));
            var markBox = Box("Mark", touch, (RemoveTouch - RemoveSize) / 2, (RemoveTouch - RemoveSize) / 2, RemoveSize, RemoveSize);
            slot.RemoveMark = BattleView.Kit("Close", markBox, "ts_remove", 4, BattleView.Red);
            if (BattleView.Ui("ts_remove") == null)
            {
                slot.RemoveMark.sprite = BattleView.Rounded;
                BattleView.Label("x", markBox, "x", TagTextSize, Color.white, TextAnchor.MiddleCenter);
            }

            // The shield under the class icon (covered back heroes only); the green "BONUS n" strip across the face's bottom, none at 0 (T1).
            if (Picker.IsShielded(slot.Square))
            {
                var kitShield = BattleView.Ui("cover_shield");   // B14: the kit piece, untinted; the code shape without the kit
                var shieldImage = BattleView.Panel("Shield", slot.Content, kitShield != null ? Color.white : BattleView.ShieldColor, kitShield ?? BattleView.ShieldShape);
                shieldImage.preserveAspect = true;
                var shield = shieldImage.rectTransform;
                shield.anchorMin = shield.anchorMax = shield.pivot = new Vector2(0, 1);
                shield.sizeDelta = new Vector2(ShieldWidth, ShieldHeight);
                shield.anchoredPosition = new Vector2(10, -(10 + SquareBadge + 4));   // under the class badge, y 48
                slot.Shield = shield.gameObject;
            }
            if (count > 0)
            {
                RectTransform strip;
                if (BattleView.Ui("tag_bonus") != null)
                {
                    // B6: the green glass tag seated on the plate's lip, centred, y 154-186; the word white with a dark green edge.
                    strip = Box("Bonus tag", slot.Content, (SlotWidth - BonusWidth) / 2, BonusTop, BonusWidth, BonusHeight);
                    slot.CountBack = BattleView.Kit("Bonus strip", strip, "tag_bonus", 4, BattleView.Green);
                    slot.Count = BattleView.Label("Bonus", strip, "BONUS " + count, TagTextSize, Color.white, TextAnchor.MiddleCenter);
                    Raise(slot.Count, CapsLift);
                    var edge = slot.Count.gameObject.AddComponent<Outline>();
                    edge.effectColor = new Color32(0x0E, 0x3A, 0x1E, 0xFF);
                    edge.effectDistance = new Vector2(2, -2);
                }
                else
                {
                    slot.CountBack = BattleView.Kit("Bonus strip", slot.Content, "strip_green", 0, BattleView.Green);   // D1d: art, not code
                    slot.CountBack.rectTransform.Inset(0);
                    strip = slot.CountBack.rectTransform;
                    strip.anchorMin = strip.anchorMax = new Vector2(0, 1);
                    strip.pivot = Vector2.zero;
                    strip.sizeDelta = new Vector2(StripWidth, StripHeight);
                    strip.anchoredPosition = new Vector2(FrameWidth, -FaceHeight);
                    slot.Count = BattleView.Label("Bonus", strip, "BONUS " + count, TagTextSize, Color.white, TextAnchor.MiddleCenter);
                }
            }

            // B31 / B36: the leader badge (gold rim, rendered crown) centred inside the top edge, y 8-50; a marker, not a button (Q7).
            if (Picker.Leader == hero)
            {
                var crown = Box("Leader badge", slot.Content, (SlotWidth - LeaderBadge) / 2, 8, LeaderBadge, LeaderBadge);
                var badge = BattleView.Kit("Badge", crown, "ts_leader", 4, BattleView.Gold);
                if (BattleView.Ui("ts_leader") == null) badge.sprite = BattleView.Spiked;
                badge.raycastTarget = false;
                slot.Crown = crown.gameObject;
            }
        }

        // A dashed frame round an empty card, drawn by code: short bars along the four edges.
        static void Dashes(RectTransform parent, Color colour)
        {
            const float dash = 16, gap = 10, thick = 4;
            void Bar(float x, float y, float w, float h)
            {
                var bar = BattleView.Panel("Dash", parent, colour).rectTransform;
                bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0, 1);
                bar.sizeDelta = new Vector2(w, h);
                bar.anchoredPosition = new Vector2(x, -y);
            }
            for (float x = 0; x < SlotWidth; x += dash + gap)
            {
                var w = Mathf.Min(dash, SlotWidth - x);
                Bar(x, 0, w, thick);
                Bar(x, SlotHeight - thick, w, thick);
            }
            for (float y = 0; y < SlotHeight; y += dash + gap)
            {
                var h = Mathf.Min(dash, SlotHeight - y);
                Bar(0, y, thick, h);
                Bar(SlotWidth - thick, y, thick, h);
            }
        }

        /// <summary>02 GDD 17.2 L2 (OWNER 2026-12-04): the empty panels' words, short enough for their wells (B3).</summary>
        /// <summary>B60 (OWNER 2026-12-16): the tip's leader line before and after the player drags a hero onto the leader spot.</summary>
        public const string LeadWords = "Drag a hero onto the leader spot to lead.", ChangeLeaderWords = "Drag another hero onto the leader spot to change leader.";
        public const string EmptyLeaderWords = "The first hero placed leads until you drag another here.";
        public const string FootHintWords = "Add heroes of one type for more bonuses.";
        public const string EmptySynergyWords = "Place heroes to\nsee bonuses.";
        /// <summary>B24: the leader invite, one wording, shown while the leader is only the default or there is none (17.2 Q7).</summary>
        public const string InviteWords = "Drag here to lead";
        /// <summary>L2 option B (OWNER 2026-12-04): every hero shows LVL 1 and one star; they do nothing until growth is designed.</summary>
        public const string LevelWords = "LVL 1";
        public const int Stars = 1;

        /// <summary>Navy for the word on a gold kit button (UI Kit v2).</summary>
        public static readonly Color Navy = new Color32(0x14, 0x1E, 0x3C, 0xFF);

        // D1d: a card's look. The rect's own clear image takes the tap; the kit card (steel, or gold when held) is drawn 8 px
        // bigger on every side, behind the face. Without the kit the old coloured box stays (the returned image).
        static Image CardFrame(RectTransform rect)
        {
            var tap = rect.gameObject.AddComponent<Image>();
            if (BattleView.Ui("card") == null) return tap;
            tap.color = Color.clear;
            return BattleView.Kit("Card", rect, "card", 8, BattleView.Grey);
        }

        static void CardLook(Image frame, bool held)
        {
            if (BattleView.Ui("card") == null || frame.gameObject.name != "Card") return;
            BattleView.SetKit(frame, held ? "card_gold" : "card");
        }

        void DrawLeader()
        {
            BattleView.Clear(spotFace);
            var leader = Picker.Leader;
            LeaderHint.gameObject.SetActive(Picker.Leader == null);   // B56b: once anyone leads (the default too), no invite
            if (leader == null)
            {
                var empty = BattleView.Panel("Empty", spotFace, BattleView.Body);   // dark inside the gold frame, so the spot reads as a slot
                var plus = BattleView.Label("Plus", empty.rectTransform, "+", (int)PlusSize, BattleView.Gold, TextAnchor.MiddleCenter);
                if (BattleView.Ui("crest_leader") != null)
                {
                    plus.color = Color.clear;   // L2 (g2): the crown crest takes the plus's place
                    BattleView.Panel("Crest", empty.rectTransform, Color.white, BattleView.Ui("crest_leader")).preserveAspect = true;
                }
                LeaderName.text = "No leader yet";
                FitOneLine(LeaderName, RightWidth - 3 * SkillMargin - SpotSize);
                LeaderName.color = BattleView.MissGrey;
                LeaderTag.gameObject.SetActive(false);
                LeaderSkill.text = EmptyLeaderWords;   // B3: fits the well at both widths (L2 empty-panel text)
                LeaderSkill.color = BattleView.MissGrey;
            }
            else
            {
                var def = data.Heroes[leader];
                Face(spotFace, def, 72, FaceFor?.Invoke(def, HeroFace.Shape.Roster));
                LeaderName.text = def.Name;
                FitOneLine(LeaderName, RightWidth - 3 * SkillMargin - SpotSize);
                LeaderName.color = Color.white;
                LeaderTag.gameObject.SetActive(true);
                LeaderSkill.text = KeepUnits(LeaderPanelSentence(def));
                LeaderSkill.color = WellWords;
            }
            // B24: the invite one line under the LEADER tag, or under the name when there is no tag.
            var inviteTop = SpotTop + (LeaderTag.gameObject.activeSelf ? LeaderHintTop : InviteNoTag);
            LeaderHint.rectTransform.Band(inviteTop, inviteTop + 40, left: SkillMargin + SpotSize + SkillMargin, right: SkillMargin);
        }

        /// <summary>One line at 40 px, or at 32 (17.1's floor) when 40 is wider than the space; never wrapped mid-word.</summary>
        static void FitOneLine(Text text, float width)
        {
            text.fontSize = LineSize;
            if (text.preferredWidth > width) text.fontSize = TagTextSize;
        }

        void DrawRows()
        {
            rows.Clear();
            BattleView.Clear(RowsContent);
            float y = RowGap;
            var synergies = Synergies.Of(Picker, data);
            if (LitRow >= synergies.Count) { LitRow = -1; lit.Clear(); }
            var lineCuts = new List<float>();   // B47: every place the list may end at rest (a row's end, or a whole line of it)
            if (synergies.Count == 0)
            {
                // B24: an intentional empty state, like the empty squares: one sunk well, the dim crest, two muted lines.
                var well = Box("Empty well", RowsContent, 0, y, RowWidth, ViewportHeight + CueStrip - 2 * RowGap);   // B63: no foot strip while empty
                BattleView.Kit("Well", well, "well", 0, BattleView.Track).raycastTarget = false;
                if (BattleView.Ui("crest") != null)
                    BattleView.Panel("Crest", Box("Crest", well, (RowWidth - 140) / 2, 24, 140, 140), new Color(1, 1, 1, 0.55f), BattleView.Ui("crest")).preserveAspect = true;
                var none = BattleView.Label("Nothing yet", well, EmptySynergyWords, TagTextSize, Muted, TextAnchor.UpperCenter);
                none.rectTransform.Band(180, ViewportHeight + CueStrip - 2 * RowGap - 8, left: Pad, right: Pad);
                y += well.sizeDelta.y + RowGap;
            }
            for (int i = 0; i < synergies.Count; i++)
            {
                var s = synergies[i];
                var index = i;
                var rect = Box("Row " + s.Title, RowsContent, 0, y, RowWidth, 100);
                var back = rect.gameObject.AddComponent<Image>();
                back.color = LitRow == i ? new Color(1, 1, 1, 0.12f) : new Color(1, 1, 1, 0.04f);
                var button = MakeButton(rect.gameObject, back);
                button.onClick.AddListener(() => TapRow(index));
                if (BattleView.Ui("row_frame") != null)
                {
                    // D1d: the row is a well. B116: no square tint behind it; a lit row gets the card's bright cut-corner rim round it.
                    back.color = Color.clear;
                    if (LitRow == i) BattleView.Kit("Lit", rect, "card", 7, Color.clear);
                    BattleView.Kit("Row frame", rect, "row_frame", 0, Color.clear);
                }

                // The tag's symbol (its first letter on a blue disc; the crown on the leader's row), the title, ACTIVE or INACTIVE.
                var crownRow = s.Tag == null && s.State != SynergyState.None;
                var top = crownRow ? (LeaderRowHeight - RowLead) / 2 : RowTop;   // B59: the title row alone, its line centred
                var symbolSprite = crownRow ? BattleView.Ui("crown") ?? BattleView.Spiked : BattleView.Ui("disc") ?? BattleView.Rounded;
                var symbol = BattleView.Panel("Symbol", rect, crownRow ? (BattleView.Ui("crown") != null ? Color.white : BattleView.Gold) : BattleView.Blue, symbolSprite).rectTransform;
                symbol.anchorMin = symbol.anchorMax = symbol.pivot = new Vector2(0, 1);
                symbol.sizeDelta = new Vector2(TagSymbol, TagSymbol);
                symbol.anchoredPosition = new Vector2(RowPad + 4, -(top + (RowLead - TagSymbol) / 2));   // centred on the title line
                if (s.Tag != null)
                    Raise(BattleView.Label("Letter", symbol, s.Tag.Substring(0, 1).ToUpperInvariant(), TagTextSize, Color.white, TextAnchor.MiddleCenter), CapsLift);

                // Team select fixes: "Tag · Hero" at 36 when it fits beside the chip, else the tag word alone ("Leader",
                // "Greek"), never the hero alone; the chip always on the title line.
                var titleX = RowPad + 4 + TagSymbol + 12;
                var state = BattleView.Label("State", rect, s.State == SynergyState.Active ? "ACTIVE" : s.State == SynergyState.Inactive ? "INACTIVE" : "",
                                             TagTextSize, s.State == SynergyState.Active ? OnGreen : BattleView.MissGrey, TextAnchor.MiddleRight);
                // B62: the chip is as wide as its word (the 12-10 still), so the title has room for "Leader · Halvard".
                // B65: INACTIVE's condensed italic word draws wider than measured, so its pill gets extra room to match ACTIVE's margin.
                var chipWidth = Mathf.Min(StateWidth, Mathf.Ceil(state.preferredWidth) + ChipPad + (s.State == SynergyState.Inactive ? InactiveChipExtra : 0));
                state.rectTransform.Band(top, top + RowLead, left: RowWidth - chipWidth - Pad, right: Pad);
                var titleRight = chipWidth + Pad + 4;
                var title = BattleView.Label("Title", rect, s.Title, RowTitleSize, Color.white, TextAnchor.MiddleLeft);
                var room = RowWidth - titleX - titleRight;
                var dot = s.Title.IndexOf(" · ", StringComparison.Ordinal);
                // B62: the Leader row keeps its hero's name, at 32 if 36 is too wide; other rows fall back to the tag word.
                if (title.preferredWidth > room && crownRow) title.fontSize = TagTextSize;
                if (title.preferredWidth > room && dot > 0) title.text = s.Title.Substring(0, dot);
                if (title.preferredWidth > room) title.fontSize = TagTextSize;
                title.rectTransform.Band(top, top + RowLead, left: titleX, right: titleRight);
                Raise(title, CapsLift);
                Raise(state, CapsLift);
                var titleHeight = RowLead;
                var chip = s.State == SynergyState.Active ? "chip_green" : s.State == SynergyState.Inactive ? "chip_grey" : null;
                if (chip != null && BattleView.Ui(chip) != null)
                {
                    // D1d: ACTIVE / INACTIVE on its chip, the word centred in it, white.
                    var chipBack = BattleView.Kit("Chip", rect, chip, 0, Color.clear).rectTransform;
                    chipBack.Band(top, top + RowLead, left: RowWidth - chipWidth - Pad + 4, right: Pad - 4);
                    chipBack.SetSiblingIndex(state.transform.GetSiblingIndex());
                    state.alignment = TextAnchor.MiddleCenter;
                    state.rectTransform.anchoredPosition += new Vector2(4, 0);   // B116: the chip's own middle
                    if (s.State == SynergyState.Active) state.color = Color.white;
                }

                // B59 (OWNER 2026-12-16): the Leader row is its title and ACTIVE only; its rule lives in the Squad Leader panel.
                var words = BattleView.Label("Words", rect, crownRow ? "" : KeepUnits(s.Words), TagTextSize, s.State == SynergyState.Inactive ? BattleView.MissGrey : RowWords, TextAnchor.UpperLeft);
                words.horizontalOverflow = HorizontalWrapMode.Wrap;
                var wr = words.rectTransform;
                wr.anchorMin = wr.anchorMax = wr.pivot = new Vector2(0, 1);
                // Measured a little narrower than drawn: the wrap is worked out at the canvas's scale, so on another screen size
                // a line can wrap one word earlier; the slack keeps the row tall enough either way.
                var wordsWidth = RowWidth - titleX - Pad;
                wr.sizeDelta = new Vector2(wordsWidth - MeasureSlack, TagTextSize);
                // B61: two lines at most; a third line drops " · none yet" (the INACTIVE chip says it already).
                if (!crownRow && words.text.EndsWith(NoneYet, StringComparison.Ordinal) && LinesOf(words) > 2)
                    words.text = words.text.Substring(0, words.text.Length - NoneYet.Length);
                var wordsHeight = crownRow ? 0 : Mathf.Max(TagTextSize, words.preferredHeight);
                words.gameObject.SetActive(!crownRow);
                wr.sizeDelta = new Vector2(wordsWidth, wordsHeight);
                wr.anchoredPosition = new Vector2(titleX, -(top + titleHeight));

                // B64: the last line's glyphs reach its box's foot, so a little extra room under it matches the title's top margin.
                var height = top + titleHeight + wordsHeight + top + (crownRow ? 0 : RowFoot);
                rect.sizeDelta = new Vector2(RowWidth, height);
                rows.Add(new Row { Data = s, Rect = rect, Button = button, Back = back, Title = title, Words = words, State = state, Top = y });
                y += height + RowGap;
                lineCuts.Add(y - RowGap);   // B58: only whole rows; a row that does not fit is not drawn at all
            }
            RowsContent.sizeDelta = new Vector2(RowWidth, y);

            // B58: only whole rows, top-aligned above the foot strip. B63 (OWNER 2026-12-16): the strip stays; it holds the
            // cue, centred, when rows are hidden, else the quiet hint.
            // B114: the empty well takes the strip's room too, so it is never a list too long to fit.
            var full = rows.Count == 0 ? ViewportHeight + CueStrip : ViewportHeight;
            RowsScroll = y > full;
            var end = full;
            if (RowsScroll) end = lineCuts.Where(c => c <= full).DefaultIfEmpty(0).Max();
            viewport.Band(0, end, left: 0, right: 0);
            lastRowEnds = lineCuts.DefaultIfEmpty(0).Last();
            ShowCue();
            FootHint.gameObject.SetActive(!RowsScroll && rows.Count > 0);
            FootDivider.SetActive(rows.Count > 0);
        }

        // B122: the "more below" arrow, until the last row is whole on screen.
        void ShowCue() => Cue.SetActive(RowsScroll && lastRowEnds > RowsContent.anchoredPosition.y + ShownHeight + 1);

        /// <summary>Team select fixes (B31): a number and its unit never split: the space before "%" becomes a no-break space.</summary>
        public static string KeepUnits(string words) =>
            string.IsNullOrEmpty(words) ? words : System.Text.RegularExpressions.Regex.Replace(words, @"(\d) %", "$1\u00A0%");

        /// <summary>The rows' full height, and whether they are taller than their panel (then they scroll).</summary>
        public float RowsHeightNow => RowsContent.sizeDelta.y;
        const string NoneYet = Synergies.NoneYet;
        static int LinesOf(Text text)
        {
            var settings = text.GetGenerationSettings(text.rectTransform.rect.size);
            text.cachedTextGeneratorForLayout.Populate(text.text, settings);
            return text.cachedTextGeneratorForLayout.lineCount;
        }

        public bool RowsScroll { get; private set; }
        /// <summary>B47: how tall the visible list is at rest (the viewport ends at the last whole line above the cue's strip).</summary>
        public float ShownHeight => viewport.rect.height;

        /// <summary>
        /// A placed hero as the fight would make them (the same final stats as <see cref="Fight.Create"/>, from the same
        /// <see cref="Bonuses.Preview"/>): the hero card a hold opens.
        /// </summary>
        public static Fighter FighterOf(HeroBonuses b, string square) => new Fighter(Rules.Side.Player, b.Slot, b.Stat("speed"), b.Hero)
        {
            Square = square,
            Health = b.Stat("health"),
            MaxHealth = b.Stat("health"),
            Damage = b.Stat("damage"),
            Armor = b.Stat("armor"),
            Accuracy = b.Stat("accuracy"),
            DodgeChance = b.Stat("dodge_chance"),
            CritChance = b.Stat("crit_chance"),
            CritDamage = b.Stat("crit_damage"),
        };

        /// <summary>The hero a hold means: as placed (with this team's bonuses) or, from the roster, with their own stats and no bonus.</summary>
        public Fighter FighterOf(string hero)
        {
            var square = Picker.SquareOf(hero);
            if (square != null) return FighterOf(Picker.Bonuses.First(b => b.Hero.Id == hero), square);
            var def = data.Heroes[hero];
            int Stat(string name) => (int)Math.Round(def.Stats[name], MidpointRounding.AwayFromZero);
            return new Fighter(Rules.Side.Player, 0, Stat("speed"), def)
            {
                Health = Stat("health"), MaxHealth = Stat("health"), Damage = Stat("damage"), Armor = Stat("armor"),
                Accuracy = Stat("accuracy"), DodgeChance = Stat("dodge_chance"), CritChance = Stat("crit_chance"), CritDamage = Stat("crit_damage"),
            };
        }

        // ---- taps, drags and drops ---------------------------------------------------------------------------------------
        //
        // Public so a test can tap and drop without a mouse. Each asks TeamPicker and draws again. Every tap but a row's clears
        // a lit row ("until you tap elsewhere", 17.2).

        public void TapRoster(string hero)
        {
            ClearLit();
            if (Picker.TapRoster(hero)) Tapped?.Invoke();
            Redraw();
        }

        /// <summary>A tap on one of the ten cards: place the held hero there (a taken card swaps), or pick a placed hero up.</summary>
        public void TapSlot(string square)
        {
            ClearLit();
            var before = Picker.Saved();
            if (Picker.TapSquare(square)) (Picker.Saved() == before ? Tapped : Placed)?.Invoke();   // the same team: picked up or let go
            Redraw();
        }

        /// <summary>A tap on the leader spot: a placed hero you lifted becomes the leader and goes back to their square (Q7).</summary>
        public void TapLeaderSpot()
        {
            ClearLit();
            if (Picker.MakeLeader(Picker.Held)) Tapped?.Invoke();
            Redraw();
        }

        public void TapRemove(string square)
        {
            ClearLit();
            if (Picker.Remove(square)) Tapped?.Invoke();
            Redraw();
        }

        /// <summary>A tap on a synergy row lights every hero in it; the same row again, or any other tap, puts them out.</summary>
        public void TapRow(int index)
        {
            if (index < 0 || index >= rows.Count) return;
            Tapped?.Invoke();
            var same = LitRow == index;
            ClearLit();
            if (!same)
            {
                LitRow = index;
                foreach (var hero in rows[index].Data.Heroes) lit.Add(hero);
            }
            Redraw();
        }

        /// <summary>A tap on bare ground (nothing but the background under the finger).</summary>
        public void TapElsewhere()
        {
            if (LitRow < 0) return;
            ClearLit();
            Redraw();
        }

        void ClearLit()
        {
            lit.Clear();
            LitRow = -1;
        }

        public void TapStart()
        {
            if (Picker != null && Picker.CanStart) StartTapped?.Invoke();
        }

        bool BeginDrag(string hero, Vector2 screen)
        {
            Dragging = hero;
            ghostText.text = data.Heroes[hero].ShortName;
            Ghost.gameObject.SetActive(true);
            Ghost.SetAsLastSibling();
            MoveGhost(screen);
            return true;
        }

        void MoveGhost(Vector2 screen)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)Root.transform, screen, null, out var local))
                Ghost.localPosition = local;
        }

        /// <summary>What a drop at this screen point lands on: <see cref="LeaderSpotName"/>, a square, or null (lets go).</summary>
        public string TargetAt(Vector2 screen)
        {
            // null camera: the canvas is an overlay.
            if (RectTransformUtility.RectangleContainsScreenPoint(LeaderSpot, screen, null)) return LeaderSpotName;
            foreach (var slot in slots.Values)
                if (RectTransformUtility.RectangleContainsScreenPoint(slot.Rect, screen, null)) return slot.Square;
            return null;
        }

        /// <summary>What <see cref="TargetAt"/> says for the leader spot.</summary>
        public const string LeaderSpotName = "leader";

        void DropAt(Vector2 screen)
        {
            var target = TargetAt(screen);
            if (target == LeaderSpotName) DropOnLeader(Dragging);
            else Drop(Dragging, target);
        }

        /// <summary>A drag of <paramref name="hero"/> ended on a card: the same as tapping them and then it. Null lets go.</summary>
        public void Drop(string hero, string square)
        {
            EndDrag();
            if (hero == null) return;
            ClearLit();
            if (Picker.Drop(hero, square)) Placed?.Invoke();   // null square: just lets go (TeamPicker.Drop)
            Redraw();
        }

        /// <summary>A drag ended on the leader spot: a placed hero leads (and keeps their square); a roster hero is ignored (Q7).</summary>
        public void DropOnLeader(string hero)
        {
            EndDrag();
            if (hero == null) return;
            ClearLit();
            if (Picker.MakeLeader(hero)) Tapped?.Invoke();
            else Picker.Drop(hero, null);   // ignored: the hand is just emptied
            Redraw();
        }

        void EndDrag()
        {
            Dragging = null;
            Ghost.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// B40: the kit's title fill (UI Kit v2 title role): white at the top of the words, light blue #BCD0FA at the bottom,
    /// the change between a quarter and three quarters of each line's height. Colours the text's own vertices; the outline and
    /// shadow copies added after it keep their own colour.
    /// </summary>
    public sealed class TitleFill : BaseMeshEffect
    {
        public static readonly Color TopColour = Color.white, BottomColour = new Color32(188, 208, 250, 255);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var v = new UIVertex();
            int start = 0;
            float lastX = float.MinValue;
            // Four corners a letter; a letter left of the one before it starts a new line.
            for (int i = 0; i < vh.currentVertCount; i += 4)
            {
                vh.PopulateUIVertex(ref v, i);
                if (v.position.x < lastX) { FillLine(vh, start, i); start = i; }
                lastX = v.position.x;
            }
            FillLine(vh, start, vh.currentVertCount);
        }

        static void FillLine(VertexHelper vh, int start, int end)
        {
            var v = new UIVertex();
            float min = float.MaxValue, max = float.MinValue;
            for (int i = start; i < end; i++) { vh.PopulateUIVertex(ref v, i); min = Mathf.Min(min, v.position.y); max = Mathf.Max(max, v.position.y); }
            for (int i = start; i < end; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                var down = max > min ? (max - v.position.y) / (max - min) : 0;
                var c = Color.Lerp(TopColour, BottomColour, Mathf.Clamp01((down - 0.25f) / 0.5f));
                v.color = new Color(c.r, c.g, c.b, v.color.a / 255f);
                vh.SetUIVertex(v, i);
            }
        }
    }
}

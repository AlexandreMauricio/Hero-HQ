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
    /// Left column: the roster (the eight heroes of heroes.json; class icon, and a check mark and the square's name once
    /// placed), then your ten squares as <b>two rows of five hero cards</b> (front row on top, F1–F5 above B1–B5) with row
    /// labels, then the hint bar. Right column: the <b>Squad Leader</b> panel, whose face frame is the <b>leader spot</b>
    /// (drop a placed card there, or tap a placed card and then the spot: that hero leads and stays on their square), the
    /// <b>Team synergies</b> rows (they scroll; a tap on one lights its heroes), and <b>Start fight</b>. A card whose hero gets
    /// a bonus ON wears a green "BONUS n" strip (T1, OWNER 2026-11-28).
    ///
    /// Sizes are 17.2's PROPOSAL, judged on screen. Press-and-hold on any card opens the hero card and places nothing.
    /// </summary>
    public sealed class TeamSelectView
    {
        // ---- sizes (1920 x 1080 reference pixels; 17.1, 17.2) ----------------------------------------------------------
        //
        // Two fixed-size columns, each anchored to its own side 90 px in and starting under the 170 px top strip at y 178, so
        // a wider phone only adds room in the middle. Every y below is measured down from the column's top (y 178).

        public const float Side = 90, Top = 178, ColumnWidth = 846, RightWidth = 870, ColumnHeight = 1040 - Top;
        /// <summary>Roster cards (as built in P2b-11): two rows of four, y 178–478.</summary>
        public const float CardWidth = 200, CardHeight = 144, CardGap = 14, CardRowGap = 12;
        /// <summary>The grid: labels 38 high, cards 158 x 190 with 14 px between, front at y 524, back at y 756, hint 964–1040.</summary>
        public const float SlotWidth = 158, SlotHeight = 190, SlotGap = 14, LabelHeight = 38, FaceHeight = 146, BandHeight = 44;
        public const float FrontLabelTop = 486 - Top, FrontTop = 524 - Top, BackLabelTop = 718 - Top, BackTop = 756 - Top;
        public const float HintTop = 964 - Top, HintHeight = 76;
        /// <summary>A card's frame, its glow's halo, and how far a lifted card rises.</summary>
        public const float FrameWidth = 4, Halo = 10, Lift = 10;
        /// <summary>Card corners (17.2's table): class icon, the x's mark and touch box, the crown, the "+".</summary>
        public const float ClassIcon = 28, MarkSize = 40, MarkTouch = 72, CrownSize = 44, PlusSize = 64;
        /// <summary>T1 (OWNER 2026-11-28): the green "BONUS n" strip across the face's bottom, and the shield under the class icon.</summary>
        public const float StripWidth = 150, StripHeight = 36, ShieldWidth = 32, ShieldHeight = 38;
        /// <summary>The right column: Squad Leader panel y 178–458 (face frame 160 = the leader spot), synergies 466–868, Start 884.</summary>
        public const float LeaderHeight = 280, PanelHeader = 56, SpotSize = 160, SynergyTop = 466 - Top, SynergyHeight = 868 - 466;
        public const float StartTop = 884 - Top, StartWidth = 560, StartHeight = 156;
        public const float GhostWidth = 220, GhostHeight = 64;
        /// <summary>17.1: names, skill text and bonus lines at least 40 px; tags and chips at least 32.</summary>
        public const int LineSize = 40, TagTextSize = 32;
        /// <summary>A synergy row's tag symbol: a 40 px disc with a 32 px letter (OWNER 2026-11-20, 02 GDD 17.12 question 3).</summary>
        public const float TagSymbol = 40;
        const float Pad = 20, RowPad = 10, RowGap = 8, MeasureSlack = 60;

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
        public RectTransform RosterBox { get; private set; }
        public Text FrontLabel { get; private set; }
        public Text BackLabel { get; private set; }
        public Text Hint { get; private set; }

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

            Title = BattleView.Label("Title", root, "PICK YOUR FIVE", 64, Color.white, TextAnchor.MiddleLeft);
            Title.fontStyle = FontStyle.Bold;
            Title.rectTransform.Band(24, 170, left: Side, right: Side + 200);

            Left = Column("Left column", root, left: true, ColumnWidth);
            Right = Column("Right column", root, left: false, RightWidth);
            RosterBox = Box("Roster", Left, 0, 0, ColumnWidth, 2 * CardHeight + CardRowGap);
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
            ghostText.fontStyle = FontStyle.Bold;
            Ghost.gameObject.SetActive(false);

            Root.SetActive(false);
        }

        // A fixed-size column under the top strip, 90 px in from the left or the right side.
        static RectTransform Column(string name, Transform parent, bool left, float width)
        {
            var rect = BattleView.NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(left ? 0 : 1, 1);
            rect.pivot = new Vector2(left ? 0 : 1, 1);
            rect.sizeDelta = new Vector2(width, ColumnHeight);
            rect.anchoredPosition = new Vector2(left ? Side : -Side, -Top);
            return rect;
        }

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

        static UnityEngine.UI.Button MakeButton(GameObject on, Image target)
        {
            var button = on.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            return button;
        }

        void BuildGrid()
        {
            FrontLabel = BattleView.Label("Front row", Box("Front row label", Left, 0, FrontLabelTop, ColumnWidth, LabelHeight),
                                          "<b>FRONT ROW</b> · closer to the enemy", TagTextSize, Color.white, TextAnchor.MiddleLeft);
            BackLabel = BattleView.Label("Back row", Box("Back row label", Left, 0, BackLabelTop, ColumnWidth, LabelHeight),
                                         "<b>BACK ROW</b>", TagTextSize, Color.white, TextAnchor.MiddleLeft);

            foreach (var square in Rules.Board.Squares)
            {
                var front = Rules.Board.IsFront(square);
                var index = Rules.Board.Squares.ToList().IndexOf(square) % 5;
                var rect = Box(square, Left, index * (SlotWidth + SlotGap), front ? FrontTop : BackTop, SlotWidth, SlotHeight);

                var glow = BattleView.Panel("Glow", rect, LitWhite, BattleView.Rounded);
                glow.type = Image.Type.Sliced;
                glow.rectTransform.Inset(-Halo);
                var frame = rect.gameObject.AddComponent<Image>();
                var button = MakeButton(rect.gameObject, frame);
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

            Hint = BattleView.Label("Hint", Box("Hint bar", Left, 0, HintTop, ColumnWidth, HintHeight), "", TagTextSize,
                                    BattleView.MissGrey, TextAnchor.UpperLeft);
            Hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        void BuildLeaderPanel()
        {
            LeaderPanel = Box("Squad leader", Right, 0, 0, RightWidth, LeaderHeight);
            BattleView.Panel("Edge", LeaderPanel, BattleView.Grey);
            BattleView.Panel("Body", LeaderPanel, BattleView.Body).rectTransform.Inset(4);
            var header = BattleView.Label("Header", LeaderPanel, "SQUAD LEADER", LineSize, BattleView.Gold, TextAnchor.MiddleLeft);
            header.fontStyle = FontStyle.Bold;
            header.rectTransform.Band(4, PanelHeader, left: Pad, right: Pad);

            LeaderSpot = Box("Leader spot", LeaderPanel, Pad, PanelHeader + 4, SpotSize, SpotSize);
            var spotFrame = LeaderSpot.gameObject.AddComponent<Image>();
            spotFrame.color = BattleView.Gold;
            LeaderSpotButton = MakeButton(LeaderSpot.gameObject, spotFrame);
            LeaderSpotButton.onClick.AddListener(TapLeaderSpot);
            spotFace = BattleView.NewRect("Face", LeaderSpot);
            spotFace.Inset(FrameWidth);

            const float textX = Pad + SpotSize + Pad;
            LeaderName = BattleView.Label("Name", LeaderPanel, "", LineSize, Color.white, TextAnchor.MiddleLeft);
            LeaderName.fontStyle = FontStyle.Bold;
            LeaderName.rectTransform.Band(PanelHeader + 4, PanelHeader + 52, left: textX, right: Pad);

            LeaderTag = Box("LEADER tag", LeaderPanel, textX, PanelHeader + 8, 130, 40);
            BattleView.Panel("Back", LeaderTag, BattleView.Gold, BattleView.Rounded).type = Image.Type.Sliced;
            var tagText = BattleView.Label("Text", LeaderTag, "LEADER", 28, BattleView.Body, TextAnchor.MiddleCenter);
            tagText.fontStyle = FontStyle.Bold;

            LeaderHint = BattleView.Label("Drag here", LeaderPanel, "Drag a hero here to lead", TagTextSize, BattleView.Gold, TextAnchor.MiddleLeft);
            LeaderHint.rectTransform.Band(PanelHeader + 52, PanelHeader + 90, left: textX, right: Pad);

            LeaderSkill = BattleView.Label("Leader skill", LeaderPanel, "", LineSize, Color.white, TextAnchor.UpperLeft);
            LeaderSkill.horizontalOverflow = HorizontalWrapMode.Wrap;
            LeaderSkill.verticalOverflow = VerticalWrapMode.Truncate;
            LeaderSkill.resizeTextForBestFit = true;   // three lines at most (17.2); a longer sentence shrinks, never below 32
            LeaderSkill.resizeTextMinSize = TagTextSize;
            LeaderSkill.resizeTextMaxSize = LineSize;
        }

        void BuildSynergies()
        {
            SynergyPanel = Box("Team synergies", Right, 0, SynergyTop, RightWidth, SynergyHeight);
            BattleView.Panel("Edge", SynergyPanel, BattleView.Grey);
            BattleView.Panel("Body", SynergyPanel, BattleView.Body).rectTransform.Inset(4);
            var header = BattleView.Label("Header", SynergyPanel, "TEAM SYNERGIES", LineSize, BattleView.Gold, TextAnchor.MiddleLeft);
            header.fontStyle = FontStyle.Bold;
            header.rectTransform.Band(4, PanelHeader, left: Pad, right: Pad);

            var viewport = BattleView.NewRect("Viewport", SynergyPanel);
            viewport.Band(PanelHeader + 8, SynergyHeight - 8, left: 8, right: 8);   // rows from y 530, as 17.2 says
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;   // takes the finger, so the list can be scrolled by dragging
            viewport.gameObject.AddComponent<RectMask2D>();

            RowsContent = BattleView.NewRect("Rows", viewport);
            RowsContent.anchorMin = RowsContent.anchorMax = new Vector2(0.5f, 1);
            RowsContent.pivot = new Vector2(0.5f, 1);
            RowsContent.sizeDelta = new Vector2(RowWidth, 0);

            Scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = viewport;
            Scroll.content = RowsContent;
            Scroll.horizontal = false;
            Scroll.vertical = true;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 40;
        }

        /// <summary>A row's width: the panel less its frame and padding.</summary>
        public const float RowWidth = RightWidth - 16;
        /// <summary>How tall the visible part of the rows is.</summary>
        public const float ViewportHeight = SynergyHeight - 16 - PanelHeader;

        void BuildStart()
        {
            var rect = Box("Start fight", Right, RightWidth - StartWidth, StartTop, StartWidth, StartHeight);
            StartFrame = rect.gameObject.AddComponent<Image>();
            StartButton = MakeButton(rect.gameObject, StartFrame);
            StartButton.onClick.AddListener(TapStart);
            BattleView.Panel("Face", rect, BattleView.Body).rectTransform.Inset(6);
            StartText = BattleView.Label("Label", rect, "", 56, Color.white, TextAnchor.MiddleCenter);
            StartText.fontStyle = FontStyle.Bold;
        }

        // ---- showing ------------------------------------------------------------------------------------------------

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
                var rect = Box(hero.Name, RosterBox, (i % 4) * (CardWidth + CardGap), (i / 4) * (CardHeight + CardRowGap), CardWidth, CardHeight);
                var frame = rect.gameObject.AddComponent<Image>();
                var button = MakeButton(rect.gameObject, frame);
                var group = rect.gameObject.AddComponent<CanvasGroup>();
                BattleView.Panel("Face", rect, BattleView.Body).rectTransform.Inset(5);

                var classIcon = ClassBadge(rect, hero, 10, 10, BattleView.Blue);
                var check = CheckMark(rect);

                var name = BattleView.Label("Name", rect, hero.ShortName, LineSize, Color.white, TextAnchor.MiddleCenter);
                name.fontStyle = FontStyle.Bold;
                name.rectTransform.Band(36, 86, left: 8, right: 8);
                name.resizeTextForBestFit = true;   // "Doc Nefer" at 40 is about as wide as the card; never below 32
                name.resizeTextMinSize = TagTextSize;
                name.resizeTextMaxSize = LineSize;
                var note = BattleView.Label("Note", rect, "", TagTextSize, BattleView.MissGrey, TextAnchor.MiddleCenter);
                note.rectTransform.Band(88, 136, left: 8, right: 8);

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
                    Hero = id, Rect = rect, Button = button, Frame = frame, Name = name, Note = note, ClassIcon = classIcon.gameObject,
                    Check = check, Group = group, Hold = hold, Drag = drag,
                });
            }
        }

        // The class icon: a 28 px round badge with the class's letter (the placeholder the old name tag had), its top-left
        // corner at (x, y) in the parent.
        static RectTransform ClassBadge(RectTransform parent, HeroDef hero, float x, float y, Color colour)
        {
            var badge = BattleView.Panel("Class icon", parent, colour, BattleView.Rounded).rectTransform;
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0, 1);
            badge.sizeDelta = new Vector2(ClassIcon, ClassIcon);
            badge.anchoredPosition = new Vector2(x, -y);
            var letter = string.IsNullOrEmpty(hero.Class) ? "?" : hero.Class.Substring(0, 1).ToUpperInvariant();
            BattleView.Label("Letter", badge, letter, 20, Color.white, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            return badge;
        }

        // The check mark on a placed hero's roster card, top-right: a green disc with a tick drawn from two bars (the built-in
        // font has no tick sign).
        static GameObject CheckMark(RectTransform parent)
        {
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
        /// drawn art (<paramref name="picture"/>, the face crop of <see cref="HeroFace"/>) the picture fills the panel instead of the letters
        /// (hero-card fast lane, OWNER 2026-11-20).
        /// </summary>
        public static Image Face(RectTransform parent, HeroDef hero, int letterSize, Sprite picture = null)
        {
            var face = BattleView.Panel("Face", parent, BattleView.Blue);
            if (picture != null)
            {
                BattleView.Panel("Picture", face.rectTransform, Color.white, picture);
                return face;
            }
            var letters = BattleView.Label("Initials", face.rectTransform, BattleView.Initials(hero.Name), letterSize, Color.white, TextAnchor.MiddleCenter);
            letters.fontStyle = FontStyle.Bold;
            return face;
        }

        /// <summary>Draws everything again from the picker: roster, the ten cards, the leader panel, the rows, the hint and Start fight.</summary>
        public void Redraw()
        {
            if (Picker == null) return;
            foreach (var card in cards)
            {
                var square = Picker.SquareOf(card.Hero);
                var held = Picker.Held == card.Hero;
                card.Frame.color = held ? BattleView.Gold : square != null ? BattleView.Grey : BattleView.Blue;
                card.Group.alpha = square != null && !held ? 0.45f : 1;
                card.Note.text = square ?? data.Classes[data.Heroes[card.Hero].Class].Name;
                card.Note.color = square != null ? BattleView.Gold : BattleView.MissGrey;
                card.Note.fontStyle = square != null ? FontStyle.Bold : FontStyle.Normal;
                card.Check.SetActive(square != null);
            }
            var badges = Picker.Bonuses.ToDictionary(b => b.Hero.Id, b => b.Badge);
            foreach (var slot in slots.Values) DrawSlot(slot, badges);
            DrawLeader();
            DrawRows();
            Hint.text = "Drag heroes to the squares, or tap a hero and then a square." + (Picker.LeaderChosen ? "" : " Drag a hero onto the leader spot to lead.");
            StartText.text = Picker.StartLabel;
            StartText.color = Picker.CanStart ? Color.white : BattleView.MissGrey;
            StartFrame.color = Picker.CanStart ? BattleView.Green : BattleView.Grey;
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
                Dashes(slot.Content, new Color(BattleView.Blue.r, BattleView.Blue.g, BattleView.Blue.b, 0.6f));
                slot.Plus = BattleView.Label("Plus", slot.Content, "+", (int)PlusSize, BattleView.LightBlue, TextAnchor.MiddleCenter);
                slot.Plus.rectTransform.Band(0, FaceHeight, 0, 0);
                slot.EmptyName = BattleView.Label("Square", slot.Content, slot.Square, TagTextSize, BattleView.LightBlue, TextAnchor.MiddleCenter);
                slot.EmptyName.fontStyle = FontStyle.Bold;
                slot.EmptyName.rectTransform.Band(FaceHeight, SlotHeight, 0, 0);
                return;
            }

            var def = data.Heroes[hero];
            var count = badges.TryGetValue(hero, out var c) ? c : 0;
            var held = Picker.Held == hero;
            var isLit = lit.Contains(hero);
            // T1 (OWNER 2026-11-28): no green frame or glow at rest; a card lights only for a tapped row (white) or when picked up (gold).
            slot.Frame.color = held ? BattleView.Gold : isLit ? Color.white : BattleView.Grey;
            slot.Glow.gameObject.SetActive(isLit);
            slot.Glow.color = LitWhite;
            if (held) slot.Rect.anchoredPosition += new Vector2(0, Lift);   // a placed card lifted by a tap rises a little

            var faceBox = BattleView.NewRect("Face box", slot.Content);
            faceBox.Band(FrameWidth, FaceHeight, FrameWidth, FrameWidth);
            Face(faceBox, def, 64, FaceFor?.Invoke(def, HeroFace.Shape.Square));

            var band = BattleView.Panel("Name band", slot.Content, BattleView.Body).rectTransform;
            band.Band(FaceHeight, SlotHeight - FrameWidth, FrameWidth, FrameWidth);
            slot.Name = BattleView.Label("Name", band, def.ShortName, TagTextSize, Color.white, TextAnchor.MiddleCenter);
            slot.Name.fontStyle = FontStyle.Bold;

            slot.ClassLetter = ClassBadge(slot.Content, def, FrameWidth + 4, FrameWidth + 4, BattleView.Body).GetComponentInChildren<Text>();

            // The x: a 40 px mark in a 72 px touch box in the top-right corner (17.2; R49 b).
            var touch = Box("Remove", slot.Content, SlotWidth - MarkTouch, 0, MarkTouch, MarkTouch);
            var area = touch.gameObject.AddComponent<Image>();
            area.color = Color.clear;
            slot.RemoveButton = MakeButton(touch.gameObject, area);
            var square = slot.Square;
            slot.RemoveButton.onClick.AddListener(() => TapRemove(square));
            var mark = BattleView.Panel("Mark", touch, BattleView.Grey, BattleView.Rounded).rectTransform;
            mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 0.5f);
            mark.sizeDelta = new Vector2(MarkSize, MarkSize);
            mark.anchoredPosition = new Vector2(MarkTouch / 2 - MarkSize / 2 - FrameWidth - 2, MarkTouch / 2 - MarkSize / 2 - FrameWidth - 2);
            BattleView.Label("x", mark, "x", TagTextSize, Color.white, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;

            // The shield under the class icon (covered back heroes only); the green "BONUS n" strip across the face's bottom, none at 0 (T1).
            if (Picker.IsShielded(slot.Square))
            {
                var shield = BattleView.Panel("Shield", slot.Content, BattleView.ShieldColor, BattleView.ShieldShape).rectTransform;
                shield.anchorMin = shield.anchorMax = shield.pivot = new Vector2(0, 1);
                shield.sizeDelta = new Vector2(ShieldWidth, ShieldHeight);
                shield.anchoredPosition = new Vector2(FrameWidth + 4, -(FrameWidth + 4 + ClassIcon + 4));
                slot.Shield = shield.gameObject;
            }
            if (count > 0)
            {
                slot.CountBack = BattleView.Panel("Bonus strip", slot.Content, BattleView.Green);
                var strip = slot.CountBack.rectTransform;
                strip.anchorMin = strip.anchorMax = new Vector2(0, 1);
                strip.pivot = Vector2.zero;
                strip.sizeDelta = new Vector2(StripWidth, StripHeight);
                strip.anchoredPosition = new Vector2(FrameWidth, -FaceHeight);
                slot.Count = BattleView.Label("Bonus", strip, "BONUS " + count, TagTextSize, Color.white, TextAnchor.MiddleCenter);
                slot.Count.fontStyle = FontStyle.Bold;
            }

            // The gold crown on the top edge, centred: the leader's marker, not a button (Q7).
            if (Picker.Leader == hero)
            {
                var crown = BattleView.Panel("Crown", slot.Content, BattleView.Gold, BattleView.Spiked).rectTransform;
                crown.anchorMin = crown.anchorMax = crown.pivot = new Vector2(0.5f, 1);
                crown.sizeDelta = new Vector2(CrownSize, CrownSize);
                crown.anchoredPosition = new Vector2(0, -FrameWidth);   // just inside the top edge, clear of the row label above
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

        void DrawLeader()
        {
            BattleView.Clear(spotFace);
            var leader = Picker.Leader;
            LeaderHint.gameObject.SetActive(!Picker.LeaderChosen);
            if (leader == null)
            {
                var empty = BattleView.Panel("Empty", spotFace, BattleView.Body);   // dark inside the gold frame, so the spot reads as a slot
                var plus = BattleView.Label("Plus", empty.rectTransform, "+", (int)PlusSize, BattleView.Gold, TextAnchor.MiddleCenter);
                plus.fontStyle = FontStyle.Bold;
                LeaderName.text = "No leader yet";
                LeaderName.color = BattleView.MissGrey;
                LeaderTag.gameObject.SetActive(false);
                LeaderSkill.text = "Place heroes on the squares; the first one leads until you drag another here.";
                LeaderSkill.color = BattleView.MissGrey;
            }
            else
            {
                var def = data.Heroes[leader];
                Face(spotFace, def, 72, FaceFor?.Invoke(def, HeroFace.Shape.Square));
                LeaderName.text = def.Name;
                LeaderName.color = Color.white;
                LeaderTag.gameObject.SetActive(true);
                LeaderTag.anchoredPosition = new Vector2(Pad + SpotSize + Pad + LeaderName.preferredWidth + 28, LeaderTag.anchoredPosition.y);
                LeaderSkill.text = SkillText.LeaderSentence(def.Leader);
                LeaderSkill.color = Color.white;
            }
            var skillTop = PanelHeader + (Picker.LeaderChosen ? 52 : 90);
            LeaderSkill.rectTransform.Band(skillTop, LeaderHeight - 12, left: Pad + SpotSize + Pad, right: Pad);
        }

        void DrawRows()
        {
            rows.Clear();
            BattleView.Clear(RowsContent);
            float y = RowGap;
            var synergies = Synergies.Of(Picker, data);
            if (LitRow >= synergies.Count) { LitRow = -1; lit.Clear(); }
            if (synergies.Count == 0)
            {
                var none = BattleView.Label("Nothing yet", RowsContent, "Place heroes to see what their leader skill and passives switch on.",
                                            LineSize, BattleView.MissGrey, TextAnchor.UpperLeft);
                none.horizontalOverflow = HorizontalWrapMode.Wrap;
                var r = none.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
                r.sizeDelta = new Vector2(RowWidth - 2 * Pad, LineSize);
                r.sizeDelta = new Vector2(r.sizeDelta.x, Mathf.Max(LineSize, none.preferredHeight));
                r.anchoredPosition = new Vector2(Pad, -y);
                y += r.sizeDelta.y + RowGap;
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

                // The tag's symbol (its first letter in a disc; the crown on the leader's row), the title, ACTIVE or INACTIVE.
                var symbol = BattleView.Panel("Symbol", rect, s.Tag == null && s.State != SynergyState.None ? BattleView.Gold : BattleView.Blue,
                                              s.Tag == null && s.State != SynergyState.None ? BattleView.Spiked : BattleView.Rounded).rectTransform;
                symbol.anchorMin = symbol.anchorMax = symbol.pivot = new Vector2(0, 1);
                symbol.sizeDelta = new Vector2(TagSymbol, TagSymbol);
                symbol.anchoredPosition = new Vector2(RowPad + 4, -(RowPad + 4));   // centred on the title line (RowPad to RowPad + 48)
                if (s.Tag != null)
                    BattleView.Label("Letter", symbol, s.Tag.Substring(0, 1).ToUpperInvariant(), TagTextSize, Color.white, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;

                var title = BattleView.Label("Title", rect, s.Title, LineSize, Color.white, TextAnchor.MiddleLeft);
                title.fontStyle = FontStyle.Bold;
                title.rectTransform.Band(RowPad, RowPad + 48, left: RowPad + 4 + TagSymbol + 12, right: 190);
                var state = BattleView.Label("State", rect, s.State == SynergyState.Active ? "ACTIVE" : s.State == SynergyState.Inactive ? "INACTIVE" : "",
                                             TagTextSize, s.State == SynergyState.Active ? OnGreen : BattleView.MissGrey, TextAnchor.MiddleRight);
                state.fontStyle = FontStyle.Bold;
                state.rectTransform.Band(RowPad, RowPad + 48, left: RowWidth - 190, right: Pad);

                var words = BattleView.Label("Words", rect, s.Words, LineSize, s.State == SynergyState.Inactive ? BattleView.MissGrey : Color.white, TextAnchor.UpperLeft);
                words.horizontalOverflow = HorizontalWrapMode.Wrap;
                var wr = words.rectTransform;
                wr.anchorMin = wr.anchorMax = wr.pivot = new Vector2(0, 1);
                // Measured a little narrower than drawn: the wrap is worked out at the canvas's scale, so on another screen size
                // a line can wrap one word earlier; the slack keeps the row tall enough either way.
                var wordsWidth = RowWidth - (RowPad + 4 + TagSymbol + 12) - Pad;
                wr.sizeDelta = new Vector2(wordsWidth - MeasureSlack, LineSize);
                var wordsHeight = Mathf.Max(LineSize, words.preferredHeight);
                wr.sizeDelta = new Vector2(wordsWidth, wordsHeight);
                wr.anchoredPosition = new Vector2(RowPad + 4 + TagSymbol + 12, -(RowPad + 52));

                var height = RowPad + 52 + wordsHeight + RowPad;
                rect.sizeDelta = new Vector2(RowWidth, height);
                rows.Add(new Row { Data = s, Rect = rect, Button = button, Back = back, Title = title, Words = words, State = state, Top = y });
                y += height + RowGap;
            }
            RowsContent.sizeDelta = new Vector2(RowWidth, y);
        }

        /// <summary>The rows' full height, and whether they are taller than their panel (then they scroll).</summary>
        public float RowsHeightNow => RowsContent.sizeDelta.y;
        public bool RowsScroll => RowsHeightNow > ViewportHeight;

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
            Picker.TapRoster(hero);
            Redraw();
        }

        /// <summary>A tap on one of the ten cards: place the held hero there (a taken card swaps), or pick a placed hero up.</summary>
        public void TapSlot(string square)
        {
            ClearLit();
            Picker.TapSquare(square);
            Redraw();
        }

        /// <summary>A tap on the leader spot: a placed hero you lifted becomes the leader and goes back to their square (Q7).</summary>
        public void TapLeaderSpot()
        {
            ClearLit();
            Picker.MakeLeader(Picker.Held);
            Redraw();
        }

        public void TapRemove(string square)
        {
            ClearLit();
            Picker.Remove(square);
            Redraw();
        }

        /// <summary>A tap on a synergy row lights every hero in it; the same row again, or any other tap, puts them out.</summary>
        public void TapRow(int index)
        {
            if (index < 0 || index >= rows.Count) return;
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
            Picker.Drop(hero, square);   // null square: just lets go (TeamPicker.Drop)
            Redraw();
        }

        /// <summary>A drag ended on the leader spot: a placed hero leads (and keeps their square); a roster hero is ignored (Q7).</summary>
        public void DropOnLeader(string hero)
        {
            EndDrag();
            if (hero == null) return;
            ClearLit();
            if (!Picker.MakeLeader(hero)) Picker.Drop(hero, null);   // ignored: the hand is just emptied
            Redraw();
        }

        void EndDrag()
        {
            Dragging = null;
            Ghost.gameObject.SetActive(false);
        }
    }
}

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
    /// Team select in the ink look (01 Vision <i>Ink look</i>, step 6, OWNER 2026-12-22; 02 GDD 17.2; 03 Architecture 14.3): the
    /// second view of the one Battle scene, built by code and drawn over the battle while you pick. It only draws
    /// <see cref="TeamPicker"/> and <see cref="Synergies"/> and sends the picker your taps, drags and drops; every placing rule
    /// lives there.
    ///
    /// Left: the leader, large, over a stroke of paint; the whole figure is the <b>leader spot</b> (drop a placed hero there, or
    /// tap a placed hero and then the spot: they lead and stay on their square). Middle: your ten squares, the front row on top.
    /// Right: the roster, three across. Bottom band: Team Synergies, three at a time (a tap on one lights its heroes), and
    /// START FIGHT. Press-and-hold on any hero opens the character sheet and places nothing.
    ///
    /// Everything stands in one 1920 x 1080 frame in the middle of the screen; a wider phone only shows more background, and
    /// the band runs on to both sides. All places below are px of that frame, y down from its top, as the still has them.
    /// </summary>
    public sealed class TeamSelectView
    {
        public const float FrameWidth = 1920, FrameHeight = 1080;
        /// <summary>The leader spot, the plate with the leader's words and how wide its lines may be.</summary>
        public static readonly Rect Spot = new Rect(40, 152, 500, 664), WordsPlate = new Rect(40, 626, 500, 190);
        /// <summary>An inked leader stands wide, past the plate's ragged end: drawn down to here, so no loose piece of a boot shows there (B140).</summary>
        public const float InkedFoot = 660;
        public const float SkillX = 92, SkillWidth = 376;
        /// <summary>The ten squares: one's size, the first one's left edge, the steps, the rows' tops, the dark foot its name stands on.</summary>
        public const float SlotWidth = 158, SlotHeight = 256, SlotX = 548, SlotStep = 168, FrontTop = 222, BackTop = 548, Foot = 44;
        /// <summary>How far a lifted hero's card rises, and the remove cross's touch box (17.1).</summary>
        public const float Lift = 10, RemoveTouch = 120;
        /// <summary>The roster's panel, the part its heroes stand in, one hero's cell and the face in it.</summary>
        public static readonly Rect RosterPanel = new Rect(1412, 166, 440, 718), RosterArea = new Rect(1412, 310, 440, 564);
        /// <summary>Free room under the last row of a list that scrolls, so the panel's torn edge never cuts it (B141).</summary>
        public const float RowUnder = 24;
        public const float CellWidth = 138, CellHeight = 186, CellX = 7, CellY = 14, Ring = 102;
        /// <summary>The touch boxes of search and TAGS (their looks are 60 high in them), then the chips'.</summary>
        public const float FindTop = 170, FindHeight = 130, SearchRight = 1706, ChipHeight = 120;
        /// <summary>The bottom band's top (its torn edge starts 30 px higher) and the synergy columns: their top, height and step.</summary>
        public const float BandTop = 836, ColumnX = 90, ColumnTop = 922, ColumnHeight = 142, ColumnStep = 392, FirstWider = 30;
        public const int ColumnsShown = 3;
        public static readonly Rect StartBox = new Rect(1300, 908, 540, 142);
        /// <summary>17.1: no word on the screen is smaller.</summary>
        public const int SmallestWords = 32;

        internal static readonly Color Dim = new Color32(176, 176, 184, 255), Words = new Color32(206, 206, 212, 255), Gold = SettingsPanel.InkGold,
                              Steel = new Color32(58, 92, 144, 255), Slate = new Color32(66, 71, 86, 255), Cloth = new Color32(33, 35, 45, 255),
                              Green = new Color32(24, 112, 56, 255), ClassWord = new Color32(214, 210, 204, 255), RingBlue = new Color32(94, 136, 194, 255), FaceBlue = new Color32(70, 90, 128, 255);
        /// <summary>A placed hero in the roster keeps this much of their colours; the hero in your fingers is this faint where they were.</summary>
        public const float PlacedDim = 0.55f, DraggedAlpha = 0.45f;

        // ---- what is built ----------------------------------------------------------------------------------------------

        public GameObject Root { get; private set; }
        public bool Visible => Root != null && Root.activeSelf;
        /// <summary>The 1920 x 1080 frame.</summary>
        public RectTransform Frame { get; private set; }
        public Text Title { get; private set; }
        public Text Hint { get; private set; }
        /// <summary>UNKNOWN what it opens: there is no screen before team select yet.</summary>
        public UnityEngine.UI.Button BackButton { get; private set; }

        /// <summary>One roster hero.</summary>
        public sealed class Card
        {
            public string Hero;
            public RectTransform Rect;
            public UnityEngine.UI.Button Button;
            public Image Ring;
            public Text Name, Class, Level;
            public GameObject ClassIcon, Check;
            public CanvasGroup Group;
            public Hold Hold;
            public Drag Drag;
            public bool Dimmed;
            /// <summary>Every picture and word of the card but the check, with its own colour.</summary>
            public (Graphic Part, Color Colour)[] Parts;
        }

        /// <summary>One of your ten squares. The box, its tap, hold and drag are made once; what is on it is drawn again at every change, under <see cref="Content"/>.</summary>
        public sealed class Slot
        {
            public string Square;
            public RectTransform Rect, Content;
            public CanvasGroup Group;
            public UnityEngine.UI.Button Button;
            public Hold Hold;
            public Drag Drag;
            /// <summary>The pen lines round the card; none on an empty square, which has its own.</summary>
            public Image Frame;
            // Drawn for a placed hero (null on an empty square):
            public string Hero;
            public Text Name, Count;
            public GameObject ClassIcon, Crown, Shield;
            public UnityEngine.UI.Button RemoveButton;
            // Drawn on an empty square:
            public Text EmptyName;
        }

        /// <summary>One synergy as drawn: a column of the bottom band.</summary>
        public sealed class Row
        {
            public SynergyRow Data;
            public RectTransform Rect;
            public UnityEngine.UI.Button Button;
            public Text Title, Words, State;
            public GameObject LitLine, Divider;
        }

        readonly List<Card> cards = new List<Card>();
        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
        readonly List<Row> rows = new List<Row>();
        readonly HashSet<string> lit = new HashSet<string>();

        public IReadOnlyList<Card> Cards => cards;
        /// <summary>Square → its card, all ten, F1–F5 then B1–B5.</summary>
        public IReadOnlyDictionary<string, Slot> Slots => slots;
        public IReadOnlyList<Row> Rows => rows;
        /// <summary>The heroes a tapped synergy lights (empty when none is tapped).</summary>
        public IReadOnlyCollection<string> Lit => lit;
        /// <summary>The synergy whose heroes are lit, or -1.</summary>
        public int LitRow { get; private set; } = -1;
        /// <summary>The first synergy of the three on screen.</summary>
        public int FirstRow { get; private set; }

        /// <summary>The leader spot: a drop target and a tap target (Q7).</summary>
        public RectTransform LeaderSpot { get; private set; }
        public Image LeaderFigure { get; private set; }
        /// <summary>The window an inked leader is drawn in (<see cref="InkedFoot"/>).</summary>
        public RectMask2D LeaderCut { get; private set; }
        public Text LeaderName { get; private set; }
        public RectTransform LeaderTag { get; private set; }
        public Text LeaderSkill { get; private set; }
        /// <summary>"Drag a hero here to lead.", while the leader is only the default.</summary>
        public Text LeaderHint { get; private set; }

        /// <summary>The part of the panel the heroes show in, the box they stand in (it moves when there are more than fit), the thin bar that says where you are, and "n / 5".</summary>
        public RectTransform RosterBox { get; private set; }
        public RectTransform RosterContent { get; private set; }
        public ScrollRect RosterScroll { get; private set; }
        public Image ScrollMark { get; private set; }
        public Text RosterCount { get; private set; }

        /// <summary>The line beside TEAM SYNERGIES: a hint, or which of them show.</summary>
        public Text SynergyHint { get; private set; }
        public Text NoSynergies { get; private set; }
        public UnityEngine.UI.Button EarlierRows { get; private set; }
        public UnityEngine.UI.Button LaterRows { get; private set; }
        public Drag SynergySwipe { get; private set; }

        public UnityEngine.UI.Button StartButton { get; private set; }
        public Text StartTitle { get; private set; }
        /// <summary>"Pick n more" under the grey START FIGHT.</summary>
        public Text StartText { get; private set; }
        /// <summary>The hero's card that follows the finger during a drag.</summary>
        public RectTransform Ghost { get; private set; }
        /// <summary>The gold brush behind the square a dragged hero would land on.</summary>
        public Image DropMark { get; private set; }

        /// <summary>One chip under the search box: a chosen tag, or one that what you type could mean.</summary>
        public sealed class Chip
        {
            public RosterFilter.Tag Tag;
            public bool Chosen;
            public RectTransform Rect;
            public UnityEngine.UI.Button Button;
            public Text Words;
        }

        /// <summary>Which heroes show, the box you type in and its small cross, TAGS and the panel it opens, the chips and "No hero found."</summary>
        public RosterFilter Filter { get; private set; }
        public InputField Search { get; private set; }
        public UnityEngine.UI.Button ClearSearch { get; private set; }
        public UnityEngine.UI.Button TagsButton { get; private set; }
        public Text TagsText { get; private set; }
        public TagsPanel Tags { get; private set; }
        public bool TagsOpen => Tags != null && Tags.Root.gameObject.activeSelf;
        public RectTransform ChipRow { get; private set; }
        public IReadOnlyList<Chip> Chips => chips;
        public Text NoHero { get; private set; }

        readonly List<Chip> chips = new List<Chip>();
        RectTransform chipBox;
        CanvasGroup rosterGroup;
        Image tagsStroke, chipFade;
        Image paint, crest, nameStroke, startStroke, rosterFade;
        RectTransform columns;
        PressShrink startPress;
        Transform cardRoot;
        Slot aimed;

        // ---- what it draws, and who hears about it --------------------------------------------------------------------------

        public TeamPicker Picker { get; private set; }
        GameData data;

        /// <summary>A hero's face crop in a shape, and their battle figure (for one without the inked drawing); null without a picture. Set by BattleScreen.</summary>
        public Func<HeroDef, HeroFace.Shape, Sprite> FaceFor;
        public Func<string, Sprite> FigureFor;

        /// <summary>START FIGHT was tapped with five placed.</summary>
        public Action StartTapped;
        /// <summary>A finger has been held 0.4 s on a roster hero or a placed one: open their sheet.</summary>
        public Action<string> HeroHeld;
        /// <summary>The finger lifted after a hold.</summary>
        public Action HoldEnded;
        /// <summary>For the sounds: a hero landed on a square; any other tap that did something.</summary>
        public Action Placed, Tapped;

        /// <summary>The panel of tags opened or closed: the gear is under its shade.</summary>
        public Action<bool> TagsShown;

        /// <summary>The hero being dragged, or null.</summary>
        public string Dragging { get; private set; }

        // ---- building -------------------------------------------------------------------------------------------------------

        /// <summary>Builds the view's boxes under <paramref name="safeArea"/>, hidden, just under the character sheet (so a hold's sheet shows over it).</summary>
        public void Build(RectTransform safeArea, Transform card)
        {
            var root = BattleView.NewRect("Team select", safeArea);
            root.Inset(0);
            Root = root.gameObject;
            var back = Root.AddComponent<Image>();
            back.color = Color.clear;   // the painted team background shows through; it still catches taps, so nothing of the battle under it does
            MakeButton(Root, back).onClick.AddListener(TapElsewhere);   // a tap on bare ground clears a lit synergy
            cardRoot = card;
            if (card != null) root.SetSiblingIndex(card.GetSiblingIndex());

            Frame = BattleView.NewRect("Frame", root);
            Frame.anchorMin = Frame.anchorMax = Frame.pivot = new Vector2(0.5f, 0.5f);
            Frame.sizeDelta = new Vector2(FrameWidth, FrameHeight);
            BuildLeader();
            BuildBand();
            BuildLeaderWords();
            BuildHeader();
            BuildSquares();
            BuildRoster();
            BuildSynergies();
            BuildStart();
            Ghost = BattleView.NewRect("Dragged hero", root);
            Ghost.anchorMin = Ghost.anchorMax = new Vector2(0.5f, 0.5f);
            Ghost.sizeDelta = new Vector2(SlotWidth, SlotHeight);
            Ghost.localScale = new Vector3(1.15f, 1.15f, 1);
            Ghost.localRotation = Quaternion.Euler(0, 0, 6);
            Ghost.gameObject.SetActive(false);
            Root.SetActive(false);
        }

        // An empty box at (x, y) from its parent's top left corner.
        internal static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = BattleView.NewRect(name, parent);
            SettingsPanel.Place(rect, x, y, width, height);
            return rect;
        }

        internal static RectTransform Box(string name, Transform parent, Rect at) => Box(name, parent, at.x, at.y, at.width, at.height);

        // An inked picture whose drawn part fills the box; its file has pad px of air all round. Without the file, a box of the plain colour.
        internal static Image Art(string name, Transform parent, string piece, float x, float y, float width, float height, float pad, Color plain)
        {
            var image = BattleView.Panel(name, parent, plain);
            BattleView.SetKit(image, piece);
            SettingsPanel.Place(image.rectTransform, x - pad, y - pad, width + 2 * pad, height + 2 * pad);
            return image;
        }

        // An inked picture at its drawn size, its middle at (x, y). Nothing without the file.
        internal static Image Mark(string name, Transform parent, string piece, float x, float y, float grow = 1)
        {
            var image = SettingsPanel.Ink(name, parent, piece, x, y, 0, 0, Color.clear);
            image.rectTransform.sizeDelta *= grow;
            return image;
        }

        // A white symbol of the given size in a colour, its middle at (x, y).
        internal static Image Symbol(string name, Transform parent, string piece, float x, float y, float size, Color colour)
        {
            var image = Mark(name, parent, piece, x, y);
            if (image.sprite == null) return image;
            image.color = colour;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        // One line of words between two x's, its middle at y. The box is what the words must fit (tested).
        internal static Text Line(string name, Transform parent, string words, int size, Color colour, TextAnchor anchor, float from, float to, float y)
        {
            var text = BattleView.Label(name, parent, words, size, colour, anchor);
            SettingsPanel.Place(text.rectTransform, from, y - size * 0.65f, to - from, size * 1.3f);
            return text;
        }

        internal static Text Lettered(Text text, float edge)
        {
            BattleView.Lettering(text);
            if (edge > 0) BattleView.InkEdge(text, edge);
            return text;
        }

        // The words' lines this far apart.
        static void Pitch(Text text, float px) => text.lineSpacing = px * text.font.fontSize / (text.font.lineHeight * (float)text.fontSize);

        // A blue brush stroke with a title on it.
        internal static void Label(Transform parent, float x, float y, float width, string words)
        {
            var box = Box(words, parent, x, y, width, 48);
            Art("Stroke", box, "ink_team_label", 0, 0, width, 48, 8, Steel);
            Lettered(Line("Words", box, words, 42, BattleView.InkBone, TextAnchor.MiddleLeft, 20, width - 8, 26), 2);
        }

        internal static UnityEngine.UI.Button MakeButton(GameObject on, Image target)
        {
            var button = on.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            return button;
        }

        // A touch box; what is drawn in it lets taps through.
        internal static UnityEngine.UI.Button Touch(RectTransform rect, Action tapped)
        {
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = MakeButton(rect.gameObject, hit);
            if (tapped != null) button.onClick.AddListener(() => tapped());
            return button;
        }

        internal static PressShrink Shrinks(Component button)
        {
            var press = button.gameObject.AddComponent<PressShrink>();
            press.Darkens = true;
            return press;
        }

        void BuildLeader()
        {
            paint = Art("Paint", Frame, "ink_team_paint", -400, 0, 1200, 864, 0, Color.clear);
            crest = Mark("Crest", Frame, "ink_team_crest", 276, 390);
            LeaderCut = Box("Leader cut", Frame, 0, 0, 1200, InkedFoot).gameObject.AddComponent<RectMask2D>();
            LeaderCut.softness = new Vector2Int(0, 14);
            LeaderFigure = BattleView.Panel("Leader", LeaderCut.transform, Color.white);
            LeaderSpot = Box("Leader spot", Frame, Spot);
            Touch(LeaderSpot, TapLeaderSpot);
        }

        void BuildLeaderWords()
        {
            var plate = Box("Leader words", Frame, WordsPlate);
            Art("Plate", plate, "ink_team_words", 0, 0, WordsPlate.width, WordsPlate.height, 4, Cloth);
            nameStroke = Art("Name stroke", plate, "ink_team_name", 26, -12, 354, 60, 8, Steel);
            LeaderName = Lettered(Line("Name", plate, "", 58, BattleView.InkBone, TextAnchor.MiddleLeft, 50, 370, 20), 3);
            LeaderTag = Box("LEADER tag", plate, 256, 0, 150, 34);
            Art("Stroke", LeaderTag, "ink_team_leader", 0, 0, 150, 34, 4, Gold);
            Line("Text", LeaderTag, "LEADER", 34, HeroFigure.Ink, TextAnchor.MiddleCenter, 4, 146, 18);
            LeaderSkill = BattleView.Label("Leader skill", plate, "", 38, BattleView.InkBone, TextAnchor.UpperLeft);
            LeaderSkill.horizontalOverflow = HorizontalWrapMode.Wrap;
            LeaderHint = Line("Drag here", plate, InviteWords, 34, Gold, TextAnchor.MiddleLeft, SkillX - WordsPlate.x, SkillX - WordsPlate.x + SkillWidth, 166);
        }

        void BuildBand()
        {
            // The torn edge's picture repeats sideways, past the safe area to both of the screen's edges.
            // The band is higher than the picture: the same picture upside down goes on under it, its torn edge below the screen.
            BattleView.Panel("Band foot", Frame, BattleView.BandInk).rectTransform.Band(FrameHeight - 40, 2 * FrameHeight, -FrameWidth, -FrameWidth);
            foreach (var flip in new[] { 1, -1 })
            {
                var band = BattleView.Panel("Band", Frame, BattleView.BandInk);
                BattleView.SetKit(band, "ink_band");
                band.type = Image.Type.Tiled;
                var top = BandTop - 30 + (flip < 0 ? BattleView.RailHeight : 0);
                band.rectTransform.Band(top, top + BattleView.RailHeight, -FrameWidth, -FrameWidth);
                band.rectTransform.localScale = new Vector3(1, flip, 1);
            }
        }

        void BuildHeader()
        {
            var back = Box("Back", Frame, 78, 20, 144, 144);
            Mark("Plate", back, "ink_gear_plate", 72, 72);
            Symbol("Icon", back, "ink_back", 72, 72, 74, BattleView.InkBone);
            BackButton = Touch(back, null);
            Shrinks(BackButton);
            Art("Title stroke", Frame, "ink_title", 254, 36, 628, 112, 8, Steel);
            Title = Lettered(Line("Title", Frame, "PICK YOUR FIVE", 92, BattleView.InkBone, TextAnchor.MiddleLeft, 296, 820, 96), 3);
            Art("Hint stroke", Frame, "ink_team_hint", 868, 46, 822, 94, 4, Cloth);
            Hint = BattleView.Label("Hint", Frame, "", 35, BattleView.InkBone, TextAnchor.MiddleLeft);
            SettingsPanel.Place(Hint.rectTransform, 900, 50, 770, 88);
            Pitch(Hint, 40);
        }

        void BuildSquares()
        {
            foreach (var top in new[] { FrontTop, BackTop })   // a soft dark stroke behind each row
                Art("Row stroke", Frame, "ink_team_hint", SlotX - 16, top - 8, 4 * SlotStep + SlotWidth + 38, SlotHeight + 20, 4, Cloth).color = new Color(0.6f, 0.55f, 0.55f, 0.9f);
            Label(Frame, SlotX, 166, 230, "FRONT ROW");
            Label(Frame, SlotX, 492, 230, "BACK ROW");
            Art("Closer stroke", Frame, "ink_team_hint", 804, 170, 426, 41, 4, Cloth);
            Line("Closer", Frame, "CLOSER TO THE ENEMY", 34, BattleView.InkBone, TextAnchor.MiddleCenter, 830, 1170, 191);
            DropMark = Mark("Drop mark", Frame, "ink_team_target", 0, 0);
            DropMark.gameObject.SetActive(false);

            for (var i = 0; i < Rules.Board.Squares.Count; i++)
            {
                var square = Rules.Board.Squares[i];
                var rect = Box(square, Frame, SlotX + i % 5 * SlotStep, Rules.Board.IsFront(square) ? FrontTop : BackTop, SlotWidth, SlotHeight);
                var slot = new Slot { Square = square, Rect = rect, Group = rect.gameObject.AddComponent<CanvasGroup>() };
                slot.Button = Touch(rect, null);
                slot.Content = BattleView.NewRect("Content", rect);
                slot.Content.Inset(0);
                (slot.Hold, slot.Drag) = Handle(slot.Button, () => Picker?.HeroAt(square), _ => true, () => TapSlot(square));
                slots[square] = slot;
            }
        }

        // The hold, the drag and the tap of a box with a hero in it. The click that ends a hold or a drag is not a tap.
        (Hold, Drag) Handle(UnityEngine.UI.Button button, Func<string> heroIn, Func<string, bool> mayDrag, Action tapped)
        {
            var hold = button.gameObject.AddComponent<Hold>();
            hold.Started = () => { if (heroIn() is string hero) HeroHeld?.Invoke(hero); };
            hold.Ended = () => HoldEnded?.Invoke();
            var drag = button.gameObject.AddComponent<Drag>();
            drag.Began = screen =>
            {
                if (!(heroIn() is string hero) || !mayDrag(hero)) return false;
                BeginDrag(hero, screen);
                return true;
            };
            drag.Moved = MoveGhost;
            drag.Ended = DropAt;
            button.onClick.AddListener(() =>
            {
                var held = hold.ConsumeClick();
                var dragged = drag.ConsumeClick();
                if (!held && !dragged) tapped();
            });
            return (hold, drag);
        }

        void BuildRoster()
        {
            var roster = BattleView.NewRect("Your heroes", Frame);
            roster.Inset(0);
            rosterGroup = roster.gameObject.AddComponent<CanvasGroup>();
            var panel = Box("Roster panel", roster, RosterPanel);
            var cloth = Art("Cloth", panel, "ink_team_roster", 0, 0, RosterPanel.width, RosterPanel.height, 24, Cloth);
            cloth.raycastTarget = true;   // a tap between two heroes does nothing
            Label(panel, 10, 8, 286, "YOUR HEROES");
            RosterCount = Line("Count", panel, "", 46, Gold, TextAnchor.MiddleRight, 300, RosterPanel.width - 22, 34);
            RosterBox = Box("Roster", roster, RosterArea);
            RosterBox.gameObject.AddComponent<Image>().color = Color.clear;   // a swipe between two heroes scrolls too
            RosterBox.gameObject.AddComponent<RectMask2D>();
            RosterContent = Box("Heroes", RosterBox, 0, 0, RosterArea.width, 0);
            RosterScroll = RosterBox.gameObject.AddComponent<ScrollRect>();
            RosterScroll.viewport = RosterBox;
            RosterScroll.content = RosterContent;
            RosterScroll.horizontal = false;
            RosterScroll.onValueChanged.AddListener(_ => ShowScroll());
            rosterFade = Art("More below", roster, "ink_team_fade", RosterArea.x + 6, RosterArea.yMax - 40, RosterArea.width - 12, 40, 0, Color.clear);
            ScrollMark = Art("Scroll mark", roster, "ink_team_scroll", RosterPanel.xMax - 13, RosterArea.y, 8, 100, 2, BattleView.InkBone);
            BuildSearch(roster);
        }

        // The search box, TAGS and under them the row of chips: the tags you chose and the ones what you type could mean.
        void BuildSearch(RectTransform roster)
        {
            var box = Box("Search", roster, RosterPanel.x, FindTop, SearchRight - RosterPanel.x, FindHeight);
            const float middle = 268 - FindTop;
            Art("Stroke", box, "ink_team_search", 14, middle - 30, 276, 60, 5, Slate);
            Symbol("Lens", box, "ink_team_lens", 47, middle + 1, 52, BattleView.InkBone);
            box.gameObject.AddComponent<Image>().color = Color.clear;
            Search = box.gameObject.AddComponent<InputField>();
            Search.transition = Selectable.Transition.None;
            Search.placeholder = Line("Hint", box, "Search", 38, Dim, TextAnchor.MiddleLeft, 76, 240, middle + 2);
            Search.textComponent = Line("Typed", box, "", 38, BattleView.InkBone, TextAnchor.MiddleLeft, 76, 230, middle + 2);
            Search.textComponent.supportRichText = false;
            Search.lineType = InputField.LineType.SingleLine;
            Search.characterLimit = 20;
            Search.shouldHideMobileInput = true;   // the words show in this box, not in a second one over the keyboard
            Search.customCaretColor = true;
            Search.caretColor = Gold;
            Search.caretWidth = 4;
            Search.selectionColor = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
            Search.onValueChanged.AddListener(words => { Filter.Query = words; Refilter(); });
            var cross = Box("Clear search", roster, SearchRight - 72, FindTop, 72, FindHeight);
            Symbol("Cross", cross, "ink_team_x", 40, middle, 22, BattleView.InkBone);
            ClearSearch = Touch(cross, () => { Tapped?.Invoke(); Search.text = ""; });

            var tags = Box("TAGS", roster, SearchRight, FindTop, RosterPanel.xMax - SearchRight, FindHeight);
            tagsStroke = Art("Stroke", tags, "ink_team_tags", 6, middle - 31, 128, 62, 5, Slate);
            TagsText = Lettered(Line("Words", tags, "TAGS", 38, BattleView.InkBone, TextAnchor.MiddleCenter, 10, 132, middle + 1), 0);
            TagsButton = Touch(tags, () => OpenTags(true));
            Shrinks(TagsButton);

            ChipRow = Box("Chips", roster, RosterPanel.x, FindTop + FindHeight, RosterPanel.width - 12, ChipHeight);
            ChipRow.gameObject.AddComponent<Image>().color = Color.clear;
            ChipRow.gameObject.AddComponent<RectMask2D>();
            chipBox = Box("All", ChipRow, 0, 0, 0, ChipHeight);
            var swipe = ChipRow.gameObject.AddComponent<ScrollRect>();   // sideways, when they are longer than the panel
            swipe.viewport = ChipRow;
            swipe.content = chipBox;
            swipe.vertical = false;
            chipFade = Art("More chips", roster, "ink_team_fade", 0, 0, ChipHeight - 20, 60, 0, Color.clear);   // the fade on its side
            chipFade.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            chipFade.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
            chipFade.rectTransform.anchoredPosition = new Vector2(RosterPanel.xMax - 42, -(FindTop + FindHeight + ChipHeight / 2));
            swipe.onValueChanged.AddListener(_ => ShowChipFade());

            NoHero = Line("No hero", roster, "No hero found.", 38, BattleView.InkBone, TextAnchor.MiddleCenter, RosterPanel.x + 10, RosterPanel.xMax - 10, 491);
            Line("Try", NoHero.transform, "Try another name or tag.", 36, Dim, TextAnchor.MiddleCenter, 0, RosterPanel.width - 20, 45 + 25);
        }

        // One chip: a chosen tag (gold edge, a tap takes it away) or a tag to add. The whole chip and half the gaps, 120 high, is its touch.
        float MakeChip(RosterFilter.Tag tag, bool chosen, float x)
        {
            var box = Box(tag.Name, chipBox, x - 6, 0, 0, ChipHeight);
            var stroke = Art("Stroke", box, chosen ? "ink_team_chip" : "ink_team_tags", 6, ChipHeight / 2 - 28, 100, 56, 4, Slate);
            var words = Line("Words", box, chosen ? tag.Name : "+ " + tag.Name, 36, chosen ? Gold : BattleView.InkBone, TextAnchor.MiddleLeft, 26, 100, ChipHeight / 2 + 1);
            var text = Mathf.Ceil(words.preferredWidth);
            var width = text + (chosen ? 74 : 40);
            words.rectTransform.sizeDelta = new Vector2(text + 1, words.rectTransform.sizeDelta.y);
            stroke.rectTransform.sizeDelta = new Vector2(width + 8, stroke.rectTransform.sizeDelta.y);
            box.sizeDelta = new Vector2(width + 12, ChipHeight);
            if (chosen) Symbol("Cross", box, "ink_team_x", 6 + width - 27, ChipHeight / 2, 22, Gold);
            chips.Add(new Chip { Tag = tag, Chosen = chosen, Rect = box, Words = words, Button = Touch(box, () => TapChip(tag)) });
            return x + width + 12;
        }

        /// <summary>A chosen tag's chip takes it away; a suggested one adds it, and what you typed has done its work.</summary>
        void TapChip(RosterFilter.Tag tag)
        {
            Tapped?.Invoke();
            Filter.Toggle(tag);
            if (Filter.Chosen.Contains(tag))
            {
                Search.SetTextWithoutNotify("");
                Filter.Query = "";
            }
            Refilter();
        }

        /// <summary>The panel of tags, over everything but the roster, which shows at once what each tag leaves.</summary>
        public void OpenTags(bool open)
        {
            if (open == TagsOpen) return;
            Tapped?.Invoke();
            ShowTags(open);
        }

        void ShowChipFade() => chipFade.enabled = chips.Count > 0 && chipBox.anchoredPosition.x + chipBox.sizeDelta.x > ChipRow.sizeDelta.x + 4;

        void ShowTags(bool open)
        {
            Tags.Root.gameObject.SetActive(open);
            if (open)
            {
                Tags.Root.SetAsLastSibling();
                rosterGroup.transform.SetAsLastSibling();
                Tags.Scroll.content.anchoredPosition = Vector2.zero;
            }
            rosterGroup.blocksRaycasts = !open;   // lit, but a tap there falls on the shade and closes the panel
            TagsShown?.Invoke(open);
        }

        // Another search or other tags: the roster again from its top.
        void Refilter()
        {
            chips.Clear();
            BattleView.Clear(chipBox);
            var x = 16f;
            foreach (var tag in Filter.Suggestions) x = MakeChip(tag, false, x);
            foreach (var tag in Filter.Chosen) x = MakeChip(tag, true, x);
            chipBox.sizeDelta = new Vector2(Mathf.Max(x, ChipRow.sizeDelta.x), ChipHeight);
            chipBox.anchoredPosition = Vector2.zero;
            ChipRow.gameObject.SetActive(chips.Count > 0);
            ShowChipFade();

            var on = Filter.Chosen.Count > 0;
            BattleView.SetKit(tagsStroke, on ? "ink_team_tags_on" : "ink_team_tags");
            TagsText.text = on ? "TAGS " + Filter.Chosen.Count : "TAGS";
            TagsText.color = on ? (Color)HeroFigure.Ink : BattleView.InkBone;
            ClearSearch.gameObject.SetActive(Search.text != "");
            foreach (var card in cards) card.Rect.gameObject.SetActive(Filter.Shows(data.Heroes[card.Hero]));
            var shown = cards.Count(c => c.Rect.gameObject.activeSelf);
            NoHero.gameObject.SetActive(shown == 0);
            Tags.Redraw(shown);
            SizeRoster(shown);
        }

        // As high as its heroes; it scrolls only when they don't all fit. The chips take its first 110 px.
        void SizeRoster(int shown)
        {
            var place = 0;
            foreach (var card in cards.Where(c => c.Rect.gameObject.activeSelf))
            {
                card.Rect.anchoredPosition = new Vector2(CellX + place % 3 * CellWidth, -CellY - place / 3 * CellHeight);
                place++;
            }
            var top = chips.Count > 0 ? FindTop + FindHeight + ChipHeight : RosterArea.y;
            SettingsPanel.Place(RosterBox, RosterArea.x, top, RosterArea.width, RosterArea.yMax - top);
            var rows = (shown + 2) / 3;
            var high = CellY + rows * CellHeight - 10;
            RosterScroll.vertical = high > RosterBox.sizeDelta.y;
            RosterContent.sizeDelta = new Vector2(RosterArea.width, high + (RosterScroll.vertical ? RowUnder : 0));
            RosterScroll.StopMovement();
            RosterContent.anchoredPosition = Vector2.zero;
            ShowScroll();
        }

        void ShowScroll()
        {
            float shown = RosterBox.sizeDelta.y, all = RosterContent.sizeDelta.y, end = all - shown;
            ScrollMark.gameObject.SetActive(RosterScroll.vertical);
            rosterFade.enabled = RosterScroll.vertical && RosterContent.anchoredPosition.y < end - 4;
            if (!RosterScroll.vertical) return;
            var high = shown * shown / all;
            var top = RosterArea.yMax - shown + (shown - high) * Mathf.Clamp01(RosterContent.anchoredPosition.y / end);
            SettingsPanel.Place(ScrollMark.rectTransform, ScrollMark.rectTransform.anchoredPosition.x, top - 2, ScrollMark.rectTransform.sizeDelta.x, high + 4);
        }

        void BuildSynergies()
        {
            // The columns stand in the swipe's area: a finger that goes down on one and moves reaches the swipe, not the column's tap (B139).
            var area = Box("Team synergies", Frame, ColumnX - 8, 856, 1210, FrameHeight - 856);
            area.gameObject.AddComponent<Image>().color = Color.clear;
            SynergySwipe = area.gameObject.AddComponent<Drag>();
            float from = 0;
            SynergySwipe.Began = screen => { from = screen.x; return true; };
            SynergySwipe.Ended = screen =>
            {
                var moved = (screen.x - from) / area.lossyScale.x;
                if (Mathf.Abs(moved) >= ColumnStep / 6) ShowRowsFrom(FirstRow - (int)Mathf.Sign(moved));
            };
            Label(Frame, ColumnX, 862, 330, "TEAM SYNERGIES");
            SynergyHint = Line("Synergy hint", Frame, "", 34, Dim, TextAnchor.MiddleLeft, 450, 1060, 887);
            NoSynergies = Line("Nothing yet", Frame, "Place heroes to see bonuses.", 42, Dim, TextAnchor.MiddleLeft, 100, 1240, 986);
            columns = Box("Columns", area, 8, ColumnTop - 856, 3 * ColumnStep + FirstWider, ColumnHeight);
            EarlierRows = Arrow("Earlier", 1060, 140, 100, false, -1);
            LaterRows = Arrow("Later", 1200, 100, 40, true, 1);
        }

        // Its touch box is as big as its place allows; the swipe does the same.
        UnityEngine.UI.Button Arrow(string name, float x, float width, float at, bool right, int by)
        {
            var box = Box(name, Frame, x, 842, width, 80);
            var button = Touch(box, () => { Tapped?.Invoke(); ShowRowsFrom(FirstRow + by); });
            var picture = Mark("Picture", box, "ink_team_arrow", at, 44);
            picture.rectTransform.localScale = new Vector3(right ? 1 : -1, 1, 1);
            return button;
        }

        void BuildStart()
        {
            var box = Box("Start fight", Frame, StartBox);
            StartButton = Touch(box, TapStart);
            startPress = Shrinks(StartButton);
            startStroke = Art("Stroke", box, "ink_button_quit", 0, 0, StartBox.width, StartBox.height, 13, Slate);
            StartTitle = Lettered(Line("Title", box, "START FIGHT", 92, HeroFigure.Ink, TextAnchor.MiddleCenter, 20, StartBox.width - 20, 0), 2);
            StartText = Line("Pick more", box, "", 44, Gold, TextAnchor.MiddleCenter, 20, StartBox.width - 20, 110);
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
                MakeCards(picker.Roster);
            }
            Picker = picker;
            ClearLit();
            FirstRow = 0;
            Root.SetActive(true);
            Filter.ClearTags();   // every visit starts with all your heroes
            Filter.Query = "";
            Search.SetTextWithoutNotify("");
            ShowTags(false);
            Refilter();
            Root.transform.SetAsLastSibling();
            if (cardRoot != null) cardRoot.SetAsLastSibling();   // the hold's sheet stays over team select
            Redraw();
        }

        public void Hide()
        {
            if (Ghost != null) EndDrag();
            if (Tags != null) ShowTags(false);
            if (Root != null) Root.SetActive(false);
        }

        void MakeCards(IReadOnlyList<string> roster)
        {
            Filter = new RosterFilter(data);
            if (Tags != null) UnityEngine.Object.DestroyImmediate(Tags.Root.gameObject);
            Tags = new TagsPanel(Frame, Filter, () => { Tapped?.Invoke(); Refilter(); }, () => OpenTags(false));
            cards.Clear();
            BattleView.Clear(RosterContent);
            foreach (var id in roster)
            {
                var hero = data.Heroes[id];
                var rect = Box(hero.Name, RosterContent, 0, 0, CellWidth, CellHeight);
                var card = new Card { Hero = id, Rect = rect, Group = rect.gameObject.AddComponent<CanvasGroup>(), Button = Touch(rect, null) };
                rect.gameObject.AddComponent<PressShrink>();
                const float middle = CellWidth / 2, ringY = Ring / 2;
                var portrait = BattleView.Portrait(rect, true, Ring, 44);
                portrait.Rect.anchorMin = portrait.Rect.anchorMax = new Vector2(0, 1);
                portrait.Rect.anchoredPosition = new Vector2(middle, -ringY);
                portrait.Face.sprite = BattleView.Ui("ink_face_" + id) ?? FaceFor?.Invoke(hero, HeroFace.Shape.Square);
                portrait.Face.enabled = portrait.Face.sprite != null;
                portrait.Initials.text = portrait.Face.enabled ? "" : BattleView.Initials(hero.Name);
                portrait.Rect.Find("Inside").GetComponent<Image>().color = FaceBlue;
                card.Ring = portrait.Ring;
                card.Ring.color = RingBlue;

                var levelY = Ring - 6;
                Art("Level", rect, "ink_team_foot", middle - 56, levelY - 19, 114, 39, 3, HeroFigure.Ink);
                card.Level = Line("LVL", rect, LevelWords, 34, BattleView.InkBone, TextAnchor.MiddleLeft, middle - 48, middle + 26, levelY + 1);
                Mark("Star", rect, "ink_team_star", middle + 40, levelY);
                card.ClassIcon = ClassMark(rect, hero, middle - 45, 14, 32);
                card.Name = Lettered(Line("Name", rect, hero.ShortName.ToUpperInvariant(), 34, BattleView.InkBone, TextAnchor.MiddleCenter, 0, CellWidth, levelY + 40), 3);
                card.Class = Line("Class", rect, data.Classes[hero.Class].Name, 33, ClassWord, TextAnchor.MiddleCenter, 0, CellWidth, levelY + 69);
                BattleView.InkEdge(card.Class, 2);
                card.Parts = rect.GetComponentsInChildren<Graphic>().Where(g => g.gameObject != rect.gameObject).Select(g => (g, g.color)).ToArray();
                card.Check = Mark("Check", rect, "ink_team_check", middle + 43, 14).gameObject;
                (card.Hold, card.Drag) = Handle(card.Button, () => id, hero_ => !Picker.IsPlaced(hero_), () => TapRoster(id));   // a placed hero's card does nothing (R48 a)
                card.Drag.Scroller = RosterScroll;
                cards.Add(card);
            }
        }

        // The hero's class symbol on a dark dab.
        static GameObject ClassMark(Transform parent, HeroDef hero, float x, float y, float size)
        {
            var dab = Mark("Class icon", parent, "ink_team_dab", x, y, (size + 8) / 42);
            var symbol = Symbol("Icon", dab.transform, "ink_class_" + hero.Class.ToLowerInvariant(), 0, 0, size, BattleView.InkBone);
            symbol.rectTransform.anchorMin = symbol.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return dab.gameObject;
        }

        /// <summary>Draws everything again from the picker.</summary>
        public void Redraw()
        {
            if (Picker == null) return;
            DrawRoster();
            var badges = Picker.Bonuses.ToDictionary(b => b.Hero.Id, b => b.Badge);
            foreach (var slot in slots.Values) DrawSlot(slot, badges);
            DrawLeader();
            DrawRows();
            Hint.text = "Drag heroes to the squares, or tap a hero and then a square.\n" + (Picker.LeaderChosen ? ChangeLeaderWords : LeadWords);
            DrawStart();
        }

        void DrawRoster()
        {
            RosterCount.text = Picker.Count + " / " + TeamPicker.TeamSize;
            foreach (var card in cards)
            {
                card.Dimmed = Picker.IsPlaced(card.Hero);
                var held = Picker.Held == card.Hero && !card.Dimmed;
                foreach (var (part, colour) in card.Parts)
                {
                    var c = held && (part == card.Ring || part == card.Name) ? Gold : colour;
                    if (card.Dimmed) c = new Color(c.r * PlacedDim, c.g * PlacedDim, c.b * PlacedDim, c.a);
                    part.color = c;
                }
                card.Check.SetActive(card.Dimmed);
            }
        }

        // A hero's card as on a square and under the finger: the blue cloth, the face, the dark foot with the name, the class.
        Text DrawHero(RectTransform parent, HeroDef hero, Color nameColour)
        {
            Art("Cloth", parent, "ink_team_card", 0, 0, SlotWidth, SlotHeight, 20, Steel);
            var picture = FaceFor?.Invoke(hero, HeroFace.Shape.Card);   // cut to the card's shape, so it needs no mask
            if (picture != null) BattleView.Panel("Picture", parent, Color.white, picture);
            else BattleView.Label("Initials", parent, BattleView.Initials(hero.Name), 64, BattleView.InkBone, TextAnchor.MiddleCenter);
            Art("Foot", parent, "ink_team_foot", -5, SlotHeight - Foot - 2, SlotWidth + 12, Foot + 7, 4, HeroFigure.Ink);
            ClassMark(parent, hero, 24, 23, 34);
            return Line("Name", parent, hero.ShortName, 36, nameColour, TextAnchor.MiddleCenter, 4, SlotWidth - 4, SlotHeight - Foot / 2 + 2);
        }

        void DrawSlot(Slot slot, IReadOnlyDictionary<string, int> badges)
        {
            BattleView.Clear(slot.Content);
            var hero = slot.Hero = Picker.HeroAt(slot.Square);
            slot.Name = slot.Count = slot.EmptyName = null;
            slot.ClassIcon = slot.Crown = slot.Shield = null;
            slot.RemoveButton = null;
            var top = Rules.Board.IsFront(slot.Square) ? FrontTop : BackTop;
            slot.Rect.anchoredPosition = new Vector2(slot.Rect.anchoredPosition.x, -top + (hero != null && Picker.Held == hero ? Lift : 0));
            if (hero == null)
            {
                Art("Empty", slot.Content, "ink_team_square", 0, 0, SlotWidth, SlotHeight, 20, Cloth);
                slot.EmptyName = Line("Square", slot.Content, slot.Square, 34, Dim, TextAnchor.MiddleCenter, 4, SlotWidth - 4, SlotHeight - Foot / 2);
                slot.Frame = Art("Frame", slot.Content, "ink_team_frame", 0, 0, SlotWidth, SlotHeight, 20, Color.clear);
                ShowFrame(slot);
                return;
            }

            var leads = Picker.Leader == hero;
            slot.Name = DrawHero(slot.Content, data.Heroes[hero], leads ? Gold : BattleView.InkBone);
            slot.ClassIcon = slot.Content.Find("Class icon").gameObject;
            slot.Frame = Art("Frame", slot.Content, "ink_team_frame", 0, 0, SlotWidth, SlotHeight, 20, Color.clear);
            ShowFrame(slot);
            if (Picker.IsShielded(slot.Square))
            {
                var badge = Mark("Shield", slot.Content, "ink_badge_cover_small", 24, 66);
                Symbol("Symbol", badge.transform, "ink_shield", 26, 29, 36, BattleView.InkBone);
                slot.Shield = badge.gameObject;
            }
            if (leads) slot.Crown = Mark("Crown", slot.Content, "ink_crown", SlotWidth / 2, 22).gameObject;
            if (badges.TryGetValue(hero, out var count) && count > 0)
            {
                var strip = Box("Bonus", slot.Content, (SlotWidth - 118) / 2, SlotHeight - Foot - 35, 118, 33);
                Art("Stroke", strip, "ink_team_active", 0, 0, 118, 33, 5, Green);
                slot.Count = Line("Words", strip, "BONUS " + count, 34, BattleView.InkBone, TextAnchor.MiddleCenter, 4, 116, 17);
            }
            const float crossX = SlotWidth - 24, crossY = 23;
            var touch = Box("Remove", slot.Content, crossX - RemoveTouch / 2, crossY - RemoveTouch / 2, RemoveTouch, RemoveTouch);
            Mark("Cross", touch, "ink_team_remove", RemoveTouch / 2, RemoveTouch / 2);
            var square = slot.Square;
            slot.RemoveButton = Touch(touch, () => TapRemove(square));
        }

        // Gold round the leader, a lifted hero and the square a drop would land on; pale round a hero a tapped synergy lights.
        void ShowFrame(Slot slot)
        {
            var gold = slot == aimed || slot.Hero != null && (Picker.Held == slot.Hero || Picker.Leader == slot.Hero);
            BattleView.SetKit(slot.Frame, lit.Contains(slot.Hero) ? "ink_team_frame_bone" : gold ? "ink_team_frame_gold" : "ink_team_frame");
            slot.Frame.enabled = slot.Frame.sprite != null && (slot.Hero != null || gold);
        }

        public const string LeadWords = "Drag a hero onto the leader spot to lead.", ChangeLeaderWords = "Drag another hero onto the leader spot to change leader.";
        /// <summary>PROPOSAL (card 137): the default leader stands on the first filled square, which need not be the first hero placed.</summary>
        public const string EmptyLeaderWords = "The hero on the first filled square leads.";
        public const string InviteWords = "Drag a hero here to lead.";
        /// <summary>L2 option B (OWNER 2026-12-04): every hero shows LVL 1 and one star; they do nothing until growth is designed.</summary>
        public const string LevelWords = "LVL 1";

        void DrawLeader()
        {
            var leader = Picker.Leader;
            var def = leader == null ? null : data.Heroes[leader];
            BattleView.SetKit(paint, def != null ? "ink_team_paint" : "ink_team_paint_empty");
            BattleView.SetKit(nameStroke, def != null ? "ink_team_name" : "ink_team_name_empty");
            crest.enabled = def == null && crest.sprite != null;
            ShowFigure(leader);
            LeaderName.text = def != null ? def.ShortName.ToUpperInvariant() : "NO LEADER YET";
            LeaderName.fontSize = def != null ? 58 : 50;
            LeaderTag.gameObject.SetActive(def != null);
            LeaderTag.anchoredPosition = new Vector2(Mathf.Max(256, 70 + LeaderName.preferredWidth), 0);

            // Two lines at 38 px, or three at 36; the invite under them where there is room.
            LeaderSkill.text = def != null ? KeepUnits(LeaderPanelSentence(def)) : EmptyLeaderWords;
            LeaderSkill.fontSize = 38;
            var lines = Wrap(LeaderSkill, SkillWidth);
            if (lines > 2)
            {
                LeaderSkill.fontSize = 36;
                lines = Wrap(LeaderSkill, SkillWidth);
            }
            var invite = def != null && !Picker.LeaderChosen && lines < 3;
            float pitch = lines > 2 ? 38 : 40, first = (lines > 2 ? 703 : invite ? 698 : 722) - WordsPlate.y;
            Pitch(LeaderSkill, pitch);
            SettingsPanel.Place(LeaderSkill.rectTransform, SkillX - WordsPlate.x, first - LeaderSkill.fontSize * 0.6f, LeaderSkill.rectTransform.sizeDelta.x, lines * pitch + 8);
            LeaderHint.gameObject.SetActive(invite);
            LeaderHint.rectTransform.anchoredPosition = new Vector2(SkillX - WordsPlate.x, -(first + lines * pitch + 2 - LeaderHint.fontSize * 0.65f));
        }

        // The leader as tall and wide as the still's, from their hair down to behind the bottom band.
        void ShowFigure(string hero)
        {
            var inked = hero == null ? null : BattleView.Ui($"ink_{hero}_sheet");
            var picture = hero == null ? null : inked ?? FigureFor?.Invoke(hero);
            LeaderFigure.sprite = picture;
            LeaderFigure.enabled = picture != null;
            LeaderCut.enabled = inked != null;
            if (picture == null) return;
            var body = Body(picture);   // the drawn part; the picture has empty edges
            var scale = Mathf.Min((inked != null ? 830 : 860) / body.height, (Spot.width - 4) / body.width);
            var x = Mathf.Min(276 - body.width * scale / 2, Spot.xMax - body.width * scale);
            SettingsPanel.Place(LeaderFigure.rectTransform, x - body.x * scale, Spot.y - body.y * scale, picture.rect.width * scale, picture.rect.height * scale);
        }

        /// <summary>The drawn part of a tightly cut sprite, in px of its picture, y down from the top.</summary>
        static Rect Body(Sprite picture)
        {
            var points = picture.vertices.Select(v => v * picture.pixelsPerUnit + picture.pivot).ToList();
            float left = points.Min(p => p.x), right = points.Max(p => p.x), low = points.Min(p => p.y), high = points.Max(p => p.y);
            return new Rect(left, picture.rect.height - high, right - left, high - low);
        }

        /// <summary>
        /// Wraps the words into lines at most <paramref name="width"/> px wide and says how many. The last line never has one
        /// word alone if the same number of lines can avoid it.
        /// </summary>
        static int Wrap(Text text, float width)
        {
            int Lines(float at, out bool lonely)
            {
                text.rectTransform.sizeDelta = new Vector2(at, 0);
                var settings = text.GetGenerationSettings(new Vector2(at - 4, 0));   // a little narrower than drawn: another screen's rounding must not wrap it again
                var generator = text.cachedTextGeneratorForLayout;
                generator.Populate(text.text, settings);
                lonely = generator.lineCount > 1 && text.text.IndexOf(' ', generator.lines[generator.lineCount - 1].startCharIdx) < 0;
                return generator.lineCount;
            }
            var lines = Lines(width, out var alone);
            for (var narrow = width - 10; alone && narrow > 250; narrow -= 10)
                if (Lines(narrow, out alone) > lines) break;
            if (alone) lines = Lines(width, out _);
            return lines;
        }

        void DrawRows()
        {
            rows.Clear();
            BattleView.Clear(columns);
            var synergies = Synergies.Of(Picker, data);
            if (LitRow >= synergies.Count) ClearLit();
            for (var i = 0; i < synergies.Count; i++) rows.Add(DrawColumn(synergies[i], i));
            NoSynergies.gameObject.SetActive(rows.Count == 0);
            ShowRowsFrom(FirstRow);
        }

        Row DrawColumn(SynergyRow synergy, int index)
        {
            var width = ColumnStep - 16 + (index == 0 ? FirstWider : 0);   // the first is wider: "Leader · Skipjack" beside ACTIVE
            var rect = Box(synergy.Title, columns, 0, 0, width, ColumnHeight);
            var row = new Row { Data = synergy, Rect = rect, Button = Touch(rect, () => TapRow(index)) };
            const float titleY = 30, titleX = 52;
            var leader = synergy.Tag == null && synergy.State != SynergyState.None;
            if (leader) Symbol("Symbol", rect, "ink_crown_plain", 24, titleY, 46, Gold);
            else
            {
                var disc = BattleView.Panel("Symbol", rect, Steel, BattleView.FaceDisc);
                SettingsPanel.Place(disc.rectTransform, 3, titleY - 21, 42, 42);
                BattleView.Label("Letter", disc.transform, synergy.Title.Substring(0, 1), 34, BattleView.InkBone, TextAnchor.MiddleCenter);
            }

            var active = synergy.State == SynergyState.Active;
            var strip = synergy.State == SynergyState.None ? 0 : active ? 112 : 130;
            if (strip > 0)
            {
                var chip = Box("State", rect, width - 6 - strip, titleY - 16, strip, 33);
                Art("Stroke", chip, active ? "ink_team_active" : "ink_team_inactive", 0, 0, strip, 33, 5, active ? Green : Slate);
                row.State = Line("Words", chip, active ? "ACTIVE" : "INACTIVE", 32, active ? BattleView.InkBone : new Color32(200, 200, 206, 255), TextAnchor.MiddleCenter, 2, strip - 2, 17);
            }

            // "Tag · Hero", smaller if it must be, else the tag alone.
            row.Title = Line("Title", rect, synergy.Title, 38, leader ? Gold : BattleView.InkBone, TextAnchor.MiddleLeft, titleX, width - (strip > 0 ? strip + 20 : 4), titleY + 2);
            var room = row.Title.rectTransform.sizeDelta.x;
            foreach (var size in new[] { 38, 35, 33 })
            {
                row.Title.fontSize = size;
                if (row.Title.preferredWidth <= room) break;
            }
            if (row.Title.preferredWidth > room) { row.Title.text = synergy.Title.Split('·')[0].Trim(); row.Title.fontSize = 38; }

            // The Leader column is its title alone: its rule stands beside the leader (B59).
            row.Words = BattleView.Label("Words", rect, leader ? "" : KeepUnits(synergy.Words), 36, Words, TextAnchor.UpperLeft);
            row.Words.horizontalOverflow = HorizontalWrapMode.Wrap;
            Pitch(row.Words, 40);
            var lines = Wrap(row.Words, width - titleX - 14);
            if (lines > 2 && row.Words.text.EndsWith(Synergies.NoneYet, StringComparison.Ordinal))   // INACTIVE says it already (B61)
            {
                row.Words.text = row.Words.text.Substring(0, row.Words.text.Length - Synergies.NoneYet.Length);
                lines = Wrap(row.Words, width - titleX - 14);
            }
            SettingsPanel.Place(row.Words.rectTransform, titleX, 82 - 22, row.Words.rectTransform.sizeDelta.x, lines * 40 + 4);

            var divider = Art("Divider", rect, "ink_rule", -12 - 66, 70, 132, 4, 6, Slate);   // between this column and the one before
            divider.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            divider.rectTransform.anchoredPosition = new Vector2(-12, -72);
            divider.rectTransform.localRotation = Quaternion.Euler(0, 0, 88);
            row.Divider = divider.gameObject;
            var line = Art("Lit", rect, "ink_rule", 4, 62, width - 10, 4, 6, BattleView.InkBone);
            line.color = Color.white;
            row.LitLine = line.gameObject;
            row.LitLine.SetActive(index == LitRow);
            return row;
        }

        /// <summary>Shows three synergies from this one on (or as near as there are).</summary>
        public void ShowRowsFrom(int first)
        {
            FirstRow = Mathf.Clamp(first, 0, Mathf.Max(0, rows.Count - ColumnsShown));
            for (var i = 0; i < rows.Count; i++)
            {
                var place = i - FirstRow;
                rows[i].Rect.gameObject.SetActive(place >= 0 && place < ColumnsShown);
                rows[i].Divider.SetActive(place > 0);
                rows[i].Rect.anchoredPosition = new Vector2(place * ColumnStep + (place > 0 && FirstRow == 0 ? FirstWider : 0), 0);
            }
            var more = rows.Count > ColumnsShown;
            SynergyHint.text = rows.Count == 0 ? "" : more ? $"{FirstRow + 1} to {FirstRow + ColumnsShown} of {rows.Count}" : FootHintWords;
            foreach (var (button, live) in new[] { (EarlierRows, FirstRow > 0), (LaterRows, FirstRow + ColumnsShown < rows.Count) })
            {
                button.gameObject.SetActive(more);
                button.interactable = live;
                BattleView.SetKit(button.GetComponentsInChildren<Image>(true)[1], live ? "ink_team_arrow" : "ink_team_arrow_off");
            }
        }

        public const string FootHintWords = "Add heroes of one type for more bonuses.";

        void DrawStart()
        {
            var ready = Picker.CanStart;
            StartButton.interactable = startPress.enabled = ready;
            startStroke.color = ready ? Gold : Slate;
            BattleView.SetKit(startStroke, ready ? "ink_button_play" : "ink_button_quit");
            StartTitle.fontSize = ready ? 92 : 68;
            StartTitle.color = ready ? (Color)HeroFigure.Ink : new Color32(190, 190, 196, 255);
            foreach (var edge in StartTitle.GetComponents<Outline>()) edge.enabled = !ready;   // ink on gold needs none
            StartTitle.rectTransform.anchoredPosition = new Vector2(20, -((ready ? 75 : 54) - 92 * 0.65f));
            StartText.text = Picker.StartLabel;
            StartText.gameObject.SetActive(!ready);
        }

        /// <summary>A number and its unit never split (B31): the space before "%" becomes a no-break space.</summary>
        public static string KeepUnits(string words) =>
            string.IsNullOrEmpty(words) ? words : System.Text.RegularExpressions.Regex.Replace(words, @"(\d) %", "$1\u00A0%");

        /// <summary>
        /// A placed hero as the fight would make them (the same final stats as <see cref="Fight.Create"/>, from the same
        /// <see cref="Bonuses.Preview"/>): the character sheet a hold opens.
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
        // Public so a test can tap and drop without a mouse. Each asks TeamPicker and draws again. Every tap but a synergy's
        // clears a lit one ("until you tap elsewhere", 17.2).

        public void TapRoster(string hero)
        {
            ClearLit();
            if (Picker.TapRoster(hero)) Tapped?.Invoke();
            Redraw();
        }

        /// <summary>A tap on one of the ten squares: place the held hero there (a taken square swaps), or pick a placed hero up.</summary>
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

        /// <summary>A tap on a synergy lights every hero in it; the same one again, or any other tap, puts them out.</summary>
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

        void BeginDrag(string hero, Vector2 screen)
        {
            Dragging = hero;
            Fade(hero, DraggedAlpha);
            BattleView.Clear(Ghost);
            Art("Shadow", Ghost, "ink_team_card", 14, 18, SlotWidth, SlotHeight, 20, Color.clear).color = new Color(0, 0, 0, 0.45f);
            DrawHero(Ghost, data.Heroes[hero], BattleView.InkBone);
            Art("Frame", Ghost, "ink_team_frame_gold", 0, 0, SlotWidth, SlotHeight, 20, Color.clear);
            Ghost.gameObject.SetActive(true);
            Ghost.SetAsLastSibling();
            MoveGhost(screen);
        }

        void Fade(string hero, float alpha)
        {
            foreach (var card in cards) if (card.Hero == hero) card.Group.alpha = alpha;
            foreach (var slot in slots.Values) if (slot.Hero == hero) slot.Group.alpha = alpha;
        }

        void MoveGhost(Vector2 screen)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)Root.transform, screen, Root.GetComponentInParent<Canvas>().worldCamera, out var local))
                Ghost.localPosition = local;
            var target = TargetAt(screen);
            Aim(target != null && slots.TryGetValue(target, out var slot) && Picker.MayDrop(Dragging, target) ? slot : null);
        }

        // Lights the square a drop would land on.
        void Aim(Slot slot)
        {
            if (slot == aimed) return;
            var before = aimed;
            aimed = slot;
            if (before != null) ShowFrame(before);
            DropMark.gameObject.SetActive(slot != null);
            if (slot == null) return;
            ShowFrame(slot);
            DropMark.rectTransform.anchoredPosition = slot.Rect.anchoredPosition + new Vector2(SlotWidth / 2 + 3, -SlotHeight / 2);
        }

        /// <summary>What a drop at this screen point lands on: <see cref="LeaderSpotName"/>, a square, or null (lets go).</summary>
        public string TargetAt(Vector2 screen)
        {
            var camera = Root.GetComponentInParent<Canvas>().worldCamera;   // none: the canvas is an overlay
            if (RectTransformUtility.RectangleContainsScreenPoint(LeaderSpot, screen, camera)) return LeaderSpotName;
            foreach (var slot in slots.Values)
                if (RectTransformUtility.RectangleContainsScreenPoint(slot.Rect, screen, camera)) return slot.Square;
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

        /// <summary>A drag of <paramref name="hero"/> ended on a square: the same as tapping them and then it. Null lets go.</summary>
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
            if (Dragging != null) Fade(Dragging, 1);
            Dragging = null;
            Aim(null);
            Ghost.gameObject.SetActive(false);
        }
    }
}

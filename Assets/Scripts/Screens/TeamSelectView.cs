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
    /// Team select (02 GDD 17.2 and 17.3.1 <i>Team select</i>; 03 Architecture 8.3 C3, P2b-11): the second view of the one
    /// Battle scene, built by code like the battle screen and drawn over it while you pick. It only draws
    /// <see cref="TeamPicker"/> and sends it your taps, drags and drops; every placing rule lives there.
    ///
    /// Left half: the roster (the eight heroes of heroes.json, a placed one dimmed with its square's name), then your board
    /// drawn as the battle draws it, your side only, at 0.9 scale, each placed hero with a <b>name tag</b> instead of the
    /// plate (class badge, short name, crown, number badge and the small x; the shield on the figure's waist). Right half:
    /// the bonus list in square order (it scrolls when taller than its panel) and <b>Start fight</b>, grey with
    /// "Pick N more" until five are placed. The gear (P2b-05) is the battle's own, in the top strip's corner.
    ///
    /// A tap or a drop on the board goes to a placed hero under the finger (its body or name tag), else to the square whose
    /// ring centre is nearest, within 120 px (every square counts, empty or not); farther, a tap does nothing and a drag lets
    /// go (reading R49 a). Press-and-hold on a roster card or a placed hero opens the hero card and places nothing.
    /// </summary>
    public sealed class TeamSelectView
    {
        /// <summary>17.3.1 <i>Team select</i>: the battle's feet points and figures at 0.9 scale; taps to the nearest ring within 120 px.</summary>
        public const float BoardScale = 0.9f, NearRing = 120;

        // The left column (roster then board) and the right column (list then Start fight), in 1920 x 1080 reference pixels,
        // 90 px in from the sides and below the 170 px top strip (17.1, 17.3). Fixed sizes, anchored to their own side, so a
        // wider phone only adds room in the middle.
        public const float Side = 90, Top = 178, ColumnWidth = 846, RightWidth = 870;
        public const float CardWidth = 200, CardHeight = 144, CardGap = 14, CardRowGap = 12;
        public const float BoardTop = 490, BoardHeight = 552;
        public const float ListHeight = 690, ListHeader = 64, StartTop = 884, StartWidth = 560, StartHeight = 156;
        public const float TagWidth = 220, TagHeight = 64, TagGap = 6, MarkTouch = 72, MarkSize = 40, NumberSize = 44;
        /// <summary>17.1: names, skill text and bonus lines at least 40 px; tags at least 32.</summary>
        public const int LineSize = 40, TagTextSize = 32;
        const float LineIndent = 32, LineGap = 8, BlockGap = 20, ListPad = 20;

        public static readonly Color OnGreen = new Color32(0x6F, 0xE0, 0x9E, 0xFF);   // ON lines: the green of 17.1, lightened to read on the dark panel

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
            public CanvasGroup Group;
            public Hold Hold;
            public Drag Drag;
        }

        /// <summary>A placed hero's name tag over the head (17.3.1 <i>Team select</i>).</summary>
        public sealed class Tag
        {
            public string Square, Hero;
            public RectTransform Rect;
            public Text Name, Number;
            public Image NumberBack, Crown;
            public UnityEngine.UI.Button CrownButton, RemoveButton;
        }

        /// <summary>One line of the bonus list as drawn, with the square of the block it belongs to (null for the leader line).</summary>
        public sealed class ListLine
        {
            public string Square;
            public Text Text;
            public float Top;
        }

        readonly List<Card> cards = new List<Card>();
        readonly Dictionary<string, HeroFigure> figures = new Dictionary<string, HeroFigure>();
        readonly Dictionary<string, Tag> tags = new Dictionary<string, Tag>();
        readonly Dictionary<string, RectTransform> empty = new Dictionary<string, RectTransform>();
        readonly List<ListLine> lines = new List<ListLine>();
        readonly Dictionary<string, float> blockTops = new Dictionary<string, float>();
        readonly Dictionary<string, (Vector2 feet, float scale)> places = new Dictionary<string, (Vector2, float)>();

        public IReadOnlyList<Card> Cards => cards;
        /// <summary>Square → the figure standing there.</summary>
        public IReadOnlyDictionary<string, HeroFigure> Figures => figures;
        public IReadOnlyDictionary<string, Tag> Tags => tags;
        /// <summary>Square → its dashed ring, for every square nobody stands on.</summary>
        public IReadOnlyDictionary<string, RectTransform> Empty => empty;
        public IReadOnlyList<ListLine> Lines => lines;

        public RectTransform RosterBox { get; private set; }
        /// <summary>The board box (pivot at its top middle) and its tap catcher (Button, Hold, Drag), like the battle's field.</summary>
        public RectTransform Board { get; private set; }
        public UnityEngine.UI.Button BoardButton { get; private set; }
        public Hold BoardHold { get; private set; }
        public Drag BoardDrag { get; private set; }
        public RectTransform ListPanel { get; private set; }
        public ScrollRect Scroll { get; private set; }
        public RectTransform ListContent { get; private set; }
        public UnityEngine.UI.Button StartButton { get; private set; }
        public Image StartFrame { get; private set; }
        public Text StartText { get; private set; }
        /// <summary>The box that follows the finger during a drag (the hero's short name).</summary>
        public RectTransform Ghost { get; private set; }
        Text ghostText;

        HeroFigure.Layers layers;
        Vector2 pressedAt;

        /// <summary>A finger goes down on the board at a board point (what a real finger does through <see cref="BoardHold"/>; public so a test can press).</summary>
        public void PressBoard(Vector2 point)
        {
            pressedAt = point;
            BoardHold.Press();
            BoardDrag.Press();
        }
        Transform cardRoot;
        RectTransform tagLayer, hiddenPlates;

        // ---- what it draws, and who hears about it --------------------------------------------------------------------------

        public TeamPicker Picker { get; private set; }
        GameData data;

        /// <summary>A hero's id to the picture they stand as, or null for the placeholder (BattleScreen.FigureLook).</summary>
        public Func<string, HeroFigure.ArtLook> ArtFor;
        /// <summary>Start fight was tapped with five placed.</summary>
        public Action StartTapped;
        /// <summary>A finger has been held 0.4 s on a roster card or a placed hero: open their card.</summary>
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
            back.color = BattleView.Background;
            back.raycastTarget = true;   // nothing of the battle under it takes a tap
            cardRoot = card;
            if (card != null) root.SetSiblingIndex(card.GetSiblingIndex());

            Title = BattleView.Label("Title", root, "PICK YOUR FIVE", 64, Color.white, TextAnchor.MiddleLeft);
            Title.fontStyle = FontStyle.Bold;
            Title.rectTransform.Band(24, 170, left: Side, right: Side + 200);

            RosterBox = Corner("Roster", root, left: true, Top, ColumnWidth, 2 * CardHeight + CardRowGap);
            BuildBoard(root);
            BuildList(root);
            BuildStart(root);

            Ghost = BattleView.NewRect("Dragged hero", root);
            Ghost.anchorMin = Ghost.anchorMax = new Vector2(0.5f, 0.5f);
            Ghost.sizeDelta = new Vector2(TagWidth, TagHeight);
            var ghostFrame = BattleView.Panel("Frame", Ghost, BattleView.Gold);
            BattleView.Panel("Inside", ghostFrame.rectTransform, BattleView.Body).rectTransform.Inset(4);
            ghostText = BattleView.Label("Name", Ghost, "", TagTextSize, Color.white, TextAnchor.MiddleCenter);
            ghostText.fontStyle = FontStyle.Bold;
            Ghost.gameObject.SetActive(false);

            Root.SetActive(false);
        }

        // A fixed-size box with its top corner `top` px down and 90 px in from the left or right side.
        static RectTransform Corner(string name, Transform parent, bool left, float top, float width, float height)
        {
            var rect = BattleView.NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(left ? 0 : 1, 1);
            rect.pivot = new Vector2(left ? 0 : 1, 1);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left ? Side : -Side, -top);
            return rect;
        }

        void BuildBoard(RectTransform root)
        {
            Board = Corner("Your board", root, left: true, BoardTop, ColumnWidth, BoardHeight);
            Board.pivot = new Vector2(0.5f, 1);
            Board.anchoredPosition = new Vector2(Side + ColumnWidth / 2, -BoardTop);
            var catcher = Board.gameObject.AddComponent<Image>();
            catcher.color = new Color(1, 1, 1, 0.03f);   // a faint floor, so the board reads as one area
            BoardButton = Board.gameObject.AddComponent<UnityEngine.UI.Button>();
            BoardButton.targetGraphic = catcher;
            BoardButton.transition = Selectable.Transition.None;
            BoardHold = Board.gameObject.AddComponent<Hold>();
            BoardDrag = Board.gameObject.AddComponent<Drag>();

            BoardHold.Down = screen => pressedAt = ToBoard(screen);
            BoardHold.Started = () =>
            {
                var hero = HeroUnder(pressedAt);   // K2: the hero under the finger, not the nearest ring's
                if (hero != null) HeroHeld?.Invoke(hero);
            };
            BoardHold.Ended = () => HoldEnded?.Invoke();
            BoardButton.onClick.AddListener(() =>
            {
                var held = BoardHold.ConsumeClick();
                var dragged = BoardDrag.ConsumeClick();
                if (!held && !dragged) TapBoard(pressedAt);
            });
            BoardDrag.Began = screen =>
            {
                var hero = HeroUnder(ToBoard(screen));
                return hero != null && BeginDrag(hero, screen);
            };
            BoardDrag.Moved = MoveGhost;
            BoardDrag.Ended = screen => DropAt(screen);

            RectTransform Layer(string name)
            {
                var layer = BattleView.NewRect(name, Board);
                layer.Inset(0);
                layer.pivot = new Vector2(0.5f, 1);
                return layer;
            }
            hiddenPlates = Layer("Plates (not used here)");
            hiddenPlates.gameObject.SetActive(false);
            layers = new HeroFigure.Layers { Rings = Layer("Rings"), Bodies = Layer("Figures"), Marks = Layer("Shields"), Plates = hiddenPlates };
            tagLayer = Layer("Name tags");
        }

        void BuildList(RectTransform root)
        {
            ListPanel = Corner("What switches on", root, left: false, Top, RightWidth, ListHeight);
            BattleView.Panel("Edge", ListPanel, BattleView.Grey);
            BattleView.Panel("Body", ListPanel, BattleView.Body).rectTransform.Inset(4);
            var header = BattleView.Label("Header", ListPanel, "WHAT SWITCHES ON", LineSize, BattleView.Gold, TextAnchor.MiddleLeft);
            header.fontStyle = FontStyle.Bold;
            header.rectTransform.Band(4, ListHeader, left: ListPad, right: ListPad);

            var viewport = BattleView.NewRect("Viewport", ListPanel);
            viewport.Band(ListHeader, ListHeight - 8, left: 8, right: 8);
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;   // takes the finger, so the list can be scrolled by dragging
            viewport.gameObject.AddComponent<RectMask2D>();

            ListContent = BattleView.NewRect("Lines", viewport);
            ListContent.anchorMin = ListContent.anchorMax = new Vector2(0.5f, 1);
            ListContent.pivot = new Vector2(0.5f, 1);
            ListContent.sizeDelta = new Vector2(ContentWidth, 0);

            Scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = viewport;
            Scroll.content = ListContent;
            Scroll.horizontal = false;
            Scroll.vertical = true;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 40;
        }

        /// <summary>The list's lines' width: the panel less its frame and padding.</summary>
        public const float ContentWidth = RightWidth - 16;
        /// <summary>How tall the visible part of the list is.</summary>
        public const float ViewportHeight = ListHeight - 8 - ListHeader;

        void BuildStart(RectTransform root)
        {
            var rect = Corner("Start fight", root, left: false, StartTop, StartWidth, StartHeight);
            StartFrame = rect.gameObject.AddComponent<Image>();
            StartButton = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            StartButton.targetGraphic = StartFrame;
            StartButton.transition = Selectable.Transition.None;
            StartButton.onClick.AddListener(TapStart);
            BattleView.Panel("Face", rect, BattleView.Body).rectTransform.Inset(6);
            StartText = BattleView.Label("Label", rect, "", 56, Color.white, TextAnchor.MiddleCenter);
            StartText.fontStyle = FontStyle.Bold;
        }

        // ---- showing ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Shows team select for this picker (kept by BattleScreen, so Quit fight and Play again come back with the same five on
        /// the same squares and the same leader). The roster and the ten squares' places are made once, from the data.
        /// </summary>
        public void Show(TeamPicker picker, GameData data)
        {
            if (picker == null) throw new ArgumentNullException(nameof(picker));
            if (this.data != data || cards.Count == 0)
            {
                this.data = data;
                Places(data.Board);
                BuildRoster(picker.Roster);
            }
            Picker = picker;
            Root.SetActive(true);
            Root.transform.SetAsLastSibling();
            if (cardRoot != null) cardRoot.SetAsLastSibling();   // the hold's card stays over team select
            Redraw();
            Scroll.verticalNormalizedPosition = 1;
            ListContent.anchoredPosition = Vector2.zero;
        }

        public void Hide()
        {
            Dragging = null;
            if (Ghost != null) Ghost.gameObject.SetActive(false);
            if (Root != null) Root.SetActive(false);
        }

        /// <summary>
        /// Where each square's feet are drawn on the board, as a board point (x from the board's middle, y down from its top):
        /// board.json's <c>at</c> and <c>scale</c> times 0.9, the back column on the left and the front toward the middle, as in
        /// battle. The whole drawing is centred across and pushed down just enough that the farthest name tag fits.
        /// </summary>
        void Places(IReadOnlyDictionary<string, BoardSquareDef> board)
        {
            places.Clear();
            var xs = board.Values.Select(s => s.At[0]).ToList();
            var middle = (xs.Min() + xs.Max()) / 2;
            var top = board.Values.Min(s => s.At[1] - HeroFigure.BaseHeight * s.Scale) - (TagGap + TagHeight + 10) / BoardScale;
            foreach (var pair in board)
            {
                var s = pair.Value;
                var feet = new Vector2((float)(middle - s.At[0]) * BoardScale, (float)(s.At[1] - top) * BoardScale);
                places[pair.Key] = (feet, (float)s.Scale * BoardScale);
            }
        }

        /// <summary>Square → (feet as a board point, x from the middle and y down from the top; the figure's scale).</summary>
        public IReadOnlyDictionary<string, (Vector2 feet, float scale)> Places() => places;

        void BuildRoster(IReadOnlyList<string> roster)
        {
            cards.Clear();
            BattleView.Clear(RosterBox);
            for (int i = 0; i < roster.Count; i++)
            {
                var id = roster[i];
                var hero = data.Heroes[id];
                var rect = BattleView.NewRect(hero.Name, RosterBox);
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, 1);
                rect.sizeDelta = new Vector2(CardWidth, CardHeight);
                rect.anchoredPosition = new Vector2((i % 4) * (CardWidth + CardGap), -(i / 4) * (CardHeight + CardRowGap));
                var frame = rect.gameObject.AddComponent<Image>();
                var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = frame;
                button.transition = Selectable.Transition.None;
                var group = rect.gameObject.AddComponent<CanvasGroup>();
                BattleView.Panel("Face", rect, BattleView.Body).rectTransform.Inset(5);

                var name = BattleView.Label("Name", rect, hero.ShortName, LineSize, Color.white, TextAnchor.MiddleCenter);
                name.fontStyle = FontStyle.Bold;
                name.rectTransform.Band(14, 70, left: 8, right: 8);
                name.resizeTextForBestFit = true;   // "Doc Nefer" at 40 is about as wide as the card; never below 32
                name.resizeTextMinSize = 32;
                name.resizeTextMaxSize = LineSize;
                var note = BattleView.Label("Note", rect, "", TagTextSize, BattleView.MissGrey, TextAnchor.MiddleCenter);
                note.rectTransform.Band(74, 130, left: 8, right: 8);

                var hold = rect.gameObject.AddComponent<Hold>();
                hold.Started = () => HeroHeld?.Invoke(id);
                hold.Ended = () => HoldEnded?.Invoke();
                var drag = rect.gameObject.AddComponent<Drag>();
                drag.Began = screen => !Picker.IsPlaced(id) && BeginDrag(id, screen);   // a placed hero's card does nothing (R48 a)
                drag.Moved = MoveGhost;
                drag.Ended = screen => DropAt(screen);
                button.onClick.AddListener(() =>
                {
                    var held = hold.ConsumeClick();
                    var dragged = drag.ConsumeClick();
                    if (!held && !dragged) TapRoster(id);
                });

                cards.Add(new Card { Hero = id, Rect = rect, Button = button, Frame = frame, Name = name, Note = note, Group = group, Hold = hold, Drag = drag });
            }
        }

        /// <summary>Draws everything again from the picker: the roster's looks, the board, the list and Start fight.</summary>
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
            }
            DrawBoard();
            DrawList();
            StartText.text = Picker.StartLabel;
            StartText.color = Picker.CanStart ? Color.white : BattleView.MissGrey;
            StartFrame.color = Picker.CanStart ? BattleView.Green : BattleView.Grey;
        }

        void DrawBoard()
        {
            figures.Clear();
            tags.Clear();
            empty.Clear();
            foreach (var layer in new[] { layers.Rings, layers.Bodies, layers.Marks, hiddenPlates, tagLayer }) BattleView.Clear(layer);

            var bonuses = Picker.Bonuses.ToDictionary(b => Picker.Squares[b.Slot]);
            foreach (var square in Rules.Board.Squares)
            {
                var (feet, scale) = places[square];
                var at = new Vector2(feet.x, -feet.y);   // a place in the layers: their origin is the board's top middle
                var hero = Picker.HeroAt(square);
                if (hero == null)
                {
                    var holder = BattleView.NewRect("Empty " + square, layers.Rings);
                    holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 1);
                    holder.sizeDelta = Vector2.zero;
                    holder.anchoredPosition = at;
                    empty[square] = HeroFigure.DashedRing(holder, BattleView.Blue, square, HeroFigure.BaseHeight * scale);
                    continue;
                }
                var b = bonuses[square];
                var figure = new HeroFigure(FighterOf(b, square), layers, at, scale, ArtFor?.Invoke(hero));
                figure.ShowShield(Picker.IsShielded(square));
                figure.ShowSpot(Picker.Held == hero);
                figures[square] = figure;
                tags[square] = NameTag(square, b, at, figure.Height);
            }
            // Far to near, as in battle: the higher feet first, so a nearer body and tag cover a farther one.
            var farToNear = figures.OrderBy(f => places[f.Key].feet.y).ToList();
            for (int i = 0; i < farToNear.Count; i++)
            {
                farToNear[i].Value.Root.SetSiblingIndex(i);
                tags[farToNear[i].Key].Rect.SetSiblingIndex(i);
            }
        }

        Tag NameTag(string square, HeroBonuses b, Vector2 feet, float height)
        {
            var hero = b.Hero;
            var rect = BattleView.NewRect(hero.Name, tagLayer);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = new Vector2(0.5f, 0);
            rect.sizeDelta = new Vector2(TagWidth, TagHeight);
            rect.anchoredPosition = feet + new Vector2(0, height + TagGap);
            var leader = Picker.Leader == hero.Id;

            var frame = BattleView.Panel("Frame", rect, BattleView.Blue);
            BattleView.Panel("Inside", frame.rectTransform, BattleView.Body).rectTransform.Inset(3);

            // Class badge at the outer (left) end, then the short name; the number badge sits on the bottom inner corner, half
            // outside, so a nine-letter name keeps 32 px (reading R49 b).
            var badge = BattleView.Panel("Class badge", rect, BattleView.Blue, BattleView.Rounded);
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(0, 0.5f);
            badge.rectTransform.sizeDelta = new Vector2(28, 28);
            badge.rectTransform.anchoredPosition = new Vector2(22, 0);
            var classLetter = string.IsNullOrEmpty(hero.Class) ? "?" : hero.Class.Substring(0, 1).ToUpperInvariant();
            BattleView.Label("Letter", badge.rectTransform, classLetter, 20, Color.white, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;

            var name = BattleView.Label("Name", rect, hero.ShortName, TagTextSize, Color.white, TextAnchor.MiddleLeft);
            name.fontStyle = FontStyle.Bold;
            name.rectTransform.Band(0, TagHeight, left: 42, right: 14);

            var number = BattleView.Panel("Number badge", rect, b.Badge > 0 ? BattleView.Green : BattleView.Grey, BattleView.Rounded);
            number.rectTransform.anchorMin = number.rectTransform.anchorMax = new Vector2(1, 0);
            number.rectTransform.sizeDelta = new Vector2(NumberSize, NumberSize);
            number.rectTransform.anchoredPosition = Vector2.zero;
            var count = BattleView.Label("Count", number.rectTransform, b.Badge.ToString(), TagTextSize, Color.white, TextAnchor.MiddleCenter);
            count.fontStyle = FontStyle.Bold;

            // The crown on the top inner corner, half outside (lit on the leader, a dim one to tap on the others), and the x on
            // the top outer corner: each a 72 px touch box (reading R49 b), the mark drawn smaller inside it.
            var (crownButton, crown) = Mark(rect, "Crown", new Vector2(1, 1), BattleView.Spiked);
            crown.color = leader ? BattleView.Gold : new Color(BattleView.Gold.r, BattleView.Gold.g, BattleView.Gold.b, 0.3f);
            crownButton.onClick.AddListener(() => TapCrown(hero.Id));
            var (removeButton, remove) = Mark(rect, "Remove", new Vector2(0, 1), BattleView.Rounded);
            remove.color = BattleView.Grey;
            var x = BattleView.Label("x", remove.rectTransform, "x", 32, Color.white, TextAnchor.MiddleCenter);
            x.fontStyle = FontStyle.Bold;
            removeButton.onClick.AddListener(() => TapRemove(square));

            return new Tag
            {
                Square = square, Hero = hero.Id, Rect = rect, Name = name, Number = count, NumberBack = number, Crown = crown,
                CrownButton = crownButton, RemoveButton = removeButton,
            };
        }

        static (UnityEngine.UI.Button button, Image mark) Mark(RectTransform tag, string name, Vector2 corner, Sprite sprite)
        {
            var touch = BattleView.NewRect(name, tag);
            touch.anchorMin = touch.anchorMax = corner;
            touch.pivot = new Vector2(0.5f, 0.5f);
            touch.sizeDelta = new Vector2(MarkTouch, MarkTouch);
            touch.anchoredPosition = Vector2.zero;
            var area = touch.gameObject.AddComponent<Image>();
            area.color = Color.clear;
            var button = touch.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = area;
            button.transition = Selectable.Transition.None;
            var mark = BattleView.Panel("Mark", touch, Color.white, sprite);
            mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            mark.rectTransform.sizeDelta = new Vector2(MarkSize, MarkSize);
            return (button, mark);
        }

        /// <summary>
        /// A placed hero as the fight would make them (the same final stats as <see cref="Fight.Create"/>, from the same
        /// <see cref="Bonuses.Preview"/>): their figure, and the hero card a hold opens.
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

        // ---- the bonus list (02 GDD 17.2) --------------------------------------------------------------------------------

        void DrawList()
        {
            lines.Clear();
            blockTops.Clear();
            BattleView.Clear(ListContent);
            float y = ListPad;

            void Add(string square, string text, Color colour, float indent, bool bold = false)
            {
                var label = BattleView.Label(square ?? "Leader", ListContent, text, LineSize, colour, TextAnchor.UpperLeft);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, 1);
                rect.sizeDelta = new Vector2(ContentWidth - ListPad - indent - ListPad, LineSize);
                var height = Mathf.Max(LineSize, label.preferredHeight);
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
                rect.anchoredPosition = new Vector2(ListPad + indent, -y);
                lines.Add(new ListLine { Square = square, Text = label, Top = y });
                y += height + LineGap;
            }

            var bonuses = Picker.Bonuses;
            if (bonuses.Count == 0)
                Add(null, "Place heroes on the board to see what their leader skill and passives switch on.", BattleView.MissGrey, 0);
            else
            {
                // The first line always names the leader and says what the leader skill does (17.2).
                var leader = data.Heroes[Picker.Leader];
                Add(null, $"Leader: {leader.Name}. {SkillText.LeaderSentence(leader.Leader)}", BattleView.Gold, 0, bold: true);
                y += BlockGap - LineGap;
                foreach (var b in bonuses)
                {
                    var square = Picker.Squares[b.Slot];
                    blockTops[square] = y;
                    var crown = b.Hero.Id == Picker.Leader ? "  (leader)" : "";
                    Add(square, $"{square}  {b.Hero.Name}  [{b.Badge}]{crown}", Color.white, 0, bold: true);
                    foreach (var line in b.Lines)
                    {
                        var text = SkillText.LineText(line);
                        if (line.AtTheMoment) Add(square, text, Color.white, LineIndent);
                        else if (line.On) Add(square, text + "  ON", OnGreen, LineIndent);
                        else Add(square, text + "  OFF", BattleView.MissGrey, LineIndent);
                    }
                    foreach (var trigger in b.Triggers) Add(square, SkillText.LineText(trigger), Color.white, LineIndent);
                    if (b.Lines.Count == 0 && b.Triggers.Count == 0) Add(square, "Nothing switches on.", BattleView.MissGrey, LineIndent);
                    y += BlockGap - LineGap;
                }
            }
            ListContent.sizeDelta = new Vector2(ContentWidth, y + ListPad);
        }

        /// <summary>The list's full height, and whether it is taller than its panel (then it scrolls).</summary>
        public float ListHeightNow => ListContent.sizeDelta.y;
        public bool ListScrolls => ListHeightNow > ViewportHeight;

        /// <summary>Square → how far down the list its block starts.</summary>
        public IReadOnlyDictionary<string, float> BlockTops => blockTops;

        /// <summary>Tap a placed hero's square to jump the list to its block (17.2).</summary>
        public void ScrollTo(string square)
        {
            if (square == null || !blockTops.TryGetValue(square, out var top)) return;
            var most = Mathf.Max(0, ListHeightNow - ViewportHeight);
            ListContent.anchoredPosition = new Vector2(0, Mathf.Clamp(top - LineGap, 0, most));
        }

        // ---- taps, drags and drops ---------------------------------------------------------------------------------------
        //
        // Public so a test can tap and drop without a mouse. Each asks TeamPicker and draws again.

        public void TapRoster(string hero)
        {
            if (Picker.TapRoster(hero)) Redraw();
        }

        /// <summary>A tap on the board at a board point (x from the middle, y down from the top). Far from every ring it does nothing.</summary>
        public void TapBoard(Vector2 point)
        {
            // Nothing in your hand: a tap on a placed hero picks them up (17.2), so it means the hero under the finger (K2).
            // A hero in your hand: the tap chooses a square, by the nearest ring (17.3.1).
            var square = Picker.Held == null ? Picker.SquareOf(HeroUnder(point)) : SquareAt(point);
            if (square == null || !Picker.TapSquare(square)) return;
            Redraw();
            if (Picker.Held != null && Picker.HeldFrom == square) ScrollTo(square);
        }

        public void TapCrown(string hero)
        {
            if (Picker.TapCrown(hero)) Redraw();
        }

        public void TapRemove(string square)
        {
            if (Picker.Remove(square)) Redraw();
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

        void DropAt(Vector2 screen) => Drop(Dragging, ToBoard(screen));

        /// <summary>A drag of <paramref name="hero"/> ended at a board point: the same square a tap there would mean, or a let-go.</summary>
        public void Drop(string hero, Vector2 point)
        {
            Dragging = null;
            Ghost.gameObject.SetActive(false);
            if (hero == null) return;
            Picker.Drop(hero, SquareAt(point));   // null square: just lets go (TeamPicker.Drop)
            Redraw();
        }

        // A finger's screen pixels to a board point: x from the board's middle, y down from its top, in reference pixels.
        Vector2 ToBoard(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Board, screen, null, out var local);   // null: an overlay canvas
            return new Vector2(local.x, -local.y);
        }

        /// <summary>
        /// The placed hero a press at this board point is on (a hold, the start of a drag, a tap with nothing in your hand; K2,
        /// 2026-11-20): the body under the finger, the nearest first (drawn on top), then a name tag, the nearest first; else the
        /// hero on the square <see cref="SquareAt"/> gives. A tall near figure stands over the rings of squares behind it, so the
        /// nearest ring alone can mean another hero (a hold on Kal on B5 opened the card of a hero on F1).
        /// </summary>
        public string HeroUnder(Vector2 point)
        {
            if (Picker == null || places.Count == 0) return null;
            var nearFirst = Picker.Squares.OrderByDescending(s => places[s].feet.y).ToList();
            foreach (var square in nearFirst)
                if (BodyOf(square).Contains(point)) return Picker.HeroAt(square);
            foreach (var square in nearFirst)
                if (TagOf(square).Contains(point)) return Picker.HeroAt(square);
            return Picker.HeroAt(SquareAt(point));
        }

        // A placed hero's body (0.38 H wide, feet to head) and name tag, as board rects (x from the middle, y down from the top).
        Rect BodyOf(string square)
        {
            var (feet, scale) = places[square];
            var h = HeroFigure.BaseHeight * scale;
            var w = HeroFigure.BodyShare * h;
            return new Rect(feet.x - w / 2, feet.y - h, w, h);
        }

        Rect TagOf(string square)
        {
            var (feet, scale) = places[square];
            var h = HeroFigure.BaseHeight * scale;
            return new Rect(feet.x - TagWidth / 2, feet.y - h - TagGap - TagHeight, TagWidth, TagHeight);
        }

        /// <summary>
        /// The square a tap or a drop at this board point means (17.3.1 <i>Team select</i>): the square whose ring centre is nearest,
        /// within 120 px, empty or not. Farther from every ring, a placed hero whose body or name tag is under the finger (the nearer
        /// one when two overlap; reading R49 a, so a tap on a head or a tag still means that hero). Else null.
        /// </summary>
        public string SquareAt(Vector2 point)
        {
            if (places.Count == 0) return null;
            string best = null;
            var bestDistance = NearRing;
            foreach (var square in Rules.Board.Squares)
            {
                var distance = Vector2.Distance(point, places[square].feet);
                if (distance > bestDistance) continue;
                bestDistance = distance;
                best = square;
            }
            if (best != null || Picker == null) return best;
            foreach (var square in Picker.Squares.OrderByDescending(s => places[s].feet.y))   // nearest (drawn on top) first
                if (BodyOf(square).Contains(point) || TagOf(square).Contains(point)) return square;
            return null;
        }
    }
}

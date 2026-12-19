using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The hero card (P2b-03; 02 GDD 17.1 *Press-and-hold*, 17.6, 03 Architecture 8.1 A3): what a hero is, in words, read
    /// by holding a finger on them. This class is the card's <b>content</b>, plain C# that knows no pictures: the name, the
    /// class, the three traits, the eight final stats, the three skills, the passive and (for the leader) the leader skill
    /// as sentences, and every effect with its turns left. <see cref="HeroCardView"/> draws it. The same content is
    /// what team select will show (P2b-11).
    ///
    /// The numbers are the ones the fight uses: the final stats are read from the <see cref="Fighter"/>, which
    /// <c>Fight.Create</c> filled in with the leader and passive bonuses already added (03 Architecture 4.6), so the card
    /// can't disagree with the rules (pillar 2: nothing hidden that the rules use). Health is the most Health the hero
    /// has, not the Health now: the bar on the field shows that, and it is ahead of what the screen has played.
    /// </summary>
    public sealed class HeroCard
    {
        /// <summary>One labelled line of the card ("Basic", "Passive", "Leader skill") and its sentence.</summary>
        public readonly struct Line
        {
            public Line(string label, string text)
            {
                Label = label;
                Text = text;
            }

            public string Label { get; }
            public string Text { get; }
        }

        /// <summary>What the Leader skill row is called on a hero who is not leading (02 GDD 17.1.1, OWNER 2026-11-20: the row is on every card, and says so when it is not active).</summary>
        public const string LeaderLabelWhenNot = "Leader skill (when leading)";

        /// <summary>The hero's definition (the card's picture is looked up from it).</summary>
        public HeroDef Hero { get; private set; }

        /// <summary>The full name (the tag on the field says the short one).</summary>
        public string Name { get; private set; }
        public Side Side { get; private set; }
        public bool IsLeader { get; private set; }
        public string ClassName { get; private set; }
        /// <summary>The three traits' names: side, pantheon, origin.</summary>
        public IReadOnlyList<string> Traits { get; private set; }
        /// <summary>
        /// The eight stats on in the first fight (02 GDD 5), label and value, in the order of the card's two rows of four
        /// tiles (02 GDD 17.1.1, the concept's order): how long the hero lives and when it acts, then how it hits.
        /// </summary>
        public IReadOnlyList<(string Label, string Value)> Stats { get; private set; }
        /// <summary>Basic, Special, Ultimate, Passive, then the Leader skill: on every card, labelled "when leading" if this hero does not lead.</summary>
        public IReadOnlyList<Line> Lines { get; private set; }
        /// <summary>Every effect on the hero in the order it was put on, in words with its turns left; empty when there are none.</summary>
        public IReadOnlyList<string> ActiveEffects { get; private set; }
        /// <summary>The effects as the card draws them (Round 9 still): icon kind, bad or not, and the short count ("1", or a momentum's stacks; "" for none).</summary>
        public IReadOnlyList<(string Kind, bool Bad, string Name, string Count)> Chips { get; private set; }

        /// <summary>The card of <paramref name="who"/> as the fight stands now. <paramref name="leader"/>: they lead their team.</summary>
        public static HeroCard Of(GameData data, Fighter who, bool leader)
        {
            var hero = who.Hero;
            var lines = new List<Line>
            {
                new Line("Basic", SkillText.Sentence(hero.Basic)),
                new Line("Special", SkillText.Sentence(hero.Special)),
                new Line("Ultimate", SkillText.Sentence(hero.Ultimate)),
                new Line("Passive", SkillText.PassiveSentence(hero.Passive, hero.Name)),
            };
            lines.Add(new Line(leader ? "Leader skill" : LeaderLabelWhenNot, SkillText.LeaderSentence(hero.Leader)));

            return new HeroCard
            {
                Hero = hero,
                Name = hero.Name,
                Side = who.Side,
                IsLeader = leader,
                ClassName = data.Classes[hero.Class].Name,
                Traits = hero.Traits.Select(t => data.Traits[t].Name).ToList(),
                Stats = new[]
                {
                    ("Health", who.MaxHealth.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)),   // "3,000", as the still
                    ("Armor", who.Armor.ToString()),
                    ("Dodge", who.DodgeChance + " %"),
                    ("Speed", who.Speed.ToString()),
                    ("Damage", who.Damage.ToString()),
                    ("Crit chance", who.CritChance + " %"),
                    ("Crit damage", who.CritDamage + " %"),
                    ("Accuracy", who.Accuracy + " %"),
                },
                Lines = lines,
                ActiveEffects = who.Effects.Select(e => EffectWords(e, who.TurnsStarted)).ToList(),
                Chips = who.Effects.Select(e => EffectChip(e, who.TurnsStarted)).ToList(),
            };
        }

        /// <summary>
        /// One effect in words: "Offense Up: 2 turns left", "Barrier (120 left): 1 turn left", "Momentum (3 stacks)",
        /// "Stun: next turn skipped". Turns left count the holder's own turns, as the icon's number does (P2b-02).
        /// </summary>
        public static (string Kind, bool Bad, string Name, string Count) EffectChip(Effect effect, int turnsStarted)
        {
            var count = effect.Kind == "momentum" ? effect.Amount.ToString() : effect.Kind == "stun" ? "1"   // one turn skipped
                      : effect.EndsAfterTurn == Effects.NoEnd || effect.EndsAfterTurn <= turnsStarted ? ""   // B43, B111: in its last turn, no "0"
                      : (effect.EndsAfterTurn - turnsStarted).ToString();
            return (effect.Kind, Effects.IsBad(effect.Kind), SkillText.Words(effect.Kind), count);
        }

        /// <summary>A card sentence as the still writes it: a final full stop (unless it ends in one already) and every
        /// number ("100 %", "+20 %", "1") bold italic. Applied after <see cref="Marked"/>; the colour tags' hex is skipped.</summary>
        public static string Sentence(string marked)
        {
            var plain = Unmarked(marked).TrimEnd();
            if (plain.Length > 0 && ".!?".IndexOf(plain[plain.Length - 1]) < 0) marked += ".";
            var bold = Regex.Replace(marked, @"(?<![#\w=])\+?\d[\d,]*(?: %)?", m => $"<b><i>{m.Value.Replace(" %", "\u00A0%")}</i></b>");
            // B30: a number never wraps away from its word ("2 turns", "380 %"): those spaces don't break.
            bold = Regex.Replace(bold, @"(\d</i></b>) (turns?\b)", "$1\u00A0$2");
            // B103: a slanted number leans over the space after it, so more space gives the word its normal gap: a second
            // space after a digit, half of one after "%", which leans less.
            bold = Regex.Replace(bold, @"(\d</i></b>)(?=[ \u00A0](<[^>]+>)*\w)", "$1\u00A0");
            bold = Regex.Replace(bold, @"(%</i></b>)(?= (<[^>]+>)*\w)", "$1<size=18>\u00A0</size>");
            // B110: the sentence font pulls an opening bracket against its space; half a space more, before the space, so it
            // never starts a wrapped line.
            return Regex.Replace(bold, @"(?<=\S)(?= \()", "<size=18>\u00A0</size>");
        }

        public static string EffectWords(Effect effect, int turnsStarted)
        {
            var name = SkillText.Words(effect.Kind);
            switch (effect.Kind)
            {
                case "stun": return name + ": next turn skipped";
                case "momentum": return $"{name} ({effect.Amount} stack{(effect.Amount == 1 ? "" : "s")})";
                case "barrier": name += $" ({effect.Amount} left)"; break;
            }
            if (effect.EndsAfterTurn == Effects.NoEnd) return name;
            var left = effect.EndsAfterTurn - turnsStarted;
            if (left <= 0) return name + ": last turn";
            return $"{name}: {left} turn{(left == 1 ? "" : "s")} left";
        }

        // ---- coloured effect words (P2b-03b; 02 GDD 17.1.1 decision 5) --------------------------------------------------

        /// <summary>A buff's name on the card: the green of the buff icons' frame, lightened so it reads on the card body (4.5 : 1, tested).</summary>
        public static readonly Color32 BuffWord = new Color32(0x6F, 0xE0, 0xA0, 0xFF);
        /// <summary>A bad effect's name on the card: the red of the bad icons' frame, lightened the same way.</summary>
        public static readonly Color32 BadWord = new Color32(0xFF, 0x8A, 0x80, 0xFF);

        static Regex effectNames;
        static Dictionary<string, string> kindOf;

        /// <summary>
        /// The same text with each of the ten effect names made bold and coloured by kind (buff green, bad effect red), as
        /// rich text for the card's Text. A marking pass over the sentence the rules' words already wrote: only the tags
        /// are added, so <see cref="Unmarked"/> gives back exactly <paramref name="text"/>. Stat words are never marked
        /// (no stat shares a word with an effect).
        /// </summary>
        public static string Marked(string text)
        {
            if (effectNames == null)
            {
                kindOf = Effects.Kinds.ToDictionary(SkillText.Words, k => k);
                var longestFirst = kindOf.Keys.OrderByDescending(w => w.Length).Select(Regex.Escape);
                effectNames = new Regex(@"\b(" + string.Join("|", longestFirst) + @")\b", RegexOptions.Compiled);
            }
            return effectNames.Replace(text, m =>
            {
                var colour = Effects.IsBad(kindOf[m.Value]) ? BadWord : BuffWord;
                return $"<b><color=#{ColorUtility.ToHtmlStringRGB(colour)}>{m.Value}</color></b>";
            });
        }

        /// <summary>The marks taken out again: what the card said before <see cref="Marked"/> added them.</summary>
        public static string Unmarked(string marked) => Regex.Replace(marked, "</?(b|i|color)(=#[0-9A-Fa-f]{6})?>", "");
    }

    /// <summary>
    /// The hero card's box (P2b-03, re-laid out in P2b-03b from the owner's Strix concept, 02 GDD 17.1.1): a panel in the
    /// middle of the screen that shows while a finger holds a hero and goes when it lifts. Built once by
    /// <see cref="BattleView"/> under the safe area, hidden, and filled each time it opens. Every piece is a plain box and
    /// a text, in reference pixels (1920 x 1080); taps pass through it (it only shows during a hold), and it has no close
    /// button (a card that closes on release has no finger left to press one).
    ///
    /// Top to bottom inside the frame: the <b>header</b> (portrait on the left: the turn bar's picture, the hero's two
    /// letters on a dark square, with the side's badge; on its right the name and the LEADER tag, the class and traits,
    /// the Effects strip and two rows of four stat tiles), then one row per skill.
    /// </summary>
    public sealed class HeroCardView
    {
        /// <summary>The card's size (UI Kit v3 Round 9, OWNER 2026-12-09): 1460 x 980, centred, so its rim ends 24 px clear of the gear at 1920.</summary>
        public const float Width = 1460, Height = 980;
        // v3 layout, in card px from the top left (make_v3_stills.py hero_card): the 96 px title bar inside the 14 px rim,
        // the portrait under it, the Effects well and eight tiles on its right, then five skill rows to the bottom rim.
        const float Rim = 14, BarTop = Rim - 8, BarHeight = 96, BarMid = BarTop + BarHeight / 2, Top = BarTop + BarHeight + 22;
        const float TextSize = 36, MinTextSize = 32, RowGap = 6, TabWidth = 270, TabHeight = 54, WhenHeight = 34, WhenRowHeight = 108;
        /// <summary>The portrait: 260 x 312 in the v3 graphite frame (was 334: B103, the longest card, Ibis's, ran 15 px into the bottom margin).</summary>
        public const float PortraitWidth = 260, PortraitHeight = 312;
        const float PortraitX = Rim + 10, RightX = PortraitX + PortraitWidth + 22, RightWidth = Width - Rim - 10 - RightX;
        const float StripHeight = 84, TilesTop = Top + StripHeight + 12, TileGap = 10;
        const float RowsTop = Top + PortraitHeight + 18, RowsBottom = Height - Rim - 6, RowsX = Rim + 10, RowsWidth = Width - 2 * RowsX;
        const float SentenceX = TabWidth + 28, SentenceWidth = RowsWidth - SentenceX - 20;
        /// <summary>The label role's colour (UI Kit v2: #a9bce0) and the word colour on graphite tabs (#ece6d8).</summary>
        static readonly Color Muted = new Color32(169, 188, 224, 255), TabWord = new Color32(236, 230, 216, 255), GoldWord = new Color32(255, 226, 140, 255);

        public GameObject Root { get; private set; }
        public Text Title { get; private set; }
        public Text Subtitle { get; private set; }
        public GameObject LeaderTag { get; private set; }
        /// <summary>The Effects well's text ("None", or every effect with its turns left, names bold and coloured).</summary>
        public Text EffectsText { get; private set; }
        /// <summary>The portrait box (side-colour backing) and the two letters on it where the hero has no drawn face.</summary>
        public RectTransform Portrait { get; private set; }
        public Text PortraitLetters { get; private set; }
        /// <summary>The hero's face crop on the portrait (<see cref="HeroFace"/>, the tall shape): on instead of the letters where the hero has drawn art.</summary>
        public Image PortraitFace { get; private set; }
        /// <summary>The side's badge at the title bar's left end: a round blue one for yours, a red diamond for the rival.</summary>
        public Image SideBadge { get; private set; }
        /// <summary>The effects row in the Effects well: per effect a framed icon, the name and the count (Round 9).</summary>
        public RectTransform EffectChips => chips;
        /// <summary>The eight stat tiles, in the order they are drawn (two rows of four).</summary>
        public IReadOnlyList<StatTile> Tiles => tiles;
        /// <summary>One box per skill row: the tab's word and the sentence (rich text) on its right.</summary>
        public IReadOnlyList<(Text Label, Text Sentence)> Rows => rows;
        /// <summary>The card now showing, or null when hidden.</summary>
        public HeroCard Showing { get; private set; }
        public bool Visible => Root != null && Root.activeSelf;
        /// <summary>The frame's box: the whole card (1460 x 980) in the middle of the screen.</summary>
        public RectTransform Frame => frame;

        /// <summary>One stat tile: a label over a big white number, in a sunk well.</summary>
        public sealed class StatTile
        {
            public RectTransform Box;
            public Text Label, Value;
        }

        RectTransform frame, content, rowsBox;
        Image wedge, backing, badgePip;
        RectTransform chips;
        bool kitLoaded;
        readonly List<StatTile> tiles = new List<StatTile>();
        readonly List<(Text, Text)> rows = new List<(Text, Text)>();

        /// <summary>The dark shade behind the card; BattleView stretches it past the safe area to the whole screen (B25).</summary>
        public Image Dim { get; private set; }

        public void Build(RectTransform parent)
        {
            var shade = BattleView.NewRect("Hero card", parent);
            shade.Inset(0);
            Root = shade.gameObject;
            Root.SetActive(false);
            Dim = BattleView.Panel("Dim", shade, new Color(0, 0, 0, BattleView.FromStill(0.62f)));   // the field darkens behind the card: the still's 62 % (B80)

            var box = BattleView.Panel("Frame", shade, BattleView.Blue);
            frame = box.rectTransform;
            Centre(frame, Width, Height);
            if (BattleView.Ui("v3_panel") != null)
            {
                // v3: the graphite panel with its title bar. OWNER 2026-12-09: no light bands or side light round the card, the card alone.
                kitLoaded = true;
                BattleView.Kit("Panel", frame, "v3_panel", 8, BattleView.Body);
            }
            else BattleView.Panel("Body", frame, BattleView.Body).rectTransform.Inset(8);
            content = BattleView.NewRect("Content", frame);
            content.Inset(0);

            // Title bar: the side's wash at its left end, badge, name, class and traits, LEADER.
            wedge = BattleView.Panel("Side wash", content, BattleView.Blue, Fade());
            Place(wedge.rectTransform, Rim - 6, BarTop, 360, BarHeight);
            SideBadge = BattleView.SideBadge(content, true, 60, new Vector2(Rim + 44, -BarMid));
            badgePip = BattleView.Panel("Pip", SideBadge.rectTransform, new Color32(235, 244, 255, 255));   // the still's pale centre: a dot, or a small diamond
            Centre(badgePip.rectTransform, 20, 20);
            Title = BattleView.Lettering(BattleView.Label("Name", content, "", 64, Color.white, TextAnchor.MiddleLeft));
            Title.fontStyle = FontStyle.Italic;
            Title.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            Place(Title.rectTransform, Rim + 92, BarTop + 4, 600, BarHeight - 8);
            Subtitle = BattleView.Label("Class and traits", content, "", 36, Muted, TextAnchor.MiddleLeft);
            Place(Subtitle.rectTransform, Rim + 92 + 630, BarTop + 4, 400, BarHeight - 8);

            var tag = BattleView.Kit("Leader tag", content, "v3_tag_gold", 0, BattleView.Gold);
            Place(tag.rectTransform, Width - Rim - 24 - 196, BarMid - 28, 196, 56);
            var crown = BattleView.Panel("Crown", tag.rectTransform, new Color32(40, 26, 6, 255), BattleView.Ui("crown"));
            Place(crown.rectTransform, 18, 11, 34, 34);
            crown.gameObject.SetActive(BattleView.Ui("crown") != null);
            var tagWord = BattleView.Lettering(BattleView.Label("Text", tag.rectTransform, "LEADER", 40, BattleView.Body, TextAnchor.MiddleLeft));
            Place(tagWord.rectTransform, 62, 0, 196 - 62 - 8, 56);
            LeaderTag = tag.gameObject;

            // The portrait: a side-colour backing darkened downwards, the face (or letters) masked, the graphite frame over it.
            // B28: the side colour sits inside the inset too, so its square corners never show past the frame's cut corners.
            Portrait = BattleView.NewRect("Portrait", content);
            Place(Portrait, PortraitX, Top, PortraitWidth, PortraitHeight);
            var inside = BattleView.NewRect("Inside", Portrait);
            inside.Inset(10);
            inside.gameObject.AddComponent<RectMask2D>();   // the inset rule (D1c): the portrait stops at the frame's inner edge
            backing = BattleView.Panel("Backing", inside, BattleView.Blue);
            BattleView.Panel("Shade", inside, new Color(0, 0, 0, 0.45f));
            PortraitFace = BattleView.Panel("Face", inside, Color.white);
            PortraitFace.gameObject.SetActive(false);
            PortraitLetters = BattleView.Label("Letters", inside, "", 120, Color.white, TextAnchor.MiddleCenter);
            PortraitLetters.fontStyle = FontStyle.Bold;
            if (BattleView.Ui("v3_card") != null) BattleView.Kit("Portrait frame", Portrait, "v3_card", 8, Color.clear);

            // The Effects well: a tab, then "None" or the list.
            var strip = BattleView.Kit("Effects strip", content, "v3_well", 4, BattleView.Track).rectTransform;
            Place(strip, RightX, Top, RightWidth, StripHeight);
            Tab(strip, "EFFECTS", 10, 18, 150, 48, false, null);
            EffectsText = BattleView.Label("Effects", strip, "", (int)TextSize, Color.white, TextAnchor.MiddleLeft);
            if (BattleView.SentenceFont != null) EffectsText.font = BattleView.SentenceFont;
            EffectsText.resizeTextForBestFit = true;
            EffectsText.resizeTextMinSize = (int)MinTextSize;
            EffectsText.resizeTextMaxSize = (int)TextSize;
            EffectsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(EffectsText.rectTransform, 182, 4, RightWidth - 182 - 16, StripHeight - 8);
            chips = BattleView.NewRect("Effect chips", strip);
            Place(chips, 182, 0, RightWidth - 182 - 16, StripHeight);

            // Two rows of four tiles, 10 px apart, filling down to the portrait's bottom.
            var tileWidth = (RightWidth - 3 * TileGap) / 4;
            var tileHeight = (Top + PortraitHeight - TilesTop - TileGap) / 2;
            for (int i = 0; i < 8; i++)
            {
                var tile = BattleView.Kit("Tile", content, "v3_well", 4, BattleView.Background).rectTransform;
                Place(tile, RightX + (i % 4) * (tileWidth + TileGap), TilesTop + (i / 4) * (tileHeight + TileGap), tileWidth, tileHeight);
                var label = BattleView.Label("Label", tile, "", 32, Muted, TextAnchor.MiddleCenter);
                Place(label.rectTransform, 4, tileHeight * 0.30f - 24, tileWidth - 8, 40);
                var value = BattleView.Label("Value", tile, "", 48, Color.white, TextAnchor.MiddleCenter);
                Place(value.rectTransform, 4, tileHeight * 0.68f - 32, tileWidth - 8, 56);
                tiles.Add(new StatTile { Box = tile, Label = label, Value = value });
            }

            rowsBox = BattleView.NewRect("Skill rows", content);
            Place(rowsBox, RowsX, RowsTop, RowsWidth, RowsBottom - RowsTop);
        }

        // A v3 label tab: graphite (or gold-rimmed) with the skill's emblem in the left slot and the word centred after it.
        static Text Tab(RectTransform parent, string word, float x, float y, float w, float h, bool gold, string icon)
        {
            var tab = BattleView.Kit("Tab", parent, gold ? "v3_tab_gold" : "v3_tab", 4, BattleView.Track);
            Place(tab.rectTransform, x, y, w, h);
            var slot = icon == null && w <= 200 ? 0 : 9 + (h - 8);
            if (icon != null && BattleView.Ui(icon) != null)
            {
                var emblem = BattleView.Panel("Emblem", tab.rectTransform, gold ? (Color)GoldWord : Color.white, BattleView.Ui(icon));
                emblem.preserveAspect = true;
                Place(emblem.rectTransform, 9, 4, h - 8, h - 8);
            }
            var text = BattleView.Label("Word", tab.rectTransform, word, 32, gold ? GoldWord : TabWord, TextAnchor.MiddleCenter);
                        Place(text.rectTransform, slot, 0, w - slot, h);
            return text;
        }

        /// <summary>The height Unity needs to lay <paramref name="text"/> out at <paramref name="size"/> px in its box's width, not shrunk.</summary>
        public static float HeightAt(Text text, int size)
        {
            var settings = text.GetGenerationSettings(new Vector2(text.rectTransform.rect.width, 0));
            settings.resizeTextForBestFit = false;
            settings.fontSize = size;
            return text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit;
        }

        // A box at (x, y) from the top left of its parent, with the given size.
        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void Centre(RectTransform rect, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// Opens the card with this content (drawn fresh each time, on top of everything in the safe area).
        /// <paramref name="face"/>: the hero's face crop where they have drawn art (null: the two letters).
        /// </summary>
        public void Show(HeroCard card, Sprite face = null)
        {
            Showing = card;
            var mine = card.Side == Side.Player;
            var side = mine ? BattleView.Blue : BattleView.Red;
            var kit = kitLoaded;
            frame.GetComponent<Image>().color = kit ? Color.clear : side;   // without the kit the frame itself is the side colour
            wedge.color = new Color(side.r, side.g, side.b, 0.62f);
            backing.color = side;
            BattleView.SetSideBadge(SideBadge, mine);
            var ring = BattleView.Ui(mine ? "disc" : "frame_diamond");   // Round 9: the ringed disc (yours), the framed diamond (rival)
            if (ring != null) { SideBadge.sprite = ring; SideBadge.rectTransform.localRotation = Quaternion.identity; }
            badgePip.sprite = mine ? BattleView.Rounded : null;
            badgePip.rectTransform.localRotation = mine || ring == null ? Quaternion.identity : Quaternion.Euler(0, 0, 45);
            badgePip.rectTransform.sizeDelta = mine ? new Vector2(20, 20) : new Vector2(17, 17);
            badgePip.color = mine ? new Color32(235, 244, 255, 255) : new Color32(255, 236, 236, 255);
            PortraitLetters.text = BattleView.Initials(card.Name);
            PortraitFace.sprite = face;
            PortraitFace.gameObject.SetActive(face != null);
            if (face != null)   // v3: the face fills the slot's width, top-aligned; the mask clips what runs below
                Place(PortraitFace.rectTransform, 0, 0, PortraitWidth - 20, (PortraitWidth - 20) * face.rect.height / face.rect.width);
            PortraitLetters.gameObject.SetActive(face == null);
            Title.text = card.Name;
            LeaderTag.SetActive(card.IsLeader);
            Subtitle.text = string.Join("  ·  ", new[] { card.ClassName }.Concat(card.Traits)).ToUpperInvariant();   // the still's capitals
            // The class line starts 30 px after the name and stops before the LEADER tag (or the rim).
            var nameWidth = Mathf.Min(Title.preferredWidth, 600);
            Place(Title.rectTransform, Rim + 92, BarTop + 4, nameWidth, BarHeight - 8);
            var subX = Rim + 92 + nameWidth + 30;
            var subEnd = card.IsLeader ? Width - Rim - 24 - 196 - 16 : Width - Rim - 16;
            Place(Subtitle.rectTransform, subX, BarTop + 4, Mathf.Max(0, subEnd - subX), BarHeight - 8);

            EffectsText.text = card.Chips.Count == 0 ? "None" : "";
            EffectsText.color = new Color32(150, 160, 182, 255);
            ShowChips(card.Chips);

            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].Label.text = card.Stats[i].Label.ToUpperInvariant();
                tiles[i].Value.text = card.Stats[i].Value;
            }

            // One well per row (four, or five with the Leader skill) sharing the height under the portrait. Each is as tall as
            // its sentence needs at the largest size that lets every row fit (36, then 34, then 32: 17.1), and what is left
            // over is shared evenly, so a long Ultimate or Leader sentence is never clipped while a short one wastes no room.
            Clear();
            var built = new List<(RectTransform Well, Text Label, Text Sentence, Text When)>();
            foreach (var line in card.Lines)
            {
                var leaderRow = line.Label.StartsWith("Leader");
                var well = BattleView.Kit(line.Label, rowsBox, "v3_well", 4, BattleView.Track).rectTransform;
                Place(well, 0, 0, RowsWidth, 100);
                var word = leaderRow ? "LEADER SKILL" : line.Label.ToUpperInvariant();
                var label = Tab(well, word, 10, 10, TabWidth, TabHeight, line.Label == "Ultimate" || leaderRow, Icon(line.Label));
                Text when = null;
                if (line.Label == HeroCard.LeaderLabelWhenNot)
                {
                    // B30: its own 34 px band under the tab, 14 px clear of the row's bottom at the smallest row (108).
                    when = BattleView.Label("When leading", well, "WHEN LEADING", 28, new Color32(140, 152, 176, 255), TextAnchor.MiddleCenter);
                    Place(when.rectTransform, 10 + 9 + 46, 10 + TabHeight, TabWidth - 55, WhenHeight);
                }
                var text = BattleView.Label(line.Label + " text", well, HeroCard.Sentence(HeroCard.Marked(line.Text)), (int)TextSize, Color.white, TextAnchor.MiddleLeft);
                if (BattleView.SentenceFont != null) text.font = BattleView.SentenceFont;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.lineSpacing = 1f;
                Place(text.rectTransform, SentenceX, 0, SentenceWidth, 100);   // the width is what the measuring needs
                built.Add((well, label, text, when));
            }
            var room = RowsBottom - RowsTop - RowGap * (built.Count - 1);
            var size = (int)MinTextSize;
            List<float> needed = null;
            foreach (var s in new[] { (int)TextSize, 34, (int)MinTextSize })
            {
                needed = built.Select(b => Mathf.Max(HeightAt(b.Sentence, s) + 12, b.When != null ? WhenRowHeight : 70)).ToList();
                size = s;
                if (needed.Sum() <= room) break;
            }
            var spare = Mathf.Max(0, (room - needed.Sum()) / built.Count);
            var y = 0f;
            for (int i = 0; i < built.Count; i++)
            {
                var rowHeight = needed[i] + spare;
                Place(built[i].Well, 0, y, RowsWidth, rowHeight);
                built[i].Sentence.fontSize = size;
                Place(built[i].Sentence.rectTransform, SentenceX, 0, SentenceWidth, rowHeight);
                rows.Add((built[i].Label, built[i].Sentence));
                y += rowHeight + RowGap;
            }

            Root.transform.SetAsLastSibling();
            Root.SetActive(true);
        }

        // A left-to-right fade (opaque to clear), made once: the side's wash on the title bar fades out to the right.
        static Sprite fade;
        static Sprite Fade()
        {
            if (fade != null) return fade;
            var tex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int x = 0; x < 64; x++) tex.SetPixel(x, 0, new Color(1, 1, 1, Mathf.Pow(1 - x / 63f, 1.3f)));
            tex.Apply();
            return fade = Sprite.Create(tex, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
        }

        // The skill's own emblem from the battle buttons (a crown on the Leader skill; Passive has none).
        static string Icon(string label) => label == "Basic" ? "emblem_fist" : label == "Special" ? "emblem_burst"
            : label == "Ultimate" ? "emblem_flame" : label.StartsWith("Leader") ? "crown" : null;

        public void Hide()
        {
            Showing = null;
            if (Root != null) Root.SetActive(false);
        }

        // The skill rows drawn by the last Show; the header pieces are built once and only refilled.
        // Round 9: each effect as its kit icon in the buff (green) or bad (red) frame, its name in the label font and colour,
        // then the count in white; 34 px between effects. Steps down to 32 px, then a 12 px gap, if the row would run past the strip.
        void ShowChips(IReadOnlyList<(string Kind, bool Bad, string Name, string Count)> list)
        {
            foreach (var (size, gap) in new[] { ((int)TextSize, 34f), ((int)MinTextSize, 34f), ((int)MinTextSize, 12f) })
            {
                Empty(chips);
                var x = 0f;
                foreach (var (kind, bad, name, count) in list)
                {
                    var tint = bad ? BattleView.BadTint : BattleView.BuffTint;
                    var frameArt = BattleView.Ui(bad ? "fx_frame_bad" : "fx_frame_buff");
                    var box = BattleView.Panel(name, chips, frameArt != null ? tint : Color.clear, frameArt);
                    Place(box.rectTransform, x, 18, 48, 48);
                    var art = BattleView.Ui("fx_" + kind);
                    if (art != null) Place(BattleView.Panel("Icon", box.rectTransform, Color.white, art).rectTransform, 7, 7, 34, 34);
                    var word = BattleView.Label("Name", chips, name, size, bad ? HeroCard.BadWord : HeroCard.BuffWord, TextAnchor.MiddleLeft);
                    var w = word.preferredWidth;
                    Place(word.rectTransform, x + 58, 0, w, StripHeight);
                    x += 58 + w;
                    if (count != "")
                    {
                        var n = BattleView.Label("Count", chips, count, size, Color.white, TextAnchor.MiddleLeft);
                        Place(n.rectTransform, x + 10, 0, n.preferredWidth, StripHeight);
                        x += 10 + n.preferredWidth;
                    }
                    x += gap;
                }
                if (x - gap <= chips.rect.width) break;
            }
        }

        static void Empty(RectTransform box)
        {
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                var child = box.GetChild(i).gameObject;
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Object.Destroy(child); else Object.DestroyImmediate(child);
            }
        }

        void Clear()
        {
            rows.Clear();
            Empty(rowsBox);
        }
    }
}

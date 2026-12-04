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

        /// <summary>The card of <paramref name="who"/> as the fight stands now. <paramref name="leader"/>: they lead their team.</summary>
        public static HeroCard Of(GameData data, Fighter who, bool leader)
        {
            var hero = who.Hero;
            var lines = new List<Line>
            {
                new Line("Basic", SkillText.Sentence(hero.Basic)),
                new Line("Special", SkillText.Sentence(hero.Special)),
                new Line("Ultimate", SkillText.Sentence(hero.Ultimate)),
                new Line("Passive", SkillText.PassiveSentence(hero.Passive)),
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
                    ("Health", who.MaxHealth.ToString()),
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
            };
        }

        /// <summary>
        /// One effect in words: "Offense Up: 2 turns left", "Barrier (120 left): 1 turn left", "Momentum (3 stacks)",
        /// "Stun: next turn skipped". Turns left count the holder's own turns, as the icon's number does (P2b-02).
        /// </summary>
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
        public static string Unmarked(string marked) => Regex.Replace(marked, "</?(b|color)(=#[0-9A-Fa-f]{6})?>", "");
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
        /// <summary>The card's size: inside the safe area at 1920 x 1080 (90 px side margins, 24 px top and bottom).</summary>
        public const float Width = 1500, Height = 980;
        // Measured inside the content box (the frame less its 8 px edge and 24 px padding): 1436 x 916, from the top left.
        const float Pad = 24, Inner = Width - 2 * 8 - 2 * Pad, InnerHeight = Height - 2 * 8 - 2 * Pad;
        const float LabelWidth = 236, TextSize = 36, MinTextSize = 32, RowGap = 6;
        /// <summary>The portrait slot: 250 wide, as designed, and the header's whole height (a reading, 03 Architecture R47).</summary>
        public const float PortraitWidth = 250, HeaderHeight = 430;
        const float RightX = PortraitWidth + 24, RightWidth = Inner - RightX;
        const float TileHeight = 92, TileGap = 8, StripTop = 130, StripHeight = 100, TilesTop = 238, RowsTop = HeaderHeight + 12;

        public GameObject Root { get; private set; }
        public Text Title { get; private set; }
        public Text Subtitle { get; private set; }
        public GameObject LeaderTag { get; private set; }
        /// <summary>The Effects strip's text ("Effects: none", or every effect with its turns left, names bold and coloured).</summary>
        public Text EffectsText { get; private set; }
        /// <summary>The portrait square and the two letters on it (the turn bar's picture, enlarged).</summary>
        public RectTransform Portrait { get; private set; }
        public Text PortraitLetters { get; private set; }
        /// <summary>The hero's face crop on the portrait (<see cref="HeroFace"/>, the tall shape): on instead of the letters where the hero has drawn art.</summary>
        public Image PortraitFace { get; private set; }
        /// <summary>The side's badge on the portrait: a round blue one for yours, a red diamond for the rival.</summary>
        public Image SideBadge { get; private set; }
        /// <summary>The eight stat tiles, in the order they are drawn (two rows of four).</summary>
        public IReadOnlyList<StatTile> Tiles => tiles;
        /// <summary>One box per skill row: the label on the left and the sentence (rich text) on the right.</summary>
        public IReadOnlyList<(Text Label, Text Sentence)> Rows => rows;
        /// <summary>The card now showing, or null when hidden.</summary>
        public HeroCard Showing { get; private set; }
        public bool Visible => Root != null && Root.activeSelf;
        /// <summary>The frame's box: the whole card (1500 x 980) in the middle of the screen.</summary>
        public RectTransform Frame => frame;

        /// <summary>One stat tile: a small gold label over a big white number, on a darker strip.</summary>
        public sealed class StatTile
        {
            public RectTransform Box;
            public Text Label, Value;
        }

        RectTransform frame, body, content, rowsBox;
        readonly List<StatTile> tiles = new List<StatTile>();
        readonly List<(Text, Text)> rows = new List<(Text, Text)>();

        public void Build(RectTransform parent)
        {
            var shade = BattleView.NewRect("Hero card", parent);
            shade.Inset(0);
            Root = shade.gameObject;
            Root.SetActive(false);

            var box = BattleView.Panel("Frame", shade, BattleView.Blue);
            frame = box.rectTransform;
            Centre(frame, Width, Height);
            body = BattleView.Panel("Body", frame, BattleView.Body).rectTransform;
            body.Inset(8);
            if (BattleView.Ui("panel") != null)
            {
                // D1d: THE panel, behind the body (now see-through glass; no live blur, Q1 OWNER).
                BattleView.Kit("Panel", frame, "panel", 8, BattleView.Body).transform.SetSiblingIndex(0);
                body.GetComponent<Image>().color = Color.clear;
            }
            content = BattleView.NewRect("Content", body);
            content.Inset(Pad);

            // The portrait: the turn bar's picture (a side-coloured frame round a dark square with the hero's letters and
            // the side's badge in the corner), enlarged. No new art; the slot takes a drawn face later.
            var picture = BattleView.Panel("Portrait", content, BattleView.Blue);
            Portrait = picture.rectTransform;
            Place(Portrait, 0, 0, PortraitWidth, HeaderHeight);
            var inside = BattleView.Panel("Inside", Portrait, BattleView.Background).rectTransform;
            inside.Inset(8);
            inside.gameObject.AddComponent<RectMask2D>(); // the inset rule (D1c): the portrait stops at the frame's inner edge
            PortraitFace = BattleView.Panel("Face", inside, Color.white);
            PortraitFace.gameObject.SetActive(false);
            PortraitLetters = BattleView.Label("Letters", inside, "", 120, Color.white, TextAnchor.MiddleCenter);
            PortraitLetters.fontStyle = FontStyle.Bold;
            SideBadge = BattleView.SideBadge(inside, true, 44, new Vector2(34, -34));

            Title = BattleView.Label("Name", content, "", 64, Color.white, TextAnchor.MiddleLeft);
            Title.fontStyle = FontStyle.Bold;
            Place(Title.rectTransform, RightX, 0, RightWidth - 260, 76);

            var tag = BattleView.Panel("Leader tag", content, BattleView.Gold, BattleView.Rounded);
            tag.type = Image.Type.Sliced;
            if (BattleView.Ui("tag_slant") != null) BattleView.SetKit(tag, "tag_slant");   // D1d: slanted tag, tinted gold below
            if (BattleView.Ui("tag_slant") != null) tag.color = BattleView.Gold;
            Place(tag.rectTransform, Inner - 240, 2, 240, 72);
            BattleView.Label("Text", tag.rectTransform, "LEADER", 40, BattleView.Body, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            LeaderTag = tag.gameObject;

            Subtitle = BattleView.Label("Class and traits", content, "", 40, HeroFigure.EdgeNavy, TextAnchor.MiddleLeft);   // navy on the light panel (D1b contrast)
            Place(Subtitle.rectTransform, RightX, 80, RightWidth, 44);

            // The Effects strip: a darker band, so "none" and a list both have a place to be.
            var strip = BattleView.Kit("Effects strip", content, "well", 0, BattleView.Track);   // D1d: a well
            Place(strip.rectTransform, RightX, StripTop, RightWidth, StripHeight);
            EffectsText = BattleView.Label("Effects", strip.rectTransform, "", (int)TextSize, Color.white, TextAnchor.MiddleLeft);
            EffectsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            EffectsText.resizeTextForBestFit = true;
            EffectsText.resizeTextMinSize = (int)MinTextSize;
            EffectsText.resizeTextMaxSize = (int)TextSize;
            EffectsText.rectTransform.offsetMin = new Vector2(16, 4);
            EffectsText.rectTransform.offsetMax = new Vector2(-16, -4);

            // Two rows of four tiles, 8 px apart.
            var tileWidth = (RightWidth - 3 * TileGap) / 4;
            for (int i = 0; i < 8; i++)
            {
                var tile = BattleView.Kit("Tile", content, "stat_tile", 0, BattleView.Background).rectTransform;   // D1d: the stat tile (a well)
                Place(tile, RightX + (i % 4) * (tileWidth + TileGap), TilesTop + (i / 4) * (TileHeight + TileGap), tileWidth, TileHeight);
                var labelStrip = BattleView.Panel("Label strip", tile, BattleView.Ui("stat_tile") != null ? Color.clear : (Color)BattleView.Track).rectTransform;
                labelStrip.Band(0, 38, left: 0, right: 0);
                var label = BattleView.Label("Label", labelStrip, "", 32, BattleView.Gold, TextAnchor.MiddleCenter);
                label.fontStyle = FontStyle.Bold;
                var value = BattleView.Label("Value", tile, "", 44, Color.white, TextAnchor.MiddleCenter);
                value.fontStyle = FontStyle.Bold;
                value.rectTransform.Band(38, TileHeight, left: 0, right: 0);
                tiles.Add(new StatTile { Box = tile, Label = label, Value = value });
            }

            rowsBox = BattleView.NewRect("Skill rows", content);
            Place(rowsBox, 0, RowsTop, Inner, InnerHeight - RowsTop);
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
            frame.GetComponent<Image>().color = side;
            Portrait.GetComponent<Image>().color = side;
            BattleView.SetSideBadge(SideBadge, mine);
            PortraitLetters.text = BattleView.Initials(card.Name);
            PortraitFace.sprite = face;
            PortraitFace.gameObject.SetActive(face != null);
            PortraitLetters.gameObject.SetActive(face == null);
            Title.text = card.Name;
            LeaderTag.SetActive(card.IsLeader);
            Subtitle.text = string.Join("  ·  ", new[] { card.ClassName }.Concat(card.Traits));

            EffectsText.text = "Effects: " + (card.ActiveEffects.Count == 0 ? "none" : string.Join("   ", card.ActiveEffects.Select(HeroCard.Marked)));
            EffectsText.color = card.ActiveEffects.Count == 0 ? BattleView.HealthColor : Color.white;

            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].Label.text = card.Stats[i].Label;
                tiles[i].Value.text = card.Stats[i].Value;
            }

            // One band per sentence (four, or five for the leader) sharing the height under the header. Each band is as tall
            // as its sentence needs at the 32 px floor, and what is left over is shared out evenly, so a long Ultimate or
            // Leader sentence (three lines) is never clipped while a short one doesn't waste room.
            Clear();
            var texts = new List<(Text Label, Text Sentence)>();
            foreach (var line in card.Lines)
            {
                var label = BattleView.Label(line.Label, rowsBox, line.Label, (int)TextSize, BattleView.Gold, TextAnchor.UpperLeft);
                label.fontStyle = FontStyle.Bold;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;   // "Leader skill (when leading)" takes two or three lines
                Place(label.rectTransform, 0, 0, LabelWidth - 8, 100);   // the width is what the measuring needs
                var text = BattleView.Label(line.Label + " text", rowsBox, HeroCard.Marked(line.Text), (int)TextSize, Color.white, TextAnchor.UpperLeft);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.resizeTextForBestFit = true;       // a long sentence shrinks a little, never under 32 px (17.1)
                text.resizeTextMinSize = (int)MinTextSize;
                text.resizeTextMaxSize = (int)TextSize;
                Place(text.rectTransform, LabelWidth, 0, Inner - LabelWidth, 100);   // the width is what the measuring needs
                texts.Add((label, text));
            }
            var needed = texts.Select(t => Mathf.Max(HeightAt(t.Sentence, (int)MinTextSize), HeightAt(t.Label, (int)TextSize)) + RowGap).ToList();
            var spare = Mathf.Max(0, (InnerHeight - RowsTop - needed.Sum()) / texts.Count);
            var y = 0f;
            for (int i = 0; i < texts.Count; i++)
            {
                var rowHeight = needed[i] + spare;
                Place(texts[i].Label.rectTransform, 0, y, LabelWidth - 8, rowHeight);
                Place(texts[i].Sentence.rectTransform, LabelWidth, y, Inner - LabelWidth, rowHeight);
                rows.Add(texts[i]);
                y += rowHeight;
            }

            Root.transform.SetAsLastSibling();
            Root.SetActive(true);
        }

        public void Hide()
        {
            Showing = null;
            if (Root != null) Root.SetActive(false);
        }

        // The skill rows drawn by the last Show; the header pieces are built once and only refilled.
        void Clear()
        {
            rows.Clear();
            for (int i = rowsBox.childCount - 1; i >= 0; i--)
            {
                var child = rowsBox.GetChild(i).gameObject;
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Object.Destroy(child); else Object.DestroyImmediate(child);
            }
        }
    }
}

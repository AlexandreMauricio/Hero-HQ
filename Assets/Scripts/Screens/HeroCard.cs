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
        /// <summary>One labelled line of the card ("Basic", "Passive", "Leader skill"), the skill's name where it has one, and its sentence.</summary>
        public readonly struct Line
        {
            public Line(string label, string text, string name = null)
            {
                Label = label;
                Text = text;
                Name = name;
            }

            public string Name { get; }
            /// <summary>The sentence without the skill's name in front, for the card that writes the name on its own line.</summary>
            public string Body => Name == null ? Text : Text.Substring(SkillText.Lead(Name).Length);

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
                new Line("Basic", SkillText.Sentence(hero.Basic), hero.Basic.Name),
                new Line("Special", SkillText.Sentence(hero.Special), hero.Special.Name),
                new Line("Ultimate", SkillText.Sentence(hero.Ultimate), hero.Ultimate.Name),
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
                Chips = who.Effects.Select(e => SheetChip(e, who.TurnsStarted)).ToList(),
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

        // B138: on the sheet a Barrier also says how much it still holds: "Barrier 860 left, 2 turns".
        static (string Kind, bool Bad, string Name, string Count) SheetChip(Effect effect, int turnsStarted)
        {
            var chip = EffectChip(effect, turnsStarted);
            if (effect.Kind != "barrier") return chip;
            var turns = chip.Count == "" ? "" : $", {chip.Count} turn{(chip.Count == "1" ? "" : "s")}";
            chip.Count = $"{effect.Amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} left{turns}";
            return chip;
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

        /// <summary>A buff's name on the card: 01 Vision's <i>good</i>, a touch lighter so it reads on the dark cloth (4.5 : 1, tested).</summary>
        public static readonly Color32 BuffWord = new Color32(140, 208, 134, 255);
        /// <summary>A bad effect's name on the card: 01 Vision's <i>bad</i>, lightened the same way.</summary>
        public static readonly Color32 BadWord = new Color32(240, 116, 102, 255);

        static Regex effectNames;
        static Dictionary<string, string> kindOf;

        /// <summary>
        /// The same text with each of the ten effect names coloured by kind (buff green, bad effect red), as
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
                return $"<color=#{ColorUtility.ToHtmlStringRGB(colour)}>{m.Value}</color>";
            });
        }

        /// <summary>The marks taken out again: what the card said before <see cref="Marked"/> added them.</summary>
        public static string Unmarked(string marked) => Regex.Replace(marked, "</?(b|i|color)(=#[0-9A-Fa-f]{6})?>", "");
    }

    /// <summary>
    /// The hero card on screen: the inked character sheet (01 Vision <i>Ink look</i>, step 2, OWNER 2026-12-22). It shows while a
    /// finger holds a hero and goes when it lifts, so it has no close button (02 GDD 17.1.1, OWNER). Built once by
    /// <see cref="BattleView"/> under the safe area, hidden, and filled each time it opens; taps pass through it.
    ///
    /// Left: the hero, large, over a stroke of their side's paint. Right: a dark cloth panel with the name on a brush stroke, the
    /// effects on them now, eight stats, then a row per skill. A hero without the inked drawing (<c>ink_&lt;id&gt;_sheet</c>) shows
    /// their battle figure, and one without skill pictures (<c>ink_&lt;id&gt;_basic</c>…) today's symbols in the same rings.
    /// </summary>
    public sealed class HeroCardView
    {
        /// <summary>The cloth panel, in px of the 1080-high screen, and its top edge.</summary>
        public const float Width = 1222, Height = 1014, Top = 32;
        /// <summary>The panel's distance from the safe area's right edge: beside the gear; or, where that leaves the hero less than <see cref="HeroRoom"/>, over the gear's place.</summary>
        public const float BesideGear = 242, OverGear = 24, HeroRoom = 674;
        /// <summary>The still's hero: this much room left of the panel at full size; feet this far down; figures at most this high.</summary>
        const float FullRoom = 876, Feet = 996, FigureHeight = 860;
        /// <summary>A battle figure stands 720 px high in its 1024 px picture, its feet 20 px above the picture's foot.</summary>
        const float FigureStands = 720, FigureFoot = 20;
        // From the panel's top left corner, as the still has them.
        const float TextX = 38, SkillX = 142, TextEnd = 1192, StatStep = 298, StatRow = 96, RowsTop = 412, RowsFoot = 1006;
        /// <summary>The sentences' sizes: the largest that lets every row fit.</summary>
        public const int TextSize = 36, MinTextSize = 32;
        const float RowGap = 14, SkillDisc = 86, LeaderDisc = 62;
        static readonly Color Dim = new Color32(176, 176, 184, 255), Words = new Color32(232, 230, 226, 255), Gold = new Color32(236, 190, 104, 255);
        static readonly Color MarkYours = new Color32(98, 136, 190, 255), MarkTheirs = new Color32(200, 84, 78, 255);
        static readonly Color BadgeYours = new Color32(58, 92, 144, 255), BadgeTheirs = new Color32(150, 44, 46, 255), Cloth = new Color32(33, 35, 45, 255);

        public GameObject Root { get; private set; }
        /// <summary>The dark shade behind everything; BattleView stretches it past the safe area to the whole screen (B25).</summary>
        public Image Shade { get; private set; }
        /// <summary>The hero standing large, the paint behind them and the pale sketches on it (only a hero who has them).</summary>
        public Image Hero { get; private set; }
        public Image Paint { get; private set; }
        public Image Sketches { get; private set; }
        /// <summary>The cloth panel's box.</summary>
        public RectTransform Frame { get; private set; }
        /// <summary>The brush stroke under the name: blue for yours, red for the rival.</summary>
        public Image NameStroke { get; private set; }
        public Text Title { get; private set; }
        public Text Subtitle { get; private set; }
        public GameObject LeaderTag { get; private set; }
        /// <summary>The side's badge before the name: a round one for yours, a diamond for the rival.</summary>
        public Image SideBadge { get; private set; }
        /// <summary>"None" when no effect is on the hero; and the row of effects: symbol, name and count.</summary>
        public Text EffectsText { get; private set; }
        public RectTransform EffectChips { get; private set; }
        /// <summary>The eight stats, in two rows of four: the short mark beside each, its label and its number.</summary>
        public List<(Image Mark, Text Label, Text Value)> Stats { get; } = new List<(Image, Text, Text)>();
        /// <summary>One per skill row: the round picture, the skill's name (null for the passive and Leader skill), what kind it is, and the sentence.</summary>
        public List<Row> Rows { get; } = new List<Row>();
        /// <summary>The card now showing, or null when hidden.</summary>
        public HeroCard Showing { get; private set; }
        public bool Visible => Root != null && Root.activeSelf;
        /// <summary>The panel lies over the gear's place (a narrow screen), so the gear hides while the card shows.</summary>
        public bool OverTheGear { get; private set; }

        public sealed class Row
        {
            public RectTransform Box, Picture;
            public Text Name, Label, Sentence;
        }

        Image badgeRing, badgeDot, badgeEdge;
        RectTransform rowsBox;

        public void Build(RectTransform parent)
        {
            var root = BattleView.NewRect("Hero card", parent);
            root.Inset(0);
            Root = root.gameObject;
            Root.SetActive(false);
            Shade = BattleView.Panel("Shade", root, new Color(24 / 255f, 23 / 255f, 30 / 255f, BattleView.FromStill(0.8f)));
            Paint = BattleView.Panel("Paint", root, Color.white);
            Sketches = BattleView.Panel("Sketches", root, Color.white);
            foreach (var picture in new[] { Paint, Sketches })
            {
                // saved from 160 px outside the screen's left edge (phones with a camera hole), 1360 wide; a little larger,
                // so the picture's outermost pixels, which the phone's compression can spoil, stay off the screen
                picture.rectTransform.anchorMax = new Vector2(0, 1);
                picture.rectTransform.pivot = new Vector2(0, 0.5f);
                picture.rectTransform.sizeDelta = new Vector2(1370, 8);
                picture.rectTransform.anchoredPosition = new Vector2(-165, 0);
            }
            Hero = BattleView.Panel("Hero", root, Color.white);

            Frame = BattleView.NewRect("Panel", root);
            BattleView.Kit("Cloth", Frame, "ink_panel", 24, Cloth);
            NameStroke = BattleView.Panel("Name stroke", Frame, Color.white);
            Place(NameStroke.rectTransform, -42, -18, 1082, 140);
            badgeEdge = Badge(60, HeroFigure.Ink);
            SideBadge = Badge(52, BattleView.InkBone);
            badgeRing = Badge(42, BadgeYours);
            badgeDot = Badge(25, BattleView.InkBone);
            Title = BattleView.Lettering(Line("Name", Frame, "", 100, BattleView.InkBone));
            BattleView.InkEdge(Title, 3);
            Subtitle = Line("Class and traits", Frame, "", 38, BattleView.InkBone);

            var tag = BattleView.NewRect("Leader tag", Frame);
            Place(tag, 1032, 26, 184, 56);
            BattleView.Kit("Stroke", tag, "ink_tag_gold", 8, HeroFigure.ChargeGold);
            var crown = BattleView.Panel("Crown", tag, HeroFigure.Ink, BattleView.Ui("ink_crown_plain"));
            Place(crown.rectTransform, 22, 11, 36, 36);
            crown.enabled = crown.sprite != null;
            Place(BattleView.Label("Text", tag, "LEADER", 34, HeroFigure.Ink, TextAnchor.MiddleLeft).rectTransform, 64, 1, 112, 56);
            LeaderTag = tag.gameObject;

            Base(Line("Effects label", Frame, "EFFECTS", 34, Dim), TextX, 169);
            EffectsText = Line("Effects", Frame, "None", 40, Dim);
            Base(EffectsText, 164, 171);
            EffectChips = BattleView.NewRect("Effect chips", Frame);
            Place(EffectChips, 164, 128, TextEnd - 164, 56);

            for (int i = 0; i < 8; i++)
            {
                float x = TextX + i % 4 * StatStep, y = 218 + i / 4 * StatRow;
                var mark = BattleView.Panel("Mark", Frame, Color.white, BattleView.Ui("ink_mark"));
                Place(mark.rectTransform, x - 9, y - 20, 20, 90);
                var label = Line("Label", Frame, "", 34, Dim);
                Base(label, x + 20, y + 12);
                var value = Line("Value", Frame, "", 54, BattleView.InkBone);
                Base(value, x + 20, y + 63);
                Stats.Add((mark, label, value));
            }
            Rule(Frame, 32, 1158, 404, 1);
            rowsBox = BattleView.NewRect("Skill rows", Frame);
            Place(rowsBox, 0, RowsTop, Width, RowsFoot - RowsTop);
        }

        Image Badge(float size, Color colour)
        {
            var part = BattleView.Panel("Badge", Frame, colour);
            Place(part.rectTransform, 58 - size / 2, 53 - size / 2, size, size);
            return part;
        }

        // One line of text whose letters start at x and stand on y (see Base).
        static Text Line(string name, Transform parent, string words, int size, Color colour) =>
            BattleView.Label(name, parent, words, size, colour, TextAnchor.UpperLeft);

        /// <summary>Puts a line's letters on <paramref name="y"/> (their foot), from <paramref name="x"/>; the box is as big as the words.</summary>
        static void Base(Text line, float x, float y) =>
            Place(line.rectTransform, Mathf.Round(x), Mathf.Round(y - Ascent(line)), Mathf.Ceil(line.preferredWidth), Mathf.Ceil(line.preferredHeight));

        // From the top of a text's first line to the letters' foot.
        static float Ascent(Text line) => line.font.ascent * (float)line.fontSize / line.font.fontSize;

        static void Rule(Transform parent, float x, float width, float y, float alpha)
        {
            var line = BattleView.Panel("Rule", parent, new Color(1, 1, 1, alpha), BattleView.Ui("ink_rule"));
            Place(line.rectTransform, x - 6, y - 8, width + 12, 16);
        }

        /// <summary>The height Unity needs to lay <paramref name="text"/> out at <paramref name="size"/> px in its box's width.</summary>
        public static float HeightAt(Text text, int size)
        {
            var settings = text.GetGenerationSettings(new Vector2(text.rectTransform.rect.width, 0));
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

        /// <summary>Opens the card with this content, on top of everything in the safe area. <paramref name="figure"/>: the hero's battle figure, for one without the inked drawing.</summary>
        public void Show(HeroCard card, Sprite figure = null)
        {
            Showing = card;
            Root.transform.SetAsLastSibling();
            Root.SetActive(true);
            var mine = card.Side == Side.Player;
            var room = PlacePanel();
            ShowHero(card.Hero.Id, figure, mine, room);

            NameStroke.sprite = BattleView.Ui(mine ? "ink_name_yours" : "ink_name_theirs");
            NameStroke.color = NameStroke.sprite != null ? Color.white : mine ? BadgeYours : BadgeTheirs;
            foreach (var part in new[] { badgeEdge, SideBadge, badgeRing, badgeDot }) part.sprite = mine ? BattleView.FaceDisc : BattleView.Diamond;
            badgeRing.color = mine ? BadgeYours : BadgeTheirs;
            LeaderTag.SetActive(card.IsLeader);
            ShowName(card);
            EffectsText.enabled = card.Chips.Count == 0;
            ShowChips(card.Chips);
            for (int i = 0; i < Stats.Count; i++)
            {
                var (mark, label, value) = Stats[i];
                mark.color = mine ? MarkYours : MarkTheirs;
                label.text = card.Stats[i].Label.ToUpperInvariant();
                value.text = card.Stats[i].Value;
                label.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(label.preferredWidth), Mathf.Ceil(label.preferredHeight));
                value.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(value.preferredWidth), Mathf.Ceil(value.preferredHeight));
            }
            ShowRows(card, mine);
        }

        // The panel at the right; returns the room left of it for the hero.
        float PlacePanel()
        {
            var wide = ((RectTransform)Root.transform).rect.width;
            var left = wide - BesideGear - Width;
            OverTheGear = left < HeroRoom;
            if (OverTheGear) left = wide - OverGear - Width;
            Place(Frame, Mathf.Round(left), Top, Width, Height);
            return left;
        }

        void ShowHero(string id, Sprite figure, bool mine, float room)
        {
            Paint.sprite = BattleView.Ui(mine ? "ink_sheet_paint_yours" : "ink_sheet_paint_theirs");
            Paint.enabled = Paint.sprite != null;
            Sketches.sprite = BattleView.Ui($"ink_{id}_sketches");
            Sketches.enabled = Sketches.sprite != null;
            var inked = BattleView.Ui($"ink_{id}_sheet");
            Hero.sprite = inked ?? figure;
            Hero.enabled = Hero.sprite != null;
            if (!Hero.enabled) return;
            var size = Hero.sprite.rect.size;
            var fit = Mathf.Min(1, room / FullRoom);
            var rect = Hero.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0.5f, 0);
            var scale = inked != null ? fit : fit * FigureHeight / FigureStands;
            rect.sizeDelta = size * scale;
            // the inked drawing touches its picture's foot; both stand in the middle of the room
            rect.anchoredPosition = new Vector2(room * 0.49f, -(Feet + (inked != null ? 0 : FigureFoot * scale)));
        }

        // The name, then class and traits, up to the LEADER tag's place; both step down together if they are too long.
        void ShowName(HeroCard card)
        {
            Title.text = card.Name.ToUpperInvariant();
            Subtitle.text = string.Join(" · ", new[] { card.ClassName }.Concat(card.Traits)).ToUpperInvariant();
            foreach (var (name, line) in new[] { (100, 38), (92, 36), (84, 34), (76, 32) })
            {
                Title.fontSize = name;
                Subtitle.fontSize = line;
                Base(Title, 100, 90 - (100 - name) * 0.3f);
                Base(Subtitle, 100 + Title.preferredWidth + 32, 81);
                if (100 + Title.preferredWidth + 32 + Subtitle.preferredWidth <= 1004) break;
            }
        }

        // Each effect: its symbol, then its name and count in its colour. Steps down until the row fits; the last step leaves the names out.
        void ShowChips(IReadOnlyList<(string Kind, bool Bad, string Name, string Count)> list)
        {
            foreach (var (size, gap, names) in new[] { (40, 34f, true), (36, 26f, true), (32, 18f, true), (40, 34f, false) })
            {
                BattleView.Clear(EffectChips);
                var x = 0f;
                foreach (var (kind, bad, name, count) in list)
                {
                    Color colour = bad ? HeroCard.BadWord : HeroCard.BuffWord;
                    var symbol = BattleView.Panel(name, EffectChips, colour, BattleView.Ui("ink_fx_" + kind));
                    symbol.enabled = symbol.sprite != null;
                    Place(symbol.rectTransform, x, 8, 40, 40);
                    x += 48;
                    var words = Line("Name", EffectChips, $"{(names ? name : "")} {count}".Trim(), size, colour);
                    Base(words, x, 43);
                    x += words.preferredWidth + gap;
                }
                if (x - gap <= EffectChips.rect.width) break;
            }
        }

        void ShowRows(HeroCard card, bool mine)
        {
            Rows.Clear();
            BattleView.Clear(rowsBox);
            foreach (var line in card.Lines) Rows.Add(NewRow(card.Hero, line));
            float[] needed = null;
            var room = rowsBox.rect.height;
            var gap = RowGap;
            foreach (var (size, tight) in new[] { (TextSize, false), (34, false), (MinTextSize, false), (MinTextSize, true) })
            {
                gap = tight ? 8 : RowGap;
                foreach (var row in Rows) SetSentence(row, size, tight);
                needed = Rows.Select(r => HeadOf(r) + HeightAt(r.Sentence, size) + (tight ? 2 : 8)).ToArray();
                if (needed.Sum() + gap * (Rows.Count - 1) <= room) break;
            }
            var spare = Mathf.Clamp((room - gap * (Rows.Count - 1) - needed.Sum()) / Rows.Count, 0, 14);
            var y = 0f;
            for (int i = 0; i < Rows.Count; i++)
            {
                var (row, high) = (Rows[i], needed[i] + spare);
                Place(row.Box, 0, y, Width, high);
                var disc = row.Picture.sizeDelta.x;
                row.Picture.localScale = Vector3.one * Mathf.Min(1, (high + gap) / (disc + 14));
                row.Picture.anchorMin = row.Picture.anchorMax = new Vector2(0, 0.5f);
                row.Picture.anchoredPosition = new Vector2(80, 0);
                var sentence = row.Sentence.rectTransform;
                var top = spare / 2 + (row.Name != null && Inline(row) ? 38 - Ascent(row.Sentence) : HeadOf(row));   // beside a name: on its line
                Place(sentence, sentence.anchoredPosition.x, Mathf.Round(top), sentence.sizeDelta.x, HeightAt(row.Sentence, row.Sentence.fontSize));
                if (row.Name != null)
                {
                    Base(row.Name, SkillX, spare / 2 + 40);
                    Base(row.Label, SkillX + row.Name.preferredWidth + 20, spare / 2 + 38);
                }
                else Base(row.Label, SkillX, Inline(row) ? top + Ascent(row.Sentence) : spare / 2 + 32);
                y += high + gap;
                if (i < Rows.Count - 1) Rule(rowsBox, SkillX, 1042, y - gap / 2, 0.75f);
            }
        }

        // A sentence under its skill's name, or beside it when it fits on that line: always for the Leader skill, and for every
        // skill when the rows are tight (Ibis and the other long kits).
        static void SetSentence(Row row, int size, bool tight)
        {
            row.Sentence.fontSize = size;
            row.Sentence.lineSpacing = tight ? 0.93f : 1;
            var beside = SkillX + (row.Name != null ? row.Name.preferredWidth + 20 : 0) + row.Label.preferredWidth + 16;
            var mayStandBeside = tight || row.Box.name.StartsWith("Leader");
            var x = Mathf.Round(mayStandBeside && beside + row.Sentence.preferredWidth <= TextEnd ? beside : SkillX);
            Place(row.Sentence.rectTransform, x, 0, TextEnd - x, 100);
        }

        static bool Inline(Row row) => row.Sentence.rectTransform.anchoredPosition.x > SkillX;

        // What stands above a row's sentence.
        static float HeadOf(Row row) => Inline(row) ? 10 : row.Name != null ? 47 : 37;

        Row NewRow(HeroDef hero, HeroCard.Line line)
        {
            var leads = line.Label.StartsWith("Leader");
            var gold = line.Label == "Ultimate" || leads;
            var box = BattleView.NewRect(line.Label, rowsBox);
            var row = new Row { Box = box, Picture = Picture(box, hero, line.Label, leads ? LeaderDisc : SkillDisc, gold) };
            if (line.Name != null) row.Name = BattleView.Lettering(Line("Name", box, line.Name.ToUpperInvariant(), 46, gold ? Gold : BattleView.InkBone));
            row.Label = Line("Label", box, line.Label == HeroCard.LeaderLabelWhenNot ? "LEADER SKILL · WHEN LEADING" : line.Label.ToUpperInvariant(), 34, gold ? Gold : Dim);
            row.Sentence = BattleView.Label("Sentence", box, HeroCard.Sentence(HeroCard.Marked(line.Body)), TextSize, Words, TextAnchor.UpperLeft);
            if (BattleView.SentenceFont != null) row.Sentence.font = BattleView.SentenceFont;
            row.Sentence.horizontalOverflow = HorizontalWrapMode.Wrap;
            return row;
        }

        // The round picture before a skill: the hero's own drawing, or the skill's symbol on slate (gold for the Ultimate, bone for the
        // passive and Leader skill), in the battle buttons' brush ring.
        static RectTransform Picture(RectTransform parent, HeroDef hero, string label, float across, bool gold)
        {
            var rect = BattleView.NewRect("Picture", parent);
            rect.sizeDelta = new Vector2(across, across);
            var skill = label == "Basic" || label == "Special" || label == "Ultimate";
            BattleView.Panel("Edge", rect, HeroFigure.Ink, BattleView.FaceDisc).rectTransform.Inset(-7);
            var drawing = skill ? BattleView.Ui($"ink_{hero.Id}_{label.ToLowerInvariant()}") : null;
            BattleView.Panel("Disc", rect, drawing != null ? Color.white : !skill ? HeroFigure.Bone : gold ? HeroFigure.ChargeGold : HeroFigure.Slate, drawing ?? BattleView.FaceDisc);
            if (drawing == null)
            {
                var symbol = BattleView.Panel("Symbol", rect, skill && !gold ? BattleView.InkBone : HeroFigure.Ink, BattleView.Ui(Symbol(hero, label)));
                symbol.rectTransform.Inset(across * (skill ? 0.19f : 0.14f));
                symbol.preserveAspect = true;
                symbol.enabled = symbol.sprite != null;
            }
            var ring = BattleView.Inked("Ring", rect, "ink_button_ring", across / 142);
            if (ring != null) ring.color = gold ? Gold : BattleView.InkBone;
            return rect;
        }

        /// <summary>The symbol of a skill that has no drawing: the battle button's, a crown, or for a passive what it gives: an effect's badge, else by its stat.</summary>
        public static string Symbol(HeroDef hero, string label)
        {
            if (label == "Basic") return "ink_" + BattleView.EmblemFor(Rules.Button.Basic);
            if (label == "Special") return "ink_" + BattleView.EmblemFor(Rules.Button.Special);
            if (label == "Ultimate") return "ink_" + BattleView.EmblemFor(Rules.Button.Ultimate);
            if (label != "Passive") return "ink_crown_plain";
            var effect = hero.Passive.Triggers?.SelectMany(t => t.Pieces).FirstOrDefault(p => p.Do == "effect");
            if (effect != null) return "ink_fx_" + effect.Effect;
            var stat = hero.Passive.Bonuses?.FirstOrDefault()?.Stat;
            return stat == "healing" ? "ink_plus" : stat == "damage" || stat == "crit_chance" || stat == "crit_damage" ? "ink_sym_damage" : "ink_fx_momentum";
        }

        public void Hide()
        {
            Showing = null;
            if (Root != null) Root.SetActive(false);
        }
    }
}

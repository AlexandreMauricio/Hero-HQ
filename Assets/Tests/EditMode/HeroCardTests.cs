using System.IO;

using System.Linq;

using HeroHQ.Rules;

using HeroHQ.Rules.Data;

using HeroHQ.Screens;

using NUnit.Framework;

using UnityEngine;

using static HeroHQ.Tests.TestFights;



namespace HeroHQ.Tests

{

    // P2b-03 (03 Architecture 8.10): the hero card and the press-and-hold (02 GDD 17.1, 17.4, 17.5). The card's content is

    // plain C#, tested against the fighters; the holds are driven without a mouse or a clock through Hold.Press, Tick and

    // Release (the click a Button sends when a finger lifts is sent here by hand: Tap.onClick.Invoke()). Built in EditMode

    // under a throwaway object; nothing is played, and nothing here has been looked at on a screen.

    public class HeroCardTests

    {

        GameObject root;

        BattleScreen screen;

        BattleView View => screen.View;



        [SetUp]

        public void BuildScreen()

        {

            root = new GameObject("HeroCardTests");

            screen = root.AddComponent<BattleScreen>();

            screen.BuildView();

        }



        [TearDown]

        public void DestroyScreen() => Object.DestroyImmediate(root);



        static GameData real;

        static GameData Real()

        {

            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));

            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),

                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));

        }



        // 02 GDD 17.1.1: the top row is "how long it lives and when it acts", the bottom "how it hits".

        static readonly string[] ConceptOrder =

            { "Health", "Armor", "Dodge", "Speed", "Damage", "Crit chance", "Crit damage", "Accuracy" };



        static Fight RealFight(string players = "greek_strike", string enemies = "enemy_crew") =>

            Fight.Create(Real(), Real().Teams[players], Real().Teams[enemies], 1);



        // Both sides 3-2, p0 the fastest so the fight opens on p0's turn; every test hero has the same stats and bare skills.

        Fight AtP0()

        {

            var fight = NewFight(

                new[] { ("p0", 130), ("p1", 100), ("p2", 90), ("p3", 80), ("p4", 70) },

                new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) });

            View.ShowFight(fight, fight.Data.Board);

            fight.AdvanceToChoice();

            Assert.AreSame(fight.Players[0], fight.Acting, "set-up: p0 acts first");

            return fight;

        }



        static void HoldFor(Hold hold, float seconds = Screens.Hold.Seconds)

        {

            hold.Press();

            hold.Tick(seconds);

        }



        // P2b-09: figures catch no taps themselves; a finger on a figure is a finger on the field's one catcher, and FieldTap

        // finds the hero (02 GDD 17.3.1, step 4 for a hold). Here the finger goes on the middle of the hero's Health row,

        // which no other plate covers (17.3.1: plates far to near, every Health row readable).

        Vector2 OnHero(Fighter hero)

        {

            var plate = View.Shapes().First(s => s.Who == hero).Plate;

            return new Vector2(plate.center.x, plate.yMin + 15);

        }



        void HoldOn(Fighter hero, float seconds = Screens.Hold.Seconds)

        {

            View.PressField(OnHero(hero));

            View.FieldHold.Tick(seconds);

        }



        // What the field's Button sends when the finger lifts.

        void Click() => View.FieldButton.onClick.Invoke();



        // ---- the card's content equals the fighter ---------------------------------------------------------------------



        [Test]
        public void Sentence_KeepsANumberWithItsWord_B30()
        {
            StringAssert.Contains("2</i></b>\u00A0\u00A0turns", HeroCard.Sentence("Defense Down for 2 turns"));
            StringAssert.Contains("380\u00A0%", HeroCard.Sentence("380 % damage"));
            StringAssert.Contains("1</i></b>\u00A0 bad effect", HeroCard.Sentence("remove 1 bad effect"));   // B103: a normal gap
            StringAssert.Contains("enemy<size=18>\u00A0</size> (always", HeroCard.Sentence("one enemy (always crits)"));   // B110
            StringAssert.Contains("60\u00A0%</i></b><size=18>\u00A0</size> damage", HeroCard.Sentence("60 % damage"));
        }

        [Test]

        public void TheCard_EqualsTheFighter_OnBothSides_ForAllTenHeroesOfARealFight()

        {

            var fight = RealFight();

            var data = Real();

            var differs = 0;

            foreach (var who in fight.Players.Concat(fight.Enemies))

            {

                var card = HeroCard.Of(data, who, false);

                var hero = who.Hero;

                Assert.AreEqual(hero.Name, card.Name, "the full name, not the tag's short one");

                Assert.AreEqual(who.Side, card.Side);

                Assert.AreEqual(data.Classes[hero.Class].Name, card.ClassName);

                CollectionAssert.AreEqual(hero.Traits.Select(t => data.Traits[t].Name), card.Traits, $"{hero.Name}: the three traits");

                Assert.AreEqual(3, card.Traits.Count);



                // the eight stats the fight uses (final, after the leader's and passives' bonuses), in the order of the

                // card's two rows of tiles: 02 GDD 17.1.1's concept order (changed on purpose in P2b-03b; the labels and

                // values are as before, only the order moved)

                CollectionAssert.AreEqual(ConceptOrder, card.Stats.Select(s => s.Label));

                CollectionAssert.AreEqual(

                    new[]

                    {

                        who.MaxHealth.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), who.Armor.ToString(), who.DodgeChance + " %", who.Speed.ToString(),

                        who.Damage.ToString(), who.CritChance + " %", who.CritDamage + " %", who.Accuracy + " %",

                    }, card.Stats.Select(s => s.Value), $"{hero.Name}: stats as the fight uses them");

                if (who.Damage != (int)hero.Stats["damage"] || who.Armor != (int)hero.Stats["armor"]

                    || who.MaxHealth != (int)hero.Stats["health"] || who.CritChance != (int)hero.Stats["crit_chance"]

                    || who.DodgeChance != (int)hero.Stats["dodge_chance"]) differs++;



                CollectionAssert.AreEqual(

                    new[] { "Basic", "Special", "Ultimate", "Passive", HeroCard.LeaderLabelWhenNot }, card.Lines.Select(l => l.Label));   // the Leader row is on every card (OWNER 2026-11-20)

                Assert.AreEqual(SkillText.Sentence(hero.Basic), card.Lines[0].Text);

                Assert.AreEqual(SkillText.Sentence(hero.Special), card.Lines[1].Text);

                Assert.AreEqual(SkillText.Sentence(hero.Ultimate), card.Lines[2].Text);

                Assert.AreEqual(SkillText.PassiveSentence(hero.Passive, hero.Name), card.Lines[3].Text);

                // a fight's first moment: only what fight start put on (P3-04: Thordis's Momentum per Outlaw ally)

                Assert.AreEqual(who.Effects.Count, card.ActiveEffects.Count, $"{hero.Name}: one line per effect the fighter holds");

                Assert.IsTrue(who.Effects.All(e => e.Kind == "momentum" || e.Kind == "ward"), $"{hero.Name}: fight start gives only Momentum or Ward");

            }

            Assert.Greater(differs, 0, "set-up: some heroes carry bonuses, so the card shows final numbers, not the data's");

        }



        [Test]

        public void TheLeaderSkillLine_IsOnEveryCard_AndTheLabelSaysWhenTheHeroDoesNotLead()

        {   // changed on purpose (OWNER 2026-11-20, 02 GDD 17.1.1): it was "only on the leader"; HeroFaceTests checks every hero

            var fight = RealFight();

            var who = fight.Players[0];

            var leading = HeroCard.Of(Real(), who, true);

            var following = HeroCard.Of(Real(), who, false);



            Assert.IsTrue(leading.IsLeader);

            Assert.AreEqual("Leader skill", leading.Lines.Last().Label);

            Assert.AreEqual(SkillText.LeaderSentence(who.Hero.Leader), leading.Lines.Last().Text);

            Assert.AreEqual(5, leading.Lines.Count);

            Assert.IsFalse(following.IsLeader);

            Assert.AreEqual(5, following.Lines.Count);

            Assert.AreEqual(HeroCard.LeaderLabelWhenNot, following.Lines.Last().Label);

            Assert.AreEqual(SkillText.LeaderSentence(who.Hero.Leader), following.Lines.Last().Text);

        }



        [Test]

        public void EveryEffectOnTheHero_IsInWordsWithItsTurnsLeft_AndTheCountsTheIconUses()

        {

            var fight = NewFight(new[] { ("p0", 130), ("p1", 100), ("p2", 90), ("p3", 80), ("p4", 70) },

                                 new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) });

            var who = fight.Players[1];

            Effects.Apply(who, "offense_up", 2);

            Effects.Apply(who, "defense_down", 1);

            Effects.Apply(who, "barrier", 3, 120);

            Effects.Apply(who, "stun", 0);

            Effects.Apply(who, "momentum", 0, 5);

            Effects.Apply(who, "momentum", 0, 5);



            CollectionAssert.AreEqual(new[]

            {

                "Offense Up: 2 turns left", "Defense Down: 1 turn left", "Barrier (120 left): 3 turns left",

                "Stun: next turn skipped", "Momentum (2 stacks)",

            }, HeroCard.Of(fight.Data, who, false).ActiveEffects, "in the order they were put on");



            who.TurnsStarted = 1;   // one of the holder's own turns has started: one fewer turn left, as the icon's number says

            Assert.AreEqual("Offense Up: 1 turn left", HeroCard.Of(fight.Data, who, false).ActiveEffects[0]);
            // B111: in its last turn an effect shows no "0".
            Assert.AreEqual("Defense Down: last turn", HeroCard.Of(fight.Data, who, false).ActiveEffects[1]);
            Assert.AreEqual("", HeroCard.Of(fight.Data, who, false).Chips[1].Count);

            // the same on the other side

            var enemy = fight.Enemies[0];

            Effects.Apply(enemy, "taunt", 2);

            Assert.AreEqual(new[] { "Taunt: 2 turns left" }, HeroCard.Of(fight.Data, enemy, false).ActiveEffects);

            Assert.AreEqual(Side.Enemy, HeroCard.Of(fight.Data, enemy, false).Side);

        }



        [Test]

        public void EveryEffectKind_HasWords_NoRawDataName()

        {

            foreach (var kind in Effects.Kinds)

            {

                // a fresh fight each time: an opposite effect would cancel the one before, a Ward would stop a bad one

                var fight = NewFight(new[] { ("p0", 130), ("p1", 100), ("p2", 90), ("p3", 80), ("p4", 70) },

                                     new[] { ("e0", 110), ("e1", 60), ("e2", 50), ("e3", 40), ("e4", 30) });

                var who = fight.Players[2];

                Effects.Apply(who, kind, 2, 100);

                var words = HeroCard.Of(fight.Data, who, false).ActiveEffects.Last();

                Assert.IsFalse(words.Contains("_"), $"{kind}: '{words}' shows a raw data name");

                Assert.IsTrue(words.StartsWith(char.ToUpper(kind[0]).ToString()), $"{kind}: '{words}'");

            }

        }



        // ---- the card's box ---------------------------------------------------------------------------------------------



        [Test]

        public void TheCardBox_ShowsTheContent_ThenHides_AndTheLeaderTagIsOnlyForTheLeader()

        {

            var fight = RealFight();

            var data = Real();

            Assert.IsFalse(View.Card.Visible, "closed until a hold");



            View.ShowCard(HeroCard.Of(data, fight.Players[0], true));

            Assert.IsTrue(View.Card.Visible);

            Assert.AreEqual(fight.Players[0].Hero.Name, View.Card.Title.text);

            Assert.IsTrue(View.Card.LeaderTag.activeSelf);

            StringAssert.Contains(data.Classes[fight.Players[0].Hero.Class].Name.ToUpperInvariant(), View.Card.Subtitle.text);

            Assert.AreEqual("None", View.Card.EffectsText.text);



            View.ShowCard(HeroCard.Of(data, fight.Enemies[1], false));

            Assert.AreEqual(fight.Enemies[1].Hero.Name, View.Card.Title.text, "drawn fresh each time");

            Assert.IsFalse(View.Card.LeaderTag.activeSelf);



            View.HideHold();

            Assert.IsFalse(View.Card.Visible);

        }



        [Test]

        public void TheCardBox_FitsInsideTheSafeArea_AtTheReferenceSize()

        {

            // 17.1: nothing the player reads sits closer than 90 px to the sides or 24 px to the top and bottom of 1920 x 1080.

            Assert.LessOrEqual(HeroCardView.Width, 1920 - 2 * 90);

            Assert.LessOrEqual(HeroCardView.Height, 1080 - 2 * 24);

        }



        // ---- the re-laid-out card (P2b-03b; 02 GDD 17.1.1, the owner's Strix concept) -------------------------------------------



        // Every fighter of every real team, both sides of a fight each, so all eight heroes are there (as leader or not).

        static System.Collections.Generic.List<Fighter> EveryRealFighter()

        {

            var all = new System.Collections.Generic.List<Fighter>();

            foreach (var team in Real().Teams.Values)

            {

                var fight = Fight.Create(Real(), team, Real().Teams["enemy_crew"], 1);

                all.AddRange(fight.Players);

            }

            return all;

        }



        // A box in the frame's own coordinates, so the checks don't depend on the canvas scale.

        Rect InFrame(RectTransform box)

        {

            var corners = new Vector3[4];

            box.GetWorldCorners(corners);

            var a = View.Card.Frame.InverseTransformPoint(corners[0]);

            var b = View.Card.Frame.InverseTransformPoint(corners[2]);

            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);

        }



        static float Luminance(Color32 c)

        {

            float Lin(byte v) { var s = v / 255f; return s <= 0.03928f ? s / 12.92f : Mathf.Pow((s + 0.055f) / 1.055f, 2.4f); }

            return 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);

        }



        static float Contrast(Color32 a, Color32 b)

        {

            var (hi, lo) = (Luminance(a), Luminance(b));

            if (hi < lo) (hi, lo) = (lo, hi);

            return (hi + 0.05f) / (lo + 0.05f);

        }



        [Test]

        public void TheEightTiles_AreInTheConceptsOrder_InTwoRowsOfFour_WithTheCardsNumbers()

        {

            var fight = RealFight();

            var card = HeroCard.Of(Real(), fight.Players[0], false);

            View.ShowCard(card);



            var tiles = View.Card.Tiles;

            Assert.AreEqual(8, tiles.Count);

            CollectionAssert.AreEqual(ConceptOrder.Select(l => l.ToUpperInvariant()), tiles.Select(t => t.Label.text));   // v3: label role, capitals

            CollectionAssert.AreEqual(card.Stats.Select(s => s.Value), tiles.Select(t => t.Value.text));



            var boxes = tiles.Select(t => InFrame(t.Box)).ToList();

            for (int i = 0; i < 8; i++)

            {

                Assert.AreEqual(boxes[i % 4 + (i / 4) * 4].yMax, boxes[(i / 4) * 4].yMax, 0.01f, $"tile {i} is in its row");

                if (i % 4 > 0) Assert.Greater(boxes[i].xMin, boxes[i - 1].xMax - 0.01f, $"tile {i} is right of tile {i - 1}");

                if (i % 4 > 0) Assert.Greater(boxes[i].xMin - boxes[i - 1].xMax, 7.9f, "8 px apart");

                for (int j = i + 1; j < 8; j++) Assert.IsFalse(boxes[i].Overlaps(boxes[j]), $"tiles {i} and {j} overlap");

                Assert.That(boxes[i].height, Is.EqualTo(103).Within(0.01f), "v3: two rows fill down to the portrait's bottom (103 px; 114 before B103)");

            }

            Assert.Less(boxes[4].yMax, boxes[0].yMin, "the second row is under the first");

        }



        [Test]

        public void TheTileTexts_AreAtLeast32Px_TheLabelInTheLabelRoleAndTheNumberBoldWhiteAt48()

        {

            View.ShowCard(HeroCard.Of(Real(), RealFight().Players[0], true));

            foreach (var tile in View.Card.Tiles)

            {

                Assert.AreEqual(32, tile.Label.fontSize);

                Assert.AreEqual((Color)new Color32(169, 188, 224, 255), tile.Label.color);   // v3: the label role's colour, gold kept for focus

                Assert.AreEqual(48, tile.Value.fontSize);   // v3: 48 px number

                Assert.AreEqual(FontStyle.Normal, tile.Value.fontStyle, "Barlow ExtraBold Italic itself: no fake bold on top (B26)");

                Assert.AreEqual(Color.white, tile.Value.color);

            }

        }



        [Test]

        public void MarkingTheWords_AndTakingTheMarksOut_GivesExactlyTodaysText_ForEveryRealHeroAndEffect()

        {

            var marks = 0;

            foreach (var who in EveryRealFighter())

            {

                foreach (var leader in new[] { false, true })

                {

                    var card = HeroCard.Of(Real(), who, leader);

                    foreach (var line in card.Lines)

                    {

                        var marked = HeroCard.Marked(line.Text);

                        Assert.AreEqual(line.Text, HeroCard.Unmarked(marked), $"{card.Name}: {line.Label}");

                        marks += marked.Length - line.Text.Length > 0 ? 1 : 0;

                    }

                }

            }

            Assert.Greater(marks, 5, "set-up: real sentences do name effects");



            foreach (var kind in Effects.Kinds)

            {

                var fight = AtP0();

                var who = fight.Players[2];

                Effects.Apply(who, kind, 2, 100);

                var words = HeroCard.Of(fight.Data, who, false).ActiveEffects.Last();

                Assert.AreEqual(words, HeroCard.Unmarked(HeroCard.Marked(words)), kind);

            }

        }



        [Test]

        public void EachOfTheTenEffectNames_IsBoldAndInItsKindsColour_BadRedTheRestGreen()

        {

            foreach (var kind in Effects.Kinds)

            {

                var name = SkillText.Words(kind);

                var colour = Effects.IsBad(kind) ? HeroCard.BadWord : HeroCard.BuffWord;

                var hex = ColorUtility.ToHtmlStringRGB(colour);

                Assert.AreEqual($"<b><color=#{hex}>{name}</color></b>", HeroCard.Marked(name), kind);

                Assert.AreEqual($"Hit one enemy, then <b><color=#{hex}>{name}</color></b> for 2 turns", HeroCard.Marked($"Hit one enemy, then {name} for 2 turns"), kind);

            }

            Assert.AreNotEqual(HeroCard.BuffWord, HeroCard.BadWord);

            Assert.IsTrue(Effects.IsBad("defense_down") && !Effects.IsBad("offense_up"), "set-up: both kinds exist");

        }



        [Test]

        public void StatWordsAndSkillNames_AreNeverMarked_OnlyEffectNamesAre()

        {

            var effectNames = Effects.Kinds.Select(SkillText.Words).ToList();

            foreach (var stat in ConceptOrder)

                Assert.AreEqual(stat, HeroCard.Marked(stat), "a stat word stays plain");

            Assert.AreEqual("+20 % Damage for every Tech ally", HeroCard.Marked("+20 % Damage for every Tech ally"));

            Assert.AreEqual("+5 % Crit chance if it is this hero's first attack", HeroCard.Marked("+5 % Crit chance if it is this hero's first attack"));



            foreach (var who in EveryRealFighter())

                foreach (var line in HeroCard.Of(Real(), who, true).Lines)

                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(HeroCard.Marked(line.Text), "<color=#[0-9A-F]{6}>(.*?)</color>"))

                        CollectionAssert.Contains(effectNames, m.Groups[1].Value, $"{who.Hero.Name}: '{m.Groups[1].Value}' is coloured but is no effect");

            foreach (var hero in Real().Heroes.Values)

                foreach (var skill in new[] { hero.Basic, hero.Special, hero.Ultimate })

                    Assert.IsFalse(HeroCard.Marked(skill.Name).Contains("<"), $"the skill name '{skill.Name}' is never marked");

        }



        [Test]

        public void TheTwoWordColours_ReadOnTheCardBody_AtFourPointFiveToOneOrBetter()

        {

            Assert.GreaterOrEqual(Contrast(HeroCard.BuffWord, (Color32)BattleView.Body), 4.5f, "buff green");

            Assert.GreaterOrEqual(Contrast(HeroCard.BadWord, (Color32)BattleView.Body), 4.5f, "bad red");

            Assert.GreaterOrEqual(Contrast(HeroCard.BuffWord, (Color32)BattleView.Track), 4.5f, "buff green on the Effects strip");

            Assert.GreaterOrEqual(Contrast(HeroCard.BadWord, (Color32)BattleView.Track), 4.5f, "bad red on the Effects strip");

        }



        [Test]

        public void TheEffectsStrip_SaysNoneOrEveryEffectWithItsTurnsLeft_NamesColoured_InTheHeader()

        {

            var fight = AtP0();

            var who = fight.Players[1];

            View.ShowCard(HeroCard.Of(fight.Data, who, false));

            Assert.AreEqual("None", View.Card.EffectsText.text);



            Effects.Apply(who, "offense_up", 2);

            Effects.Apply(who, "defense_down", 1);

            Effects.Apply(who, "barrier", 3, 120);

            Effects.Apply(who, "stun", 0);

            var card = HeroCard.Of(fight.Data, who, false);

            View.ShowCard(card);

            // Round 9 (B26): a framed icon, the coloured name and the count per effect; "None" is gone
            Assert.AreEqual("", View.Card.EffectsText.text);
            var names = View.Card.EffectChips.GetComponentsInChildren<UnityEngine.UI.Text>().Where(t => t.name == "Name").ToList();
            Assert.AreEqual(new[] { "Offense Up", "Defense Down", "Barrier", "Stun" }, names.Select(t => t.text));
            Assert.AreEqual((Color)HeroCard.BuffWord, names[0].color);
            Assert.AreEqual((Color)HeroCard.BadWord, names[1].color);
            Assert.AreEqual(new[] { "2", "1", "3", "1" }.Length, View.Card.EffectChips.GetComponentsInChildren<UnityEngine.UI.Text>().Count(t => t.name == "Count"));

            // the strip is in the header: above the skill rows, right of the portrait, and the four effects fit inside it
            var strip = InFrame(View.Card.EffectsText.rectTransform);
            var portrait = InFrame(View.Card.Portrait);
            Assert.Greater(strip.xMin, portrait.xMax, "right of the portrait");
            Assert.Greater(strip.yMin, InFrame(View.Card.Rows[0].Label.rectTransform).yMax, "above the first skill row");
            var row = InFrame(View.Card.EffectChips);
            foreach (RectTransform piece in View.Card.EffectChips)
            {
                var r = InFrame(piece);
                Assert.LessOrEqual(r.xMax, row.xMax + 0.5f, $"{piece.name} inside the Effects well");
                Assert.GreaterOrEqual(r.yMin, row.yMin - 0.5f, $"{piece.name} inside the Effects well");
            }
            Assert.IsTrue(View.Card.Rows.All(r => r.Sentence.supportRichText), "rich text is on");

        }



        // The height Unity needs to lay this text out at a given size in its box, not shrunk (the card's own best-fit shrinks to 32).

        static float Measure(UnityEngine.UI.Text text, int size) => HeroCardView.HeightAt(text, size);



        [Test]

        public void EverySentenceOfEveryRealHero_FitsItsRow_AtTheThirtyTwoPixelFloor_Leader_OrNot()

        {

            foreach (var who in EveryRealFighter())

                foreach (var leader in new[] { false, true })

                {

                    View.ShowCard(HeroCard.Of(Real(), who, leader));

                    foreach (var (label, sentence) in View.Card.Rows)

                        Assert.LessOrEqual(Measure(sentence, 32), sentence.rectTransform.rect.height + 0.5f,

                                           $"{who.Hero.Name}{(leader ? " (leader)" : "")}: {label.text} is clipped at 32 px");
                    // B103: the last row ends at the same height on every card, the margin above the frame's bottom rim.
                    var last = (RectTransform)View.Card.Rows.Last().Sentence.transform.parent;
                    var rows = (RectTransform)last.parent;
                    Assert.AreEqual(rows.rect.height, last.sizeDelta.y - last.anchoredPosition.y, 0.5f,
                                    $"{who.Hero.Name}{(leader ? " (leader)" : "")}: the rows fill their box and no more");

                }

        }



        [Test]

        public void TheCard_HasNoCloseButton_NothingOnItCatchesATap_AndStaysTheSizeItWas()

        {

            View.ShowCard(HeroCard.Of(Real(), RealFight().Players[0], true));

            Assert.IsEmpty(View.Card.Root.GetComponentsInChildren<UnityEngine.UI.Selectable>(true), "no button, no control of any kind");

            Assert.IsEmpty(View.Card.Root.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Where(g => g.raycastTarget),

                           "taps and holds pass through the card (it shows only during a hold)");

            Assert.AreEqual(new Vector2(1460, 980), View.Card.Frame.sizeDelta);

            Assert.AreEqual(1460f, HeroCardView.Width);   // UI Kit v3 Round 9

            Assert.AreEqual(980f, HeroCardView.Height);

        }



        [Test]

        public void TheCard_EveryPieceIsInsideTheFrame_AndNoTwoHeaderPiecesOverlap_ForAllRealHeroes_LeaderOrNot()

        {

            foreach (var who in EveryRealFighter())

                foreach (var leader in new[] { false, true })

                {

                    View.ShowCard(HeroCard.Of(Real(), who, leader));

                    var frame = new Rect(View.Card.Frame.rect);

                    var pieces = new System.Collections.Generic.List<(string, Rect)>

                    {

                        ("portrait", InFrame(View.Card.Portrait)),

                        ("name", InFrame(View.Card.Title.rectTransform)),

                        ("traits", InFrame(View.Card.Subtitle.rectTransform)),

                        ("effects", InFrame(View.Card.EffectsText.rectTransform)),

                    };

                    if (leader) pieces.Add(("tag", InFrame((RectTransform)View.Card.LeaderTag.transform)));

                    pieces.AddRange(View.Card.Tiles.Select((t, i) => ($"tile {i}", InFrame(t.Box))));

                    pieces.AddRange(View.Card.Rows.SelectMany(r => new[] { ("label", InFrame(r.Label.rectTransform)), ("sentence", InFrame(r.Sentence.rectTransform)) }));



                    foreach (var (name, box) in pieces)

                    {

                        Assert.GreaterOrEqual(box.xMin, frame.xMin + 8, $"{who.Hero.Name}: {name} runs out on the left");

                        Assert.LessOrEqual(box.xMax, frame.xMax - 8.01f, $"{who.Hero.Name}: {name} runs out on the right");

                        Assert.GreaterOrEqual(box.yMin, frame.yMin + 8, $"{who.Hero.Name}: {name} runs out at the bottom");

                        Assert.LessOrEqual(box.yMax, frame.yMax - 8.01f, $"{who.Hero.Name}: {name} runs out at the top");

                    }

                    for (int i = 0; i < pieces.Count; i++)

                        for (int j = i + 1; j < pieces.Count; j++)

                        {

                            // boxes that only touch (a label and its sentence, one row and the next) don't count: shrink each by a pixel

                            Rect Shrunk(Rect r) => Rect.MinMaxRect(r.xMin + 0.5f, r.yMin + 0.5f, r.xMax - 0.5f, r.yMax - 0.5f);

                            Assert.IsFalse(Shrunk(pieces[i].Item2).Overlaps(Shrunk(pieces[j].Item2)), $"{who.Hero.Name}: {pieces[i].Item1} overlaps {pieces[j].Item1}");

                        }

                }

        }



        [Test]

        public void TheFrameAndBadge_SayWhoseHeroItIs_BlueAndRoundForYours_RedAndADiamondForTheRival()

        {

            var fight = RealFight();

            View.ShowCard(HeroCard.Of(Real(), fight.Players[0], false));

            Assert.AreEqual(BattleView.Blue, View.Card.Frame.GetComponent<UnityEngine.UI.Image>().color);

            Assert.AreEqual(BattleView.Blue, View.Card.Portrait.Find("Inside/Backing").GetComponent<UnityEngine.UI.Image>().color);

            Assert.AreEqual(BattleView.Blue, View.Card.SideBadge.color);

            Assert.IsNotNull(View.Card.SideBadge.sprite, "a round badge for yours");

            Assert.AreEqual(Quaternion.identity, View.Card.SideBadge.rectTransform.localRotation);



            View.ShowCard(HeroCard.Of(Real(), fight.Enemies[0], false));

            Assert.AreEqual(BattleView.Red, View.Card.Frame.GetComponent<UnityEngine.UI.Image>().color);

            Assert.AreEqual(BattleView.Red, View.Card.Portrait.Find("Inside/Backing").GetComponent<UnityEngine.UI.Image>().color);

            Assert.AreEqual(BattleView.Red, View.Card.SideBadge.color);

            Assert.IsNull(View.Card.SideBadge.sprite, "a plain square, turned: the diamond");

            Assert.AreEqual(45f, View.Card.SideBadge.rectTransform.localEulerAngles.z, 0.01f);

            var badge = InFrame(View.Card.SideBadge.rectTransform);

            var portrait = InFrame(View.Card.Portrait);

            Assert.Less(badge.xMax, InFrame(View.Card.Title.rectTransform).xMin + 0.5f, "v3: the badge leads the title bar, left of the name");



            View.ShowCard(HeroCard.Of(Real(), fight.Players[0], false));

            Assert.AreEqual(Quaternion.identity, View.Card.SideBadge.rectTransform.localRotation, "and back to round for yours");

        }



        [Test]

        public void ThePortrait_IsTheTurnBarsPicture_TheHerosTwoLetters_NotNewArt()

        {

            var fight = RealFight();

            foreach (var who in fight.Players)

            {

                View.ShowCard(HeroCard.Of(Real(), who, false));

                Assert.AreEqual(who.Hero.Name.Substring(0, 2), View.Card.PortraitLetters.text);

                Assert.IsEmpty(View.Card.Portrait.GetComponentsInChildren<UnityEngine.UI.RawImage>(true), "a drawn square and letters, no picture file");

            }

            // the bar uses the same two letters and the same badge shape

            var f = AtP0();

            View.ShowBar(f.PredictTurns(8));

            Assert.AreEqual(BattleView.Initials(f.Players[0].Hero.Name), View.Bar[0].Initials.text);

            Assert.AreEqual(View.Bar[0].Initials.text, BattleView.Initials(f.Players[0].Hero.Name));

        }



        [Test]

        public void EveryTextOnTheCard_IsAtLeast32Px_AtItsSmallest()

        {

            var fight = RealFight();

            foreach (var who in new[] { fight.Players[0], fight.Enemies[0] })

            {

                View.ShowCard(HeroCard.Of(Real(), who, true));

                foreach (var text in View.Card.Root.GetComponentsInChildren<UnityEngine.UI.Text>(true))

                {

                    var smallest = text.resizeTextForBestFit ? text.resizeTextMinSize : text.fontSize;

                    Assert.GreaterOrEqual(smallest, 32, $"'{text.name}' is smaller than 32 px");

                }

            }

        }



        // ---- holds on a figure --------------------------------------------------------------------------------------------



        [Test]

        public void AHoldIsFourTenthsOfASecond()

        {

            Assert.AreEqual(0.4f, Screens.Hold.Seconds);

        }



        [Test]

        public void AShortPress_IsStillATap_AndOpensNoCard()

        {

            var fight = AtP0();

            var taps = 0;

            View.HeroTapped = _ => taps++;

            HoldOn(fight.Enemies[0], 0.39f);

            View.FieldHold.Release();

            Click();



            Assert.IsFalse(View.Card.Visible, "0.39 s is not yet a hold");

            Assert.AreEqual(1, taps, "a short press is a tap");

        }



        [Test]

        public void AHold_OpensTheHeroCard_ReleaseClosesIt_AndTheClickThatEndsItIsNotATap()

        {

            var fight = AtP0();

            screen.PlayerLeaderId = "p0";

            var taps = 0;

            View.HeroTapped = _ => taps++;

            HoldOn(fight.Players[0]);

            Assert.IsTrue(View.Card.Visible);

            Assert.AreEqual("P0", View.Card.Title.text);

            Assert.AreSame(fight.Players[0], screen.CardOf);

            Assert.IsTrue(View.Card.LeaderTag.activeSelf, "p0 leads");

            Assert.IsFalse(View.Bar.Any(e => e.Lit), "a hold on a figure lights no bar entries");



            View.FieldHold.Release();

            Assert.IsFalse(View.Card.Visible, "release closes the card");

            Assert.IsNull(screen.CardOf);

            Click();

            Assert.AreEqual(0, taps, "the click after a hold is part of the hold");



            // and the next short press is a tap again

            View.PressField(OnHero(fight.Players[0]));

            View.FieldHold.Release();

            Click();

            Assert.AreEqual(1, taps);

        }



        [Test]

        public void AHold_OnAnEnemyFigure_ShowsTheEnemysCard_WithNoLeaderSkillUnlessTheyLead()

        {

            var fight = AtP0();

            screen.EnemyLeaderId = "e0";

            HoldOn(fight.Enemies[1]);

            Assert.AreEqual("E1", View.Card.Title.text);

            Assert.IsFalse(View.Card.LeaderTag.activeSelf);

            View.FieldHold.Release();



            HoldOn(fight.Enemies[0]);

            Assert.IsTrue(View.Card.LeaderTag.activeSelf);

        }



        [Test]

        public void AHold_NeverArmsCommitsOrReAims_WhateverIsArmed()

        {

            var fight = AtP0();

            var e = fight.Enemies;

            screen.BeginYourTurn(fight);

            screen.TapButton(Button.Special);          // an area skill: the first tap on an enemy aims, the second commits

            screen.TapHero(e[1]);

            Assert.AreEqual(Button.Special, screen.Armed);

            Assert.AreSame(e[1], screen.Aimed);



            // hold another enemy, and a friend, and a button: the click after each is dropped

            foreach (var hero in new[] { e[0], e[1], fight.Players[1] })

            {

                HoldOn(hero);

                View.FieldHold.Release();

                Click();

                Assert.AreEqual(Button.Special, screen.Armed, $"holding {hero} armed or took back something");

                Assert.AreSame(e[1], screen.Aimed, $"holding {hero} re-aimed");

                Assert.IsNull(screen.Committed, $"holding {hero} committed");

            }

            var basic = View.Buttons[(int)Button.Basic];

            HoldFor(basic.Hold);

            basic.Hold.Release();

            basic.Ui.onClick.Invoke();

            Assert.AreEqual(Button.Special, screen.Armed, "a hold on the Basic button did not arm it");

            Assert.IsNull(screen.Committed);

        }



        // ---- holds on the turn-bar entries (17.4) ----------------------------------------------------------------------------



        [Test]

        public void AHold_OnABarEntry_LightsEveryEntryOfTheirs_AndRingsTheirFigure_ButOpensNoCard()   // finding H1, option A

        {

            var fight = AtP0();

            View.ShowBar(fight.PredictTurns(8));

            var hero = fight.Players[0];

            var entries = View.Bar.Where(b => b.Who == hero).ToList();

            Assert.GreaterOrEqual(entries.Count, 2, "set-up: the fastest hero has more than one entry in eight (a double turn)");



            HoldFor(entries[1].Hold);

            Assert.IsFalse(View.Card.Visible, "the card would hide the ring (finding H1)");

            foreach (var entry in View.Bar) Assert.AreEqual(entry.Who == hero, entry.Lit, $"entry of {entry.Who}");

            foreach (var pair in View.Figures) Assert.AreEqual(pair.Key == hero, pair.Value.SpotRing.activeSelf, $"{pair.Key}'s ring");



            entries[1].Hold.Release();

            Assert.IsFalse(View.Card.Visible);

            Assert.IsFalse(View.Bar.Any(b => b.Lit), "every light is out");

            Assert.IsFalse(View.Figures.Values.Any(f => f.SpotRing.activeSelf));

        }



        [Test]

        public void ABarEntry_IsNotATapTarget_AShortPressDoesNothing()

        {

            var fight = AtP0();

            View.ShowBar(fight.PredictTurns(8));

            var entry = View.Bar[1];

            entry.Hold.Press();

            entry.Hold.Tick(0.2f);

            entry.Hold.Release();

            Assert.IsFalse(View.Card.Visible);

            Assert.IsFalse(View.Bar.Any(b => b.Lit));

        }



        [Test]

        public void TheBarRedrawnMidHold_PutsTheRingOut_ItsFingerUpWillNeverCome()

        {

            var fight = AtP0();

            View.ShowBar(fight.PredictTurns(8));

            HoldFor(View.Bar[2].Hold);

            Assert.IsTrue(View.Figures.Values.Any(f => f.SpotRing.activeSelf));



            View.ShowBar(fight.PredictTurns(8));   // the entry under the finger is destroyed

            Assert.IsFalse(View.Figures.Values.Any(f => f.SpotRing.activeSelf), "a ring never stays on with nothing holding it");

            Assert.IsFalse(View.Bar.Any(b => b.Lit));

        }



        // ---- holds on a button (17.5) ---------------------------------------------------------------------------------------



        [Test]

        public void AHold_OnAButton_ReadsItsSentenceInTheInfoStrip_ArmsNothing_AndReleasePutsTheStripBack()

        {

            var fight = AtP0();

            screen.BeginYourTurn(fight);

            var special = View.Buttons[(int)Button.Special];

            Assert.AreEqual(BattleView.StartHint, View.InfoStrip.text, "set-up: nothing armed, the start hint");



            HoldFor(special.Hold);

            Assert.AreEqual(BattleTurnTests.Hint(fight.Acting.Hero.Special), View.InfoStrip.text);

            Assert.AreEqual(fight.Acting.Hero.Special.Name.ToUpperInvariant(), View.SkillName.text, "B4: the held skill's name in gold");

            Assert.IsNull(screen.Armed, "a hold arms nothing");



            special.Hold.Release();

            special.Ui.onClick.Invoke();

            Assert.IsNull(screen.Armed, "the click that ends a hold does not arm either");

            Assert.AreEqual(BattleView.StartHint, View.InfoStrip.text, "back to what it said");



            // an armed Basic keeps its sentence after a hold on the Ultimate

            screen.TapButton(Button.Basic);

            var ultimate = View.Buttons[(int)Button.Ultimate];

            HoldFor(ultimate.Hold);

            Assert.AreEqual(BattleTurnTests.Hint(fight.Acting.Hero.Ultimate), View.InfoStrip.text, "even a grey button can be read");

            ultimate.Hold.Release();

            Assert.AreEqual(Button.Basic, screen.Armed);

            Assert.AreEqual(BattleTurnTests.Hint(fight.Acting.Hero.Basic), View.InfoStrip.text);

        }



        [Test]

        public void AShortPress_OnAButton_IsStillATap()

        {

            var fight = AtP0();

            screen.BeginYourTurn(fight);

            var basic = View.Buttons[(int)Button.Basic];

            basic.Hold.Press();

            basic.Hold.Tick(0.1f);

            basic.Hold.Release();

            basic.Ui.onClick.Invoke();

            Assert.AreEqual(Button.Basic, screen.Armed);

        }



        [Test]

        public void AHold_OnAButton_OnAnEnemysTurn_ReadsNothing()

        {

            var fight = AtP0();   // p0 acts, but the screen is not waiting for taps (no BeginYourTurn): the buttons are locked

            var special = View.Buttons[(int)Button.Special];

            HoldFor(special.Hold);

            Assert.AreEqual("", View.InfoStrip.text);

            special.Hold.Release();

        }



        // ---- the hold itself -------------------------------------------------------------------------------------------------------



        [Test]

        public void SlidingOffBeforeFourTenths_IsNoHold_ButOnceOpenTheCardStaysUntilTheFingerLifts()

        {

            var go = new GameObject("hold test");

            try

            {

                var hold = go.AddComponent<Hold>();

                var started = 0;

                var ended = 0;

                hold.Started = () => started++;

                hold.Ended = () => ended++;



                hold.Press();

                hold.Tick(0.2f);

                hold.OnPointerExit(null);

                hold.Tick(1f);

                Assert.AreEqual(0, started, "the finger slid off at 0.2 s");



                hold.Press();

                hold.Tick(0.4f);

                Assert.AreEqual(1, started);

                hold.Tick(5f);

                Assert.AreEqual(1, started, "started once");

                hold.OnPointerExit(null);

                Assert.AreEqual(0, ended, "a thumb drifting a little does not close the card");

                hold.Release();

                Assert.AreEqual(1, ended);

                hold.Release();

                Assert.AreEqual(1, ended, "a second release does nothing");

            }

            finally { Object.DestroyImmediate(go); }

        }

    }

}


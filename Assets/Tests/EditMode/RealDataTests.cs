using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using NUnit.Framework;
using UnityEngine;

namespace HeroHQ.Tests
{
    // P1-17 (03 Architecture 4.12): the six REAL data files in Assets/Data/ load with no problem, and the numbers
    // in them are the ones 02 GDD 10.2-10.4 (OWNER) and 01 Vision write. Unlike every other test file, these tests
    // read the real files, so they fail on purpose when the owner re-tunes a number: change the expectation here
    // in the same turn as the file (the table below IS the 02 GDD 10.3 table).
    public class RealDataTests
    {
        static string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));

        static GameData Load() =>
            GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));

        static GameData data;
        [OneTimeSetUp] public void LoadOnce() => data = Load();

        // ---- the files load ------------------------------------------------------------------------------------

        [Test]
        public void TheSixFiles_LoadWithNoProblem()
        {
            Assert.DoesNotThrow(() => Load(), "GameData.Load collects every problem of 03 Architecture 3.4 and throws with the list");
        }

        // ---- short names (P2b-02) ---------------------------------------------------------------------------------

        [Test]
        public void OnlyKalAndTalos_HasAShortName_AndEveryTagFitsNineCharacters()
        {
            foreach (var hero in data.Heroes.Values)
            {
                Assert.LessOrEqual(hero.ShortName.Length, 9, $"{hero.Id}'s name tag");
                Assert.AreEqual(hero.Id == "kal", !string.IsNullOrWhiteSpace(hero.ShortNameText),
                                $"{hero.Id}: only Kal & Talos needs a short_name (17.6)");
            }
            Assert.AreEqual("Kal", data.Heroes["kal"].ShortName);
            Assert.AreEqual("Kal & Talos", data.Heroes["kal"].Name, "the full name stays");
        }

        // ---- the board (P2b-07; 02 GDD 2 *The board*, Q12; 03 Architecture 8.2 B1; P2b-09: 8.2 B4, 02 GDD 17.3.1) -------

        // P2b-09 (replaces reading R36's stand-in places): 17.3.1's table, all twenty numbers, written out as the GDD has them.
        [TestCase("F1", 480, 470, 0.65, 5, 530, 0.67)]
        [TestCase("F2", 370, 560, 0.73, 85, 602, 0.73)]
        [TestCase("F3", 260, 650, 0.81, 165, 675, 0.80)]
        [TestCase("F4", 150, 740, 0.90, 245, 748, 0.86)]
        [TestCase("F5", 40, 830, 0.98, 325, 820, 0.92)]
        [TestCase("B1", 770, 490, 0.67, 380, 490, 0.63)]
        [TestCase("B2", 702.5, 580, 0.75, 450, 555, 0.69)]
        [TestCase("B3", 635, 670, 0.83, 520, 620, 0.75)]
        [TestCase("B4", 567.5, 760, 0.92, 590, 685, 0.80)]
        [TestCase("B5", 500, 850, 1.00, 660, 750, 0.86)]
        public void TheRealBoard_HoldsTheDiagonalFeetAndScalesOf17_14_1(string square, double x, double y, double scale, double rivalX, double rivalY, double rivalScale)
        {
            CollectionAssert.AreEquivalent(Board.Squares, data.Board.Keys);
            var def = data.Board[square];
            CollectionAssert.AreEqual(new[] { x, y }, def.At, "your feet");
            Assert.AreEqual(scale, def.Scale, 1e-9, "your scale");
            CollectionAssert.AreEqual(new[] { rivalX, rivalY }, def.RivalAt, "the rival's feet");
            Assert.AreEqual(rivalScale, def.RivalScale, 1e-9, "the rival's scale");
            // The diagonal's rule (17.14.1): scale = 0.62 + (feet y - 440) / 410 x 0.38, the rival x 0.95 (rounded to 0.01).
            double ScaleAt(double feetY) => 0.62 + (feetY - 440) / 410 * 0.38;
            Assert.AreEqual(ScaleAt(def.At[1]), def.Scale, 0.011, "your scale by the rule");
            Assert.AreEqual(ScaleAt(def.RivalAt[1]) * 0.95, def.RivalScale, 0.011, "the rival's scale by the rule");
        }

        // 02 GDD 2 Q12: 3-2 → F1, F3, F5 + B2, B4; 2-3 → F2, F4 + B1, B3, B5.
        [TestCase("enemy_crew", "F2 F4 B1 B3 B5")]
        [TestCase("greek_strike", "F2 F4 B1 B3 B5")]
        [TestCase("hero_squad", "F2 F4 B1 B3 B5")]
        [TestCase("outlaw_burn", "F2 F4 B1 B3 B5")]
        public void TheRealTeams_StandOnTheSquaresOfQ12(string id, string squares)
        {
            Assert.AreEqual(squares.Split(' '), data.Teams[id].Squares.ToArray());
        }

        // 8.2 B3's INFERENCE, proven: on Q12's squares every back hero of the four real teams has exactly the covering
        // heroes it had under 2a's lane map (written here as the expected answer, in slot numbers counted from 0:
        // 3-2: slot 3 ← 0, 1 and slot 4 ← 1, 2; 2-3: slot 2 ← 0, slot 3 ← 0, 1, slot 4 ← 1).
        [TestCase("enemy_crew", "-|-|0|0,1|1")]
        [TestCase("greek_strike", "-|-|0|0,1|1")]
        [TestCase("hero_squad", "-|-|0|0,1|1")]
        [TestCase("outlaw_burn", "-|-|0|0,1|1")]
        public void OnQ12sSquares_EveryBackHero_HasTheCoveringHeroesOfTheOldLaneMap(string id, string oldMap)
        {
            var team = data.Teams[id];
            var fight = Fight.Create(data, team, team, seed: 1);
            var expected = oldMap.Split('|');
            foreach (var hero in fight.Players)
            {
                var covering = fight.Players.Where(f => Board.IsFront(f.Square) && Board.Touch(f.Square, hero.Square)).Select(f => f.Slot);
                var written = hero.Row == Row.Front ? "-" : string.Join(",", covering);
                Assert.AreEqual(expected[hero.Slot], written, $"{id}: {hero.Hero.Id} on {hero.Square}");
                Assert.AreEqual(hero.Row == Row.Back, Targeting.Covered(fight, hero), $"{id}: {hero.Hero.Id} wears a shield at the start");
            }
        }

        [Test]
        public void Counts_EightHeroes_SixClasses_NineTraits_SevenTeams()
        {
            Assert.AreEqual(8, data.Heroes.Count);
            Assert.AreEqual(6, data.Classes.Count);
            Assert.AreEqual(9, data.Traits.Count, "Side 2 + Pantheon 3 + Origin 4 (01 Vision)");
            Assert.AreEqual(7, data.Teams.Count, "three rival crews (02 GDD 18.1), the retired crew and three target teams (02 GDD 10.1)");
        }

        [Test]
        public void EveryId_IsLowerCaseWithUnderscores_SoDocNeferIsDoc_Nefer()
        {
            var ids = data.Heroes.Keys.Concat(data.Classes.Keys).Concat(data.Traits.Keys).Concat(data.Teams.Keys);
            foreach (var id in ids) StringAssert.IsMatch("^[a-z][a-z_]*$", id, "ids are lower case with underscores");
            Assert.That(data.Heroes.Keys, Is.EquivalentTo(
                new[] { "skipjack", "strix", "kal", "halvard", "thordis", "ibis", "hori", "doc_nefer" }));
        }

        // ---- classes and traits (01 Vision) and colours (03 Architecture 3.3) ----------------------------------

        [Test]
        public void Classes_AreTheSixOf01Vision()
        {
            Assert.That(data.Classes.Keys, Is.EquivalentTo(new[] { "vanguard", "bruiser", "hunter", "caster", "disruptor", "mender" }));
        }

        [TestCase("hero", "side"), TestCase("outlaw", "side"),
         TestCase("greek", "pantheon"), TestCase("norse", "pantheon"), TestCase("egyptian", "pantheon"),
         TestCase("godborn", "origin"), TestCase("sworn", "origin"), TestCase("relic", "origin"), TestCase("tech", "origin")]
        public void Traits_HaveTheirFamily(string id, string kind)
        {
            Assert.AreEqual(kind, data.Traits[id].Kind);
        }

        [TestCase("greek", "#1b6fd1", "#ffd23f"), TestCase("norse", "#d7263d", "#a8e6ff"), TestCase("egyptian", "#10b3a6", "#f2c14e")]
        public void PantheonColours_AreTheMockUpsPairs(string id, string background, string glow)
        {
            Assert.AreEqual(background, data.Traits[id].CutinColors.Background);
            Assert.AreEqual(glow, data.Traits[id].CutinColors.Glow);
        }

        // ---- tuning (02 GDD 10.2) ------------------------------------------------------------------------------

        [Test]
        public void Tuning_IsTheTableOf10_2()
        {
            var expected = new (string name, double value)[]
            {
                ("meter_full", 1000), ("turn_bar_length", 8), ("charge_basic", 25), ("charge_special", 15), ("charge_per_hurt", 1),
                ("max_dodge", 30), ("armor_k", 1000), ("offense_change", 25), ("defense_change", 25),
                ("momentum_step", 8), ("momentum_max", 5),
            };
            // card 76: the three placeholder rewards of the result screen (card 70; which rewards exist is a /designer task)
            Assert.AreEqual(250, data.Tuning["reward_coins"]);
            Assert.AreEqual(10, data.Tuning["reward_crystals"]);
            Assert.AreEqual(5, data.Tuning["reward_shards"]);
            // card 84: the battle moments' starting timings (01 Vision Battle animation; FigureMotionTests reads them)
            var anim = data.Tuning.Keys.Count(k => k.StartsWith("anim_"));
            Assert.AreEqual(9, anim);
            Assert.AreEqual(expected.Length + 3 + anim, data.Tuning.Count, "no extra values");
            foreach (var (name, value) in expected) Assert.AreEqual(value, data.Tuning[name], name);
        }

        // ---- heroes: classes, traits, stats (01 Vision table; 02 GDD 10.3) -------------------------------------

        // id, class, side, pantheon, origin, Health, Armor, Damage, Speed, Accuracy, Dodge, Crit Chance, Crit Damage
        static readonly object[][] Heroes =
        {
            new object[] { "skipjack", "hunter",    "hero",   "greek",    "godborn", 2600, 150, 515, 140,  0, 10, 20, 150 },
            new object[] { "strix",    "hunter",    "outlaw", "greek",    "sworn",   2700, 150, 515, 115, 15,  5, 25, 175 },
            new object[] { "kal",      "caster",    "outlaw", "greek",    "tech",    3000, 150, 460,  90,  0,  0, 10, 150 },
            new object[] { "halvard",  "vanguard",  "hero",   "norse",    "godborn", 5000, 500, 300,  70,  0,  0,  5, 150 },
            new object[] { "thordis",  "bruiser",   "outlaw", "norse",    "tech",    4200, 350, 445,  85, 10,  0, 10, 150 },
            new object[] { "ibis",     "disruptor", "hero",   "egyptian", "sworn",   3000, 200, 350, 100, 10,  5, 10, 150 },
            new object[] { "hori",     "bruiser",   "hero",   "egyptian", "godborn", 3600, 250, 430, 110, 20, 10, 15, 150 },
            new object[] { "doc_nefer", "mender",   "outlaw", "egyptian", "relic",   3200, 200, 270,  95,  0,  5,  5, 150 },
        };

        [TestCaseSource(nameof(Heroes))]
        public void Hero_HasItsClassTraitsAndStats(string id, string cls, string side, string pantheon, string origin,
                                                   int health, int armor, int damage, int speed, int accuracy, int dodge,
                                                   int critChance, int critDamage)
        {
            var hero = data.Heroes[id];
            Assert.AreEqual(cls, hero.Class);
            Assert.That(hero.Traits, Is.EquivalentTo(new[] { side, pantheon, origin }));

            var stats = hero.Stats;
            Assert.AreEqual(health, stats["health"]);
            Assert.AreEqual(armor, stats["armor"]);
            Assert.AreEqual(damage, stats["damage"]);
            Assert.AreEqual(speed, stats["speed"]);
            Assert.AreEqual(accuracy, stats["accuracy"]);
            Assert.AreEqual(dodge, stats["dodge_chance"]);
            Assert.AreEqual(critChance, stats["crit_chance"]);
            Assert.AreEqual(critDamage, stats["crit_damage"], "Crit Damage is a percent, 150 = x1.5 (P1-04 reading)");
            foreach (var off in new[] { "block_chance", "block_amount", "will", "grit" })
                Assert.AreEqual(0, stats[off], off + " is off in the first playable (02 GDD 5)");
        }

        [Test]
        public void Speed_RunsFromSeventyToOneForty_ExactlyTwice()
        {
            var speeds = data.Heroes.Values.Select(h => h.Stats["speed"]).ToList();
            Assert.AreEqual(70, speeds.Min());
            Assert.AreEqual(140, speeds.Max());
        }

        // ---- kits (02 GDD 10.4): spot checks of the lines that are easy to get wrong ----------------------------

        [Test]
        public void Skipjack_Damage515_ReturnToSenderPunishesThoseWhoHaveNotActed_UltimateReachesTheBackRow()
        {
            var skipjack = data.Heroes["skipjack"];
            Assert.AreEqual(515, skipjack.Stats["damage"]);

            var special = skipjack.Special;
            Assert.AreEqual("Return to Sender", special.Name);
            Assert.AreEqual(1, special.Cooldown);
            Assert.AreEqual(new double?[] { 150, 150 }, special.Pieces.Select(p => p.Power).ToArray());
            Assert.IsNull(special.Pieces[0].If);
            Assert.AreEqual("target_not_acted", special.Pieces[1].If.Test);

            var ultimate = skipjack.Ultimate;
            Assert.AreEqual(450, ultimate.Pieces.Single().Power);
            Assert.IsTrue(ultimate.Pieces.Single().AlwaysCrits);
            Assert.IsTrue(ultimate.Pieces.Single().ReachesBackRow);

            var fill = skipjack.Leader.Triggers.Single();
            Assert.AreEqual("fight_start", fill.When);
            Assert.AreEqual("greek", fill.Who.Trait);
            Assert.AreEqual(60, fill.Pieces.Single().Percent, "50 until 02 GDD 10.8 (OWNER 2026-11-27)");
        }

        [Test]
        public void CooldownsAreAllOne_ReachesTheBackRowOnlyWhereTheGDDSays()
        {
            // Haul In was cooldown 2 while it stunned; Kits grill round 3 Q5 (OWNER 2026-11-27): cooldown 1, no Stun (P3-03)
            Assert.AreEqual(8, data.Heroes.Values.Count(h => h.Special.Cooldown == 1));

            var reaching = data.Heroes.Values
                .SelectMany(h => new[] { (h.Id, "basic", h.Basic), (h.Id, "special", h.Special), (h.Id, "ultimate", h.Ultimate) })
                .Where(s => s.Item3.Pieces.Any(p => p.ReachesBackRow))
                .Select(s => $"{s.Item1}.{s.Item2}");
            Assert.That(reaching, Is.EquivalentTo(new[] { "skipjack.ultimate", "strix.ultimate", "thordis.special", "ibis.special" }));
        }

        [Test]
        public void EveryUltimateShout_IsTheUltimatesName_EndingInABang()
        {
            // 02 GDD 17.15 (B85): every shout ends in "!"; the skill name may not ("FROM ABOVE" / "FROM ABOVE!").
            foreach (var hero in data.Heroes.Values)
            {
                Assert.AreEqual(hero.Ultimate.Name.TrimEnd('!'), hero.Cutin.Shout.TrimEnd('!'), hero.Id);
                StringAssert.EndsWith("!", hero.Cutin.Shout, hero.Id);
            }
            Assert.AreEqual("kal_behind", data.Heroes["kal"].Cutin.Behind);
            Assert.IsNull(data.Heroes["kal"].Cutin.Place, "Kal keeps the mock-up's placement");
            foreach (var hero in data.Heroes.Values)
                Assert.AreEqual(hero.Id, hero.Cutin.Drawing, "every hero has their own drawing (OWNER 2026-12-17)");
        }

        // ---- teams (02 GDD 10.1) -------------------------------------------------------------------------------

        [Test]
        public void TheCrew_IsKalHori_StrixHalvardThordis_LeaderThordis_TwoThree()
        {
            // P2b-07: the slots are read in square order from "placed", and every real hero keeps the slot it had (Q12)
            var crew = data.Teams["enemy_crew"];
            Assert.AreEqual("retired", crew.Kind, "kept for tests only (02 GDD 18.1)");
            Assert.AreEqual(new[] { "F2", "F4", "B1", "B3", "B5" }, crew.Squares.ToArray());
            Assert.AreEqual("thordis", crew.Leader);
            Assert.AreEqual(new[] { "kal", "hori", "strix", "halvard", "thordis" }, crew.Slots.ToArray());
        }

        [TestCase("greek_strike", "skipjack", "F2 F4 B1 B3 B5", "halvard,hori,skipjack,strix,kal")]
        [TestCase("hero_squad", "halvard", "F2 F4 B1 B3 B5", "halvard,hori,skipjack,ibis,doc_nefer")]
        [TestCase("outlaw_burn", "thordis", "F2 F4 B1 B3 B5", "halvard,thordis,strix,kal,doc_nefer")]
        public void TheThreeTargetTeams_AreAsDesigned(string id, string leader, string squares, string slots)
        {
            // the three trait squads (02 GDD 10.4 Kits grill round 2 Q1, round 4 Q5): the Hero squad replaced the Healing wall
            Assert.That(data.Teams.Values.Where(t => t.Kind == "target").Select(t => t.Id),
                        Is.EquivalentTo(new[] { "greek_strike", "hero_squad", "outlaw_burn" }));
            var team = data.Teams[id];
            Assert.AreEqual("target", team.Kind);
            Assert.AreEqual(leader, team.Leader);
            Assert.AreEqual(squares.Split(' '), team.Squares.ToArray());
            Assert.AreEqual(slots.Split(','), team.Slots.ToArray());
        }

        // ---- the real kits actually run (not balance: that is P1-18's report) ----------------------------------

        [TestCase("greek_strike")]
        [TestCase("hero_squad")]
        [TestCase("outlaw_burn")]
        public void EachTargetTeam_FightsTheCrewToAWinner_WithinTheTurnLimit(string team)
        {
            for (var seed = 1; seed <= 5; seed++)
            {
                var played = TestFights.Play(data, data.Teams[team], data.Teams["enemy_crew"], seed);
                Assert.AreNotEqual(Outcome.Going, played.Fight.Outcome, $"{team}, seed {seed}: no winner in {TestFights.MaxTurns} turns");
            }
        }

        [Test]
        public void GreekStrike_TheThreeGreeksStartSixtyPercentFull_TheOthersEmpty()
        {
            var fight = Fight.Create(data, data.Teams["greek_strike"], data.Teams["enemy_crew"], 1);
            var meters = fight.Players.ToDictionary(f => f.Hero.Id, f => f.Meter);
            Assert.AreEqual(new[] { 0, 0, 600, 600, 600 },
                new[] { meters["halvard"], meters["hori"], meters["skipjack"], meters["strix"], meters["kal"] },
                "Skipjack's leader skill (02 GDD 10.8): Greek allies fill 60 % of 1,000");
            Assert.IsTrue(fight.Enemies.All(f => f.Meter == 0), "the crew's leader (Thordis) fills nobody");
        }

        // 02 GDD 18.1 (OWNER 2026-12-17): the three rival crews, their squares and leaders; the seed picks one, each equally.
        [TestCase("medic_crew", "skipjack", "F2:thordis F4:doc_nefer B1:skipjack B3:strix B5:kal")]
        [TestCase("brawler_crew", "thordis", "F2:thordis F4:hori B1:skipjack B3:strix B5:kal")]
        [TestCase("glass_crew", "kal", "F2:strix F4:kal B1:skipjack B3:halvard B5:thordis")]
        public void RivalCrews_AreAsTheGddLists(string id, string leader, string placed)
        {
            var crew = data.Teams[id];
            Assert.AreEqual("enemy", crew.Kind);
            Assert.AreEqual(leader, crew.Leader);
            Assert.AreEqual(placed, string.Join(" ", crew.Squares.Select((sq, i) => sq + ":" + crew.Slots[i])));
        }

        [Test]
        public void TheSeed_PicksEachCrewEqually_TheRetiredCrewNever_AndTheSameSeedTheSameCrew()
        {
            var counts = Enumerable.Range(1, 3000).GroupBy(s => BattleScreen.CrewFor(data, s).Id).ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(BattleScreen.EnemyCrews, counts.Keys);
            Assert.IsTrue(counts.Values.All(c => c == 1000));
            Assert.AreEqual("retired", data.Teams["enemy_crew"].Kind);
            Assert.AreSame(BattleScreen.CrewFor(data, 42), BattleScreen.CrewFor(data, 42));
        }
    }
}

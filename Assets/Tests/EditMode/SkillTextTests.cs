using System;
using System.IO;
using System.Linq;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using Newtonsoft.Json;
using HeroHQ.Rules;
using NUnit.Framework;
using UnityEngine;

namespace HeroHQ.Tests
{
    // P2a-06 (03 Architecture 7.7, 02 GDD 17.5 and 17.10 item 3): one sentence per skill, built from its pieces, so the
    // text on the info strip can't disagree with what the rules do. Most cases build a small skill from JSON (single
    // quotes are fine for Newtonsoft) so each piece kind, target kind and condition is checked on its own; the last
    // group reads the REAL heroes.json, like RealDataTests, and fails on purpose when the owner changes a kit.
    public class SkillTextTests
    {
        static SkillDef Skill(params string[] pieces) =>
            JsonConvert.DeserializeObject<SkillDef>("{ 'name': 'Test', 'pieces': [" + string.Join(",", pieces) + "] }");

        static string Say(params string[] pieces) => SkillText.Sentence(Skill(pieces));

        static GameData data;
        [OneTimeSetUp]
        public void LoadOnce()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
        }

        // ---- the two sentences the task names ---------------------------------------------------------------------

        [TestCase("STORM'S COMING!", "STORM'S COMING! ")]   // B87: no colon after a name that already ends in "!"
        [TestCase("Overheat", "Overheat: ")]
        public void Lead_NameThenColon_UnlessItEndsInABang(string name, string lead) =>
            Assert.AreEqual(lead, HeroHQ.Screens.SkillText.Lead(name));

        [Test]
        public void ReturnToSender_IsTheSentenceOf17_5()
        {
            Assert.AreEqual("Return to Sender: 150 % damage to one enemy, then 150 % more if they haven't acted yet this fight",
                            SkillText.Sentence(data.Heroes["skipjack"].Special));
        }

        [Test]
        public void Mark_ADamagePieceThenAnEffectPiece_NamesTheSameEnemyWithThat()
        {
            Assert.AreEqual("Mark: 80 % damage to one enemy, then Defense Down on that enemy for 2 turns",
                            SkillText.Sentence(data.Heroes["strix"].Special));
        }

        // ---- every target kind has words (02 GDD 7.2) -------------------------------------------------------------

        [TestCase("enemy", "one enemy")]
        [TestCase("enemy_and_neighbours", "one enemy and their neighbors")]
        [TestCase("all_enemies", "all enemies")]
        [TestCase("self", "self")]
        [TestCase("ally", "one ally")]
        [TestCase("all_allies", "all allies")]
        [TestCase("most_hurt_ally", "the most hurt ally")]
        [TestCase("next_enemy", "the enemy who acts next")]
        public void EveryTargetKind_HasWords(string target, string words)
        {
            Assert.AreEqual($"Test: Taunt on {words} for 1 turn",
                            Say($"{{ 'do': 'effect', 'target': '{target}', 'effect': 'taunt', 'turns': 1 }}"));
        }

        [Test]
        public void AnUnknownTarget_IsRefused_NotShownAsRawData()
        {
            Assert.Throws<ArgumentException>(() => Say("{ 'do': 'damage', 'target': 'everyone', 'power': 100 }"));
        }

        [Test]
        public void AnUnknownPieceKind_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => Say("{ 'do': 'teleport', 'target': 'self' }"));
        }

        // ---- every piece kind has words (02 GDD 7.1) --------------------------------------------------------------

        [Test]
        public void Damage_SaysThePowerAndWhoGetsIt()
        {
            Assert.AreEqual("Test: 100 % damage to one enemy", Say("{ 'do': 'damage', 'target': 'enemy', 'power': 100 }"));
            Assert.AreEqual("Test: 12.5 % damage to all enemies", Say("{ 'do': 'damage', 'target': 'all_enemies', 'power': 12.5 }"),
                            "a fraction is kept, a whole number has no decimals");
        }

        [Test]
        public void Damage_WithSeveralHits_SaysTheHitsAndTheirPower()
        {
            Assert.AreEqual("Test: 2 hits of 55 % damage to one enemy", Say("{ 'do': 'damage', 'target': 'enemy', 'power': 55, 'hits': 2 }"));
            Assert.AreEqual("Test: 100 % damage to one enemy", Say("{ 'do': 'damage', 'target': 'enemy', 'power': 100, 'hits': 1 }"),
                            "one hit is the plain form");
        }

        [Test]
        public void Damage_FlagsAreListedInBrackets_InAFixedOrder()
        {
            Assert.AreEqual("Test: 70 % damage to one enemy (can't miss)",
                            Say("{ 'do': 'damage', 'target': 'enemy', 'power': 70, 'cant_miss': true }"));
            Assert.AreEqual("Test: 70 % damage to one enemy (can't miss, always crits, reaches the back row)",
                            Say("{ 'do': 'damage', 'target': 'enemy', 'power': 70, 'reaches_back_row': true, 'always_crits': true, 'cant_miss': true }"));
        }

        [Test]
        public void Heal_SaysThePercentOfMaxHealth()
        {
            Assert.AreEqual("Test: Heal all allies for 30 % of max Health", Say("{ 'do': 'heal', 'target': 'all_allies', 'percent': 30 }"));
            Assert.AreEqual("Test: Heal self for 3 % of max Health", Say("{ 'do': 'heal', 'target': 'self', 'percent': 3 }"));
        }

        [Test]
        public void Effect_NamesTheEffectInWordsAndHowLong()
        {
            Assert.AreEqual("Test: Offense Down on all enemies for 2 turns", Say("{ 'do': 'effect', 'target': 'all_enemies', 'effect': 'offense_down', 'turns': 2 }"));
            Assert.AreEqual("Test: Offense Up on self for 1 turn", Say("{ 'do': 'effect', 'target': 'self', 'effect': 'offense_up', 'turns': 1 }"));
        }

        [Test]
        public void Effect_StunAndMomentumHaveNoTurnCount()
        {
            Assert.AreEqual("Test: Stun on one enemy", Say("{ 'do': 'effect', 'target': 'enemy', 'effect': 'stun' }"));
            Assert.AreEqual("Test: Momentum on self", Say("{ 'do': 'effect', 'target': 'self', 'effect': 'momentum' }"));
        }

        [Test]
        public void Effect_ABarrierSaysItsSize()
        {
            Assert.AreEqual("Test: Barrier (25 % of max Health) on all allies for 2 turns",
                            Say("{ 'do': 'effect', 'target': 'all_allies', 'effect': 'barrier', 'turns': 2, 'percent': 25 }"));
        }

        [Test]
        public void Clear_SaysHowManyBadEffects_OrAll()
        {
            Assert.AreEqual("Test: Clear 1 bad effect from one ally", Say("{ 'do': 'clear', 'target': 'ally', 'count': 1 }"));
            Assert.AreEqual("Test: Clear 2 bad effects from one ally", Say("{ 'do': 'clear', 'target': 'ally', 'count': 2 }"));
            Assert.AreEqual("Test: Clear all bad effects from all allies", Say("{ 'do': 'clear', 'target': 'all_allies' }"));
        }

        [Test]
        public void Meter_FillsOrDrainsTheTurnMeter()
        {
            Assert.AreEqual("Test: Fill the turn meter of self by 50 %", Say("{ 'do': 'meter', 'target': 'self', 'percent': 50 }"));
            Assert.AreEqual("Test: Drain the turn meter of all enemies by 30 %", Say("{ 'do': 'meter', 'target': 'all_enemies', 'percent': -30 }"));
        }

        // ---- every condition has words (02 GDD 7.3) ---------------------------------------------------------------

        [TestCase("{ 'test': 'allies_with', 'count': 2, 'trait': 'egyptian' }", "if 2 or more other allies are Egyptian")]
        [TestCase("{ 'test': 'allies_with', 'count': 1, 'class': 'hunter' }", "if 1 or more other allies are Hunter")]
        [TestCase("{ 'test': 'per_ally_with', 'trait': 'greek' }", "for each other Greek ally")]
        [TestCase("{ 'test': 'target_has_effect', 'effect': 'defense_down' }", "if they have Defense Down")]
        [TestCase("{ 'test': 'target_has', 'trait': 'outlaw' }", "when the target is an Outlaw")]
        [TestCase("{ 'test': 'target_has', 'class': 'mender' }", "when the target is a Mender")]
        [TestCase("{ 'test': 'target_not_acted' }", "if they haven't acted yet this fight")]
        [TestCase("{ 'test': 'first_attack' }", "on this hero's first attack")]
        public void EveryCondition_HasWords(string condition, string words)
        {
            Assert.AreEqual($"Test: 100 % damage to one enemy {words}",
                            Say($"{{ 'do': 'damage', 'target': 'enemy', 'power': 100, 'if': {condition} }}"));
        }

        // ---- how pieces are joined ---------------------------------------------------------------------------------

        [Test]
        public void ADamagePieceWithAConditionRightAfterDamageToTheSameTarget_SaysMore()
        {
            Assert.AreEqual("Test: 100 % damage to one enemy, then 50 % more if they have Defense Down",
                            Say("{ 'do': 'damage', 'target': 'enemy', 'power': 100 }",
                                "{ 'do': 'damage', 'target': 'enemy', 'power': 50, 'if': { 'test': 'target_has_effect', 'effect': 'defense_down' } }"));
        }

        [Test]
        public void ADamagePieceWithAConditionAfterDamageToAnotherTarget_SaysItInFull()
        {
            Assert.AreEqual("Test: 100 % damage to one enemy, then 50 % damage to all enemies if they have Defense Down",
                            Say("{ 'do': 'damage', 'target': 'enemy', 'power': 100 }",
                                "{ 'do': 'damage', 'target': 'all_enemies', 'power': 50, 'if': { 'test': 'target_has_effect', 'effect': 'defense_down' } }"));
        }

        [Test]
        public void ADamagePieceWithoutACondition_IsNeverShortenedToMore()
        {
            Assert.AreEqual("Test: 120 % damage to one enemy and their neighbors, then 230 % damage to that enemy",
                            Say("{ 'do': 'damage', 'target': 'enemy_and_neighbours', 'power': 120 }",
                                "{ 'do': 'damage', 'target': 'enemy', 'power': 230 }"));
        }

        [Test]
        public void ThatEnemy_OnlyWhenAnEarlierPieceNamedTheChosenEnemy()
        {
            Assert.AreEqual("Test: 100 % damage to all enemies, then Stun on one enemy",
                            Say("{ 'do': 'damage', 'target': 'all_enemies', 'power': 100 }", "{ 'do': 'effect', 'target': 'enemy', 'effect': 'stun' }"),
                            "all enemies are not a chosen enemy");
        }

        [Test]
        public void ThatAlly_WhenAnEarlierPieceNamedTheChosenAlly()
        {
            Assert.AreEqual("Patch Job: Heal one ally for 20 % of max Health, then clear 1 bad effect from that ally",
                            SkillText.Sentence(data.Heroes["doc_nefer"].Special));
        }

        // ---- the real heroes ---------------------------------------------------------------------------------------

        [TestCase("hori", "special", "Falcon's Sight: 150 % damage to the enemy who acts next (can't miss)")]
        [TestCase("hori", "ultimate", "EYE OF HORUS! 6 hits of 70 % damage to one enemy (can't miss)")]
        [TestCase("skipjack", "ultimate", "SPECIAL DELIVERY! 450 % damage to one enemy (always crits, reaches the back row)")]
        [TestCase("strix", "ultimate", "FROM ABOVE: 380 % damage to one enemy (reaches the back row), then 200 % more if they have Defense Down")]
        [TestCase("kal", "special", "Overheat: 70 % damage to one enemy and their neighbors, then Offense Up on self for 1 turn")]
        [TestCase("halvard", "ultimate", "I GAVE MY WORD! Barrier (25 % of max Health) on all allies for 2 turns, then Taunt on self for 1 turn")]
        [TestCase("thordis", "special", "Haul In: 130 % damage to one enemy (reaches the back row)")]
        [TestCase("thordis", "ultimate", "STORM'S COMING! 120 % damage to one enemy and their neighbors, then 230 % damage to that enemy, then Stun on that enemy")]
        [TestCase("ibis", "special", "Threshold: 60 % damage to one enemy (reaches the back row), then drain the turn meter of that enemy by 50 %")]
        [TestCase("doc_nefer", "ultimate", "NOT ON MY TABLE! Heal all allies for 30 % of max Health, then clear all bad effects from all allies")]
        public void SomeRealSkills_ReadAsTheirKitIdeaDoes(string hero, string button, string expected)
        {
            var h = data.Heroes[hero];
            Assert.AreEqual(expected, SkillText.Sentence(button == "special" ? h.Special : h.Ultimate));
        }

        [Test]
        public void All24RealSkills_GiveASentenceWithNoRawDataName()
        {
            var skills = data.Heroes.Values.SelectMany(h => new[] { h.Basic, h.Special, h.Ultimate }).ToList();
            Assert.AreEqual(24, skills.Count, "set-up: eight heroes with three skills each");

            foreach (var skill in skills)
            {
                var sentence = SkillText.Sentence(skill);
                StringAssert.StartsWith(SkillText.Lead(skill.Name), sentence);   // B87: "NAME! " for a shout-like name
                Assert.IsFalse(sentence.Contains("_"), $"'{sentence}' shows a raw data name (underscore)");

                // the data names themselves (an effect id, a trait id) never appear as written in the file
                foreach (var piece in skill.Pieces)
                {
                    foreach (var raw in new[] { piece.Effect, piece.If?.Effect, piece.If?.Trait, piece.If?.Class }.Where(r => r != null))
                        StringAssert.DoesNotContain(raw, sentence, $"'{sentence}' shows the data name '{raw}'");
                    StringAssert.DoesNotContain("null", sentence);
                }
            }
        }

        [Test]
        public void NoWordAPlayerReads_CallsAHeroIt_OrSpellsItNeighbours()   // 17.15, wording round (B98)
        {
            foreach (var h in data.Heroes.Values)
            {
                var all = new[] { h.Basic, h.Special, h.Ultimate }.SelectMany(s => new[] { SkillText.Sentence(s), s.RailHint })
                    .Concat(new[] { SkillText.LeaderSentence(h.Leader), SkillText.PassiveSentence(h.Passive, h.Name), h.LeaderShort });
                foreach (var text in all.Where(t => t != null))
                    Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text.Replace("while it lasts", ""), @"\b(it|its|itself|neighbours?)\b"), $"{h.Id}: {text}");
            }
        }

        // ---- leader skills and passives (P2b-03; 02 GDD 17.10 item 3) -----------------------------------------------------

        static BonusSkillDef Bonus(string json) => JsonConvert.DeserializeObject<BonusSkillDef>(json);

        [Test]
        public void ABonus_ReadsAsAPercentOnAStat_ForWhoItIsFor()
        {
            Assert.AreEqual("Tech allies get +20 % Damage",
                SkillText.LeaderSentence(Bonus("{ 'bonuses': [ { 'stat': 'damage', 'percent': 20, 'who': { 'trait': 'tech' } } ] }")));
            Assert.AreEqual("Hunter allies get +20 % Crit Chance",
                SkillText.LeaderSentence(Bonus("{ 'bonuses': [ { 'stat': 'crit_chance', 'percent': 20, 'who': { 'class': 'hunter' } } ] }")));
            Assert.AreEqual("All allies get +10 % Speed",
                SkillText.LeaderSentence(Bonus("{ 'bonuses': [ { 'stat': 'speed', 'percent': 10 } ] }")));
            Assert.AreEqual("Hero allies get +12.5 % Armor and +15 % Health",
                SkillText.LeaderSentence(Bonus("{ 'bonuses': [ { 'stat': 'armor', 'percent': 12.5, 'who': { 'trait': 'hero' } }, { 'stat': 'health', 'percent': 15, 'who': { 'trait': 'hero' } } ] }")));
        }

        [Test]
        public void APassiveBonus_NeedsNoWho_AndSaysItsCondition()
        {
            Assert.AreEqual("+5 % Dodge Chance for each other Greek ally",
                SkillText.PassiveSentence(Bonus("{ 'bonuses': [ { 'stat': 'dodge_chance', 'percent': 5, 'if': { 'test': 'per_ally_with', 'trait': 'greek' } } ] }"), "Hori"));
            Assert.AreEqual("+100 % Crit Chance on Hori's first attack",
                SkillText.PassiveSentence(Bonus("{ 'bonuses': [ { 'stat': 'crit_chance', 'percent': 100, 'if': { 'test': 'first_attack' } } ] }"), "Hori"));
        }

        [Test]
        public void ATrigger_SaysWhen_AndWho_AndWhatItDoes()
        {
            Assert.AreEqual("At the start of the fight, every Greek ally: fill their own turn meter by 50 %",
                SkillText.LeaderSentence(Bonus("{ 'triggers': [ { 'when': 'fight_start', 'who': { 'trait': 'greek' }, 'pieces': [ { 'do': 'meter', 'target': 'self', 'percent': 50 } ] } ] }")));
            Assert.AreEqual("At the start of each Greek ally's turn: heal that ally for 3 % of max Health",
                SkillText.LeaderSentence(Bonus("{ 'triggers': [ { 'when': 'turn_start', 'who': { 'trait': 'greek' }, 'pieces': [ { 'do': 'heal', 'target': 'self', 'percent': 3 } ] } ] }")));
            Assert.AreEqual("Whenever an Outlaw ally's attack hits: fill that ally's turn meter by 5 %",
                SkillText.LeaderSentence(Bonus("{ 'triggers': [ { 'when': 'attack_hits', 'who': { 'trait': 'outlaw' }, 'pieces': [ { 'do': 'meter', 'target': 'self', 'percent': 5 } ] } ] }")));
            Assert.AreEqual("At the start of Hori's turn: Counter on Hori for 1 turn",
                SkillText.PassiveSentence(Bonus("{ 'triggers': [ { 'when': 'turn_start', 'pieces': [ { 'do': 'effect', 'target': 'self', 'effect': 'counter', 'turns': 1 } ] } ] }"), "Hori"));
            Assert.AreEqual("When an ally falls below half Health: Taunt on Hori for 1 turn",
                SkillText.PassiveSentence(Bonus("{ 'triggers': [ { 'when': 'ally_below_half', 'pieces': [ { 'do': 'effect', 'target': 'self', 'effect': 'taunt', 'turns': 1 } ] } ] }"), "Hori"));
            Assert.AreEqual("Whenever Hori's attack hits: Momentum on Hori",
                SkillText.PassiveSentence(Bonus("{ 'triggers': [ { 'when': 'attack_hits', 'pieces': [ { 'do': 'effect', 'target': 'self', 'effect': 'momentum' } ] } ] }"), "Hori"));
        }

        [Test]
        public void ANamedBonusSkill_StartsWithItsName()
        {
            Assert.AreEqual("Crew: All allies get +10 % Damage",
                SkillText.LeaderSentence(Bonus("{ 'name': 'Crew', 'bonuses': [ { 'stat': 'damage', 'percent': 10 } ] }")));
        }

        [TestCase("skipjack", "At the start of the fight, every Greek ally: fill their own turn meter by 60 %", "+5 % Dodge Chance for each other Greek ally")]
        [TestCase("strix", "Hunter allies get +20 % Crit Chance", "+100 % Crit Chance on Strix's first attack; +5 % Crit Chance for each other Outlaw ally")]
        [TestCase("kal", "Tech allies get +20 % Damage", "+20 % Damage for each other Tech ally")]
        [TestCase("halvard", "Hero allies get +15 % Health and Armor", "+20 % Barrier when the target is a Hero; when an ally falls below half Health: Taunt on Halvard for 1 turn")]
        [TestCase("thordis", "Outlaw allies get +20 % Damage", "Whenever Thordis's attack hits: Momentum on Thordis; at the start of the fight: Momentum on Thordis for each other Outlaw ally")]
        [TestCase("ibis", "Sworn allies get +20 % Armor; at the start of the fight, every Sworn ally: Ward on themselves for 2 turns", "+3 % Speed for each other Hero ally; at the start of the fight: Ward on Ibis for 2 turns, then Ward on the most hurt ally for 2 turns")]
        [TestCase("hori", "Egyptian allies get +20 % Damage", "+5 % Dodge Chance for each other Hero ally; at the start of Hori's turn: Counter on Hori for 1 turn")]
        [TestCase("doc_nefer", "At the start of each ally's turn: heal that ally for 3 % of max Health", "+20 % Healing when the target is an Outlaw")]
        public void TheEightRealHeroes_LeaderSkillAndPassive_ReadAsTheirKitIdeaDoes(string hero, string leader, string passive)
        {
            var h = data.Heroes[hero];
            Assert.AreEqual(leader, SkillText.LeaderSentence(h.Leader));
            Assert.AreEqual(passive, SkillText.PassiveSentence(h.Passive, h.Name));
        }

        [Test]
        public void All16RealLeaderSkillsAndPassives_GiveASentenceWithNoRawDataName()
        {
            var all = data.Heroes.Values.SelectMany(h => new[] { (h.Leader, true), (h.Passive, false) }).ToList();
            Assert.AreEqual(16, all.Count, "set-up: eight heroes, a leader skill and a passive each");

            foreach (var (def, leader) in all)
            {
                var sentence = leader ? SkillText.LeaderSentence(def) : SkillText.PassiveSentence(def, "Rowan");
                if (!leader) Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(sentence, @"\b(it|its|itself)\b"), $"B97: '{sentence}' calls a hero \"it\"");
                Assert.IsNotEmpty(sentence);
                Assert.IsFalse(sentence.Contains("_"), $"'{sentence}' shows a raw data name (underscore)");
                StringAssert.DoesNotContain("null", sentence);
                // the ids as the file writes them (lower case) never show: "dodge_chance", "greek", "ward"...
                var raw = (def.Bonuses ?? new BonusDef[0]).SelectMany(b => new[] { b.Stat, b.Who?.Trait, b.Who?.Class, b.If?.Trait, b.If?.Class })
                    .Concat((def.Triggers ?? new TriggerDef[0]).SelectMany(t => new[] { t.Who?.Trait, t.Who?.Class }
                        .Concat(t.Pieces.Select(p => p.Effect))))
                    .Where(r => r != null);
                foreach (var id in raw)
                    StringAssert.DoesNotContain(id, sentence, $"'{sentence}' shows the data name '{id}'");
            }
        }

        // ---- P2b-10: team select's lines (03 Architecture 8.3 C2; 02 GDD 17.2) -------------------------------------------------------

        static HeroBonuses ListFor(string heroId, string leader, params (string square, string hero)[] team)
        {
            var def = new TeamDef("t", "target", leader, team.ToDictionary(p => p.square, p => p.hero));
            return Bonuses.Preview(data, def.Slots, def.Leader).Single(b => b.Hero.Id == heroId);
        }

        // the Greek strike (02 GDD 10.1): Halvard F2, Hori F4 · Skipjack B1, Strix B3, Kal B5, leader Skipjack
        static readonly (string, string)[] GreekStrike = { ("F2", "halvard"), ("F4", "hori"), ("B1", "skipjack"), ("B3", "strix"), ("B5", "kal") };

        [Test]
        public void TheList_SaysTheLeadersMeterFill_AndASkipjackDodgeThatIsOn()
        {
            var skipjack = ListFor("skipjack", "skipjack", GreekStrike);
            Assert.AreEqual("Leader: At the start of the fight: fill Skipjack's turn meter by 60 %", SkillText.LineText(skipjack.Triggers.Single(t => t.Source == BonusSource.Leader), skipjack.Hero.Name));
            Assert.AreEqual("Passive: +5 % Dodge Chance for each other Greek ally (have 2: +10 %)", SkillText.LineText(skipjack.Lines.Single(), skipjack.Hero.Name));
        }

        [Test]
        public void TheList_SaysAnOffLineWithWhatIsMissing_AndAnOnLineWithTheResult()
        {
            var kal = ListFor("kal", "skipjack", GreekStrike);
            Assert.IsFalse(kal.Lines.Single().On);
            Assert.AreEqual("Passive: +20 % Damage for each other Tech ally (have 0)", SkillText.LineText(kal.Lines.Single(), kal.Hero.Name));

            var lit = ListFor("kal", "skipjack", ("F2", "thordis"), ("F4", "hori"), ("B1", "skipjack"), ("B3", "strix"), ("B5", "kal"));
            Assert.IsTrue(lit.Lines.Single().On);
            Assert.AreEqual("Passive: +20 % Damage for each other Tech ally (have 1: +20 %)", SkillText.LineText(lit.Lines.Single(), lit.Hero.Name));
        }

        [Test]
        public void TheList_SaysALeaderStatBonus_AndAPassiveThatWaitsForAMoment()
        {
            var kal = ListFor("kal", "thordis", ("F2", "halvard"), ("F4", "hori"), ("B1", "strix"), ("B3", "kal"), ("B5", "thordis"));
            Assert.AreEqual("Leader: +20 % Damage", SkillText.LineText(kal.Lines.First(l => l.Source == BonusSource.Leader), kal.Hero.Name));

            var strix = ListFor("strix", "thordis", ("F2", "halvard"), ("F4", "hori"), ("B1", "strix"), ("B3", "kal"), ("B5", "thordis"));
            var first = strix.Lines.Single(l => l.AtTheMoment);
            Assert.AreEqual("Passive: +100 % Crit Chance on Strix's first attack", SkillText.LineText(first, strix.Hero.Name));
        }

        [Test]
        public void TheList_NamesIbisWardAlly_AndSaysHalvardsTauntAndHorisCounter()
        {
            var ibis = ListFor("ibis", "skipjack", ("F1", "doc_nefer"), ("F3", "hori"), ("F5", "thordis"), ("B2", "ibis"), ("B4", "halvard"));
            Assert.AreEqual("Passive: At the start of the fight: Ward on Ibis for 2 turns, then Ward on Doc Nefer for 2 turns",
                            SkillText.LineText(ibis.Triggers.Single(t => t.Source == BonusSource.Passive), ibis.Hero.Name));

            var other = ListFor("ibis", "skipjack", ("F1", "halvard"), ("F3", "hori"), ("F5", "thordis"), ("B2", "ibis"), ("B4", "doc_nefer"));
            StringAssert.Contains("Ward on Halvard for 2 turns", SkillText.LineText(other.Triggers.Single(t => t.Source == BonusSource.Passive), other.Hero.Name), "moving heroes changes who");

            var halvard = ListFor("halvard", "skipjack", GreekStrike);
            Assert.AreEqual("Passive: When an ally falls below half Health: Taunt on Halvard for 1 turn", SkillText.LineText(halvard.Triggers.Single(), halvard.Hero.Name));
            var hori = ListFor("hori", "skipjack", GreekStrike);
            Assert.AreEqual("Passive: At the start of Hori's turn: Counter on Hori for 1 turn", SkillText.LineText(hori.Triggers.Single(), hori.Hero.Name));
        }

        [Test]
        public void TheCardsLeaderAndPassiveSentences_AreUnchangedByTheSharedPieces()
        {
            // P2b-03's words, still: the trigger code is shared with the list now
            Assert.AreEqual("At the start of the fight, every Greek ally: fill their own turn meter by 60 %", SkillText.LeaderSentence(data.Heroes["skipjack"].Leader));
            StringAssert.Contains("when an ally falls below half Health: Taunt on Halvard for 1 turn", SkillText.PassiveSentence(data.Heroes["halvard"].Passive, "Halvard"));
            StringAssert.Contains("Ward on Ibis for 2 turns, then Ward on the most hurt ally for 2 turns", SkillText.PassiveSentence(data.Heroes["ibis"].Passive, "Ibis"));
        }

        [Test]
        public void EveryLineOfEveryRealHero_OnAnyTeam_HasWords_AndNoDataNameShows()
        {
            var rng = new System.Random(3);
            for (var i = 0; i < 30; i++)
            {
                var heroes = data.Heroes.Keys.OrderBy(_ => rng.Next()).Take(5).ToList();
                var squares = Board.Squares.OrderBy(_ => rng.Next()).Take(5).ToList();
                var team = new TeamDef("t", "target", heroes[0], Enumerable.Range(0, 5).ToDictionary(k => squares[k], k => heroes[k]));
                foreach (var b in Bonuses.Preview(data, team.Slots, team.Leader))
                {
                    var lines = b.Lines.Select(l => SkillText.LineText(l, b.Hero.Name)).Concat(b.Triggers.Select(t => SkillText.LineText(t, b.Hero.Name))).ToList();
                    foreach (var text in lines)
                    {
                        StringAssert.DoesNotContain("_", text, text);
                        StringAssert.DoesNotContain("null", text, text);
                        StringAssert.DoesNotContain("most hurt", text, "fight start names who: " + text);
                    }
                }
            }
        }
    }
}

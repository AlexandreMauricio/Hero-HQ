using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using static HeroHQ.Tests.TestFights;

namespace HeroHQ.Tests
{
    // Phase 3 step 2 (03 Architecture 10): the kit changes of the kits grill (02 GDD 10.4 *Kits grill*, OWNER 2026-11-27),
    // at their starting values. One section per task.
    //
    // The made-up fights are SkillPiecesTests': p0 (Speed 200) acts first, everyone else (Speed 50) after it. Test heroes:
    // Damage 200, Armor 100, Health 1,000,000 (1,000 where a test sets it), Crit Chance 0 here. Tuning: charge_per_hurt 1,
    // armor_k 1000, momentum_max 5. A 100 % hit with no crit does 182.
    public class KitsGrillTests
    {
        static GameData real;
        static GameData Real()
        {
            if (real != null) return real;
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
        }

        static Fight Duel(Action<string, JObject> edit = null) => NewFight(
            new[] { ("p0", 200), ("p1", 50), ("p2", 50), ("p3", 50), ("p4", 50) },
            new[] { ("e0", 50), ("e1", 50), ("e2", 50), ("e3", 50), ("e4", 50) },
            edit: (id, h) => { h["stats"]["crit_chance"] = 0; edit?.Invoke(id, h); });

        static void Pieces(JObject hero, string button, params string[] pieces) =>
            hero[button]["pieces"] = JArray.Parse("[" + string.Join(",", pieces) + "]");

        static List<FightEvent> Of(IEnumerable<FightEvent> events, FightEventKind kind, Fighter who = null) =>
            events.Where(e => e.Kind == kind && (who == null || e.Who == who)).ToList();

        static Fighter UntilP0(Fight fight)
        {
            for (var guard = 0; guard < 100; guard++)
            {
                fight.AdvanceToChoice();
                if (fight.Acting == fight.Players[0]) return fight.Acting;
                fight.Act(Basic(fight));
            }
            Assert.Fail("p0 never got a turn");
            return null;
        }

        // ---- B138: a heal leaves a Barrier alone, in the real kits (the owner thought Doc Nefer's heal took Halvard's off) ----

        [Test]
        public void B138_DocNefersHeals_LeaveHalvardsBarrierAsItIs([Values(Button.Special, Button.Ultimate)] Button heal, [Values(30, 97, 100)] int healthPercent)
        {
            var data = Real();
            var fight = Fight.Create(data, data.Teams["hero_squad"], data.Teams["medic_crew"], 1);
            Fighter halvard = fight.Players.Single(h => h.Hero.Id == "halvard"), doc = fight.Players.Single(h => h.Hero.Id == "doc_nefer");
            void Turn(Fighter who, Button button, Fighter target)
            {
                who.Meter = 1000000;
                who.Charge = 100;
                fight.AdvanceToChoice();
                Assert.AreSame(who, fight.Acting, "set-up");
                fight.Act(new Choice(button, target));
            }
            Effect Barrier() => halvard.Effects.Single(e => e.Kind == "barrier");
            Turn(halvard, Button.Ultimate, null);
            var size = Barrier().Amount;
            Assert.Greater(size, 0);
            halvard.Health = halvard.MaxHealth * healthPercent / 100;
            var before = halvard.Health;

            Turn(doc, heal, heal == Button.Special ? halvard : null);

            Assert.AreEqual(size, Barrier().Amount);
            if (healthPercent < 100) Assert.Greater(halvard.Health, before, "healed");
        }

        [Test]
        public void B138_InPlayedFights_DocNefersUltimate_NeverTakesABarrierAway([Values("hero_squad", "outlaw_burn")] string team)
        {
            var data = Real();
            var crews = data.Teams.Values.Where(t => t.Kind == "enemy").ToList();
            var kept = 0;
            for (var seed = 1; seed <= 300; seed++)
            {
                var before = new Dictionary<Fighter, int>();
                TestFights.Play(data, data.Teams[team], crews[seed % crews.Count], seed, after: (fight, batch) =>
                {
                    var hers = batch.FirstOrDefault(e => e.Kind == FightEventKind.SkillUsed && e.Button == Button.Ultimate && e.Who.Hero.Id == "doc_nefer");
                    if (hers != null)
                        foreach (var pair in before)
                        {
                            var ranOut = pair.Key == hers.Who && batch.Any(e => e.Kind == FightEventKind.EffectExpired && e.Who == pair.Key && e.Effect == "barrier");
                            if (ranOut) continue;
                            Assert.AreEqual(pair.Value, BarrierOf(pair.Key), $"{team}, seed {seed}: {pair.Key.Hero.Id}'s Barrier after Doc Nefer's Ultimate");
                            kept++;
                        }
                    before = fight.Players.Concat(fight.Enemies).Where(h => BarrierOf(h) > 0).ToDictionary(h => h, BarrierOf);
                });
            }
            Assert.Greater(kept, 100, "the case comes up often enough to mean something");
        }

        static int BarrierOf(Fighter hero) => hero.Effects.FirstOrDefault(e => e.Kind == "barrier")?.Amount ?? 0;

        // ---- P3-02: Halvard charges double while Shield Wall's Taunt lasts (Kits grill round 3 Q4; 02 GDD 4) ----------

        /// <summary>p0 hits all five enemies once with a 100 % Basic (182 each); the enemies have 1,000 Health.</summary>
        static (Fight fight, List<FightEvent> events) HitAllOnce(Action<Fight> before)
        {
            var fight = Duel((id, h) =>
            {
                if (id.StartsWith("e")) h["stats"]["health"] = 1000;
                if (id == "p0") Pieces(h, "basic", "{ do: 'damage', target: 'all_enemies', power: 100 }");
            });
            UntilP0(fight);
            before(fight);
            var events = fight.Act(new Choice(Button.Basic, null)).ToList();
            return (fight, events);
        }

        [Test]
        public void HurtCharge_AnEffectWithHurtCharge2_DoublesTheChargeFromHealthLost_OthersChargeAsBefore()
        {
            var (fight, _) = HitAllOnce(f => Effects.Apply(f.Enemies[0], "taunt", 1, hurtCharge: 2));
            Assert.AreEqual(36.4, fight.Enemies[0].Charge, 1e-9, "182 lost = 18.2 % of 1,000, times 2");
            Assert.AreEqual(18.2, fight.Enemies[1].Charge, 1e-9, "no such effect: charge_per_hurt as before");
        }

        [Test]
        public void HurtCharge_ATauntWithoutIt_ChargesOnce()
        {
            var (fight, _) = HitAllOnce(f => Effects.Apply(f.Enemies[0], "taunt", 1));
            Assert.AreEqual(18.2, fight.Enemies[0].Charge, 1e-9, "the ultimate's and the passive's Taunt don't double (reading R52)");
        }

        [Test]
        public void HurtCharge_OnceTheEffectIsGone_ChargesOnceAgain()
        {
            var (fight, _) = HitAllOnce(f =>
            {
                Effects.Apply(f.Enemies[0], "taunt", 1, hurtCharge: 2);
                Effects.UseUp(f.Enemies[0], "taunt");
            });
            Assert.AreEqual(18.2, fight.Enemies[0].Charge, 1e-9);
        }

        [Test]
        public void HurtCharge_WhatTheBarrierSoaks_StillGivesNone()
        {
            var (fight, _) = HitAllOnce(f =>
            {
                Effects.Apply(f.Enemies[0], "taunt", 1, hurtCharge: 2);
                Effects.Apply(f.Enemies[0], "barrier", 2, amount: 100);
            });
            Assert.AreEqual(16.4, fight.Enemies[0].Charge, 1e-9, "182 − 100 soaked = 82 lost = 8.2 %, times 2");
        }

        [Test]
        public void HurtCharge_TwoTauntsMergeIntoOne_ThatKeepsTheDouble_EitherOrder()
        {
            var (fight, _) = HitAllOnce(f =>
            {
                Effects.Apply(f.Enemies[0], "taunt", 1, hurtCharge: 2);
                Effects.Apply(f.Enemies[0], "taunt", 1);                 // the passive's Taunt on top (reading R52)
                Effects.Apply(f.Enemies[1], "taunt", 1);
                Effects.Apply(f.Enemies[1], "taunt", 1, hurtCharge: 2);  // Shield Wall on top of the ultimate's Taunt
            });
            Assert.AreEqual(1, fight.Enemies[0].Effects.Count(e => e.Kind == "taunt"), "one copy of each effect (7.4)");
            Assert.AreEqual(36.4, fight.Enemies[0].Charge, 1e-9);
            Assert.AreEqual(36.4, fight.Enemies[1].Charge, 1e-9);
        }

        [Test]
        public void HurtCharge_FromASkillPiece_LastsAsLongAsItsTaunt()
        {
            // p0 (Speed 100) wins the tie at tick 10, uses Shield Wall with the double; then the enemies (Speed 100) act,
            // and the Taunt makes e0's Basic hit p0
            var fight = NewFight(
                new[] { ("p0", 100), ("p1", 50), ("p2", 50), ("p3", 50), ("p4", 50) },
                new[] { ("e0", 100), ("e1", 100), ("e2", 100), ("e3", 100), ("e4", 100) },
                edit: (id, h) =>
                {
                    h["stats"]["crit_chance"] = 0;
                    if (id == "p0")
                    {
                        h["stats"]["health"] = 1000;
                        Pieces(h, "special", "{ do: 'effect', target: 'self', effect: 'taunt', turns: 1, hurt_charge: 2 }");
                    }
                });
            var p0 = UntilP0(fight);
            fight.Act(new Choice(Button.Special, null));
            Assert.AreEqual(2, p0.Effects.Single(e => e.Kind == "taunt").HurtCharge);

            fight.AdvanceToChoice();
            Assert.AreSame(fight.Enemies[0], fight.Acting, "set-up: e0 acts next, inside the Taunt");
            var health = p0.Health;
            var charge = p0.Charge;
            fight.Act(Basic(fight));
            var percent = (health - p0.Health) * 100.0 / p0.MaxHealth;
            Assert.Greater(percent, 0, "set-up: e0 hit p0");
            Assert.AreEqual(charge + percent * 2, p0.Charge, 1e-9, "the Health lost charges double");
        }

        [Test]
        public void Load_HurtCharge_OnlyOnAnEffectPiece_AndOneOrMore()
        {
            var onDamage = TestData.HeroesWith("rowan", h => h["special"]["pieces"] =
                JArray.Parse("[{ do: 'damage', target: 'enemy', power: 100, hurt_charge: 2 }]"));
            var problems = Assert.Throws<GameDataException>(() => TestData.Load(heroes: onDamage)).Problems;
            Assert.AreEqual(1, problems.Count, string.Join(" | ", problems));
            StringAssert.Contains("special.pieces[0].hurt_charge", problems[0]);

            var tooSmall = TestData.HeroesWith("rowan", h => h["special"]["pieces"] =
                JArray.Parse("[{ do: 'effect', target: 'self', effect: 'taunt', turns: 1, hurt_charge: 0.5 }]"));
            problems = Assert.Throws<GameDataException>(() => TestData.Load(heroes: tooSmall)).Problems;
            Assert.AreEqual(1, problems.Count, string.Join(" | ", problems));
            StringAssert.Contains("special.pieces[0].hurt_charge", problems[0]);
        }

        [Test]
        public void RealHalvard_ShieldWallsTaunt_ChargesDouble_HisOtherTauntsDont()
        {
            var halvard = Real().Heroes["halvard"];
            var taunt = halvard.Special.Pieces.Single(p => p.Effect == "taunt");
            Assert.AreEqual(2, taunt.HurtCharge, "Kits grill round 3 Q4: starting value x2");
            Assert.IsNull(halvard.Ultimate.Pieces.Single(p => p.Effect == "taunt").HurtCharge);
            Assert.IsTrue(halvard.Passive.Triggers.SelectMany(t => t.Pieces).All(p => p.HurtCharge == null));
            Assert.IsTrue(Real().Heroes.Values.Where(h => h.Id != "halvard")
                .SelectMany(h => new[] { h.Basic, h.Special, h.Ultimate }).SelectMany(s => s.Pieces).All(p => p.HurtCharge == null),
                "only Halvard's Shield Wall has it");
        }

        [Test]
        public void RealHalvard_ShieldWall_SaysItInWords()
        {
            Assert.AreEqual("Shield Wall: Taunt on self for 1 turn (while it lasts, Health lost charges the ultimate 2 times as much), " +
                            "then Defense Up on self for 1 turn",
                            SkillText.Sentence(Real().Heroes["halvard"].Special));
        }

        // ---- P3-03: Thordis's Haul In to cooldown 1 without Stun; STORM'S COMING! stuns (Kits grill round 3 Q5) ----------

        [Test]
        public void RealThordis_HaulIn_Cooldown1_NoStun_StillReachesTheBackRow()
        {
            var haulIn = Real().Heroes["thordis"].Special;
            Assert.AreEqual(1, haulIn.Cooldown);
            Assert.IsFalse(haulIn.Pieces.Any(p => p.Effect == "stun"));
            Assert.IsTrue(haulIn.Pieces.Single().ReachesBackRow);
            Assert.AreEqual(130, haulIn.Pieces.Single().Power, "no number change (OWNER: starting values)");
        }

        [Test]
        public void RealThordis_StormsComing_StunsTheChosenEnemyLast_DamageAsBefore()
        {
            var storm = Real().Heroes["thordis"].Ultimate;
            Assert.That(storm.Pieces.Select(p => (p.Do, p.Target, p.Power, p.Effect)), Is.EqualTo(new (string, string, double?, string)[]
            {
                ("damage", "enemy_and_neighbours", 120, null),
                ("damage", "enemy", 230, null),
                ("effect", "enemy", null, "stun"),
            }));
        }

        [Test]
        public void StunOnlyOnSpecialsAndUltimates_TheOnlyRealStunIsStormsComing()
        {
            var stuns = Real().Heroes.Values
                .SelectMany(h => new[] { (h.Id, "basic", h.Basic), (h.Id, "special", h.Special), (h.Id, "ultimate", h.Ultimate) })
                .Where(s => s.Item3.Pieces.Any(p => p.Effect == "stun"))
                .Select(s => $"{s.Item1}.{s.Item2}");
            Assert.That(stuns, Is.EqualTo(new[] { "thordis.ultimate" }));
        }

        [Test]
        public void AStormLikeUltimate_StunsOnlyTheChosenEnemy_NotItsNeighbours()
        {
            var fight = Duel((id, h) =>
            {
                if (id == "p0") Pieces(h, "ultimate",
                    "{ do: 'damage', target: 'enemy_and_neighbours', power: 120 }",
                    "{ do: 'damage', target: 'enemy', power: 230 }",
                    "{ do: 'effect', target: 'enemy', effect: 'stun' }");
            });
            var p0 = UntilP0(fight);
            p0.Charge = 100;
            var chosen = fight.Enemies[1];                           // F3: its neighbours are B2 and B4 (02 GDD 2 Q7)
            var events = fight.Act(new Choice(Button.Ultimate, chosen));
            Assert.IsTrue(Effects.IsStunned(chosen));
            Assert.AreEqual(1, fight.Enemies.Count(Effects.IsStunned), "only the chosen enemy");
            Assert.Greater(Of(events, FightEventKind.Damaged).Count, 2, "set-up: the splash hit the neighbours too");
        }

        // ---- P3-04: the five new trait clauses (Kits grill round 4 Q1) --------------------------------------------------

        static TeamDef RealTeam(string id, string leader, params (string square, string hero)[] placed) =>
            new TeamDef(id, "target", leader, placed.ToDictionary(p => p.square, p => p.hero));

        /// <summary>The Hero squad as the grill places it (round 4 Q5), built here so this task doesn't need teams.json's (P3-05).</summary>
        static TeamDef HeroSquad() => RealTeam("hero_squad", "halvard",
            ("F2", "halvard"), ("F4", "hori"), ("B1", "skipjack"), ("B3", "ibis"), ("B5", "doc_nefer"));

        static HeroBonuses BonusesOf(TeamDef team, string hero) =>
            Bonuses.Preview(Real(), team.Slots, team.Leader).Single(b => b.Hero.Id == hero);

        /// <summary>p0's Ultimate puts a 25 % Barrier on all allies; p0's passive gets <paramref name="bonus"/>; p1 is a Villain (the test data's other side), the rest Heroes. Health 1,000.</summary>
        static Fight BarrierFight(string bonus) => Duel((id, h) =>
        {
            h["stats"]["health"] = 1000;
            if (id == "p1") h["traits"] = new JArray("villain", "greek", "human");
            if (id == "p0")
            {
                Pieces(h, "ultimate", "{ do: 'effect', target: 'all_allies', effect: 'barrier', turns: 2, percent: 25 }");
                h["passive"]["bonuses"] = JArray.Parse("[" + bonus + "]");
            }
        });

        static int[] BarriersAfterUltimate(Fight fight)
        {
            var p0 = UntilP0(fight);
            p0.Charge = 100;
            fight.Act(new Choice(Button.Ultimate, null));
            return fight.Players.Select(f => f.Effects.Single(e => e.Kind == "barrier").Amount).ToArray();
        }

        [Test]
        public void BarrierBonus_OnATrait_MakesTheBarrierBiggerOnThoseAlliesOnly_TheHeroIncluded()
        {
            var amounts = BarriersAfterUltimate(BarrierFight("{ stat: 'barrier', percent: 20, if: { test: 'target_has', trait: 'hero' } }"));
            Assert.That(amounts, Is.EqualTo(new[] { 300, 250, 300, 300, 300 }),
                        "25 % of 1,000 = 250, 20 % bigger on Hero allies (p0 itself is a Hero: 10.6 q. 9); p1 is a Villain");
        }

        [Test]
        public void BarrierBonus_WithNoCondition_IsOnEveryBarrierTheHeroGives()
        {
            var amounts = BarriersAfterUltimate(BarrierFight("{ stat: 'barrier', percent: 20 }"));
            Assert.That(amounts, Is.EqualTo(new[] { 300, 300, 300, 300, 300 }));
        }

        [Test]
        public void BarrierBonus_IsAMomentLine_ForATraitTest_AndLoads()
        {
            var halvard = BonusesOf(HeroSquad(), "halvard");
            var line = halvard.Lines.Single(l => l.Stat == "barrier");
            Assert.IsTrue(line.AtTheMoment, "target has a trait: checked when the skill is used (10.6 q. 11)");
            Assert.AreEqual(20, line.Percent, "Kits grill round 4 Q1: starting value");
        }

        [Test]
        public void MomentumAtFightStart_OneStackPerMatchingAlly_NoneWhenNoAllyMatches()
        {
            // the test data's sides are Hero and Villain: Villain stands in for Outlaw
            const string trigger = "[{ when: 'fight_start', pieces: [{ do: 'effect', target: 'self', effect: 'momentum', if: { test: 'per_ally_with', trait: 'villain' } }] }]";
            var fight = Duel((id, h) =>
            {
                if (id == "p1" || id == "p2" || id == "p0") h["traits"] = new JArray("villain", "greek", "human");
                if (id == "p0" || id == "e0") h["passive"]["triggers"] = JArray.Parse(trigger);
            });
            Assert.AreEqual(2, fight.Players[0].Effects.Single(e => e.Kind == "momentum").Amount, "p1 and p2 are Villains; p0 doesn't count itself");
            Assert.IsFalse(fight.Enemies[0].Effects.Any(e => e.Kind == "momentum"), "no Villain ally: no stack, no empty Momentum");
        }

        [Test]
        public void MomentumStacks_SeveralAtOnce_NeverPastTheMost()
        {
            var fight = Duel();
            var p0 = fight.Players[0];
            Effects.Apply(p0, "momentum", 0, 5, stacks: 3);
            Assert.AreEqual(3, p0.Effects.Single(e => e.Kind == "momentum").Amount);
            Effects.Apply(p0, "momentum", 0, 5, stacks: 3);
            Assert.AreEqual(5, p0.Effects.Single(e => e.Kind == "momentum").Amount, "momentum_max");
        }

        [Test]
        public void RealHeroSquad_IbisSpeed_HoriDodge_GrowPerHeroAlly()
        {
            var squad = HeroSquad();
            // Ibis's Hero allies: Halvard, Hori, Skipjack = 3: +9 % of Speed 100
            Assert.AreEqual(109, BonusesOf(squad, "ibis").Stat("speed"));
            // Hori's Hero allies: Halvard, Skipjack, Ibis = 3: +15 points on Dodge 10 (10.2: chance bonuses add points)
            Assert.AreEqual(25, BonusesOf(squad, "hori").Stat("dodge_chance"));
        }

        [Test]
        public void RealOutlawSquad_StrixCrit_ThordisMomentum_GrowPerOutlawAlly()
        {
            // the Outlaw squad = 10.1's Outlaw burn: Halvard F2, Thordis F4, Strix B1, Kal B3, Doc Nefer B5; leader Thordis
            var squad = RealTeam("outlaw_squad", "thordis",
                ("F2", "halvard"), ("F4", "thordis"), ("B1", "strix"), ("B3", "kal"), ("B5", "doc_nefer"));
            // Strix's Outlaw allies: Thordis, Kal, Doc Nefer = 3: +15 points on Crit 25
            Assert.AreEqual(40, BonusesOf(squad, "strix").Stat("crit_chance"));
            // Thordis starts with 3 stacks (Strix, Kal, Doc Nefer); Halvard is a Hero
            var fight = Fight.Create(Real(), squad, Real().Teams["enemy_crew"], 1);
            Assert.AreEqual(3, fight.Players.Single(f => f.Hero.Id == "thordis").Effects.Single(e => e.Kind == "momentum").Amount);
            // the crew's Thordis: Kal and Strix are her Outlaw allies, so 2
            Assert.AreEqual(2, fight.Enemies.Single(f => f.Hero.Id == "thordis").Effects.Single(e => e.Kind == "momentum").Amount);
        }
    }
}

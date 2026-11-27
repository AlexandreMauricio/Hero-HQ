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
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using static HeroHQ.Tests.TestFights;

namespace HeroHQ.Tests
{
    // P2a-06 (03 Architecture 7.7, reading R19; 02 GDD 17.5 and 17.10 item 1): SkillResolver.WillTouch says which
    // heroes a skill will touch for a chosen hero, so the aiming outlines come from the rules and can't disagree with
    // them. It asks Targeting.Targets for each piece, so these tests cover joining, order and repeats, plus one case per
    // target kind. Players are p0..p4 and enemies e0..e4, both standing on Q12's 3-2 (F1, F3, F5 · B2, B4; P2b-07).
    public class WillTouchTests
    {
        // ---- set-up helpers -----------------------------------------------------------------------------------

        /// <summary>A fight where p0's Special is made of the given pieces (JSON), so a test names the skill it needs.</summary>
        static Fight WithSpecial(string pieces, (string, int)[] enemies = null, string[] enemySquares = null) => NewFight(
            new[] { ("p0", 100), ("p1", 100), ("p2", 100), ("p3", 100), ("p4", 100) },
            enemies ?? new[] { ("e0", 100), ("e1", 100), ("e2", 100), ("e3", 100), ("e4", 100) },
            enemySquares: enemySquares,
            edit: (id, hero) => { if (id == "p0") hero["special"]["pieces"] = JArray.Parse(pieces); });

        static IReadOnlyList<Fighter> Touch(Fight fight, Fighter chosen = null) =>
            SkillResolver.WillTouch(fight, fight.Players[0], Button.Special, chosen);

        static string Ids(IEnumerable<Fighter> heroes) => string.Join(",", heroes.Select(f => f.Hero.Id));

        static string Effect(string target) => $"{{ 'do': 'effect', 'target': '{target}', 'effect': 'taunt', 'turns': 1 }}".Replace('\'', '"');
        static string Damage(string target) => $"{{ 'do': 'damage', 'target': '{target}', 'power': 100 }}".Replace('\'', '"');
        static string Pieces(params string[] pieces) => "[" + string.Join(",", pieces) + "]";

        static Fighter Knock(Fighter f)
        {
            f.KnockedOut = true;
            f.Health = 0;
            return f;
        }

        // ---- one case per target kind (02 GDD 7.2) ------------------------------------------------------------

        [Test]
        public void Enemy_IsTheChosenHeroOnly()
        {
            var fight = WithSpecial(Pieces(Damage("enemy")));
            Assert.AreEqual("e1", Ids(Touch(fight, fight.Enemies[1])));
        }

        // P2b-07 (02 GDD 2 Q7), changed on purpose: neighbours are every standing hero on a touching square, diagonals
        // included, so on the 3-2 the front heroes reach the back heroes behind them and no longer each other.
        [TestCase(1, "e1,e3,e4")]    // F3: B2 and B4 (F2, F4, B3 empty)
        [TestCase(0, "e0,e3")]       // F1: B2 (F2, B1 empty)
        [TestCase(2, "e2,e4")]       // F5: B4 (F4, B5 empty)
        [TestCase(3, "e0,e1,e3")]    // B2: F1 and F3, across the columns (B1, B3, F2 empty)
        public void EnemyAndNeighbours_IsTheChosenHeroAndTheOnesOnTouchingSquares(int chosen, string expected)
        {
            var fight = WithSpecial(Pieces(Damage("enemy_and_neighbours")));
            Assert.AreEqual(expected, Ids(Touch(fight, fight.Enemies[chosen])));
        }

        [TestCase(0, "e0")]
        [TestCase(2, "e2,e3")]
        public void EnemyAndNeighbours_NeverReachAcrossAGap(int chosen, string expected)
        {
            // P2b-07 (02 GDD 2 Q7: "an empty square passes nothing on"), changed on purpose from
            // EnemyAndNeighbours_ReachAcrossAGap: enemies on F1, F2, F3 · B4, B5; e1 on F2 has fallen, so F1 and F3 are no
            // longer neighbours (2a jumped the gap). F3 still reaches B4 diagonally.
            var fight = WithSpecial(Pieces(Damage("enemy_and_neighbours")), enemySquares: new[] { "F1", "F2", "F3", "B4", "B5" });
            Knock(fight.Enemies[1]);
            Assert.AreEqual(expected, Ids(Touch(fight, fight.Enemies[chosen])));
        }

        [Test]
        public void AllEnemies_IsEveryStandingEnemyInSlotOrder()
        {
            var fight = WithSpecial(Pieces(Damage("all_enemies")));
            Assert.AreEqual("e0,e1,e2,e3,e4", Ids(Touch(fight)));

            Knock(fight.Enemies[2]);
            Assert.AreEqual("e0,e1,e3,e4", Ids(Touch(fight)), "a fallen hero is not touched");
        }

        [Test]
        public void Self_IsTheActing_Hero()
        {
            var fight = WithSpecial(Pieces(Effect("self")));
            Assert.AreEqual("p0", Ids(Touch(fight)));
        }

        [TestCase(2, "p2")]
        [TestCase(0, "p0")]          // the actor may choose themselves (02 GDD 10.6 q. 9)
        public void Ally_IsTheChosenHeroOnly(int chosen, string expected)
        {
            var fight = WithSpecial(Pieces(Effect("ally")));
            Assert.AreEqual(expected, Ids(Touch(fight, fight.Players[chosen])));
        }

        [Test]
        public void AllAllies_IsTheWholeSideIncludingTheActor()
        {
            var fight = WithSpecial(Pieces(Effect("all_allies")));
            Assert.AreEqual("p0,p1,p2,p3,p4", Ids(Touch(fight)));
        }

        [Test]
        public void MostHurtAlly_IsTheLowestHealthPercent()
        {
            var fight = WithSpecial(Pieces(Effect("most_hurt_ally")));
            fight.Players[3].Health = 10;
            Assert.AreEqual("p3", Ids(Touch(fight)));
        }

        [Test]
        public void NextEnemy_IsTheFirstEnemyOnTheTurnBar()
        {
            var fight = WithSpecial(Pieces(Damage("next_enemy")),
                                    enemies: new[] { ("e0", 100), ("e1", 100), ("e2", 100), ("e3", 100), ("e4", 300) });
            Assert.AreEqual("e4", Ids(Touch(fight)));
            Assert.AreSame(fight.PredictTurns(1)[0].Who, Touch(fight).Single(), "the outline is the bar's first portrait");
        }

        // ---- joining the pieces -------------------------------------------------------------------------------

        [Test]
        public void SeveralPieces_AreJoined_ThePlayersSideFirstThenTheEnemyInSlotOrder()
        {
            // Overheat's shape: the chosen enemy and neighbours, then a buff on self. Written enemy-first, listed player-first.
            // P2b-07 (Q7), changed on purpose: e1 on F3 now reaches B2 and B4 (e3, e4), no longer F1 and F5 (was "p0,e0,e1,e2").
            var fight = WithSpecial(Pieces(Damage("enemy_and_neighbours"), Effect("self")));
            Assert.AreEqual("p0,e1,e3,e4", Ids(Touch(fight, fight.Enemies[1])));
        }

        [Test]
        public void AHeroTwoPiecesAimAt_IsListedOnce()
        {
            var fight = WithSpecial(Pieces(Damage("enemy"), Effect("enemy"), Effect("self"), Effect("all_allies")));
            Assert.AreEqual("p0,p1,p2,p3,p4,e1", Ids(Touch(fight, fight.Enemies[1])));
        }

        [Test]
        public void ForAnEnemyActing_TheOpponentsAreThePlayersAndTheListIsStillPlayersFirst()
        {
            // the test heroes' own skills: Special = chosen hero and neighbours, Ultimate = all opponents
            var fight = WithSpecial(Pieces(Damage("enemy")));
            var enemy = fight.Enemies[0];

            // P2b-07 (Q7), changed on purpose: p1 on F3 reaches B2 and B4 (p3, p4); was "p0,p1,p2"
            Assert.AreEqual("p1,p3,p4", Ids(SkillResolver.WillTouch(fight, enemy, Button.Special, fight.Players[1])));
            Assert.AreEqual("p0,p1,p2,p3,p4", Ids(SkillResolver.WillTouch(fight, enemy, Button.Ultimate, null)));
        }

        [Test]
        public void APiecesCondition_IsNotLookedAt_ItIsWhoTheSkillIsAimedAt()
        {
            // reading R19: e1 has no Defense Down, so the piece would skip them, but the outline still shows them
            var fight = WithSpecial(Pieces(
                "{ \"do\": \"damage\", \"target\": \"enemy\", \"power\": 100, \"if\": { \"test\": \"target_has_effect\", \"effect\": \"defense_down\" } }"));
            Assert.AreEqual("e1", Ids(Touch(fight, fight.Enemies[1])));
        }

        // ---- edges --------------------------------------------------------------------------------------------

        [Test]
        public void ASkillThatNeedsAChosenHero_AskedWithNobodyChosen_IsRefused()
        {
            var fight = WithSpecial(Pieces(Damage("enemy")));
            Assert.Throws<ArgumentException>(() => Touch(fight, null));
        }

        [Test]
        public void AChosenHeroWhoIsKnockedOut_IsNotTouched()
        {
            var fight = WithSpecial(Pieces(Damage("enemy")));
            Knock(fight.Enemies[1]);
            Assert.IsEmpty(Touch(fight, fight.Enemies[1]));
        }

        [Test]
        public void ItChangesNothing_NoRollNoHealthNoMeter()
        {
            var fight = WithSpecial(Pieces(Damage("enemy_and_neighbours"), Effect("self")));
            var all = fight.Players.Concat(fight.Enemies).ToList();
            string Snapshot() => string.Join("|", all.Select(f => $"{f.Health}/{f.Meter}/{f.Charge}/{f.Effects.Count()}/{f.Cooldown}"));
            var before = Snapshot();
            var untouched = WithSpecial(Pieces(Damage("enemy_and_neighbours"), Effect("self")));   // same seed, never asked

            Touch(fight, fight.Enemies[1]);

            Assert.AreEqual(before, Snapshot());
            // the generator was not used: the next rolls are the ones the fight that never asked gets
            for (var i = 0; i < 5; i++) Assert.AreEqual(untouched.Roll(50), fight.Roll(50), $"roll {i}");
        }

        // ---- the real heroes ----------------------------------------------------------------------------------

        [Test]
        public void EveryRealSkillOfEveryRealHero_HasAnOutlineAtTheStartOfTheFight()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            var data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
            var fight = Fight.Create(data, data.Teams["greek_strike"], data.Teams["enemy_crew"], seed: 1);

            foreach (var actor in fight.Players.Concat(fight.Enemies))
                foreach (var button in new[] { Button.Basic, Button.Special, Button.Ultimate })
                {
                    var option = SkillResolver.Option(fight, actor, button);
                    var chosen = option.NeedsChoice ? option.Choosable[0] : null;      // the first hero a tap may pick
                    var touched = SkillResolver.WillTouch(fight, actor, button, chosen);
                    var label = $"{actor.Hero.Id}'s {button}";

                    Assert.IsNotEmpty(touched, label);
                    Assert.IsTrue(touched.All(f => !f.KnockedOut), label);
                    Assert.AreEqual(touched.Count, touched.Distinct().Count(), $"{label} lists a hero twice");
                    CollectionAssert.AreEqual(touched.OrderBy(f => f.Side == Side.Player ? 0 : 1).ThenBy(f => f.Slot).ToList(), touched.ToList(), $"{label} is not in order");
                    if (chosen != null) CollectionAssert.Contains(touched, chosen, label);
                }
        }

        [Test]
        public void RealKalsUltimate_OutlinesAllFiveOfTheCrew()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            var data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
            var fight = Fight.Create(data, data.Teams["greek_strike"], data.Teams["enemy_crew"], seed: 1);
            var kal = fight.Players.Single(f => f.Hero.Id == "kal");

            Assert.AreEqual(5, SkillResolver.WillTouch(fight, kal, Button.Ultimate, null).Count);
        }
    }
}

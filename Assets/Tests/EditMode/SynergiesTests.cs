using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using NUnit.Framework;
using UnityEngine;

namespace HeroHQ.Tests
{
    // P2b-11b (03 Architecture 8.10; 02 GDD 17.2 *Team synergies*, OWNER grill Q4, Q6, Q12): the synergy rows, worked out from
    // TeamPicker.Bonuses (the fight's own Bonuses.Preview), and the heroes a tap on each row lights. Plain C#, no scene.
    public class SynergiesTests
    {
        static GameData real;
        static GameData Real()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            return real ?? (real = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"),
                                                 Read("tuning.json"), Read("teams.json"), Read("board.json")));
        }

        static TeamPicker Team(string id)
        {
            var team = Real().Teams[id];
            var p = new TeamPicker(Real());
            foreach (var pair in team.Placed) p.Drop(pair.Value, pair.Key);
            p.MakeLeader(team.Leader);
            return p;
        }

        [Test]
        public void NobodyPlaced_NoRows()
        {
            CollectionAssert.IsEmpty(Synergies.Of(new TeamPicker(Real()), Real()));
        }

        [Test]
        public void TheBonusNumber_IsTheActiveRowsThatGiveThatHeroSomething_UnderAllEightLeaders()   // 02 GDD 17.16
        {
            foreach (var team in Real().Teams.Values)
                foreach (var leader in Real().Heroes.Keys)
                {
                    var p = new TeamPicker(Real());
                    foreach (var pair in team.Placed) p.Drop(pair.Value, pair.Key);
                    if (!p.IsPlaced(leader)) p.Drop(leader, team.Placed.Keys.First());
                    p.MakeLeader(leader);
                    var rows = Synergies.Of(p, Real()).Where(r => r.State == SynergyState.Active).ToList();
                    foreach (var b in p.Bonuses)
                    {
                        // The leader's row lights the leader too, so ask the list itself whether they get anything.
                        var led = rows.Any(r => r.Title.StartsWith("Leader ·") && r.Heroes.Contains(b.Hero.Id))
                                  && (b.Lines.Any(l => l.On && l.Source == BonusSource.Leader) || b.Triggers.Any(t => t.Source == BonusSource.Leader));
                        var own = rows.Count(r => !r.Title.StartsWith("Leader ·") && (r.Title == b.Hero.ShortName || r.Title.EndsWith("· " + b.Hero.ShortName)));
                        Assert.AreEqual((led ? 1 : 0) + own, b.Badge, $"{team.Id} led by {leader}: {b.Hero.Id}");
                    }
                }
        }

        [Test]
        public void HalvardAlone_SaysOne_AsHisOneRow()   // 17.16: Health and Armor, one row
        {
            var p = new TeamPicker(Real());
            p.Drop("halvard", "F2");
            Assert.AreEqual(1, Synergies.Of(p, Real()).Count(r => r.State == SynergyState.Active));
            Assert.AreEqual(1, p.Bonuses.Single().Badge);
        }

        [Test]
        public void TheGreekStrike_Is17Point2sWorkedExample()
        {
            // Halvard F2, Hori F4, Skipjack B1, Strix B3, Kal B5; leader Skipjack.
            // Kits grill round 4 Q1 (OWNER 2026-11-27): Hori's Dodge per Hero ally and Strix's Crit per Outlaw ally are ON here; 02 GDD 17.2's example predates them: two more rows, Hero · Hori and Outlaw · Strix, in square order
            var rows = Synergies.Of(Team("greek_strike"), Real());
            Assert.AreEqual(5, rows.Count, "leader, Hero · Hori, Greek · Skipjack, Outlaw · Strix, Tech · Kal; Strix's first attack, Halvard's Barrier and the triggers are no rows");

            Assert.AreEqual("Leader · Skipjack", rows[0].Title);
            Assert.AreEqual(TeamSelectView.LeaderPanelSentence(Real().Heroes["skipjack"]), rows[0].Words);   // the leader panel's short sentence (team select fixes stills)
            Assert.AreEqual(SynergyState.Active, rows[0].State);
            Assert.IsNull(rows[0].Tag);
            CollectionAssert.AreEqual(new[] { "skipjack", "strix", "kal" }, rows[0].Heroes, "the leader and the three Greeks it gives half a meter");

            Assert.AreEqual("Hero · Hori", rows[1].Title);
            Assert.AreEqual(SynergyState.Active, rows[1].State);
            Assert.AreEqual("Dodge Chance +10 % for 2 other Hero allies", rows[1].Words);
            CollectionAssert.AreEqual(new[] { "halvard", "hori", "skipjack" }, rows[1].Heroes);

            Assert.AreEqual("Greek · Skipjack", rows[2].Title);
            Assert.AreEqual("greek", rows[2].Tag);
            Assert.AreEqual(SynergyState.Active, rows[2].State);
            Assert.AreEqual("Dodge Chance +10 % for 2 other Greek allies", rows[2].Words);
            CollectionAssert.AreEqual(new[] { "skipjack", "strix", "kal" }, rows[2].Heroes);

            Assert.AreEqual("Outlaw · Strix", rows[3].Title);
            Assert.AreEqual(SynergyState.Active, rows[3].State);
            Assert.AreEqual("Crit Chance +5 % for 1 other Outlaw ally", rows[3].Words);
            CollectionAssert.AreEqual(new[] { "strix", "kal" }, rows[3].Heroes);

            Assert.AreEqual("Tech · Kal", rows[4].Title);
            Assert.AreEqual(SynergyState.Inactive, rows[4].State);
            Assert.AreEqual("Damage +20 % per Tech ally · none yet", rows[4].Words);
            CollectionAssert.AreEqual(new[] { "kal" }, rows[4].Heroes, "nobody else counts yet");
        }

        [Test]
        public void ThordisOnHalvardsSquare_TurnsKalsRowActive_AndLightsThordisToo()
        {
            var p = Team("greek_strike");
            p.Drop("thordis", "F2");
            var kal = Synergies.Of(p, Real()).Single(r => r.Title.StartsWith("Tech"));
            Assert.AreEqual(SynergyState.Active, kal.State);
            Assert.AreEqual("Damage +20 % for 1 other Tech ally", kal.Words);
            CollectionAssert.AreEqual(new[] { "thordis", "kal" }, kal.Heroes, "square order: F2, then B5");
        }

        [Test]
        public void EveryCountedRow_AgreesWithTheBonusLineItCameFrom()
        {
            foreach (var id in new[] { "greek_strike", "hero_squad", "outlaw_burn" })
            {
                var p = Team(id);
                var rows = Synergies.Of(p, Real());
                var counted = p.Bonuses.SelectMany(b => b.Lines.Where(l => l.Source == BonusSource.Passive && !l.AtTheMoment)).ToList();
                var countRows = rows.Where(r => r.Tag != null).ToList();
                Assert.AreEqual(counted.Count, countRows.Count, id);
                for (int i = 0; i < counted.Count; i++)
                {
                    Assert.AreEqual(counted[i].On ? SynergyState.Active : SynergyState.Inactive, countRows[i].State, id);
                    Assert.AreEqual(counted[i].Allies + 1, countRows[i].Heroes.Count, id + ": the hero and each ally the count counted");
                }
                var leaderGives = p.Bonuses.Any(b => b.Lines.Any(l => l.Source == BonusSource.Leader && l.On) || b.Triggers.Any(t => t.Source == BonusSource.Leader));
                Assert.AreEqual(leaderGives ? SynergyState.Active : SynergyState.Inactive, rows[0].State, id);
            }
        }

        [Test]
        public void IbisOnTheTeam_HasAWardRow_WithNoTag_LightingHerAndTheNamedAlly()
        {
            var p = Team("hero_squad");     // Ibis on B3; the first other ally in square order is Halvard on F2
            var ward = Synergies.Of(p, Real()).Single(r => r.Title == "Ibis");
            Assert.AreEqual(SynergyState.None, ward.State);
            StringAssert.Contains("Halvard", ward.Words);
            CollectionAssert.AreEqual(new[] { "halvard", "ibis" }, ward.Heroes);
        }

        [Test]
        public void ANewLeader_ChangesTheLeaderRow()
        {
            var p = Team("greek_strike");
            p.MakeLeader("halvard");
            var rows = Synergies.Of(p, Real());
            Assert.AreEqual("Leader · Halvard", rows[0].Title);
            CollectionAssert.AreEqual(new[] { "halvard", "hori", "skipjack" }, rows[0].Heroes, "Halvard's leader skill is for Hero allies");
        }
    }
}

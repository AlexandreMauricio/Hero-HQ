using System.IO;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using NUnit.Framework;

namespace HeroHQ.Tests.EditMode
{
    // The shot tool's debug start (DebugStart.cs): each state has a seed that really shows it, played as the screen plays it.
    public class DebugStartTests
    {
        static GameData Data()
        {
            string Read(string f) => File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "Data", f));
            return GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
        }

        [TestCase("miss", DebugStart.State.Miss)]
        [TestCase(" Result ", DebugStart.State.Result)]
        [TestCase("defeat", DebugStart.State.Defeat)]
        public void ReadsTheWord(string word, DebugStart.State state) => Assert.AreEqual(state, DebugStart.Parse(word));

        [TestCase(null)]
        [TestCase("")]
        [TestCase("win")]
        [TestCase("7")]
        public void AnythingElseIsANormalStart(string word) => Assert.IsNull(DebugStart.Parse(word));

        [Test]
        public void Waiting_AsUltimate_WithEverySpecialOfYoursCoolingOneTurn()
        {
            Assert.AreEqual(DebugStart.State.Waiting, DebugStart.Parse("waiting"));
            var data = Data();
            var fight = Fight.Create(data, data.Teams[DebugStart.Team], BattleScreen.CrewFor(data, 1), 1);
            DebugStart.Prepare(fight, DebugStart.State.Waiting);
            foreach (var h in fight.Players) { Assert.AreEqual(100, h.Charge); Assert.AreEqual(1, h.Cooldown); }
            Assert.IsFalse(DebugStart.PlaysYourSide(DebugStart.State.Waiting));
        }

        [Test]
        public void UltimateFillsEveryChargeOfYours()
        {
            var data = Data();
            var fight = Fight.Create(data, data.Teams[DebugStart.Team], BattleScreen.CrewFor(data, 1), 1);
            DebugStart.Prepare(fight, DebugStart.State.Ultimate);
            Assert.That(fight.Players.All(h => h.Charge >= 100));
            Assert.IsFalse(DebugStart.PlaysYourSide(DebugStart.State.Ultimate));
        }

        [TestCase("thordis")]
        [TestCase("strix")]
        [TestCase("ibis")]
        public void UltimateWithAHero_PutsThemInYourTeam_AndTheyActFirst(string id)
        {
            var data = Data();
            Assert.AreEqual(DebugStart.State.Ultimate, DebugStart.Parse("ultimate:" + id));
            var fight = Fight.Create(data, DebugStart.TeamFor(data), BattleScreen.CrewFor(data, 1), 1);
            DebugStart.Prepare(fight, DebugStart.State.Ultimate);
            fight.AdvanceToChoice();
            Assert.AreEqual(id, fight.Acting.Hero.Id);
            Assert.AreEqual(Side.Player, fight.Acting.Side);
            DebugStart.Parse("ultimate");
            Assert.IsNull(DebugStart.Hero);
        }

        [Test]
        public void Charging_PutsEveryHeroAtTheNumber_WithOrWithoutAHero()
        {
            var data = Data();
            Assert.AreEqual(DebugStart.State.Charging, DebugStart.Parse("charging:95:strix"));
            Assert.AreEqual("strix", DebugStart.Hero);
            var fight = Fight.Create(data, DebugStart.TeamFor(data), BattleScreen.CrewFor(data, 1), 1);
            DebugStart.Prepare(fight, DebugStart.State.Charging);
            Assert.That(fight.Players.Concat(fight.Enemies).All(h => h.Charge == 95));
            fight.AdvanceToChoice();
            Assert.AreEqual("strix", fight.Acting.Hero.Id);
            Assert.AreEqual(DebugStart.State.Charging, DebugStart.Parse("charging:62"));
            Assert.AreEqual(62, DebugStart.Number);
            Assert.IsNull(DebugStart.Hero);
            DebugStart.Parse("ultimate");
            Assert.AreEqual(100, DebugStart.Number);
        }

        [Test]
        public void OnlyTheFloatsFreeze()
        {
            Assert.Greater(DebugStart.FreezeAfter(DebugStart.State.Miss), 0);
            Assert.Greater(DebugStart.FreezeAfter(DebugStart.State.Barrier), 0);
            Assert.Less(DebugStart.FreezeAfter(DebugStart.State.Result), 0, "the result panel waits by itself");
        }

        [Test]
        public void Shielded_HalvardIsHurtBehindABarrier_AndDocNefersUltimateIsReady()
        {
            var data = Data();
            var fight = Fight.Create(data, data.Teams[DebugStart.Team], BattleScreen.CrewFor(data, 1), 1);
            DebugStart.Prepare(fight, DebugStart.State.Shielded);
            fight.AdvanceToChoice();
            Assert.AreEqual("doc_nefer", fight.Acting.Hero.Id);
            Assert.AreEqual(100, fight.Acting.Charge);
            Assert.IsFalse(DebugStart.PlaysYourSide(DebugStart.State.Shielded), "you tap it");
            var halvard = fight.Players.Single(h => h.Hero.Id == "halvard");
            Assert.AreEqual(0.45f, (float)halvard.Health / halvard.MaxHealth, 0.01f);
            Assert.AreEqual(0.3f, (float)halvard.Effects.Single(e => e.Kind == "barrier").Amount / halvard.MaxHealth, 0.01f);
        }

        [TestCase(DebugStart.State.Miss)]
        [TestCase(DebugStart.State.Barrier)]
        [TestCase(DebugStart.State.Result)]
        [TestCase(DebugStart.State.Windup)]
        [TestCase(DebugStart.State.Lunge)]
        [TestCase(DebugStart.State.Hit)]
        [TestCase(DebugStart.State.Knockout)]
        [TestCase(DebugStart.State.Broken)]
        public void TheSeedShowsTheState(DebugStart.State state)
        {
            var data = Data();
            var seed = DebugStart.SeedFor(data, state);
            var fight = Fight.Create(data, data.Teams[DebugStart.Team], BattleScreen.CrewFor(data, seed), seed);
            DebugStart.Prepare(fight, state);
            var reached = DebugStart.Reached(state, fight.StartEvents);
            while (!reached && fight.Outcome == Outcome.Going)
            {
                fight.AdvanceToChoice();
                if (fight.Acting == null) break;
                reached = DebugStart.Reached(state, fight.Act(EnemyAI.Choose(fight)));
            }
            Assert.IsTrue(reached, $"seed {seed}");
        }
    }
}

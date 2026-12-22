using System.IO;
using System.Linq;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using NUnit.Framework;
using UnityEngine;

namespace HeroHQ.Tests
{
    // Search and tags on team select (01 Vision, How search and tags work, OWNER 2026-12-22), on the real data.
    public class RosterFilterTests
    {
        GameData data;
        RosterFilter filter;

        [SetUp]
        public void Fresh()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", file));
            data = GameData.Load(Read("heroes.json"), Read("classes.json"), Read("traits.json"), Read("tuning.json"), Read("teams.json"), Read("board.json"));
            filter = new RosterFilter(data);
        }

        string Shown => string.Join(" ", data.Heroes.Values.Where(filter.Shows).Select(h => h.Id));
        void Choose(params string[] names) { foreach (var name in names) filter.Toggle(filter.Groups.SelectMany(g => g).Single(t => t.Name == name)); }

        [Test]
        public void TheGroups_AreClassThenEveryKindOfTrait_WithEveryTag()
        {
            CollectionAssert.AreEqual(new[] { "class", "side", "pantheon", "origin" }, filter.Groups.Select(g => g[0].Kind));
            Assert.AreEqual(data.Classes.Count + data.Traits.Count, filter.Groups.Sum(g => g.Count));
        }

        [TestCase("", "skipjack strix kal halvard thordis ibis hori doc_nefer")]
        [TestCase("nor", "halvard thordis")]
        [TestCase("NOR ", "halvard thordis")]
        [TestCase("nefer", "doc_nefer")]
        [TestCase("doc n", "doc_nefer")]
        [TestCase("talos", "kal")]
        [TestCase("hunt", "skipjack strix")]
        [TestCase("rix", "")]
        [TestCase("zeus", "")]
        public void TheSearch_FindsNamesClassesAndTags_ByTheStartOfAWord(string typed, string heroes)
        {
            filter.Query = typed;
            Assert.AreEqual(heroes, Shown);
        }

        [Test]
        public void TheSearch_OffersTheTagsItCouldMean_ButNotAChosenOne()
        {
            filter.Query = "nor";
            CollectionAssert.AreEqual(new[] { "Norse" }, filter.Suggestions.Select(t => t.Name));
            Choose("Norse");
            CollectionAssert.IsEmpty(filter.Suggestions);
            filter.Query = "";
            CollectionAssert.IsEmpty(filter.Suggestions);
        }

        // The rule as the owner approved it: the same kind, either one; different kinds narrow.
        [Test]
        public void TwoTagsOfAKind_ShowEither_DifferentKindsNarrow()
        {
            Choose("Greek", "Norse");
            Assert.AreEqual("skipjack strix kal halvard thordis", Shown);
            Choose("Outlaw");
            Assert.AreEqual("strix kal thordis", Shown, "Outlaws who are Greek or Norse");
            Choose("Tech");
            Assert.AreEqual("kal", Shown.Split(' ')[0]);
            Choose("Outlaw", "Tech");
            Assert.AreEqual("skipjack strix kal halvard thordis", Shown, "taken away again");
            filter.ClearTags();
            Choose("Hunter", "Mender");
            Assert.AreEqual("skipjack strix doc_nefer", Shown, "a class is a kind too");
            filter.Query = "str";
            Assert.AreEqual("strix", Shown, "the search narrows the tags");
        }

        [Test]
        public void EveryTag_ShowsExactlyTheHeroesWhoHaveIt()
        {
            foreach (var tag in filter.Groups.SelectMany(g => g))
            {
                filter.ClearTags();
                filter.Toggle(tag);
                CollectionAssert.AreEqual(data.Heroes.Values.Where(h => h.Class == tag.Id || h.Traits.Contains(tag.Id)).Select(h => h.Id), data.Heroes.Values.Where(filter.Shows).Select(h => h.Id), tag.Name);
            }
        }
    }
}

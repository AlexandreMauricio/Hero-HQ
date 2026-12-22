using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules.Data;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Which heroes team select's roster shows (01 Vision <i>How search and tags work</i>, OWNER 2026-12-22). The search finds
    /// hero names, classes and tags by the start of a word. Chosen tags of the same kind (Class, Side, Pantheon, Origin) show
    /// heroes with either one; tags of different kinds narrow the list. The groups come from the data, so a new tag, or a new
    /// kind of tag, is a line in traits.json.
    /// </summary>
    public sealed class RosterFilter
    {
        /// <summary>A class or a trait, as something to filter by.</summary>
        public sealed class Tag
        {
            public string Id, Name;
            /// <summary>"class", or the trait's kind.</summary>
            public string Kind;
        }

        readonly GameData data;
        readonly List<Tag> chosen = new List<Tag>();

        public RosterFilter(GameData data)
        {
            this.data = data;
            Groups = data.Classes.Values.Select(c => new Tag { Id = c.Id, Name = c.Name, Kind = ClassKind })
                .Concat(data.Traits.Values.Select(t => new Tag { Id = t.Id, Name = t.Name, Kind = t.Kind }))
                .GroupBy(t => t.Kind).Select(g => (IReadOnlyList<Tag>)g.ToList()).ToList();
        }

        public const string ClassKind = "class";

        /// <summary>Every tag, by kind: the classes, then the traits' kinds in the order of traits.json.</summary>
        public IReadOnlyList<IReadOnlyList<Tag>> Groups { get; }
        /// <summary>The chosen tags, in the order they were chosen.</summary>
        public IReadOnlyList<Tag> Chosen => chosen;
        /// <summary>What is typed in the search box.</summary>
        public string Query { get; set; } = "";

        public void Toggle(Tag tag)
        {
            if (!chosen.Remove(tag)) chosen.Add(tag);
        }

        public void ClearTags() => chosen.Clear();

        /// <summary>The tags what is typed could mean, not chosen yet: "nor" offers Norse.</summary>
        public IEnumerable<Tag> Suggestions => Typed == "" ? Enumerable.Empty<Tag>() : Groups.SelectMany(g => g).Where(t => Finds(t.Name) && !chosen.Contains(t));

        public bool Shows(HeroDef hero) =>
            chosen.GroupBy(t => t.Kind).All(kind => kind.Any(t => Has(hero, t)))
            && (Typed == "" || Finds(hero.Name) || Finds(hero.ShortName) || Groups.SelectMany(g => g).Any(t => Has(hero, t) && Finds(t.Name)));

        static bool Has(HeroDef hero, Tag tag) => tag.Kind == ClassKind ? hero.Class == tag.Id : hero.Traits.Contains(tag.Id);

        string Typed => (Query ?? "").Trim();

        // The start of any word of the name.
        bool Finds(string name) => (" " + name).IndexOf(" " + Typed, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

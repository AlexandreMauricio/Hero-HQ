using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;

namespace HeroHQ.Screens
{
    /// <summary>ACTIVE (green), INACTIVE (grey), or no tag at all (Ibis's Ward row).</summary>
    public enum SynergyState
    {
        Active,
        Inactive,
        None,
    }

    /// <summary>One row of team select's <i>Team synergies</i> (02 GDD 17.2, OWNER grill Q4, Q6, Q12).</summary>
    public sealed class SynergyRow
    {
        /// <summary>The trait or class id the row is about (its symbol), or null for the leader row and the Ward row.</summary>
        public string Tag;
        /// <summary>"Leader · Skipjack", "Greek · Skipjack", "Ibis".</summary>
        public string Title;
        /// <summary>The effect line under the title: what the bonus gives, or what is missing.</summary>
        public string Words;
        public SynergyState State;
        /// <summary>The heroes a tap on the row lights: the one who gives it and each hero who counts toward it, in square order.</summary>
        public IReadOnlyList<string> Heroes;
    }

    /// <summary>
    /// Team select's synergy rows (02 GDD 17.2; 03 Architecture 8.10 P2b-11b), worked out from <see cref="TeamPicker.Bonuses"/>:
    /// the same <see cref="Bonuses.Preview"/> the fight builds its fighters from, so a row can't say what the fight won't do.
    /// Plain C#, no Unity, so every row is tested without the editor.
    ///
    /// Rows, in square order: the leader's row first (while anyone is placed); then one row for each counted passive (a trait
    /// or class count, fixed at fight start); then a row for a passive trigger that names an ally at fight start (Ibis's Ward,
    /// 17.2's PROPOSAL row). Passives that wait for a moment (Strix's first attack, Halvard's Taunt…) are not rows: the hero
    /// card shows them.
    ///
    /// <b>Who a row lights</b> needs no new field in <see cref="HeroBonuses"/> (the Lead's decision, 8.10): a counted passive
    /// lights its hero and every other placed hero for whom <see cref="Bonuses.Has"/>, the very test the count uses, is true;
    /// the leader row lights the leader and every hero who gets a leader line ON or a leader trigger; the Ward row lights its
    /// hero and the ally <see cref="TriggerLine.Named"/>.
    /// </summary>
    public static class Synergies
    {
        /// <summary>B61: what an inactive per-ally row ends with.</summary>
        public const string NoneYet = " · none yet";

        public static IReadOnlyList<SynergyRow> Of(TeamPicker picker, GameData data)
        {
            var rows = new List<SynergyRow>();
            var bonuses = picker.Bonuses;
            if (bonuses.Count == 0) return rows;
            var placed = bonuses.Select(b => b.Hero).ToList();   // square order

            // The leader's own row.
            var leader = data.Heroes[picker.Leader];
            var gets = bonuses.Where(b => b.FromLeader).Select(b => b.Hero.Id).ToList();
            rows.Add(new SynergyRow
            {
                Title = $"Leader · {leader.ShortName}",
                Words = TeamSelectView.LeaderPanelSentence(leader),   // the leader panel's sentence (the passed stills: one wording, the short one)
                State = gets.Count > 0 ? SynergyState.Active : SynergyState.Inactive,
                Heroes = placed.Where(h => h.Id == leader.Id || gets.Contains(h.Id)).Select(h => h.Id).ToList(),
            });

            foreach (var b in bonuses)
            {
                foreach (var line in b.Lines.Where(l => l.Source == BonusSource.Passive && !l.AtTheMoment))
                    rows.Add(Passive(b.Hero, line, placed, data));
                foreach (var trigger in b.Triggers.Where(t => t.Source == BonusSource.Passive && t.Named != null))
                    rows.Add(new SynergyRow
                    {
                        Title = b.Hero.ShortName,
                        Words = Starting(trigger, b.Hero),
                        State = SynergyState.None,
                        Heroes = placed.Where(h => h.Id == b.Hero.Id || h.Id == trigger.Named.Id).Select(h => h.Id).ToList(),
                    });
            }
            return rows;
        }

        // The same effect on the hero and the named ally as the fight starts (Ibis's Ward), in two short lines (PROPOSAL, card
        // 137): "2-turn Ward on Ibis and Hori at the start". Anything else in the character sheet's words.
        static string Starting(TriggerLine line, HeroDef hero)
        {
            var pieces = line.Trigger.Pieces;
            var first = pieces[0];
            return line.When == "fight_start" && pieces.Count == 2 && pieces.All(p => p.Do == "effect" && p.Effect == first.Effect && p.Turns == first.Turns)
                ? $"{first.Turns}-turn {SkillText.EffectName(first)} on {hero.ShortName} and {line.Named.ShortName} at the start"
                : SkillText.LineText(line, hero.Name);
        }

        // A counted passive: "Greek · Skipjack", "Dodge Chance +10 % for 2 other Greek allies" (ON) or
        // "Damage +20 % per Tech ally · none yet" (OFF, B61).
        static SynergyRow Passive(HeroDef hero, BonusLine line, IReadOnlyList<HeroDef> placed, GameData data)
        {
            var condition = line.Bonus.If;
            var stat = SkillText.Words(line.Stat);
            var written = Num(line.Bonus.Percent);
            if (condition == null)
                return new SynergyRow
                {
                    Title = hero.ShortName, Words = $"{stat} +{written} %", State = SynergyState.Active, Heroes = new[] { hero.Id },
                };

            var tag = condition.Trait ?? condition.Class;
            var tagName = condition.Trait != null ? data.Traits[tag].Name : data.Classes[tag].Name;
            var allies = $"{line.Allies} other {tagName} {(line.Allies == 1 ? "ally" : "allies")}";
            string words;
            if (condition.Test == "per_ally_with")
                words = line.On ? $"{stat} +{Num(line.Percent)} % for {allies}" : $"{stat} +{written} % per {tagName} ally{NoneYet}";   // B61
            else
                words = $"{stat} +{written} % with {condition.Count} or more other {tagName} allies: {allies}";

            return new SynergyRow
            {
                Tag = tag,
                Title = $"{tagName} · {hero.ShortName}",
                Words = words,
                State = line.On ? SynergyState.Active : SynergyState.Inactive,
                Heroes = placed.Where(h => h.Id == hero.Id || Bonuses.Has(h, condition.Trait, condition.Class)).Select(h => h.Id).ToList(),
            };
        }

        static string Num(double? n) => (n ?? 0).ToString("0.##", CultureInfo.InvariantCulture);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules.Data;

namespace HeroHQ.Rules
{
    /// <summary>Where a bonus comes from: the named leader's leader skill, or the hero's own passive (02 GDD 8).</summary>
    public enum BonusSource
    {
        Leader,
        Passive,
    }

    /// <summary>
    /// One bonus a hero receives (02 GDD 8, 03 Architecture 4.6): one line of team select's list (02 GDD 17.2).
    /// A <b>fixed</b> line (no condition, or a trait or class count) is ON or OFF for the whole fight;
    /// a line <see cref="AtTheMoment"/> waits for the moment a skill touches a target, so it has no ON or OFF.
    /// </summary>
    public class BonusLine
    {
        internal BonusLine(BonusSource source, HeroDef from, BonusDef bonus, bool atTheMoment, bool on, int allies, double percent)
        {
            Source = source;
            From = from;
            Bonus = bonus;
            AtTheMoment = atTheMoment;
            On = on;
            Allies = allies;
            Percent = percent;
        }

        public BonusSource Source { get; }

        /// <summary>The hero whose leader skill or passive it is.</summary>
        public HeroDef From { get; }

        /// <summary>The bonus as written in the data: stat, percent, who, if.</summary>
        public BonusDef Bonus { get; }

        public string Stat => Bonus.Stat;

        /// <summary>The condition depends on the moment a skill is used (Strix's first attack…): checked then, by SkillResolver (P1-13).</summary>
        public bool AtTheMoment { get; }

        /// <summary>A fixed line that counts for the whole fight. Always false on a line at the moment.</summary>
        public bool On { get; }

        /// <summary>For a count condition, how many of the hero's other four allies have the trait or class (the "have" of 17.10); else 0.</summary>
        public int Allies { get; }

        /// <summary>What the line adds: the written percent, times <see cref="Allies"/> for "for each ally with", 0 when OFF.
        /// On a line at the moment, the written percent.</summary>
        public double Percent { get; }
    }

    /// <summary>
    /// One trigger a hero has in a given team (02 GDD 8, 17.2): the named leader's trigger that names this hero (it runs as
    /// the hero's own) or a trigger of the hero's own passive. A line of team select's list with no ON or OFF: it fires during
    /// the fight (P2b-10, 03 Architecture 8.3 C2).
    /// </summary>
    public class TriggerLine
    {
        internal TriggerLine(BonusSource source, HeroDef from, TriggerDef trigger, HeroDef named)
        {
            Source = source;
            From = from;
            Trigger = trigger;
            Named = named;
        }

        public BonusSource Source { get; }

        /// <summary>The hero whose leader skill or passive it is.</summary>
        public HeroDef From { get; }

        /// <summary>The trigger as written in the data: the moment and its pieces.</summary>
        public TriggerDef Trigger { get; }

        public string When => Trigger.When;

        /// <summary>
        /// The ally a "most hurt ally" piece lands on, when that is already known: at fight start nobody is hurt, so it is the
        /// first of the hero's other four allies in square order (02 GDD 10.4, 10.6 q. 5; Ibis's Ward). Null for every other trigger.
        /// </summary>
        public HeroDef Named { get; }
    }

    /// <summary>
    /// One hero's bonuses for a given team and leader, and the final stats they give (02 GDD 8, 10.2, 10.6 q. 1–2).
    /// <see cref="Fight.Create"/> builds every fighter from this, so team select shows exactly what the fight uses.
    /// </summary>
    public class HeroBonuses
    {
        internal HeroBonuses(HeroDef hero, int slot, IReadOnlyList<BonusLine> lines, IReadOnlyList<TriggerLine> triggers)
        {
            Hero = hero;
            Slot = slot;
            Lines = lines;
            Triggers = triggers;
        }

        public HeroDef Hero { get; }
        public int Slot { get; }

        /// <summary>The leader's lines first, then the passive's, each in the order written.</summary>
        public IReadOnlyList<BonusLine> Lines { get; }

        /// <summary>The leader's triggers that name this hero, then the passive's own, each in the order written (P2b-10).</summary>
        public IReadOnlyList<TriggerLine> Triggers { get; }

        /// <summary>
        /// The number badge of team select (02 GDD 17.2, 17.16: it counts Team Synergies rows): how many ACTIVE rows give this
        /// hero something. The leader's row counts once, however many parts it has (a stat bonus that is ON, or a trigger); then
        /// each counted passive that is ON. A passive that waits for a moment, or a trigger of the hero's own passive, never counts.
        /// </summary>
        public int Badge => (FromLeader ? 1 : 0) + Lines.Count(l => l.On && l.Source == BonusSource.Passive);

        /// <summary>The leader's skill gives this hero something.</summary>
        public bool FromLeader => Lines.Any(l => l.On && l.Source == BonusSource.Leader) || Triggers.Any(t => t.Source == BonusSource.Leader);

        /// <summary>The sum of the fixed lines that are ON for one stat (bonuses add, 02 GDD 8).</summary>
        public double Total(string stat) => Lines.Where(l => l.On && l.Stat == stat).Sum(l => l.Percent);

        /// <summary>
        /// A final stat, a whole number, rounded once with halves up (10.6 q. 2). Health, Armor and Speed grow by
        /// a % of the stat; Accuracy, Dodge Chance and Crit Chance add points (10.2). Damage is not changed here:
        /// its bonus stays a % that the damage formula adds to Offense Up (<see cref="DamageBonus"/>).
        /// </summary>
        public int Stat(string stat)
        {
            var value = Hero.Stats[stat];
            switch (stat)
            {
                case "health":
                case "armor":
                case "speed":
                    value *= 1 + Total(stat) / 100;
                    break;
                case "accuracy":
                case "dodge_chance":
                case "crit_chance":
                    value += Total(stat);
                    break;
            }
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        /// <summary>The fixed % added to every damage the hero deals (02 GDD 6: added with Offense Up, applied once).</summary>
        public double DamageBonus => Total("damage");

        /// <summary>The fixed % added to every heal the hero gives (02 GDD 6, 10.2).</summary>
        public double HealingBonus => Total("healing");

        /// <summary>The fixed % added to the size of every Barrier the hero gives (P3-04), like <see cref="HealingBonus"/>.</summary>
        public double BarrierBonus => Total("barrier");
    }

    /// <summary>
    /// Leader and passive bonuses (02 GDD 8; 03 Architecture 4.6), fixed part. Only the named leader's leader
    /// skill counts; trait and class counts are taken once, here, so nothing switches off after a knockout and a
    /// fallen leader's bonuses stay. Bonuses that depend on the moment are listed here and kept on the fighter;
    /// SkillResolver applies them when a skill touches a target (P1-13).
    /// </summary>
    public static class Bonuses
    {
        /// <summary>
        /// The team-select preview (02 GDD 8, 17.2): for five hero ids in slot order and the named leader, each
        /// hero's bonus lines and final stats, in slot order. <see cref="Fight.Create"/> calls this same function.
        /// </summary>
        public static IReadOnlyList<HeroBonuses> Preview(GameData data, IReadOnlyList<string> slots, string leader)
        {
            var heroes = slots.Select(id => data.Heroes[id]).ToList();
            var leaderSkill = data.Heroes[leader];
            return heroes.Select((hero, slot) =>
            {
                var others = heroes.Where((_, i) => i != slot).ToList();   // the other four (02 GDD 7.3)
                var lines = new List<BonusLine>();
                foreach (var bonus in leaderSkill.Leader.Bonuses ?? new BonusDef[0])
                    if (Matches(hero, bonus.Who))
                        lines.Add(Line(BonusSource.Leader, leaderSkill, bonus, others));
                foreach (var bonus in hero.Passive.Bonuses ?? new BonusDef[0])
                    lines.Add(Line(BonusSource.Passive, hero, bonus, others));
                var triggers = new List<TriggerLine>();
                foreach (var trigger in leaderSkill.Leader.Triggers ?? new TriggerDef[0])
                    if (Matches(hero, trigger.Who))
                        triggers.Add(new TriggerLine(BonusSource.Leader, leaderSkill, trigger, Named(trigger, others)));
                foreach (var trigger in hero.Passive.Triggers ?? new TriggerDef[0])
                    triggers.Add(new TriggerLine(BonusSource.Passive, hero, trigger, Named(trigger, others)));
                return new HeroBonuses(hero, slot, lines, triggers);
            }).ToList();
        }

        /// <summary>
        /// Who a "most hurt ally" piece names at fight start (02 GDD 10.6 q. 5): nobody is hurt, so the first of the other four
        /// in square order, as <c>Targeting</c> picks it (a tie goes to the lowest slot, the owner left out inside a trigger).
        /// </summary>
        static HeroDef Named(TriggerDef trigger, IReadOnlyList<HeroDef> others) =>
            trigger.When == "fight_start" && trigger.Pieces.Any(p => p.Target == "most_hurt_ally") ? others.FirstOrDefault() : null;

        /// <summary>
        /// One bonus for one hero. A count condition is counted among the RECEIVING hero's other four allies
        /// (a leader's bonus works as that ally's own, like its triggers, 03 Architecture 3.2).
        /// </summary>
        static BonusLine Line(BonusSource source, HeroDef from, BonusDef bonus, IReadOnlyList<HeroDef> others)
        {
            var percent = bonus.Percent.Value;
            var condition = bonus.If;
            if (condition == null) return new BonusLine(source, from, bonus, false, true, 0, percent);

            var allies = others.Count(h => Has(h, condition.Trait, condition.Class));
            switch (condition.Test)
            {
                case "allies_with":
                    var on = allies >= condition.Count;
                    return new BonusLine(source, from, bonus, false, on, allies, on ? percent : 0);
                case "per_ally_with":
                    return new BonusLine(source, from, bonus, false, allies > 0, allies, percent * allies);
                default:
                    return new BonusLine(source, from, bonus, true, false, 0, percent);
            }
        }

        /// <summary>
        /// The triggers one hero has for one moment (02 GDD 8): the named leader's whose <c>who</c> names the hero,
        /// which run as that hero's own (03 Architecture 3.2), then the hero's own passive's, each in the written order.
        /// The two flags pick one half: fight start runs every leader's triggers before any passive's (10.6 q. 5).
        /// </summary>
        internal static IEnumerable<TriggerDef> Triggers(HeroDef leader, HeroDef hero, string when, bool fromLeader, bool fromPassive)
        {
            var none = new TriggerDef[0];
            var fromTheLeader = fromLeader ? (leader.Leader.Triggers ?? none).Where(t => t.When == when && Matches(hero, t.Who)) : none;
            var fromThePassive = fromPassive ? (hero.Passive.Triggers ?? none).Where(t => t.When == when) : none;
            return fromTheLeader.Concat(fromThePassive);
        }

        /// <summary>A leader's <c>who</c> filter: everyone when empty; else the trait and/or the class must match.</summary>
        static bool Matches(HeroDef hero, WhoDef who) =>
            who == null || ((who.Trait == null || hero.Traits.Contains(who.Trait)) && (who.Class == null || hero.Class == who.Class));

        /// <summary>A trait or class condition: the trait if one is named, else the class. Public so team select's synergy rows
        /// (P2b-11b) light the same heroes the count counts.</summary>
        public static bool Has(HeroDef hero, string trait, string cls) =>
            trait != null ? hero.Traits.Contains(trait) : hero.Class == cls;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules.Data;

namespace HeroHQ.Rules
{
    /// <summary>
    /// What one button offers the acting hero (03 Architecture 4.3, 02 GDD 17.5): can it be pressed, does it need
    /// a tapped hero and which ones, and the miss chance to show over each enemy before the tap (02 GDD 6).
    /// </summary>
    public class ButtonOption
    {
        internal ButtonOption(Button button, SkillDef skill, bool usable, bool needsChoice,
                              IReadOnlyList<Fighter> choosable, IReadOnlyDictionary<Fighter, double> missChance)
        {
            Button = button;
            Skill = skill;
            Usable = usable;
            NeedsChoice = needsChoice;
            Choosable = choosable;
            MissChance = missChance;
        }

        public Button Button { get; }

        /// <summary>The skill behind the button (its name for the label, its pieces for the symbols).</summary>
        public SkillDef Skill { get; }

        /// <summary>Basic always; Special when its cooldown is 0; Ultimate when the charge is 100 (02 GDD 4).</summary>
        public bool Usable { get; }

        /// <summary>True when the skill aims at a chosen enemy (or the centre of one and their neighbours) or a chosen ally.</summary>
        public bool NeedsChoice { get; }

        /// <summary>Who a tap may pick, in slot order (Taunt, front row first…); empty when the skill needs no choice.</summary>
        public IReadOnlyList<Fighter> Choosable { get; }

        /// <summary>
        /// Every standing enemy's miss chance in percent, for a skill that touches enemies (empty for heals and
        /// buffs: they never miss). It is the very number the roll uses, so the chip can't disagree with it.
        /// </summary>
        public IReadOnlyDictionary<Fighter, double> MissChance { get; }
    }

    /// <summary>
    /// Does one skill (02 GDD 6 and 7, 03 Architecture 4.5): its pieces in the written order. Built so far:
    /// Damage pieces, the hit and crit rolls, the Barrier, knockouts (P1-09); Heal, Apply effect, Clear, Turn
    /// meter, the six piece conditions and ultimate charge (P1-10); counter-attacks (P1-11); fixed leader and passive bonuses in damage and heals (P1-12);
    /// moment bonuses and triggered pieces (P1-13); Momentum and the attack-hits and ally-below-half triggers (P1-14).
    ///
    /// A piece's condition is checked per target as the piece runs; when it is false the piece skips that
    /// target without touching it (no roll).
    ///
    /// The rolls (02 GDD 6): the first time a skill touches an enemy, that enemy gets one hit roll and, on a
    /// hit, one crit roll; the result holds for the rest of the skill (a miss cancels everything the skill does
    /// to them). Targets are met in the pieces' order, each piece's targets in slot order, so a seed always
    /// rolls the same way. Only the fight's own generator rolls (<see cref="Fight.Roll"/>).
    /// </summary>
    public static class SkillResolver
    {
        static readonly string[] EnemyTargets = { "enemy", "enemy_and_neighbours", "all_enemies", "next_enemy" };
        static readonly string[] ChosenEnemyTargets = { "enemy", "enemy_and_neighbours" };

        /// <summary>Whether any piece of the skill is for an enemy (the screen lunges only then; B123).</summary>
        public static bool TouchesEnemies(SkillDef skill) => skill.Pieces.Any(p => EnemyTargets.Contains(p.Target));

        public static SkillDef Skill(Fighter hero, Button button)
        {
            switch (button)
            {
                case Button.Basic: return hero.Hero.Basic;
                case Button.Special: return hero.Hero.Special;
                default: return hero.Hero.Ultimate;
            }
        }

        /// <summary>The acting hero's options for one button (see <see cref="ButtonOption"/>).</summary>
        public static ButtonOption Option(Fight fight, Fighter actor, Button button)
        {
            var skill = Skill(actor, button);
            var usable = button == Button.Basic
                      || (button == Button.Special && actor.Cooldown == 0)
                      || (button == Button.Ultimate && actor.Charge >= 100);

            var chosenEnemy = skill.Pieces.Where(p => ChosenEnemyTargets.Contains(p.Target)).ToList();
            var chosenAlly = skill.Pieces.Any(p => p.Target == "ally");
            if (chosenEnemy.Count > 0 && chosenAlly)
                throw new NotSupportedException($"{actor.Hero.Id}'s {button} aims at a chosen enemy and a chosen ally: a skill chooses one hero (02 GDD 7.2).");

            // reading R2 (03 Architecture 4.12): the skill reaches the back row if any of its chosen-enemy pieces does
            var choosable = chosenEnemy.Count > 0 ? Targeting.Choosable(fight, actor, chosenEnemy.Any(p => p.ReachesBackRow))
                          : chosenAlly ? Targeting.Allies(fight, actor, includeSelf: true)
                          : new Fighter[0];

            var missChance = TouchesEnemies(skill)
                ? Targeting.Opponents(fight, actor).ToDictionary(e => e, e => MissChance(fight, actor, skill, e))
                : new Dictionary<Fighter, double>();

            return new ButtonOption(button, skill, usable, chosenEnemy.Count > 0 || chosenAlly, choosable, missChance);
        }

        /// <summary>
        /// The heroes this button's skill will touch for <paramref name="chosen"/> (02 GDD 17.5 and 17.10 item 1: the
        /// aiming outlines), each hero once: every piece's targets, joined. It asks <see cref="Targeting.Targets"/>, so
        /// the outline can't disagree with the skill. Reading R19 (03 Architecture 7.7): it says who the skill is aimed
        /// at, not what it will do to them, so a piece's condition and the hit roll are not looked at. Only standing
        /// heroes; the player's side comes first, then the enemy side (whoever acts), each in slot order. A skill that needs a chosen
        /// hero is refused when <paramref name="chosen"/> is null (as <see cref="Targeting.Targets"/> does). It changes
        /// nothing and rolls nothing.
        /// </summary>
        public static IReadOnlyList<Fighter> WillTouch(Fight fight, Fighter actor, Button button, Fighter chosen) =>
            Skill(actor, button).Pieces
                .SelectMany(piece => Targeting.Targets(fight, actor, piece.Target, chosen))
                .Where(hero => !hero.KnockedOut)
                .Distinct()
                .OrderBy(hero => hero.Side == Side.Player ? 0 : 1).ThenBy(hero => hero.Slot)
                .ToList();

        /// <summary>
        /// The chance, in percent, that this skill misses <paramref name="target"/> (02 GDD 6). "Can't miss" is a
        /// property of the skill: it holds if any of its pieces is marked so (reading R6, 03 Architecture 4.12).
        /// Accuracy includes the actor's moment bonuses that hold for this target now (4.6), so the chip and the roll agree.
        /// </summary>
        public static double MissChance(Fight fight, Fighter actor, SkillDef skill, Fighter target) =>
            DamageMath.MissChance(target.DodgeChance, actor.Accuracy + Moment(fight, actor, target, "accuracy"),
                                  fight.Data.Tuning["max_dodge"], skill.Pieces.Any(p => p.CantMiss));

        /// <summary>
        /// The actor's bonuses that wait for the moment (03 Architecture 4.6) whose condition holds for this
        /// target right now, summed for one stat (bonuses add, 02 GDD 8). Used by skills and counter-attacks only.
        /// </summary>
        static double Moment(Fight fight, Fighter actor, Fighter target, string stat) =>
            actor.MomentBonuses.Where(l => l.Stat == stat && Scale(fight, actor, l.Bonus.If, target) > 0).Sum(l => l.Percent);

        /// <summary>
        /// 02 GDD 2, step 4: the acting hero uses <paramref name="button"/>. <paramref name="chosen"/> is the
        /// tapped hero (already checked by <see cref="Fight.Act"/>), null when the skill needs no choice. The
        /// first event is always <see cref="FightEventKind.SkillUsed"/>, so an ultimate's cut-in plays first.
        /// </summary>
        public static IReadOnlyList<FightEvent> Use(Fight fight, Fighter actor, Button button, Fighter chosen)
        {
            var skill = Skill(actor, button);
            var tuning = fight.Data.Tuning;
            var events = new List<FightEvent> { new FightEvent(FightEventKind.SkillUsed, actor) { Button = button } };

            // the ultimate's charge goes back to 0 as it starts, so the meter empties with the cut-in (02 GDD 4)
            if (button == Button.Ultimate) events.AddRange(SetCharge(actor, 0));

            var rolled = Resolve(fight, actor, skill, chosen, events);

            // action charge, even on a miss (02 GDD 4); the ultimate gives none
            if (button == Button.Basic) events.AddRange(SetCharge(actor, actor.Charge + tuning["charge_basic"]));
            if (button == Button.Special) events.AddRange(SetCharge(actor, actor.Charge + tuning["charge_special"]));

            // counters, after the whole skill (02 GDD 2 step 4)
            Counters(fight, actor, rolled, events);
            return events;
        }

        /// <summary>
        /// The pieces of one skill, in the written order, added to <paramref name="events"/>; shared by a turn's
        /// skill and a counter-attack. Returns, per enemy the skill touched, null = missed, else crit?
        /// </summary>
        static Dictionary<Fighter, bool?> Resolve(Fight fight, Fighter actor, SkillDef skill, Fighter chosen, List<FightEvent> events)
        {
            var rolled = new Dictionary<Fighter, bool?>();

            foreach (var piece in skill.Pieces)
            {
                // the piece's targets are fixed before it does anything; a hero knocked out on the way is skipped
                foreach (var target in Targeting.Targets(fight, actor, piece.Target, chosen).ToList())
                {
                    if (target.KnockedOut) continue;
                    var scale = Scale(fight, actor, piece.If, target);
                    if (scale == 0) continue;                     // condition false: the piece skips this hero, no roll
                    var crit = Contact(fight, actor, skill, target, rolled, events);
                    if (crit == null) continue;                   // missed: nothing this skill does reaches them
                    events.AddRange(Do(fight, actor, piece, target, scale, crit.Value,
                                       Moment(fight, actor, target, "damage"), Moment(fight, actor, target, "healing"),
                                       Moment(fight, actor, target, "barrier")));
                }
            }

            // "first attack" (02 GDD 7.3) is the whole of the first skill aimed at an enemy, hit or miss (R4): it ends here
            if (TouchesEnemies(skill))
            {
                actor.Attacked = true;
                events.AddRange(AfterAttack(fight, actor, rolled));
            }
            return rolled;
        }

        /// <summary>
        /// What a finished skill aimed at an enemy sets off (02 GDD 8, 7.4; 10.6 q. 3 and 7). If it hit at least one
        /// enemy, the owner's "attack hits" triggers fire, once for the skill, not once per target (Thordis's
        /// Momentum: +1 stack). If it touched enemies and missed every one, the owner loses all their Momentum. A
        /// skill that touched nobody (every piece's condition was false) does neither (reading R15). Skills not
        /// aimed at an enemy never get here, so a heal or a self-buff leaves Momentum alone (q. 7). A counter-attack
        /// comes through here too (q. 3).
        /// </summary>
        static IReadOnlyList<FightEvent> AfterAttack(Fight fight, Fighter actor, Dictionary<Fighter, bool?> rolled)
        {
            var events = new List<FightEvent>();
            if (rolled.Values.Any(result => result != null))
            {
                foreach (var trigger in Bonuses.Triggers(fight.Leader(actor.Side), actor.Hero, "attack_hits", fromLeader: true, fromPassive: true))
                    events.AddRange(Trigger(fight, actor, trigger));
            }
            else if (rolled.Count > 0)
                events.AddRange(Effects.Lose(actor, "momentum"));
            return events;
        }

        /// <summary>
        /// The "ally below half" triggers (02 GDD 8): the moment a hero's hit leaves them standing below half
        /// their max Health, for the first time this fight, every other standing hero on their side fires its own
        /// (the leader's that name them, then their passive). The skill that did it carries on with the targets it
        /// already had: its pieces' targets were fixed before it hit.
        /// </summary>
        static IReadOnlyList<FightEvent> AllyBelowHalf(Fight fight, Fighter dropped)
        {
            var events = new List<FightEvent>();
            foreach (var owner in Targeting.Allies(fight, dropped, includeSelf: false))
                foreach (var trigger in Bonuses.Triggers(fight.Leader(owner.Side), owner.Hero, "ally_below_half", fromLeader: true, fromPassive: true))
                    events.AddRange(Trigger(fight, owner, trigger));
            return events;
        }

        /// <summary>
        /// One triggered piece list (02 GDD 8), run as <paramref name="owner"/>'s own: a leader's trigger on each
        /// ally it names, a passive's on its hero. "Ally" means the other four (10.6 q. 9). No roll, no crit and no
        /// moment bonus (03 Architecture 4.6: Doc Nefer's leader heal stays 3 % on everyone); piece conditions
        /// still apply. Only own-side targets: no approved kit triggers a piece at an enemy (reading R13).
        /// </summary>
        internal static IReadOnlyList<FightEvent> Trigger(Fight fight, Fighter owner, TriggerDef trigger)
        {
            var events = new List<FightEvent>();
            foreach (var piece in trigger.Pieces)
            {
                if (piece.Target != "self" && piece.Target != "all_allies" && piece.Target != "most_hurt_ally")
                    throw new NotSupportedException($"{owner.Hero.Id}'s {trigger.When} trigger aims at '{piece.Target}': a trigger has nobody tapped and never rolls, so it aims only at its own side (reading R13).");
                foreach (var target in Targeting.Targets(fight, owner, piece.Target, null, inTrigger: true).ToList())
                {
                    if (target.KnockedOut) continue;
                    var scale = Scale(fight, owner, piece.If, target);
                    if (scale == 0) continue;
                    events.AddRange(Do(fight, owner, piece, target, scale, crit: false, momentDamage: 0, momentHealing: 0, momentBarrier: 0));
                }
            }
            return events;
        }

        /// <summary>
        /// Counter-attacks (02 GDD 7.4, 10.6 q. 3). After the skill is done, every enemy of <paramref name="attacker"/>
        /// that the skill hit, still stands and holds a Counter hits back, once, in slot order: its Counter is used
        /// up and it uses its whole Basic with the attacker as the chosen hero (Taunt and the front row don't
        /// apply: a counter is not a choice). It gives no action charge (only <see cref="Use"/> adds that) and
        /// <see cref="Resolve"/> starts no counters, so a counter never triggers another. Nobody is left to hit
        /// once the attacker is knocked out; the holders after that keep their Counter (reading R11).
        /// </summary>
        static void Counters(Fight fight, Fighter attacker, Dictionary<Fighter, bool?> rolled, List<FightEvent> events)
        {
            foreach (var holder in Targeting.Opponents(fight, attacker))
            {
                if (attacker.KnockedOut) return;
                if (!rolled.TryGetValue(holder, out var hit) || hit == null) continue;    // not touched, or missed
                if (!holder.Effects.Any(e => e.Kind == "counter")) continue;

                var basic = holder.Hero.Basic;
                if (basic.Pieces.Any(p => p.Target == "ally"))
                    throw new NotSupportedException($"{holder.Hero.Id}'s Basic aims at a chosen ally, so it can't be a counter-attack (a counter has no tapped hero).");

                events.Add(new FightEvent(FightEventKind.CounterAttack, holder));
                events.AddRange(Effects.UseUp(holder, "counter"));
                Resolve(fight, holder, basic, attacker, events);
            }
        }

        /// <summary>
        /// One piece on one target that it has reached (02 GDD 7.1). <paramref name="scale"/> multiplies the
        /// piece's number (1 unless a <c>per_ally_with</c> condition counts more allies, reading R8).
        /// <paramref name="momentDamage"/>, <paramref name="momentHealing"/> and <paramref name="momentBarrier"/> are the
        /// actor's moment bonuses that hold for this target (4.6), 0 for a triggered piece.
        /// </summary>
        static IReadOnlyList<FightEvent> Do(Fight fight, Fighter actor, PieceDef piece, Fighter target, int scale, bool crit,
                                            double momentDamage, double momentHealing, double momentBarrier)
        {
            switch (piece.Do)
            {
                case "damage":
                    var events = new List<FightEvent>();
                    for (var hit = 0; hit < (piece.Hits ?? 1) && !target.KnockedOut; hit++)
                        events.AddRange(Hit(fight, actor, target, piece.Power.Value * scale, crit, momentDamage));
                    return events;

                case "heal":
                    // the healer's fixed and moment healing bonuses, added (02 GDD 6); no roll, no crit
                    var healed = DamageMath.Heal(piece.Percent.Value * scale, new[] { actor.HealingBonus, momentHealing }, target.MaxHealth, target.Health);
                    target.Health += healed;
                    return new[] { new FightEvent(FightEventKind.Healed, target) { Amount = healed } };

                case "effect":
                    // a Barrier holds percent of the holder's max Health, halves up (reading R9), made bigger by the giver's
                    // fixed and moment Barrier bonuses, added (P3-04, as heals are in 02 GDD 6)
                    // Momentum's number is the most stacks it may have (momentum_max, P1-14); a "for each ally" count adds
                    // that many stacks at once (P3-04)
                    var size = piece.Effect == "barrier"
                                   ? Whole(target.MaxHealth * piece.Percent.Value * scale / 100 * (1 + (actor.BarrierBonus + momentBarrier) / 100))
                             : piece.Effect == "momentum" ? Whole(fight.Data.Tuning["momentum_max"]) : 0;
                    return Effects.Apply(target, piece.Effect, piece.Turns ?? 0, size, piece.HurtCharge ?? 1,
                                         stacks: piece.Effect == "momentum" ? scale : 1);

                case "clear":
                    return Effects.Clear(target, piece.Count * scale);   // no count stays "all"

                case "meter":
                    return Meter(fight, target, piece.Percent.Value * scale);

                default:
                    throw new ArgumentException($"Unknown piece '{piece.Do}' (the loader should have stopped it).");
            }
        }

        /// <summary>
        /// A Turn meter piece (02 GDD 7.1, 03 Architecture 4.4): fills (+) or drains (−) a % of a full bar,
        /// rounded down; a drain never takes the meter below 0, a fill keeps what goes over a full bar (so the
        /// hero can act at once). The event says what really changed.
        /// </summary>
        static IReadOnlyList<FightEvent> Meter(Fight fight, Fighter target, double percent)
        {
            // the tiny nudge keeps a whole result that binary fractions store as 28.999… from rounding down to 28
            var size = (int)Math.Floor(fight.Data.Tuning["meter_full"] * Math.Abs(percent) / 100 + 1e-9);
            var before = target.Meter;
            target.Meter = percent >= 0 ? target.Meter + size : Math.Max(0, target.Meter - size);
            return new[] { new FightEvent(FightEventKind.MeterChanged, target) { Amount = target.Meter - before } };
        }

        /// <summary>
        /// A piece's condition (02 GDD 7.3) for one target, checked when the piece runs: 0 = skip, 1 = do it.
        /// <c>per_ally_with</c> gives the number of matching allies, which multiplies the piece (reading R8).
        /// </summary>
        static int Scale(Fight fight, Fighter actor, ConditionDef condition, Fighter target)
        {
            // the hero's first attack lasts until their first skill aimed at an enemy has ended (Resolve sets Attacked then)
            var firstAttack = !actor.Attacked;
            if (condition == null) return 1;
            switch (condition.Test)
            {
                case "allies_with": return AlliesWith(fight, actor, condition) >= condition.Count ? 1 : 0;
                case "per_ally_with": return AlliesWith(fight, actor, condition);
                case "target_has_effect": return target.Effects.Any(e => e.Kind == condition.Effect) ? 1 : 0;
                case "target_has": return Has(target, condition) ? 1 : 0;
                case "target_not_acted": return target.Acted ? 0 : 1;
                case "first_attack": return firstAttack ? 1 : 0;
                default: throw new ArgumentException($"Unknown condition '{condition.Test}' (the loader should have stopped it).");
            }
        }

        /// <summary>
        /// How many of the hero's other four allies have the condition's trait or class. Knocked-out allies
        /// count: trait and class counts are fixed at fight start (02 GDD 8).
        /// </summary>
        static int AlliesWith(Fight fight, Fighter actor, ConditionDef condition) =>
            (actor.Side == Side.Player ? fight.Players : fight.Enemies).Count(f => f != actor && Has(f, condition));

        static bool Has(Fighter fighter, ConditionDef condition) => Bonuses.Has(fighter.Hero, condition.Trait, condition.Class);

        /// <summary>Sets a hero's ultimate charge, capped at 100 (02 GDD 4); an event only if it really changed.</summary>
        static IReadOnlyList<FightEvent> SetCharge(Fighter hero, double charge)
        {
            charge = Math.Min(100, charge);
            if (charge == hero.Charge) return new FightEvent[0];
            hero.Charge = charge;
            return new[] { new FightEvent(FightEventKind.ChargeChanged, hero) { Charge = charge } };
        }

        /// <summary>A whole number, halves rounded up (03 Architecture 4.12, review checklist 4).</summary>
        static int Whole(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

        /// <summary>
        /// The skill's first touch on a hero decides hit and crit for the whole skill (02 GDD 6): one hit roll,
        /// then, on a hit, one crit roll, skipped when the skill always crits (reading R6: if any piece is marked
        /// so). Returns null for a miss, else whether it crits. A hero of the acting hero's own side is never
        /// rolled for: it lands, no crit (no approved kit damages its own side).
        /// </summary>
        static bool? Contact(Fight fight, Fighter actor, SkillDef skill, Fighter target,
                             Dictionary<Fighter, bool?> rolled, List<FightEvent> events)
        {
            if (target.Side == actor.Side) return false;
            if (rolled.TryGetValue(target, out var known)) return known;

            bool? result;
            if (fight.Roll(MissChance(fight, actor, skill, target)))
            {
                result = null;
                events.Add(new FightEvent(FightEventKind.Missed, target));
            }
            else
                result = skill.Pieces.Any(p => p.AlwaysCrits) || fight.Roll(actor.CritChance + Moment(fight, actor, target, "crit_chance"));
            rolled[target] = result;
            return result;
        }

        /// <summary>
        /// One hit (02 GDD 6): the damage number from <see cref="DamageMath.Damage"/>, the Barrier soaks first,
        /// then Health drops (never below 0). At 0 the hero is knocked out at once and loses every effect (02 GDD 2);
        /// otherwise Health lost to an enemy charges the ultimate, + <c>charge_per_hurt</c> per 1 % of max Health
        /// (02 GDD 4; the Barrier's share is not lost, so it gives none), times the biggest <see cref="Effect.HurtCharge"/>
        /// of the effects the hero holds (P3-02: Shield Wall's Taunt doubles it).
        /// </summary>
        static IEnumerable<FightEvent> Hit(Fight fight, Fighter actor, Fighter target, double power, bool crit, double momentDamage)
        {
            var tuning = fight.Data.Tuning;
            var amount = DamageMath.Damage(actor.Damage, power, OffenseChanges(actor, tuning).Append(momentDamage), target.Armor,
                                           tuning["armor_k"], DefenseChanges(target, tuning), crit, actor.CritDamage);

            var barrierEvents = Effects.Soak(target, amount, out var soaked);
            var before = target.Health;
            target.Health = Math.Max(0, target.Health - (amount - soaked));
            var events = new List<FightEvent> { new FightEvent(FightEventKind.Damaged, target) { Amount = amount, Soaked = soaked, Crit = crit } };
            events.AddRange(barrierEvents);

            if (target.Health == 0)
            {
                target.KnockedOut = true;
                Effects.LoseAll(target);
                events.Add(new FightEvent(FightEventKind.KnockedOut, target));
            }
            else if (target.Side != actor.Side)
            {
                var lostPercent = (before - target.Health) * 100.0 / target.MaxHealth;
                var times = target.Effects.Select(e => e.HurtCharge).DefaultIfEmpty(1).Max();
                events.AddRange(SetCharge(target, target.Charge + lostPercent * tuning["charge_per_hurt"] * times));
            }

            // the first time the hero is left standing below half Health (02 GDD 8): the allies' triggers fire now (P1-14)
            if (!target.KnockedOut && !target.FellBelowHalf && target.Health * 2 < target.MaxHealth)
            {
                target.FellBelowHalf = true;
                events.AddRange(AllyBelowHalf(fight, target));
            }
            return events;
        }

        /// <summary>
        /// The attacker's % changes to damage dealt: the fixed leader and passive bonus (P1-12), then Offense Up +,
        /// Offense Down − and Momentum, `momentum_step` % per stack (02 GDD 7.4, P1-14). DamageMath adds them all
        /// and applies the sum once (02 GDD 6).
        /// </summary>
        static IEnumerable<double> OffenseChanges(Fighter actor, IReadOnlyDictionary<string, double> tuning) =>
            new[] { actor.DamageBonus }.Concat(
                actor.Effects.Select(e => e.Kind == "offense_up" ? tuning["offense_change"]
                                        : e.Kind == "offense_down" ? -tuning["offense_change"]
                                        : e.Kind == "momentum" ? e.Amount * tuning["momentum_step"] : 0));

        /// <summary>The target's % changes to damage taken: Defense Up −, Defense Down + (02 GDD 7.4).</summary>
        static IEnumerable<double> DefenseChanges(Fighter target, IReadOnlyDictionary<string, double> tuning) =>
            target.Effects.Select(e => e.Kind == "defense_up" ? -tuning["defense_change"]
                                     : e.Kind == "defense_down" ? tuning["defense_change"] : 0);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;

namespace HeroHQ.Screens
{
    /// <summary>
    /// One plain-English sentence per skill, built from the skill's pieces (03 Architecture 7.7, 02 GDD 17.5 and 17.10
    /// item 3), so the info strip can't disagree with what the rules do. Plain C#: it reads the data classes only and
    /// knows no hero, class, trait or effect by name; it turns data names into words ("offense_up" becomes "Offense
    /// Up"). A trait or class is
    /// written as its id in capitals ("greek" is "Greek"), which is also its name in today's data. P2b-03 added
    /// <see cref="LeaderSentence"/> and <see cref="PassiveSentence"/> (02 GDD 17.10 item 3), built from the same pieces,
    /// for the hero card and, in P2b-10, for team select.
    ///
    /// The shape: <c>Name: piece, then piece, then piece</c>. Example (02 GDD 17.5): "Return to Sender: 150 % damage to
    /// one enemy, then 150 % more if they haven't acted yet this fight".
    /// </summary>
    public static class SkillText
    {
        /// <summary>The skill's name, a colon, then one phrase per piece in the written order, joined with ", then ".</summary>
        /// <summary>B87: a name leading its sentence: "Name: ", or "Name " when it already ends in "!" (STORM'S COMING!).</summary>
        public static string Lead(string name) => name.EndsWith("!") ? name + " " : name + ": ";

        public static string Sentence(SkillDef skill)
        {
            var phrases = new List<string>();
            var enemyChosen = false;     // an earlier piece already aimed at the chosen enemy, so "one enemy" becomes "that enemy"
            var allyChosen = false;
            PieceDef previous = null;

            foreach (var piece in skill.Pieces)
            {
                var again = piece.Target == "ally" ? allyChosen : enemyChosen;
                phrases.Add(Phrase(piece, previous, again, "self"));
                if (piece.Target == "enemy" || piece.Target == "enemy_and_neighbours") enemyChosen = true;
                if (piece.Target == "ally") allyChosen = true;
                previous = piece;
            }
            return Lead(skill.Name) + Capital(string.Join(", then ", phrases));
        }

        /// <summary>A sentence after the skill's name starts with a capital (17.15, wording round).</summary>
        static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary><paramref name="self"/>: how "self" reads, "self" in a skill, the hero's name in a passive (17.15 B97), "themselves" or "that ally" in a leader skill's trigger.</summary>
        static string Phrase(PieceDef piece, PieceDef previous, bool again, string self, string named = null)
        {
            var who = Who(piece.Target, again, self, named);
            string text;
            switch (piece.Do)
            {
                case "damage":
                    text = Damage(piece, previous, who);
                    break;
                case "heal":
                    text = $"heal {who} for {Num(piece.Percent)} % of max Health";
                    break;
                case "effect":
                    text = $"{EffectName(piece)} on {who}";
                    if ((piece.Turns ?? 0) > 0) text += $" for {piece.Turns} turn{(piece.Turns == 1 ? "" : "s")}";
                    if (piece.HurtCharge != null) text += $" (while it lasts, Health lost charges the ultimate {Num(piece.HurtCharge)} times as much)";
                    break;
                case "clear":
                    text = piece.Count == null ? $"clear all bad effects from {who}"
                         : $"clear {piece.Count} bad effect{(piece.Count == 1 ? "" : "s")} from {who}";
                    break;
                case "meter" when piece.Target == "self" && self != "self":
                    text = $"{(piece.Percent >= 0 ? "fill" : "drain")} {(self == "themselves" ? "their own" : self + "'s")} turn meter by {Num(Math.Abs(piece.Percent ?? 0))} %";
                    break;
                case "meter":
                    text = piece.Percent >= 0 ? $"fill the turn meter of {who} by {Num(piece.Percent)} %"
                                              : $"drain the turn meter of {who} by {Num(-piece.Percent)} %";
                    break;
                default:
                    throw new ArgumentException($"SkillText has no words for the piece kind '{piece.Do}'.");
            }
            return piece.If == null ? text : text + " " + Condition(piece.If);
        }

        static string Damage(PieceDef piece, PieceDef previous, string who)
        {
            var hits = piece.Hits ?? 1;
            // "150 % more if ...": a conditional damage piece straight after damage to the same target reads as a bonus
            var isBonus = piece.If != null && hits <= 1 && previous != null && previous.Do == "damage" && previous.Target == piece.Target;
            var text = isBonus ? $"{Num(piece.Power)} % more"
                     : hits > 1 ? $"{hits} hits of {Num(piece.Power)} % damage to {who}"
                     : $"{Num(piece.Power)} % damage to {who}";

            var flags = new List<string>();
            if (piece.CantMiss) flags.Add("can't miss");
            if (piece.AlwaysCrits) flags.Add("always crits");
            if (piece.ReachesBackRow) flags.Add("reaches the back row");
            return flags.Count == 0 ? text : $"{text} ({string.Join(", ", flags)})";
        }

        // ---- leader skills and passives (P2b-03; 02 GDD 17.10 item 3) -----------------------------------------------

        /// <summary>
        /// A leader skill in words, from its bonuses and triggers: "Tech allies get +20 % Damage" and, for a trigger,
        /// "At the start of the fight, every Greek ally: fill their own turn meter by 50 %". Several parts are joined
        /// with "; ". The name comes first when the data gives one.
        /// </summary>
        public static string LeaderSentence(BonusSkillDef leader) => Bonus(leader, null);

        /// <summary>A passive in words: "+5 % Dodge Chance for each other Greek ally", "When an ally falls below half Health: Taunt on Halvard for 1 turn".
        /// <paramref name="hero"/>: the name of the hero who has it; a passive never calls a hero "it" (17.15 B97).</summary>
        public static string PassiveSentence(BonusSkillDef passive, string hero) => Bonus(passive, hero);

        // hero: whose passive it is; null for a leader skill.
        static string Bonus(BonusSkillDef def, string hero)
        {
            var leader = hero == null;
            var parts = new List<string>();
            string lastAllies = null; double? lastPercent = null;
            foreach (var b in def.Bonuses ?? new BonusDef[0])
            {
                var text = $"+{Num(b.Percent)} % {Words(b.Stat)}";
                if (leader)
                {
                    // Round 9 (OWNER): "Tech allies get +20 % Damage". B56c: the same allies twice in a row are one sentence:
                    // "Hero allies get +15 % Health and Armor" (same %), "… +12.5 % Armor and +15 % Health" (not).
                    var allies = (b.Who == null ? "All allies" : Words(b.Who.Trait ?? b.Who.Class) + " allies") + " get ";
                    var last = parts.Count - 1;
                    if (b.If == null && last >= 0 && lastAllies == allies && lastPercent.HasValue)
                    {
                        parts[last] += lastPercent == b.Percent ? $" and {Words(b.Stat)}" : $" and {text}";
                        lastPercent = null;   // three in a row stay readable: the third starts its own sentence
                        continue;
                    }
                    lastAllies = allies; lastPercent = b.If == null ? b.Percent : (double?)null;
                    text = allies + text;
                }
                parts.Add(b.If == null ? text : text + " " + Condition(b.If, hero));
            }
            foreach (var t in def.Triggers ?? new TriggerDef[0])
            {
                // A leader's moment that is one ally's own (their turn, their attack) names that ally; the others say "every ally".
                var own = leader && (t.When == "turn_start" || t.When == "attack_hits");
                var ally = t.Who == null ? "ally" : Words(t.Who.Trait ?? t.Who.Class) + " ally";
                var when = own ? (t.When == "turn_start" ? $"At the start of each {ally}'s turn" : $"Whenever {AOrAn(ally)}'s attack hits")
                         : When(t.When, hero);   // after "; " the moment carries on the sentence: "…on Thordis; at the start…"
                if (parts.Count > 0) when = char.ToLowerInvariant(when[0]) + when.Substring(1);
                parts.Add($"{when}{(leader && !own ? ", every " + ally : "")}: {TriggerPieces(t, hero ?? (own ? "that ally" : "themselves"), null)}");
            }
            var sentence = string.Join("; ", parts);
            return string.IsNullOrEmpty(def.Name) ? sentence : Lead(def.Name) + sentence;
        }

        /// <summary>A trigger's pieces in the written order, joined with ", then ".</summary>
        static string TriggerPieces(TriggerDef trigger, string self, string named)
        {
            var pieces = new List<string>();
            PieceDef previous = null;
            foreach (var piece in trigger.Pieces)
            {
                pieces.Add(Phrase(piece, previous, false, self, named));
                previous = piece;
            }
            return string.Join(", then ", pieces);
        }

        // ---- team select's bonus list (P2b-10; 02 GDD 17.2, 03 Architecture 8.3 C2) --------------------------------------

        /// <summary>
        /// One line of team select's list for one hero, from a bonus the hero gets: "Leader: +20 % Damage", "Passive: +5 % Dodge
        /// Chance for each other Greek ally (have 2: +10 %)", "Passive: +100 % Crit Chance on Strix's first attack". The words only: ON or OFF is <see cref="BonusLine.On"/> (a line at the moment has neither), so the screen
        /// colours it and the sentence can't disagree with the fight.
        /// </summary>
        public static string LineText(BonusLine line, string hero)
        {
            var b = line.Bonus;
            var text = $"{Prefix(line.Source)}: +{Num(b.Percent)} % {Words(b.Stat)}";
            if (b.If == null) return text;
            text += " " + Condition(b.If, hero);
            if (line.AtTheMoment) return text;
            return b.If.Test == "per_ally_with" && line.On
                ? $"{text} (have {line.Allies}: +{Num(line.Percent)} %)"
                : $"{text} (have {line.Allies})";
        }

        /// <summary>
        /// One line of the list for a trigger the hero has: "Leader: At the start of the fight: fill Skipjack's turn meter by 50 %",
        /// "Passive: At the start of the fight: Ward on Ibis for 2 turns, then Ward on Doc Nefer for 2 turns" (the named ally,
        /// <see cref="TriggerLine.Named"/>). No ON or OFF: it happens during the fight.
        /// </summary>
        public static string LineText(TriggerLine line, string hero) =>
            $"{Prefix(line.Source)}: {When(line.When, hero)}: {TriggerPieces(line.Trigger, hero, line.Named?.Name)}";

        static string Prefix(BonusSource source) => source == BonusSource.Leader ? "Leader" : "Passive";

        /// <summary>The four trigger moments of 02 GDD 8; <paramref name="hero"/>, the passive's owner, is named in the two that are theirs.</summary>
        static string When(string when, string hero)
        {
            switch (when)
            {
                case "fight_start": return "At the start of the fight";
                case "turn_start": return $"At the start of {hero}'s turn";
                case "attack_hits": return $"Whenever {hero}'s attack hits";
                case "ally_below_half": return "When an ally falls below half Health";
                default: throw new ArgumentException($"SkillText has no words for the trigger moment '{when}'.");
            }
        }

        /// <summary>The eight targets of 02 GDD 7.2. <paramref name="again"/>: the chosen hero was named by an earlier piece.</summary>
        static string Who(string target, bool again, string self = "self", string named = null)
        {
            switch (target)
            {
                case "enemy": return again ? "that enemy" : "one enemy";
                case "enemy_and_neighbours": return again ? "that enemy and their neighbors" : "one enemy and their neighbors";
                case "all_enemies": return "all enemies";
                case "self": return self;
                case "ally": return again ? "that ally" : "one ally";
                case "all_allies": return "all allies";
                case "most_hurt_ally": return named ?? "the most hurt ally";
                case "next_enemy": return "the enemy who acts next";
                default: throw new ArgumentException($"SkillText has no words for the target '{target}'.");
            }
        }

        /// <summary>The six conditions of 02 GDD 7.3; "they" in a skill is the hero the piece is aimed at. <paramref name="hero"/>: the passive's owner.</summary>
        static string Condition(ConditionDef c, string hero = null)
        {
            switch (c.Test)
            {
                case "allies_with": return $"if {c.Count} or more other allies are {Words(c.Trait ?? c.Class)}";
                case "per_ally_with": return $"for each other {Words(c.Trait ?? c.Class)} ally";
                case "target_has_effect": return $"if they have {Words(c.Effect)}";
                case "target_has": return $"when the target is {AOrAn(Words(c.Trait ?? c.Class))}";   // B97
                case "target_not_acted": return "if they haven't acted yet this fight";
                case "first_attack": return $"on {hero ?? "this hero"}'s first attack";
                default: throw new ArgumentException($"SkillText has no words for the condition '{c.Test}'.");
            }
        }

        static string AOrAn(string word) => ("AEIOU".IndexOf(char.ToUpperInvariant(word[0])) >= 0 ? "an " : "a ") + word;

        /// <summary>The effect's name in words; a Barrier also says its size (a piece's percent is % of the holder's max Health).</summary>
        public static string EffectName(PieceDef piece) =>
            piece.Effect == "barrier" ? $"Barrier ({Num(piece.Percent)} % of max Health)" : Words(piece.Effect);

        /// <summary>A data name in words: "offense_up" is "Offense Up" (the same as the fight log's). The effect chips use it too.</summary>
        public static string Words(string dataName)
        {
            if (string.IsNullOrEmpty(dataName)) throw new ArgumentException("SkillText was given a name that is missing in the data.");
            return string.Join(" ", dataName.Split('_').Where(w => w.Length > 0).Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));
        }

        /// <summary>A number the way a player reads it: 150, 12.5 (never 150.00).</summary>
        static string Num(double? n) => (n ?? 0).ToString("0.##", CultureInfo.InvariantCulture);
    }
}

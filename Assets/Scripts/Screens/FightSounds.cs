using System.Collections.Generic;
using HeroHQ.Rules;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Which sound answers which moment of a fight (01 Vision S2, S7). BattleScreen tells it each event as it is shown, and which
    /// cut-in is on screen; the cut-in's sounds follow the cut-in's own clock, so a pause or a skip can't put them out of step.
    /// </summary>
    public sealed class FightSounds
    {
        readonly EffectsPlayer effects;
        readonly SoundData data;

        // One skill on several heroes: the first hero's sound is full, the others' quieter. Per sound: the first hero.
        readonly Dictionary<string, Fighter> first = new Dictionary<string, Fighter>();
        bool heavy;

        CutInTiming.Clock clock;
        (float at, string sound)[] cues;
        int next;

        public FightSounds(EffectsPlayer effects, SoundData data)
        {
            this.effects = effects;
            this.data = data;
        }

        /// <summary>The crouch before an Ultimate. With cut-ins off only the release plays, at the flash.</summary>
        public void WindUp(CutInVersion version)
        {
            if (version != CutInVersion.Off) effects.Play(SoundData.WindUp);
        }

        /// <summary>A cut-in has just started.</summary>
        public void CutInStarted(CutInTiming.Clock started)
        {
            clock = started;
            next = 0;
            var full = started.Version == CutInVersion.Full;
            var times = full ? "full_" : "short_";
            cues = new[]
            {
                (data[times + "slash"], SoundData.Slash),
                (data[times + "sting"], full ? SoundData.StingFull : SoundData.StingShort),
                (data[times + "release"], SoundData.Release),
            };
            Step();   // a cue at 0 plays with the first frame
        }

        /// <summary>Every frame: plays the cut-in sounds that are due. A skip fades the sting and goes straight to the release.</summary>
        public void Step()
        {
            if (clock == null) return;
            if (clock.SkippedAt.HasValue)
            {
                effects.FadeOut(cues[1].sound, data["skip_fade"]);
                next = cues.Length - 1;
            }
            while (next < cues.Length && (clock.SkippedAt.HasValue || clock.Time >= cues[next].at)) effects.Play(cues[next++].sound);
            if (next == cues.Length) clock = null;
        }

        /// <summary>The fight was left: nothing more of its cut-in plays.</summary>
        public void Clear() => clock = null;

        /// <summary>An event has just been shown. <paramref name="cutIn"/>: an Ultimate's use that a cut-in shows.</summary>
        public void Shown(FightEvent e, bool cutIn)
        {
            switch (e.Kind)
            {
                case FightEventKind.TurnStarted:
                case FightEventKind.SkillUsed:
                case FightEventKind.CounterAttack:   // a counter is a Basic with no SkillUsed of its own
                    first.Clear();
                    heavy = e.Kind == FightEventKind.SkillUsed && e.Button != Button.Basic;
                    if (e.Kind == FightEventKind.SkillUsed && e.Button == Button.Ultimate && !cutIn) effects.Play(SoundData.Release);
                    break;
                case FightEventKind.Damaged:
                    Hit(heavy || e.Crit ? SoundData.HeavyHit : SoundData.LightHit, e.Who);   // a crit has no sound of its own yet (S2)
                    break;
                case FightEventKind.Missed:
                    effects.Play(SoundData.Miss, Share(SoundData.Miss, e.Who));
                    break;
                case FightEventKind.Healed when e.Amount > 0:
                    effects.Play(SoundData.Heal, Share(SoundData.Heal, e.Who));
                    break;
                case FightEventKind.KnockedOut:
                    effects.Play(SoundData.Knockout);
                    break;
                case FightEventKind.EffectApplied:
                    var sound = Effects.IsBad(e.Effect) ? SoundData.BadEffect : SoundData.GoodEffect;
                    effects.Play(sound, Share(sound, e.Who));
                    break;
            }
        }

        // While the release still booms, a hit at full volume on top of it distorts (measured, S7).
        void Hit(string sound, Fighter who)
        {
            var share = Share("hit", who);
            if (effects.Sounding(SoundData.Release)) share = data[share < 1 ? "after_release_other" : "after_release"];
            effects.Play(sound, share);
        }

        float Share(string sound, Fighter who)
        {
            if (!first.TryGetValue(sound, out var firstHero)) first[sound] = firstHero = who;
            return firstHero == who ? 1 : data["other_target"];
        }
    }
}

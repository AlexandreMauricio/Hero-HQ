#if UNITY_EDITOR || HEROHQ_DEBUG_START
using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using UnityEngine;

namespace HeroHQ.Screens
{
    // A start straight into one battle state, so tools/shot.sh can photograph it (shot tool second pass, retro 2026-12-17).
    // Compiled only in the editor and in a build made with tools/build-android.sh --debug-start (scripting define
    // HEROHQ_DEBUG_START); a normal build has none of this. Asked for by the Android intent extra "debug_start"
    // (tools/shot.sh --state) or, in the editor, the environment variable HEROHQ_DEBUG_START.
    //   ultimate  every hero of yours has a full Ultimate; the fight waits on your first turn
    //             (the rival's too, so both sides' gold charge lines show)
    //   charging  charging:<0-99>[:<hero id>]: as ultimate, every hero's charge at that number (card 95)
    //   burst     burst:<milliseconds>[:<hero id>]: as ultimate, frozen that long into the Ultimate button's fill burst (UI Kit 93.5)
    //   knockout  the computer plays both sides, every enemy on 1 Health; frozen half-way through the first knockout's slide (B109)
    //   waiting   as ultimate, and every Special of yours waits one turn (02 GDD 17.15's NEXT TURN pill, card 83)
    //   miss      the computer plays both sides until the first MISS; the game freezes 0.3 s after it shows
    //   barrier   your heroes start behind a Barrier; played until a hit (not a crit) is soaked whole, then frozen the same way
    //   broken    both sides start behind a Barrier of 5 % of max Health; frozen 0.3 s after the first one breaks (B138);
    //             broken:<hero id>[:enemy or :player]: that hero's
    //   shielded  as ultimate:doc_nefer, Halvard hurt to 45 % of max Health behind a fresh Barrier of 30 %: tap her Ultimate (B138)
    //   result    every enemy has 1 Health; played to the end, so the result screen shows
    //   defeat    every hero of yours has 1 Health; played to the end, so the Defeat result shows (card 76)
    //   windup    as ultimate, the computer playing both sides; frozen in the first Ultimate's wind-up (card 84)
    //   lunge     the computer plays both sides; frozen mid-lunge of the first skill (card 84); lunge:<hero id>: of that
    //             hero's first skill, on either side; lunge:<hero id>:enemy or :player
    //             picks the side (card 88: every back-row lunge)
    //   fight     the computer plays both sides to the end, nothing changed (the sound log, card 99); fight:<seed> plays that
    //             seed's fight (card 111: fight films)
    //   roster    roster:<n>: team select with n heroes, the eight and stand-ins copied from them (card 137: the scrolling roster)
    //   hit       the computer plays both sides; frozen 0.08 s into the first hit's flash and recoil (card 84)
    // The team is hero_squad against the seed's rival crew; the seed is found by playing the fight here first, so the same state
    // comes up every time. Nothing of the rules changes: only the starting numbers.
    public static class DebugStart
    {
        public enum State { Ultimate, Miss, Barrier, Result, Defeat, Waiting, Windup, Lunge, Hit, Charging, Knockout, Burst, Fight, Roster, Broken, Shielded }

        public const string Team = "hero_squad";
        const int Actions = 12;  // the state must show within this many actions of the start

        /// <summary>The state asked for, or null for a normal start.</summary>
        public static State? Requested()
        {
            string word = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                    word = intent.Call<string>("getStringExtra", "debug_start");
            }
            catch (Exception e) { Debug.LogWarning("DebugStart: could not read the intent: " + e.Message); }
#else
            word = Environment.GetEnvironmentVariable("HEROHQ_DEBUG_START");
#endif
            return Parse(word);
        }

        /// <summary>"ultimate:&lt;hero id&gt;": that hero acts first, in a team of yours that has them (card 75's shots).</summary>
        public static string Hero { get; private set; }
        /// <summary>"lunge:&lt;hero id&gt;:enemy": only that side's hero of the id (both sides may field the same hero).</summary>
        public static Side? OnSide { get; private set; }

        /// <summary>The number in "charging:62" (every hero's charge) or "burst:150" (milliseconds); 100 without one.</summary>
        public static int Number { get; private set; }

        /// <summary>The number in "fight:62"; 0 without one.</summary>
        static int Seed { get; set; }

        public static State? Parse(string word)
        {
            var parts = (word ?? "").Trim().Split(':');
            Number = 100;
            Seed = 0;
            if (parts.Length > 1 && int.TryParse(parts[1], out var number))
            {
                Number = Seed = number;
                parts = parts.Where((_, i) => i != 1).ToArray();   // the rest reads as without the number
            }
            Hero = parts.Length > 1 ? parts[1] : null;
            OnSide = parts.Length > 2 && Enum.TryParse(parts[2], true, out Side side) ? side : (Side?)null;
            return !int.TryParse(parts[0], out _) && Enum.TryParse(parts[0], true, out State s) && Enum.IsDefined(typeof(State), s) ? s : (State?)null;
        }

        /// <summary>heroes.json's text with stand-ins added until there are <paramref name="count"/> heroes: "Hero 9" is the first hero again, and so on.</summary>
        public static string WithStandIns(string heroes, int count)
        {
            var list = Newtonsoft.Json.Linq.JArray.Parse(heroes);
            for (int real = list.Count, i = real; i < count; i++)
            {
                var copy = list[i % real].DeepClone();
                copy["id"] = StandInId((string)copy["id"], i + 1);
                copy["name"] = copy["short_name"] = "Hero " + (i + 1);
                list.Add(copy);
            }
            return list.ToString();
        }

        static string StandInId(string id, int number) => id + "~" + number;

        /// <summary>The same pictures again under the stand-ins' ids.</summary>
        public static Sprite[] WithStandIns(Sprite[] art, GameData data) => art.Concat(
            from id in data.Heroes.Keys where id.Contains('~')
            from sprite in art where sprite != null && sprite.name == id.Split('~')[0]
            select Named(UnityEngine.Object.Instantiate(sprite), id)).ToArray();

        static Sprite Named(Sprite sprite, string name)
        {
            sprite.name = name;
            return sprite;
        }

        /// <summary>The team you play: hero_squad, or with <see cref="Hero"/> the first non-enemy team that has them.</summary>
        public static TeamDef TeamFor(GameData data) => Hero == null || OnSide == Side.Enemy || data.Teams[Team].Placed.Values.Contains(Hero) ? data.Teams[Team]
            : data.Teams.Values.FirstOrDefault(t => t.Kind != "enemy" && t.Placed.Values.Contains(Hero)) ?? data.Teams[Team];

        /// <summary>Changes the starting numbers for the state (before the fight-start events play).</summary>
        public static void Prepare(Fight fight, State state)
        {
            switch (state)
            {
                case State.Ultimate:
                case State.Waiting:
                case State.Windup:
                case State.Charging:
                case State.Burst:
                    var charge = state == State.Charging ? Mathf.Clamp(Number, 0, 99) : 100;
                    foreach (var h in fight.Players) h.Charge = charge;
                    if (state == State.Ultimate || state == State.Charging) foreach (var h in fight.Enemies) h.Charge = charge;
                    if (state == State.Waiting) foreach (var h in fight.Players) h.Cooldown = 1;
                    if (Hero != null) fight.Players.Single(h => h.Hero.Id == Hero).Meter = 1000000;   // first to act
                    break;
                case State.Barrier:
                    foreach (var h in fight.Players) Effects.Apply(h, "barrier", 2, h.MaxHealth / 2);
                    break;
                case State.Shielded:
                    fight.Players.Single(h => h.Hero.Id == "doc_nefer").Charge = 100;
                    fight.Players.Single(h => h.Hero.Id == "doc_nefer").Meter = 1000000;
                    var halvard = fight.Players.Single(h => h.Hero.Id == "halvard");
                    halvard.Health = halvard.MaxHealth * 45 / 100;
                    Effects.Apply(halvard, "barrier", 2, halvard.MaxHealth * 30 / 100);
                    break;
                case State.Broken:
                    foreach (var h in fight.Players.Concat(fight.Enemies)) Effects.Apply(h, "barrier", 2, h.MaxHealth / 20);
                    break;
                case State.Result:
                case State.Knockout:
                    foreach (var h in fight.Enemies) h.Health = 1;
                    break;
                case State.Defeat:
                    foreach (var h in fight.Players) h.Health = 1;
                    break;
            }
        }

        /// <summary>True while the computer should also choose for your side.</summary>
        public static bool PlaysYourSide(State state) => state != State.Ultimate && state != State.Waiting && state != State.Charging && state != State.Burst && state != State.Shielded;

        // The hero asked for by id (and side), or anybody.
        static bool Meant(Fighter who) => Hero == null || (who?.Hero.Id == Hero && (OnSide == null || who.Side == OnSide));

        /// <summary>This event shows the state: from here the fight goes back to your taps.</summary>
        public static bool Shows(State state, FightEvent e)
        {
            switch (state)
            {
                case State.Miss: return e.Kind == FightEventKind.Missed;
                case State.Windup: return e.Kind == FightEventKind.SkillUsed && e.Button == HeroHQ.Rules.Button.Ultimate;
                case State.Lunge: return e.Kind == FightEventKind.SkillUsed && Meant(e.Who);
                case State.Broken: return e.Kind == FightEventKind.EffectUsedUp && e.Effect == "barrier" && Meant(e.Who);
                case State.Knockout: return e.Kind == FightEventKind.KnockedOut;
                case State.Hit: return e.Kind == FightEventKind.Damaged;
                case State.Barrier: return e.Kind == FightEventKind.Damaged && !e.Crit && e.Soaked >= e.Amount;   // soaked whole: the light-blue number
                case State.Fight:
                case State.Result:
                case State.Defeat: return e.Kind == FightEventKind.FightWon || e.Kind == FightEventKind.FightLost;
                default: return true;
            }
        }

        public static bool Reached(State state, IReadOnlyList<FightEvent> batch) => batch.Any(e => Shows(state, e));

        /// <summary>Every sound goes to the log as it starts, with the time, its volume and the music's: sound can't be shot, so this is its proof.</summary>
        public static void LogSounds(BattleScreen screen)
        {
            if (screen.SoundEffects == null) return;
            screen.SoundEffects.Played = (clip, volume) => Debug.Log(
                $"Sound {Time.unscaledTime:0.000} {clip.name} {volume:0.00} (playing {screen.SoundEffects.Count}; music {screen.Music.Playing} {screen.Music.Level:0.00}{(screen.Music.Silent ? " silent" : "")})");
        }

        /// <summary>A fight, result or defeat debug start also writes everything the game sends to the loudspeaker into this file beside <see cref="ReadyFile"/>.</summary>
        public const string MixFile = "sound_mix.f32";

        /// <summary>The line in the device log when the state is on screen.</summary>
        public const string ReadyLine = "DebugStart: ready";
        /// <summary>The file it waits for: reading BlueStacks' log is not reliable (it can return an old run's lines for minutes).</summary>
        public const string ReadyFile = "debug_ready";
        public static void SayReady(State state)
        {
            Debug.Log($"{ReadyLine} ({state})");
#if UNITY_ANDROID && !UNITY_EDITOR
            System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, ReadyFile), state.ToString());
#endif
        }

        /// <summary>A MISS or a soaked hit is frozen this long after it shows (Time.timeScale 0), its float mid-rise, for the shot.</summary>
        public static float FreezeAfter(State state) => state == State.Miss || state == State.Barrier || state == State.Broken ? 0.3f : state == State.Hit ? 0.08f : state == State.Knockout ? HeroFigure.FallSeconds / 2 : -1;

        /// <summary>The first seed whose fight shows the state within a few actions, the computer choosing for both sides.</summary>
        public static int SeedFor(GameData data, State state)
        {
            if (state == State.Fight && Seed > 0) return Seed;
            if (!PlaysYourSide(state) || state == State.Fight) return 1;
            for (var seed = 1; seed <= 5000; seed++)
            {
                var fight = Fight.Create(data, data.Teams[Team], BattleScreen.CrewFor(data, seed), seed);
                Prepare(fight, state);
                if (Reached(state, fight.StartEvents)) return seed;
                for (var i = 0; i < Actions && fight.Outcome == Outcome.Going; i++)
                {
                    fight.AdvanceToChoice();
                    if (fight.Acting == null) break;
                    if (Reached(state, fight.Act(EnemyAI.Choose(fight)))) return seed;
                }
            }
            throw new InvalidOperationException("DebugStart: no seed up to 5000 shows " + state);
        }
    }

    /// <summary>Sits beside the AudioListener and writes its finished mix as raw 32-bit samples (stereo), so clipping can be measured (card 99).</summary>
    public sealed class MixRecorder : MonoBehaviour
    {
        System.IO.BinaryWriter file;

        void Awake()
        {
            file = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(Application.persistentDataPath, DebugStart.MixFile)));
            Debug.Log($"Sound mix: {AudioSettings.outputSampleRate} a second, from {Time.unscaledTime:0.000}");
        }

        // Unity calls this on its sound thread with each piece of the mix.
        void OnAudioFilterRead(float[] samples, int channels)
        {
            if (file == null) return;
            var bytes = new byte[samples.Length * 4];
            Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
            file.Write(bytes);
        }

        void OnDestroy()
        {
            var open = file;
            file = null;
            open?.Dispose();
        }
    }
}
#endif

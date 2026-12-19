using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Plays the sound effects (01 Vision S2): at most eight at once on eight AudioSources (Unity's "loudspeakers"), never the
    /// same file twice in a row, each play a little higher or lower and a little quieter than the last. It counts each sound's
    /// seconds itself (<see cref="Step"/>), so the rules can be tested without hearing anything.
    /// </summary>
    public sealed class EffectsPlayer
    {
        sealed class Voice
        {
            public AudioSource Source;
            public string Name;
            /// <summary>Seconds left; 0 or less = free.</summary>
            public float Left;
            public float Level, Fade, FadeSeconds;
            public bool Held;
        }

        readonly SoundData data;
        readonly Dictionary<string, AudioClip[]> files;
        readonly Dictionary<string, AudioClip> last = new Dictionary<string, AudioClip>();
        readonly Voice[] voices;
        readonly System.Random random = new System.Random();   // its own, so no sound moves the fight's dice

        /// <summary>The Effects slider, 0–1.</summary>
        public float Volume { get; set; } = 1;
        /// <summary>Told of every sound as it starts: the file and how loud (slider included). For the tests and the sound log.</summary>
        public Action<AudioClip, float> Played;

        public EffectsPlayer(GameObject on, SoundData data, IEnumerable<AudioClip> clips)
        {
            this.data = data;
            files = data.Effects.Keys.ToDictionary(name => name, name => clips.Where(c => IsFileOf(c.name, name)).ToArray());
            voices = Enumerable.Range(0, (int)data["most_effects"]).Select(_ => new Voice { Source = NewSource(on) }).ToArray();
        }

        internal static AudioSource NewSource(GameObject on)
        {
            var source = on.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        // "sfx_12_miss" owns "sfx_12_miss_01" and "_02".
        static bool IsFileOf(string file, string name) =>
            file == name || file.StartsWith(name + "_") && int.TryParse(file.Substring(name.Length + 1), out _);

        /// <summary>The files a sound can play.</summary>
        public IReadOnlyList<AudioClip> FilesOf(string name) => files[name];

        /// <summary>How many sounds are playing (held ones too).</summary>
        public int Count => voices.Count(v => v.Left > 0);

        public bool Sounding(string name) => voices.Any(v => v.Left > 0 && v.Name == name);

        /// <summary>Plays a sound now, <paramref name="scale"/> (0–1) times as loud as its file.</summary>
        public void Play(string name, float scale = 1)
        {
            var clips = files[name];
            var voice = FreeVoice();
            if (clips.Length == 0 || voice == null) return;

            last.TryGetValue(name, out var before);
            var choices = clips.Length > 1 ? clips.Where(c => c != before).ToArray() : clips;
            var clip = last[name] = choices[random.Next(choices.Length)];
            voice.Name = name;
            voice.Source.clip = clip;
            voice.Source.pitch = 1 + data["pitch_shift"] * (float)(2 * random.NextDouble() - 1);
            // Only down: the files are levelled so that nothing distorts.
            voice.Level = (float)data.Effects[name] * scale * (1 - data["volume_shift"] * (float)random.NextDouble());
            voice.Left = clip.length / voice.Source.pitch;
            voice.Fade = 1;
            voice.FadeSeconds = 0;
            voice.Held = false;
            voice.Source.volume = voice.Level * Volume;
            voice.Source.Play();
            Played?.Invoke(clip, voice.Source.volume);
        }

        // A free one, or the ordinary sound nearest its end makes room; a cut-in sound never does.
        Voice FreeVoice() =>
            voices.FirstOrDefault(v => v.Left <= 0) ?? voices.Where(v => !SoundData.IsCutIn(v.Name)).OrderBy(v => v.Left).FirstOrDefault();

        /// <summary>Fades a sound that is playing down to nothing.</summary>
        public void FadeOut(string name, float seconds)
        {
            foreach (var v in voices.Where(v => v.Left > 0 && v.Name == name)) v.FadeSeconds = seconds;
        }

        /// <summary>The fight is paused: what is playing waits where it is until <see cref="CarryOn"/>. New sounds still play (the panel's).</summary>
        public void Hold()
        {
            foreach (var v in voices.Where(v => v.Left > 0))
            {
                v.Held = true;
                v.Source.Pause();
            }
        }

        public void CarryOn()
        {
            foreach (var v in voices.Where(v => v.Held))
            {
                v.Held = false;
                v.Source.UnPause();
            }
        }

        public void StopAll()
        {
            foreach (var v in voices) Stop(v);
        }

        static void Stop(Voice v)
        {
            v.Left = 0;
            v.Held = false;
            v.Source.Stop();
        }

        public void Step(float seconds)
        {
            foreach (var v in voices)
            {
                if (v.Left <= 0 || v.Held) continue;
                v.Left -= seconds;
                if (v.FadeSeconds > 0) v.Fade -= seconds / v.FadeSeconds;
                if (v.Fade <= 0) Stop(v);
                else v.Source.volume = v.Level * v.Fade * Volume;
            }
        }
    }
}

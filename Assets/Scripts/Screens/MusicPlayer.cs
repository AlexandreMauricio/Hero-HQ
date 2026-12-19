using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Plays the music (01 Vision S3): one loop at a time, the old one fading out before the next starts, and <i>ducking</i> (the
    /// music drops by itself so the Ultimate can be heard, then comes back).
    /// </summary>
    public sealed class MusicPlayer
    {
        readonly SoundData data;
        readonly Dictionary<string, AudioClip> clips;
        readonly AudioSource source;
        string wanted;
        float fade = 1, fadeSeconds, duck;   // fade 0–1; duck in decibels, 0 = not ducked

        /// <summary>The Music slider, 0–1.</summary>
        public float Volume { get; set; } = 1;
        /// <summary>True from an Ultimate's wind-up until its hits are over.</summary>
        public bool Ducked { get; set; }
        /// <summary>Another app is playing: ours stays silent.</summary>
        public bool Silent { get => source.mute; set => source.mute = value; }
        /// <summary>The loop that is playing (fading out included), or null.</summary>
        public string Playing { get; private set; }
        /// <summary>How loud it is now, 0–1.</summary>
        public float Level => source.volume;

        public MusicPlayer(GameObject on, SoundData data, IEnumerable<AudioClip> all)
        {
            this.data = data;
            clips = all.Where(c => data.Music.ContainsKey(c.name)).ToDictionary(c => c.name);
            source = EffectsPlayer.NewSource(on);
            source.loop = true;
        }

        /// <summary>Changes to a loop, or to silence (null), once the one playing has faded out. The same loop plays on.</summary>
        public void Play(string name, float fadeOutSeconds)
        {
            wanted = name;
            fadeSeconds = fadeOutSeconds;
        }

        public void Step(float seconds)
        {
            if (Playing != null) fade = Mathf.Clamp01(fade + (wanted == Playing ? seconds : -seconds) / fadeSeconds);
            if (wanted != Playing && (Playing == null || fade <= 0))
            {
                source.Stop();
                Playing = wanted;
                fade = 1;
                if (Playing != null)
                {
                    source.clip = clips[Playing];
                    source.Play();
                }
            }
            var depth = data["duck_decibels"];
            duck = Mathf.MoveTowards(duck, Ducked ? -depth : 0, depth * seconds / data[Ducked ? "duck_down" : "duck_up"]);
            source.volume = Playing == null ? 0 : (float)data.Music[Playing] * Volume * fade * Mathf.Pow(10, duck / 20);
        }
    }
}

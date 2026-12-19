using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Plays the music (01 Vision S3): one loop at a time, the old one fading out before the next starts, and <i>ducking</i> (the
    /// music drops by itself so the Ultimate can be heard, then comes back). A fight's ending (S8) plays once on a source of its
    /// own, over the battle loop's fade; the next loop waits until it has faded.
    /// </summary>
    public sealed class MusicPlayer
    {
        readonly SoundData data;
        readonly Dictionary<string, AudioClip> clips;
        readonly AudioSource source, endingSource;
        string wanted;
        float fade = 1, fadeSeconds, duck;   // fade 0–1; duck in decibels, 0 = not ducked
        float endingLeft, endingFade;        // seconds of the ending still to play; 0–1

        /// <summary>The Music slider, 0–1.</summary>
        public float Volume { get; set; } = 1;
        /// <summary>True from an Ultimate's wind-up until its hits are over.</summary>
        public bool Ducked { get; set; }
        /// <summary>Another app is playing: ours stays silent.</summary>
        public bool Silent { get => source.mute; set => source.mute = endingSource.mute = value; }
        /// <summary>The loop that is playing (fading out included), or null.</summary>
        public string Playing { get; private set; }
        /// <summary>How loud it is now, 0–1.</summary>
        public float Level => source.volume;
        /// <summary>The fight's ending that is playing (fading out included), or null.</summary>
        public string Ending { get; private set; }
        public float EndingLevel => Ending == null ? 0 : endingSource.volume;

        public MusicPlayer(GameObject on, SoundData data, IEnumerable<AudioClip> all)
        {
            this.data = data;
            clips = all.Where(c => data.Music.ContainsKey(c.name)).ToDictionary(c => c.name);
            source = EffectsPlayer.NewSource(on);
            source.loop = true;
            endingSource = EffectsPlayer.NewSource(on);
        }

        /// <summary>Changes to a loop, or to silence (null), once the one playing has faded out. The same loop plays on.
        /// A loop also cuts an ending short, with the same fade.</summary>
        public void Play(string name, float fadeOutSeconds)
        {
            wanted = name;
            fadeSeconds = fadeOutSeconds;
        }

        /// <summary>Plays a fight's ending now, once, whatever the loop is doing.</summary>
        public void PlayOnce(string name)
        {
            Ending = name;
            endingSource.clip = clips[name];
            endingLeft = endingSource.clip.length;
            endingFade = 1;
            SetEndingVolume();
            endingSource.Play();
        }

        void SetEndingVolume() => endingSource.volume = (float)data.Music[Ending] * Volume * endingFade;

        void StepEnding(float seconds)
        {
            if (Ending == null) return;
            endingLeft -= seconds;
            if (wanted != null) endingFade -= seconds / fadeSeconds;
            if (endingLeft > 0 && endingFade > 0) SetEndingVolume();
            else
            {
                endingSource.Stop();
                Ending = null;
            }
        }

        public void Step(float seconds)
        {
            StepEnding(seconds);
            if (Playing != null) fade = Mathf.Clamp01(fade + (wanted == Playing ? seconds : -seconds) / fadeSeconds);
            if (wanted != Playing && (Playing == null || fade <= 0) && (wanted == null || Ending == null))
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
